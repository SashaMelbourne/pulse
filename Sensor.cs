using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Reflection;
using System.Threading;
using System.Collections.Generic;
using System.Globalization;
using System.Security.Principal;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.ServiceProcess;
using Microsoft.Win32.SafeHandles;
using LibreHardwareMonitor.Hardware;
[assembly:AssemblyTitle("Pulse Sensor")]
[assembly:AssemblyProduct("Pulse Sensors")]
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Pulse {
 internal sealed class Sensor:ServiceBase {
  [DllImport("kernel32.dll")]static extern bool GetNamedPipeServerSessionId(SafePipeHandle h,out uint id);
  [DllImport("kernel32.dll")]static extern bool ProcessIdToSessionId(uint pid,out uint id);
  readonly ManualResetEvent done=new ManualResetEvent(false);
  NamedPipeClientStream connection;
  volatile bool stopping;
  public Sensor(){ServiceName="PulseSensors";AutoLog=false;CanStop=true;}
  static readonly Dictionary<string, Assembly> loaded=new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
  static Assembly Embedded(object sender, ResolveEventArgs e) {
   string name=new AssemblyName(e.Name).Name;
   if(String.IsNullOrEmpty(name)||name.EndsWith(".resources"))return null;
   lock(loaded){
    Assembly a;
    if(loaded.TryGetValue(name,out a))return a;
    using(Stream st=Assembly.GetExecutingAssembly().GetManifestResourceStream("lib."+name+".dll")){
     if(st==null)return null;
     using(var ms=new MemoryStream()){ st.CopyTo(ms); a=Assembly.Load(ms.ToArray()); }
    }
    loaded[name]=a;
    return a;
   }
  }
  static void Main() {
   AppDomain.CurrentDomain.AssemblyResolve+=Embedded;
   using(var host=new Sensor())Run(host);
  }
  protected override void OnStart(string[] args){
   Guid token;
   if(args.Length!=1 || !Guid.TryParseExact(args[0],"N",out token))throw new ArgumentException("Open Pulse to start the sensors.");
   ThreadPool.QueueUserWorkItem(delegate{
    try { Serve(token); }catch(Exception){}
    finally{done.Set();if(!stopping)try{Stop();}catch{}}
   });
  }
  protected override void OnStop(){
   stopping=true;
   var c=connection;
   if(c!=null)try{c.Dispose();}catch{}
   done.WaitOne(9000);
  }
  void Serve(Guid token) {
   try {
    using(var pipe=new NamedPipeClientStream(".","PulseData_"+token.ToString("N"),PipeDirection.InOut,PipeOptions.Asynchronous,TokenImpersonationLevel.Anonymous)){
     connection=pipe;
     if(stopping)return;
     pipe.Connect(6500);
     uint session;
     if(!GetNamedPipeServerSessionId(pipe.SafePipeHandle,out session)||session==0)return;
     using(StreamWriter w=new StreamWriter(pipe, new UTF8Encoding(false))){
      w.AutoFlush=true;
      using(var fps=new Frames()){
       try{ReadOnly(w,pipe,session,fps);} catch(IOException){return;} catch(Exception ex){ w.WriteLine("ERROR|"+ex.GetType().Name);return; }
      }
     }
    }
   }catch(IOException){}catch(ObjectDisposedException){}finally{connection=null;}
  }
  static uint Target(NamedPipeClientStream pipe,uint session){
   var data=new byte[4];
   int got=0;
   while(got<4){
    var pending=pipe.ReadAsync(data,got,4-got);
    if(!pending.Wait(12000)||pending.Result==0)throw new EndOfStreamException();
    got+=pending.Result;
   }
   uint id=BitConverter.ToUInt32(data,0),owner;
   return id>0&&ProcessIdToSessionId(id,out owner)&&owner==session?id:0;
  }
  static string F(double val){return double.IsNaN(val)?"":val.ToString("0.##",CultureInfo.InvariantCulture);}
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void ReadOnly(StreamWriter w,NamedPipeClientStream pipe,uint session,Frames fps) {
   var pc=new Computer{IsCpuEnabled=true};
   try{
    pc.Open();
    IHardware cpu=null;
    foreach(IHardware h in pc.Hardware)if(h.HardwareType==HardwareType.Cpu){cpu=h;break;}
    if(cpu==null){w.WriteLine("ERROR|NoCPU");return;}
    for(;;){
     var timer=System.Diagnostics.Stopwatch.StartNew();
     fps.Target(Target(pipe,session));
     cpu.Update();
     double package=double.NaN,cores=double.NaN,power=double.NaN,mhz=double.NaN;
     foreach(ISensor s in cpu.Sensors) {
      if(!s.Value.HasValue)continue;
      double v=s.Value.Value;
      if(s.SensorType==SensorType.Temperature&&v>0&&v<=125){
       if(s.Name=="CPU Package")package=v;
       if(s.Name=="Core Max")cores=v;
      }
      if(s.SensorType==SensorType.Power&&s.Name=="CPU Package"&&v>0&&v<700)power=v;
      if(s.SensorType==SensorType.Clock&&s.Name.IndexOf("Core",StringComparison.OrdinalIgnoreCase)>=0&&v>100&&v<9000&&(double.IsNaN(mhz)||v>mhz))mhz=v;
     }
     w.WriteLine("S|"+F(package)+"|"+F(cores)+"|"+F(power)+"|"+F(mhz)+fps.Pack());
     Thread.Sleep((int)Math.Max(50,1000-timer.ElapsedMilliseconds));
    }
   }finally{pc.Close();}
  }
 }
}
