using System;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Threading;
using System.Security.Cryptography;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

namespace Pulse {
 internal static class VerifyUpdates {
  static void Require(bool ok,string msg){if(!ok)throw new Exception(msg);}
  static void Refuse(Action test){
   try{test();}catch(InvalidDataException){return;}catch(IOException){return;}
   throw new Exception("unexpected acceptance");
  }
  static Release Parse(string json,bool installed){
   using(var stream=new MemoryStream(Encoding.UTF8.GetBytes(json)))return Release.Parse(stream,installed);
  }
  static string Sha(byte[] input){
   using(var sha=SHA256.Create())return BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
  }
  static byte[] Zip(string exe,string sensor,bool escape){
   using(var mem=new MemoryStream()){
    using(var archive=new ZipArchive(mem,ZipArchiveMode.Create,true)){
     foreach(string name in PortableUpdate.Files){
      string entry=escape&&name=="Guide.ru.txt"?"../pulse.ini":name;
      using(var dest=archive.CreateEntry(entry).Open()){
       if(name=="Pulse.exe"||name=="Pulse.Sensor.exe"){
        using(var stream=File.OpenRead(name=="Pulse.exe"?exe:sensor))stream.CopyTo(dest);
       }else dest.WriteByte(17);
      }
     }
    }
    return mem.ToArray();
   }
  }
  static void Test(string root){
   var v=new Version("1.10.0");
   var msi=Release.Name(v,true);var zip=Release.Name(v,false);
   var data=Encoding.UTF8.GetBytes("test");
   var hash=Sha(data);
   string json="{\"draft\":false,\"prerelease\":false,\"tag_name\":\"v1.10.0\",\"assets\":[";
   string asset="{\"state\":\"uploaded\",\"name\":\"{0}\",\"digest\":\"sha256:"+hash+"\",\"size\":4}";
   json+=asset.Replace("{0}",msi)+","+asset.Replace("{0}",zip)+"]}";
   var portable=Parse(json,false);
   Require(portable.Version>new Version("1.9.9")&&portable.Url.EndsWith("/"+zip)&&Parse(json,true).Url.EndsWith("/"+msi),"selection");
   Require(!Release.Allowed(new Uri("http://github.com/x"))&&!Release.Allowed(new Uri("https://github.com.example.com/x"))&&
    !Release.Allowed(new Uri("https://github.com:9090/x"))&&Release.Allowed(new Uri("https://release-assets.githubusercontent.com/download")),"redirects");
   foreach(string bad in new[]{json.Replace("false","true"),json.Replace("v1.10.0","v1.10.0-beta"),json.Replace("v1.10.0","v../x"),
    json.Replace("sha256:","md5:"),json.Replace("uploaded","open"),json.Replace(zip,msi),json.Replace(msi,zip),json.Replace(":4}",":999999999}")}){
    Refuse(()=>Parse(bad,false));
   }
   portable.Verify(new MemoryStream(data));
   Refuse(()=>portable.Verify(new MemoryStream(new byte[4])));
   Refuse(()=>portable.Verify(new MemoryStream(new byte[3])));
   Require(Release.SameLocation(root,root.ToUpperInvariant()+"\\")&&!Release.SameLocation(root,root+"-other"),"installation root");
   var prefs=new UpdatePrefs(root);
   var now=DateTime.UtcNow;
   Require(prefs.Due(now),"first check");prefs.Checked=now;prefs.Latest=v;
   Require(!prefs.Due(now.AddHours(23))&&prefs.Due(now.AddDays(1)),"check interval");
   prefs.Enabled=false;Require(prefs.Save(),"write opt-out");prefs=new UpdatePrefs(root);
   Require(!prefs.Due(now.AddDays(8))&&prefs.Latest==v,"persist opt-out");
   Console.WriteLine("PASS release channel, package selection, integrity, URL restrictions, daily checks and opt-out");
   string exe=Path.GetFullPath("bin/Pulse.exe"),sensor=Path.GetFullPath("bin/Pulse.Sensor.exe");
   var expected=new Version(System.Reflection.AssemblyName.GetAssemblyName(exe).Version.ToString(3));
   var bytes=Zip(exe,sensor,false);
   var user=new[]{"pulse.ini","games.txt","Logs/game.csv","Screenshots/image.png","Licenses/extra.txt","custom.dll"};
   Directory.CreateDirectory(Path.Combine(root,"Licenses"));
   Directory.CreateDirectory(Path.Combine(root,"Logs"));Directory.CreateDirectory(Path.Combine(root,"Screenshots"));
   foreach(var f in user)File.WriteAllText(Path.Combine(root,f),"user");
   foreach(var f in PortableUpdate.Files)File.WriteAllText(Path.Combine(root,f),"old");
   using(var x=new PortableUpdate(root))Refuse(()=>x.Prepare(new MemoryStream(Zip(exe,sensor,true)),expected));
   using(var x=new PortableUpdate(root))Refuse(()=>x.Prepare(new MemoryStream(bytes),new Version("0.0.1")));
   using(var x=new PortableUpdate(root)){
    x.Prepare(new MemoryStream(bytes),expected);
    using(var locked=new FileStream(Path.Combine(root,"Pulse.Sensor.exe"),FileMode.Open,FileAccess.Read,FileShare.None))
     Refuse(x.Install);
   }
   foreach(string f in PortableUpdate.Files)Require(File.ReadAllText(Path.Combine(root,f))=="old","rollback "+f);
   using(var x=new PortableUpdate(root)){x.Prepare(new MemoryStream(bytes),expected);x.Install();}
   Require(Sha(File.ReadAllBytes(Path.Combine(root,"Pulse.exe")))==Sha(File.ReadAllBytes(exe)),"app replacement");
   foreach(string f in user)Require(File.ReadAllText(Path.Combine(root,f))=="user","retention "+f);
   Require(!new UpdatePrefs(root).Enabled&&Directory.GetDirectories(root,".pulse-*").Length==0,"cleanup");
   Console.WriteLine("PASS traversal and wrong-version rejection, locked-file rollback, portable update and retained user files");
  }
  static int Main(string[] args){
   string root=Path.GetFullPath(Path.Combine("test12","upgrade-"+Guid.NewGuid().ToString("N")));
   Directory.CreateDirectory(root);
   try{
    Test(root);
    if(args.Length==1&&args[0]=="--live"){
     foreach(bool installed in new[]{true,false}){
      var release=Release.Check(installed,CancellationToken.None);
      release.Download(Path.Combine(root,Release.Name(release.Version,installed)),CancellationToken.None,null);
      Console.WriteLine("PASS fresh check and verified download "+release.Url+" "+release.Digest);
     }
    }
    return 0;
   }catch(Exception e){Console.WriteLine(e);return 1;}
   finally{Directory.Delete(root,true);}
  }
 }
}
