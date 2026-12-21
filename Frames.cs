using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Cryptography;
namespace Pulse {
 internal sealed class Frames : IDisposable {
  readonly FrameWindow frames=new FrameWindow();
  readonly string tool=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"PresentMon.exe");
  readonly string session="Pulse01_"+Guid.NewGuid().ToString("N");
  readonly object gate=new object();
  Process proc;
  FileStream fileLock;
  int swap=-1,ms=-1,time=-1;
  long lastDelivery;
  volatile string status="";
  long retry;
  uint pid;
  ProcessStartInfo Options(string args){
   return new ProcessStartInfo(tool,args){WorkingDirectory=Environment.SystemDirectory,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
  }
  public void Target(uint id){
   if(pid!=id){Stop();pid=id;retry=0;}
   if(id==0)return;
   if(proc!=null){
    if(!proc.HasExited)return;
    Stop();status="offline";retry=Stopwatch.GetTimestamp()+20*Stopwatch.Frequency;return;
   }
   if(Stopwatch.GetTimestamp()<retry)return;
   retry=Stopwatch.GetTimestamp()+30*Stopwatch.Frequency;
   try{
    if(fileLock==null){
     fileLock=File.Open(tool,FileMode.Open,FileAccess.Read,FileShare.Read);
     using(var sha=SHA256.Create()){
      if(BitConverter.ToString(sha.ComputeHash(fileLock)).Replace("-","")!="809C339627136CB618B1C702A330045614D90BED42A9A4C74F0D817D8142845A"){
       fileLock.Dispose();fileLock=null;status="file";return;
      }
     }
    }
    var p=new Process();
    p.StartInfo=Options("--process_id "+id+" --session_name "+session+" --output_stdout --v1_metrics --no_console_stats --no_track_display --no_track_gpu --no_track_input --terminate_on_proc_exit");
    p.OutputDataReceived+=Data;
    p.ErrorDataReceived+=delegate(object src,DataReceivedEventArgs e){if(e.Data!=null&&e.Data.StartsWith("error",StringComparison.OrdinalIgnoreCase))status="offline";};
    status="wait";p.Start();proc=p;p.BeginOutputReadLine();p.BeginErrorReadLine();
   }catch{Stop();status="file";}
  }
  void Data(object sender,DataReceivedEventArgs e){
   string line=e.Data;if(String.IsNullOrEmpty(line)||sender!=proc)return;
   var f=line.Split(',');
   if(ms<0||time<0||swap<0){
    for(int i=0;i<f.Length;i++){
     if(String.Equals(f[i],"MsBetweenPresents",StringComparison.OrdinalIgnoreCase))ms=i;
     if(String.Equals(f[i],"SwapChainAddress",StringComparison.OrdinalIgnoreCase))swap=i;
     if(String.Equals(f[i],"TimeInSeconds",StringComparison.OrdinalIgnoreCase))time=i;
    }
    return;
   }
   if(ms>=f.Length||swap>=f.Length||time>=f.Length)return;
   double v,t;
   if(!double.TryParse(f[ms],NumberStyles.Float,CultureInfo.InvariantCulture,out v)||
      !double.TryParse(f[time],NumberStyles.Float,CultureInfo.InvariantCulture,out t))return;
   lock(gate){
    if(sender!=proc)return;
    if(frames.Push(t,f[swap],v))lastDelivery=Stopwatch.GetTimestamp();
   }
  }
  public string Pack(){
   if(pid==0)return "|0||||";
   string prefix="|"+pid+"|";
   // Receipt time only detects a stale pipe. Window boundaries come from PresentMon.
   lock(gate){
    if(lastDelivery==0||Stopwatch.GetTimestamp()-lastDelivery>Stopwatch.Frequency)return prefix+"|||"+status;
    var window=frames.Read(frames.Latest);
    if(window==null)return prefix+"|||"+status;
    return prefix+window.Encode();
   }
  }
  void Stop(){
   var p=proc;proc=null;
   if(p!=null){
    try{
     if(!p.HasExited){
      using(var end=Process.Start(Options("--session_name "+session+" --terminate_existing_session"))){end.WaitForExit(2200);}
      if(!p.WaitForExit(2200))p.Kill();
     }
    }catch{try{if(!p.HasExited)p.Kill();}catch{}}
    p.Dispose();
   }
   lock(gate){frames.Clear();lastDelivery=0;ms=swap=time=-1;status="";}
  }
  public void Dispose(){Stop();if(fileLock!=null)fileLock.Dispose();}
 }
}
