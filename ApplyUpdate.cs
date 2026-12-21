using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;

namespace Pulse {
 // Never unpack arbitrary paths. Files owned by the user (including games.txt,
 // pulse.ini, updates.ini, screenshots and running logs) cannot enter this list.
 internal sealed class PortableUpdate:IDisposable {
  internal static readonly string[] Files={"Pulse.exe","Pulse.Sensor.exe","Guide.ru.txt","Guide.en.txt","Guide.zh-CN.txt","games.example.txt",
   "Licenses/Components.txt","Licenses/HidSharp.txt","Licenses/LibreHardwareMonitor-notices.txt",
   "Licenses/Microsoft.NET.txt","Licenses/MPL-2.0.txt","Licenses/PresentMon.txt"};
  readonly string root,stage;
  bool recovery;
  public PortableUpdate(string folder){
   root=folder;stage=Path.Combine(root,".pulse-"+Guid.NewGuid().ToString("N"));
  }
  static void NoLink(string path){
   if((File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0)throw new IOException();
  }
  // Windows may briefly retain an image or scan a freshly written EXE.
  // Only retry sharing/lock violations, before advancing to the next file.
  static void MoveFile(string src,string dest,string backup,bool replace){
   for(int attempt=0;;attempt++){
    try{
     if(replace)File.Replace(src,dest,backup);
     else File.Move(src,dest);
     return;
    }catch(IOException ex){
     int code=ex.HResult&0xffff;
     if((code!=32&&code!=33)||attempt>=25||!File.Exists(src))throw;
     Thread.Sleep(120);
    }
   }
  }
  public void Prepare(Stream file,Version version){
   NoLink(root);
   string licenses=Path.Combine(root,"Licenses");
   if(Directory.Exists(licenses))NoLink(licenses);
   Directory.CreateDirectory(stage);
   var wanted=new HashSet<string>(Files,StringComparer.Ordinal);
   using(var zip=new ZipArchive(file,ZipArchiveMode.Read,true)){
    if(zip.Entries.Count!=Files.Length)throw new InvalidDataException();
    long remaining=Release.MaxSize;
    foreach(var item in zip.Entries){
     if(!wanted.Remove(item.FullName)||item.Length<=0||item.Length>remaining)throw new InvalidDataException();
     string path=Path.Combine(stage,item.Name);
     using(Stream src=item.Open())
     using(var dest=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None)){
      byte[] buf=new byte[65536];int n;
      while((n=src.Read(buf,0,buf.Length))>0){
       if(n>remaining)throw new InvalidDataException();
       remaining-=n;dest.Write(buf,0,n);
      }
      if(dest.Length!=item.Length)throw new InvalidDataException();
     }
    }
   }
   if(AssemblyName.GetAssemblyName(Path.Combine(stage,"Pulse.exe")).Version.ToString(3)!=version.ToString())
    throw new InvalidDataException();
   AssemblyName.GetAssemblyName(Path.Combine(stage,"Pulse.Sensor.exe"));
  }
  public void Install(){
   string licenses=Path.Combine(root,"Licenses");
   Directory.CreateDirectory(licenses);NoLink(licenses);
   var done=new Stack<string>();
   try{
    // Replace the main executable last. All moves stay on the same volume.
    for(int i=Files.Length-1;i>=0;i--){
     string dest=Path.Combine(root,Files[i]),src=Path.Combine(stage,Path.GetFileName(dest));
     bool present=File.Exists(dest);
     if(present)NoLink(dest);
     MoveFile(src,dest,src+".bak",present);
     done.Push(dest);
    }
   }catch{
    while(done.Count!=0){
     string dest=done.Pop(),backup=Path.Combine(stage,Path.GetFileName(dest))+".bak";
     try{
      if(File.Exists(backup))MoveFile(backup,dest,null,true);
      else File.Delete(dest);
     }catch(Exception){recovery=true;}
    }
    throw;
   }
  }
  public void Dispose(){
   if(recovery)return; // Keep recovery copies if even rollback was blocked.
   try{
    foreach(string f in Files){
     string path=Path.Combine(stage,Path.GetFileName(f));
     File.Delete(path);File.Delete(path+".bak");
    }
    Directory.Delete(stage,false);
   }catch(IOException){}catch(UnauthorizedAccessException){}
  }
 }

 // The helper is an unprivileged copy of Pulse in a fresh temporary directory.
 // It prepares everything while the UI still runs and waits for explicit commit.
 internal static class ApplyUpdate {
  static string Folder(Guid id){return Path.Combine(Path.GetTempPath(),"PulseUpdate-"+id.ToString("N"));}
  static string Package(string dir,bool installed){return Path.Combine(dir,installed?"Pulse.msi":"Pulse.zip");}
  static string Helper(string dir){return Path.Combine(dir,"Apply.exe");}
  internal static void Cleanup(Guid id){
   string dir=Folder(id);
   for(int i=0;i<30&&Directory.Exists(dir);i++){
    try{
     if((File.GetAttributes(dir)&FileAttributes.ReparsePoint)!=0)return;
     File.Delete(Helper(dir));File.Delete(Package(dir,true));File.Delete(Package(dir,false));
     Directory.Delete(dir,false);return;
    }catch(IOException){}catch(UnauthorizedAccessException){}
    Thread.Sleep(100);
   }
  }
  internal static async Task<bool> Start(Release release,CancellationToken cancel,Action<int> progress,Func<bool> canClose){
   if(release.Version<=Release.Current)throw new InvalidOperationException();
   Guid id=Guid.NewGuid();
   string dir=Folder(id);
   bool sent=false;
   try{
    await Task.Run(delegate{
     Directory.CreateDirectory(dir);
     release.Download(Package(dir,release.Installed),cancel,progress);
     File.Copy(typeof(ApplyUpdate).Assembly.Location,Helper(dir),false);
    });
    cancel.ThrowIfCancellationRequested();
    if(!canClose())return false;
    using(var parent=Process.GetCurrentProcess())
    using(var child=Process.Start(new ProcessStartInfo(Helper(dir),"--apply-update "+id.ToString("N")+" "+parent.Id+" "+
     release.Version+" "+release.Digest+" "+release.Size+" "+Lang.Index+" "+(release.Installed?"1":"0")){
     WorkingDirectory=dir,UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true}))
    using(var input=child.StandardInput){
     var answer=child.StandardOutput.ReadLineAsync();
     if(await Task.WhenAny(answer,Task.Delay(30000,cancel))!=answer||await answer!="ready")throw new IOException();
     cancel.ThrowIfCancellationRequested();
     if(!canClose())return false;
     input.WriteLine("commit");input.Flush();
     sent=true;return true;
    }
   }finally{
    if(!sent)ThreadPool.QueueUserWorkItem(delegate{Cleanup(id);});
   }
  }
  static bool InstallMsi(string path){
   using(var p=Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory,"msiexec.exe"),
    "/i \""+path+"\" /passive /norestart"){UseShellExecute=false,WorkingDirectory=Environment.SystemDirectory})){
    p.WaitForExit();return p.ExitCode==0||p.ExitCode==3010;
   }
  }
  internal static int Run(string[] args){
   Guid id;int pid,language,size;
   if(args.Length!=8||!Guid.TryParseExact(args[1],"N",out id)||!int.TryParse(args[2],out pid)||
    !int.TryParse(args[5],out size)||!int.TryParse(args[6],out language)||language<0||language>2||
    (args[7]!="1"&&args[7]!="0"))return 87;
   string dir=Folder(id),exe=null;
   bool committed=false,ok=false;
   try{
    if(!String.Equals(typeof(ApplyUpdate).Assembly.Location,Helper(dir),StringComparison.OrdinalIgnoreCase))return 87;
    var release=new Release(Release.Stable(args[3]),args[7]=="1",args[4],size);
    if(release.Version<=Release.Current)return 87;
    using(var parent=Process.GetProcessById(pid)){
     exe=parent.MainModule.FileName;
     string root=Path.GetDirectoryName(exe);
     if(!String.Equals(Path.GetFileName(exe),"Pulse.exe",StringComparison.OrdinalIgnoreCase)||
       Release.IsInstalled(root)!=release.Installed||!Identical(exe,Helper(dir)))return 87;
     string package=Package(dir,release.Installed);
     using(var file=File.OpenRead(package))
     using(var portable=release.Installed?null:new PortableUpdate(root)){
      release.Verify(file);
      if(portable!=null)portable.Prepare(file,release.Version);
      Console.WriteLine("ready");Console.Out.Flush();
      if(Console.ReadLine()!="commit"||!parent.WaitForExit(30000))return 1223;
      committed=true;
      if(release.Installed){
       if(!InstallMsi(package))throw new IOException();
      }else portable.Install();
      ok=AssemblyName.GetAssemblyName(exe).Version.ToString(3)==release.Version.ToString();
     }
    }
   }catch(Exception){ok=false;}
   if(!committed)return 1;
   try{
    if(!ok)MessageBox.Show(Lang.T("Не удалось обновить Pulse. Закрой другие копии и повтори попытку.",language),
     "Pulse",MessageBoxButton.OK,MessageBoxImage.Warning);
    File.Delete(Package(dir,args[7]=="1"));
   }catch(Exception){}
   try{
    if(File.Exists(exe))Process.Start(new ProcessStartInfo(exe,"--updated "+id.ToString("N")){
     UseShellExecute=false,WorkingDirectory=Path.GetDirectoryName(exe)});
   }catch(Exception){return 1;}
   return ok?0:1;
  }
  static bool Identical(string a,string b){
   using(var x=File.OpenRead(a))using(var y=File.OpenRead(b))using(var sha=System.Security.Cryptography.SHA256.Create())
    return x.Length==y.Length&&BitConverter.ToString(sha.ComputeHash(x))==BitConverter.ToString(sha.ComputeHash(y));
  }
 }
}
