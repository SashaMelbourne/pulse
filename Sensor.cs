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
[assembly:AssemblyVersion("1.5.1.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Pulse {
 // One set per poll. Labels here are those of LibreHardwareMonitor v0.9.6
 // (Cpu/Amd17Cpu.cs, RyzenSMU.cs, Cpu/IntelCpu.cs and Cpu/GenericCpu.cs).
 internal struct CpuReadings {
  double temperature,hot,power,clock;
  int temperaturePriority,powerPriority;
  public double Temperature{get{return temperature>0?temperature:double.NaN;}}
  public double Hot{get{return hot>0?hot:double.NaN;}}
  public double Power{get{return power>0?power:double.NaN;}}
  public double Clock{get{return clock>0?clock:double.NaN;}}

  static bool Numbered(string name,string prefix,string suffix=""){
   int end=name.Length-suffix.Length;
   if(end<=prefix.Length||!name.StartsWith(prefix,StringComparison.Ordinal)||
      !name.EndsWith(suffix,StringComparison.Ordinal))return false;
   for(int i=prefix.Length;i<end;i++)if(name[i]<'0'||name[i]>'9')return false;
   return true;
  }
  static bool Core(string name){
   return name=="CPU Core"||Numbered(name,"Core #")||Numbered(name,"CPU Core #")||
          Numbered(name,"P-Core #")||Numbered(name,"E-Core #");
  }
  static int TemperaturePriority(string name){
   // Older Ryzen models report an offset in Tctl. LHM already corrects it for Tdie.
   if(name=="CPU Package"||name=="Core (Tdie)")return 5;
   if(name=="Core (Tctl/Tdie)")return 4;
   if(name=="Package")return 3;
   if(name=="Core (Tctl)")return 2;
   // A chiplet can supply a fallback CPU temperature, never a per-core reading.
   if(name=="CCDs Max (Tdie)"||Numbered(name,"CCD"," (Tdie)"))return 1;
   return 0;
  }
  public void Add(SensorType type,string name,double value){
   if(!(value>0)||String.IsNullOrEmpty(name))return;
   if(type==SensorType.Temperature&&value<=125){
    if(name=="Core Max"||Core(name)){hot=Math.Max(hot,value);return;}
    int rank=TemperaturePriority(name);
    if(rank>temperaturePriority){temperature=value;temperaturePriority=rank;}
    else if(rank!=0&&rank==temperaturePriority)temperature=Math.Max(temperature,value);
   }else if(type==SensorType.Power&&value<700){
    int rank=name=="CPU Package"||name=="Package"?2:name=="CPU PPT"?1:0;
    if(rank>powerPriority){power=value;powerPriority=rank;}
   }else if(type==SensorType.Clock&&value>100&&value<9000&&Core(name)){
    // Excludes Uncore, averages and time-integrated "(Effective)" clocks.
    clock=Math.Max(clock,value);
   }
  }
 }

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
     var readings=new CpuReadings();
     foreach(ISensor s in cpu.Sensors) {
      var value=s.Value;
      if(value.HasValue)readings.Add(s.SensorType,s.Name,value.Value);
     }
     w.WriteLine("S|"+F(readings.Temperature)+"|"+F(readings.Hot)+"|"+F(readings.Power)+"|"+F(readings.Clock)+fps.Pack());
     Thread.Sleep((int)Math.Max(50,1000-timer.ElapsedMilliseconds));
    }
   }finally{pc.Close();}
  }
 }
}
