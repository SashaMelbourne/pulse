using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;

namespace Pulse {
 internal sealed class Release {
  internal const string Latest="https://api.github.com/repos/SashaMelbourne/pulse/releases/latest";
  internal const int MaxSize=64*1024*1024;
  internal static readonly Version Current=new Version(typeof(Release).Assembly.GetName().Version.ToString(3));
  internal static readonly string Root=AppDomain.CurrentDomain.BaseDirectory;
  internal readonly Version Version;
  internal readonly bool Installed;
  internal readonly string Digest;
  internal readonly int Size;
  internal static string Name(Version v,bool installed){
   return "Pulse-"+v+(installed?"-setup-win-x64.msi":"-portable-win-x64.zip");
  }
  internal string Page {get{return Lang.Project+"/releases/tag/v"+Version;}}
  internal string Url {get{return Lang.Project+"/releases/download/v"+Version+"/"+Name(Version,Installed);}}
  internal static bool SameLocation(string path,string registered){
   return !String.IsNullOrWhiteSpace(registered)&&String.Equals(Path.GetFullPath(path).TrimEnd('\\'),
    Path.GetFullPath(registered).TrimEnd('\\'),StringComparison.OrdinalIgnoreCase);
  }
  internal static bool IsInstalled(string root){
   using(var key=Registry.CurrentUser.OpenSubKey(@"Software\SashaKovalev\Pulse"))
    return key!=null&&key.GetValue("Installed")!=null&&SameLocation(root,key.GetValue("InstallPath") as string);
  }
  internal static Version Stable(string s){
   Version v;
   return s!=null&&s.Length<=16&&Version.TryParse(s,out v)&&v.Build>=0&&v.Revision<0&&v.ToString()==s?v:null;
  }
  internal Release(Version v,bool installed,string hash,int size){
   if(v==null||hash==null||!Regex.IsMatch(hash,@"\A[0-9a-fA-F]{64}\z")||size<=0||size>MaxSize)
    throw new InvalidDataException();
   Version=v;Installed=installed;Digest=hash;Size=size;
  }
  [DataContract] sealed class Payload {
   [DataMember(IsRequired=true)] public string tag_name {get;set;}
   [DataMember(IsRequired=true)] public bool draft {get;set;}
   [DataMember(IsRequired=true)] public bool prerelease {get;set;}
   [DataMember(IsRequired=true)] public Asset[] assets {get;set;}
  }
  [DataContract] sealed class Asset {
   [DataMember] public string name {get;set;}
   [DataMember] public string state {get;set;}
   [DataMember] public string digest {get;set;}
   [DataMember] public long size {get;set;}
  }
  internal static Release Parse(Stream stream,bool installed){
   var r=(Payload)new DataContractJsonSerializer(typeof(Payload)).ReadObject(stream);
   if(r==null||r.draft||r.prerelease||r.assets==null||String.IsNullOrEmpty(r.tag_name)||r.tag_name[0]!='v')throw new InvalidDataException();
   var v=Stable(r.tag_name.Substring(1));
   if(v==null)throw new InvalidDataException();
   string expected=Name(v,installed);
   Release match=null;
   foreach(var a in r.assets){
    if(a==null||a.name!=expected)continue;
    if(match!=null||a.state!="uploaded"||a.digest==null||!a.digest.StartsWith("sha256:",StringComparison.Ordinal)||a.size<1||a.size>MaxSize)
     throw new InvalidDataException();
    match=new Release(v,installed,a.digest.Substring(7),(int)a.size);
   }
   if(match==null)throw new InvalidDataException();
   return match;
  }
  // Build URLs from the known repository and canonical version only. Never
  // follow a link supplied by release text, an asset field or a local cache.
  internal static bool Allowed(Uri u){
   return u.Scheme==Uri.UriSchemeHttps&&u.IsDefaultPort&&u.UserInfo==""&&
    (u.Host=="api.github.com"||u.Host=="github.com"||u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com");
  }
  static void Fetch(string url,Stream dest,int limit,CancellationToken cancel,Action<int> progress){
   var uri=new Uri(url);
   var sw=Stopwatch.StartNew();
   for(int step=0;step<4;step++){
    if(!Allowed(uri))throw new InvalidDataException();
    cancel.ThrowIfCancellationRequested();
    var req=(HttpWebRequest)WebRequest.Create(uri);
    req.AllowAutoRedirect=false;req.Timeout=12000;req.ReadWriteTimeout=12000;
    req.UserAgent="Pulse/"+Current;
    req.Accept=url==Latest?"application/vnd.github+json":"application/octet-stream";
    using(cancel.Register(req.Abort))
    using(var resp=(HttpWebResponse)req.GetResponse()){
     int code=(int)resp.StatusCode;
     if(code==301||code==302||code==303||code==307||code==308){
      uri=new Uri(uri,resp.Headers["Location"]);continue;
     }
     if(code!=200||resp.ContentLength>limit)throw new InvalidDataException();
     using(Stream src=resp.GetResponseStream()){
      byte[] buf=new byte[65536];int n,total=0,last=-1;
      while((n=src.Read(buf,0,buf.Length))>0){
       cancel.ThrowIfCancellationRequested();
       if(sw.Elapsed.TotalSeconds>120||total+n>limit)throw new InvalidDataException();
       dest.Write(buf,0,n);total+=n;
       int pct=(int)(100L*total/limit);
       if(progress!=null&&last!=pct){last=pct;progress(pct);}
      }
     }
     return;
    }
   }
   throw new InvalidDataException();
  }
  internal static Release Check(bool installed,CancellationToken cancel){
   using(var mem=new MemoryStream()){
    Fetch(Latest,mem,1024*1024,cancel,null);
    mem.Position=0;return Parse(mem,installed);
   }
  }
  internal void Verify(Stream file){
   file.Position=0;
   using(var sha=SHA256.Create()){
    if(file.Length!=Size||!String.Equals(BitConverter.ToString(sha.ComputeHash(file)).Replace("-",""),Digest,StringComparison.OrdinalIgnoreCase))
     throw new InvalidDataException();
   }
   file.Position=0;
  }
  internal void Download(string path,CancellationToken cancel,Action<int> progress){
   using(var file=new FileStream(path,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    Fetch(Url,file,Size,cancel,progress);Verify(file);
   }
  }
 }

 // Cache is for the menu badge only. Installation always needs a fresh check.
 internal sealed class UpdatePrefs {
  readonly string path;
  public bool Enabled=true;
  public DateTime Checked;
  public Version Latest;
  public UpdatePrefs(string root){
   path=Path.Combine(root,"updates.ini");
   try{
    if(!File.Exists(path))return;
    foreach(var line in File.ReadAllLines(path)){
     long ticks;
     if(line=="auto=0")Enabled=false;
     if(line.StartsWith("checked=")&&long.TryParse(line.Substring(8),out ticks)&&ticks>0&&ticks<=DateTime.UtcNow.Ticks)
      Checked=new DateTime(ticks,DateTimeKind.Utc);
     if(line.StartsWith("latest="))Latest=Release.Stable(line.Substring(7));
    }
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
  public bool Due(DateTime now){return Enabled&&(now-Checked>=TimeSpan.FromDays(1)||now<Checked);}
  public bool Save(){
   try{
    File.WriteAllLines(path,new[]{"auto="+(Enabled?1:0),"checked="+Checked.Ticks,"latest="+Latest});
    return true;
   }catch(IOException){}catch(UnauthorizedAccessException){}
   return false;
  }
 }
}
