using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.IO.Pipes;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Globalization;
using Microsoft.Win32;

namespace Pulse {
 internal sealed class Sample {
  public DateTime At=DateTime.UtcNow;
  public double Cpu=double.NaN, Hot=double.NaN, CpuPower=double.NaN, CpuMHz=double.NaN, CpuLoad=double.NaN;
  public double Gpu=double.NaN, GpuPower=double.NaN, GpuMHz=double.NaN, Fan=double.NaN, GpuLoad=double.NaN;
  public double Ram=double.NaN, RamTotal=double.NaN, Vram=double.NaN, VramTotal=double.NaN;
  public double Fps=double.NaN,Low=double.NaN,Ms=double.NaN;
  public double P1=double.NaN,LowByTime=double.NaN,Worst=double.NaN;
  public int Frames,SlowFrames;
  public uint FpsPid,WorkPid;
  public double WorkRam=double.NaN,WorkPeak=double.NaN,WorkCpu=double.NaN,WorkPeakCpu=double.NaN;
  public string FrameState="";
  public int GpuLimit=84;
  public double FanRpm=double.NaN;
  public bool Shared,TemperatureOnly;
  public string AdapterId="";
  public bool? Thermal=null;
  public string CpuName="Процессор", GpuName="GPU", CpuState="";
  public double CpuTemp {get{return double.IsNaN(Cpu)?Hot:Cpu;}}
  public double RamPct {get{return Ram/RamTotal*100;}}
  public double VramPct {get{return Vram/VramTotal*100;}}
 }
 internal sealed class CpuLink : IDisposable {
  public const string SettingUp="Настройка", Empty="Нет данных", Connecting="Подключение", Reconnecting="Переподключение";
  public volatile uint GameId;
  public static string FileName {get{return Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Pulse.Sensor.exe");}}
  readonly object gate=new object();
  volatile bool stopping;
  volatile string state="Ожидание";
  NamedPipeServerStream active;
  int running;
  Sample last;
  public bool Busy { get {return Interlocked.CompareExchange(ref running,0,0)!=0;} }
  public const string Service="PulseSensors";
  internal static bool Installed{
   get{using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\"+Service))return k!=null;}
  }
  internal static bool Ready{
   get{using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO"))return k!=null&&Installed;}
  }
  public void Begin(bool setup=false){
   if(stopping||Interlocked.CompareExchange(ref running,1,0)!=0)return;
   state="Подключение";
   ThreadPool.QueueUserWorkItem(delegate { try{
    if(!Ready){
     if(!setup){state="Нужна настройка";return;}
     if(!Install())return;
    }
    int lost=0;
    while(!stopping&&Installed){
     var duration=Stopwatch.StartNew();
     try{Connect();}catch(IOException){}catch(ObjectDisposedException){}catch(AggregateException){}
     if(stopping)return;
     lock(gate){active=null;last=null;}
     if(duration.Elapsed.TotalSeconds>=15)lost=0;
     if(++lost>3){state="Нет связи";break;}
     state="Переподключение";
     Thread.Sleep(lost*1000);
    }
   }catch(System.ComponentModel.Win32Exception e){state=e.NativeErrorCode==1223?"Отменено":e.NativeErrorCode==5?"Нет доступа":"Служба "+e.NativeErrorCode;}
    catch(Exception){state="Нет связи";}
    finally{lock(gate){active=null;last=null;} Interlocked.Exchange(ref running,0);}
   });
  }
  static double Val(string word,double max){
   double d;return double.TryParse(word,NumberStyles.Float,CultureInfo.InvariantCulture,out d)&&d>0&&d<=max?d:double.NaN;
  }
  public static Sample Decode(string line){
   string[] p=line.Split('|');
   if(p.Length<5||p[0]!="S")return null;
   var s=new Sample{Cpu=Val(p[1],125),Hot=Val(p[2],125),CpuPower=Val(p[3],700),CpuMHz=Val(p[4],9000)};
   if(p.Length>=10&&uint.TryParse(p[5],out s.FpsPid)){
    s.Fps=Val(p[6],9999);s.Low=Val(p[7],9999);s.Ms=Val(p[8],10000);s.FrameState=p[9];
    if(p.Length>=15){
     s.P1=Val(p[10],9999);s.LowByTime=Val(p[11],9999);s.Worst=Val(p[12],double.MaxValue);
     int.TryParse(p[13],out s.Frames);int.TryParse(p[14],out s.SlowFrames);
    }
   }
   return s;
  }
  bool Install(){
   if(!File.Exists(FileName)){state="Нет установщика";return false;}
   using(var sha=SHA256.Create())using(var file=File.OpenRead(FileName)){
    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!=SensorStamp.Hash){state="Файл изменён";return false;}
    state="Настройка";
    using(var p=Process.Start(new ProcessStartInfo(FileName,"--install "+WindowsIdentity.GetCurrent().User.Value+" "+Lang.Index){UseShellExecute=true,Verb="runas",WorkingDirectory=Environment.SystemDirectory,WindowStyle=ProcessWindowStyle.Hidden})){
     p.WaitForExit();
     if(p.ExitCode!=0||!Ready){state="Нет службы";return false;}
    }
   }
   state="Подключение";return true;
  }
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenSCManager(string host,string db,uint access);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenService(IntPtr scm,string name,uint access);
  [DllImport("advapi32.dll",CharSet=CharSet.Unicode,SetLastError=true)]static extern bool StartService(IntPtr service,int count,[MarshalAs(UnmanagedType.LPArray,ArraySubType=UnmanagedType.LPWStr)]string[] args);
  [DllImport("advapi32.dll",SetLastError=true)]static extern bool QueryServiceStatusEx(IntPtr service,int level,[Out]uint[] info,int size,out int need);
  [DllImport("advapi32.dll")]static extern bool CloseServiceHandle(IntPtr h);
  [DllImport("kernel32.dll")]static extern bool GetNamedPipeClientProcessId(Microsoft.Win32.SafeHandles.SafePipeHandle pipe,out uint id);
  void StartHost(NamedPipeServerStream pipe,string key){
   var scm=OpenSCManager(null,null,1);
   if(scm==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
   IntPtr service=IntPtr.Zero;
   try{
    service=OpenService(scm,Service,0x14);
    if(service==IntPtr.Zero)throw new System.ComponentModel.Win32Exception();
    int need;var info=new uint[9];
    var wait=Stopwatch.StartNew();
    while(!stopping){
     if(!QueryServiceStatusEx(service,0,info,36,out need))throw new System.ComponentModel.Win32Exception();
     if(info[1]==1)break; // SERVICE_STOPPED, including a fast reopen after closing Pulse
     if(wait.ElapsedMilliseconds>8500)throw new IOException();
     Thread.Sleep(125);
    }
    if(stopping)return;
    var connect=pipe.BeginWaitForConnection(null,null);
    if(!StartService(service,1,new[]{key}))throw new System.ComponentModel.Win32Exception();
    if(!connect.AsyncWaitHandle.WaitOne(12000))throw new IOException();
    pipe.EndWaitForConnection(connect);
    uint id;
    if(!GetNamedPipeClientProcessId(pipe.SafePipeHandle,out id)||id==0)throw new IOException();
    // The host may have opened the pipe just before SCM reports RUNNING.
    wait.Restart();
    do{
     if(!QueryServiceStatusEx(service,0,info,36,out need))throw new IOException();
     if(info[1]==4&&info[7]==id)return;
     if(info[1]!=2||wait.ElapsedMilliseconds>3000)throw new IOException();
     Thread.Sleep(45);
    }while(!stopping);
   }finally{if(service!=IntPtr.Zero)CloseServiceHandle(service);CloseServiceHandle(scm);}
  }
  void Connect(){
   var key=Guid.NewGuid().ToString("N");
   var acl=new PipeSecurity();
   acl.SetAccessRuleProtection(true,false);
   acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid,null),PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Deny));
   acl.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.LocalSystemSid,null),PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
   acl.AddAccessRule(new PipeAccessRule(WindowsIdentity.GetCurrent().User,PipeAccessRights.FullControl,System.Security.AccessControl.AccessControlType.Allow));
   using(var pipe=new NamedPipeServerStream("PulseData_"+key,PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous,4096,4096,acl)){
    lock(gate){if(stopping)return; active=pipe;}
    StartHost(pipe,key);
     if(stopping)return;
     using(var r=new StreamReader(pipe)){
      var command=new BinaryWriter(pipe);
      while(!stopping) {
       command.Write(GameId);command.Flush();
       var pending=r.ReadLineAsync();
       if(!pending.Wait(15000)){state="Нет ответа";return;}
       var line=pending.Result;
       if(line==null){state="Нет связи";break;}
       Sample s=Decode(line);
       if(s==null){state="Ошибка датчика";break;}
       lock(gate)last=s;
       state=double.IsNaN(s.CpuTemp)?"Нет данных":"Подключён";
      }
     }
   }
  }
  public void CopyTo(Sample s){
   Sample z;lock(gate)z=last;
   s.CpuState=state;
   if(z==null)return;
   if((DateTime.UtcNow-z.At).TotalSeconds>4){s.CpuState="Нет ответа";return;}
   s.Cpu=z.Cpu;s.Hot=z.Hot;s.CpuPower=z.CpuPower;s.CpuMHz=z.CpuMHz;
   if(z.FpsPid==GameId&&GameId!=0){s.FpsPid=z.FpsPid;s.Fps=z.Fps;s.Low=z.Low;s.Ms=z.Ms;s.FrameState=z.FrameState;
    s.P1=z.P1;s.LowByTime=z.LowByTime;s.Worst=z.Worst;s.Frames=z.Frames;s.SlowFrames=z.SlowFrames;}
  }
  public void Dispose(){stopping=true;lock(gate)if(active!=null)try{active.Dispose();}catch{}}
 }

 internal sealed class Nvidia : IGraphicsSource {
  [StructLayout(LayoutKind.Sequential)] struct Util{public uint gpu, memory;}
  [StructLayout(LayoutKind.Sequential)] struct Mem{public ulong total, free, used;}
  const string Dll="nvml.dll";
  [DllImport(Dll)]static extern int nvmlInit_v2();
  [DllImport(Dll)]static extern int nvmlShutdown();
  [DllImport(Dll)]static extern int nvmlDeviceGetCount_v2(out uint count);
  [DllImport(Dll)]static extern int nvmlDeviceGetHandleByIndex_v2(uint i,out IntPtr dev);
  [DllImport(Dll)]static extern int nvmlDeviceGetName(IntPtr d,StringBuilder text,uint n);
  [DllImport(Dll)]static extern int nvmlDeviceGetUtilizationRates(IntPtr d,out Util u);
  [DllImport(Dll)]static extern int nvmlDeviceGetMemoryInfo(IntPtr d,out Mem m);
  [DllImport(Dll)]static extern int nvmlDeviceGetClockInfo(IntPtr d,uint kind,out uint mhz);
  [DllImport(Dll)]static extern int nvmlDeviceGetFanSpeed(IntPtr d,out uint pct);
  [DllImport(Dll)]static extern int nvmlDeviceGetPowerUsage(IntPtr d,out uint power);
  [DllImport(Dll)]static extern int nvmlDeviceGetTemperature(IntPtr d,uint sensor,out uint temp);
  [DllImport(Dll)]static extern int nvmlDeviceGetTemperatureThreshold(IntPtr d,uint what,out uint temp);
  [DllImport(Dll)]static extern int nvmlDeviceGetCurrentClocksEventReasons(IntPtr d,out ulong reasons);
  [DllImport(Dll)]static extern int nvmlDeviceGetCurrentClocksThrottleReasons(IntPtr d,out ulong reasons);
  IntPtr gpu;
  bool init;
  int limit=84;
  string name="GPU";
  readonly string model;
  readonly int ordinal;
  readonly bool single;
  public Nvidia(string target=null,int which=0,bool only=true){single=only;model=target;ordinal=which;if(model!=null)name=model;}
  DateTime retry;
  void Link(){
   if(DateTime.UtcNow<retry)return;
   retry=DateTime.UtcNow.AddSeconds(5);
   if(!init)init=nvmlInit_v2()==0;
   uint count;
   if(!init||nvmlDeviceGetCount_v2(out count)!=0)return;
   int index=ordinal;
   for(uint i=0;i<count;i++){
    IntPtr d;
    if(nvmlDeviceGetHandleByIndex_v2(i,out d)!=0)continue;
    var sb=new StringBuilder(128);
    bool named=nvmlDeviceGetName(d,sb,128)==0;
    if((count>1||!single)&&model!=null&&(!named||Adapter.Key(sb.ToString())!=Adapter.Key(model)||index-- > 0))continue;
    if(named)name=sb.ToString().Replace("NVIDIA GeForce ","GeForce ");
    gpu=d;break;
   }
   if(gpu==IntPtr.Zero)return;
   uint th;
   if(nvmlDeviceGetTemperatureThreshold(gpu,3,out th)==0&&th>=70&&th<=95)limit=Math.Min(84,(int)th);
  }
  public void Poll(Sample s){
   try{
    if(gpu==IntPtr.Zero)Link();
    s.GpuName=name; s.GpuLimit=limit;
    if(gpu==IntPtr.Zero)return;
    uint q;Util u;Mem m;ulong flags;
    if(nvmlDeviceGetTemperature(gpu,0,out q)==0&&q>0&&q<130)s.Gpu=q;
    else{Dispose();return;}
    if(nvmlDeviceGetUtilizationRates(gpu,out u)==0&&u.gpu<=100)s.GpuLoad=u.gpu;
    if(nvmlDeviceGetMemoryInfo(gpu,out m)==0&&m.total>0&&m.used<=m.total){s.Vram=m.used/1073741824.0;s.VramTotal=m.total/1073741824.0;}
    if(nvmlDeviceGetPowerUsage(gpu,out q)==0)s.GpuPower=q/1000.0;
    if(nvmlDeviceGetClockInfo(gpu,0,out q)==0)s.GpuMHz=q;
    if(nvmlDeviceGetFanSpeed(gpu,out q)==0)s.Fan=q;
    int err;
    try{err=nvmlDeviceGetCurrentClocksEventReasons(gpu,out flags);}catch(EntryPointNotFoundException){err=nvmlDeviceGetCurrentClocksThrottleReasons(gpu,out flags);}
    if(err==0)s.Thermal=(flags&0x60UL)!=0;
   }catch{Dispose();}
  }
  public void Dispose(){if(init)try{nvmlShutdown();}catch{}init=false;gpu=IntPtr.Zero;}
 }
 internal sealed class SystemStats{
  [StructLayout(LayoutKind.Sequential)]struct MemoryStatus {public uint length,load;public ulong total,avail,page,availPage,virt,availVirt,ext;}
  [DllImport("kernel32.dll")]static extern bool GlobalMemoryStatusEx(ref MemoryStatus mem);
  [DllImport("kernel32.dll")]static extern bool GetSystemTimes(out long idle,out long kernel,out long user);
  long oldIdle,oldTime;
  readonly string name;
  public SystemStats(){
   string n=Convert.ToString(Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0","ProcessorNameString","Процессор"));
   name=n.Replace("(R)","").Replace("(TM)","").Replace("13th Gen ","").Trim();
   Poll(new Sample());
  }
  public void Poll(Sample s){
   s.CpuName=name;
   var m=new MemoryStatus();m.length=(uint)Marshal.SizeOf(m);
   if(GlobalMemoryStatusEx(ref m)){s.RamTotal=m.total/1073741824.0;s.Ram=(m.total-m.avail)/1073741824.0;}
   long i,k,u;
   if(GetSystemTimes(out i,out k,out u)){
    long dt=k+u-oldTime;
    if(dt>0&&oldTime>0)s.CpuLoad=Math.Max(0,Math.Min(100.0,100.0*(dt-(i-oldIdle))/dt));
    oldIdle=i;oldTime=k+u;
   }
  }
 }
 internal sealed class EventLogFeed:IDisposable {
  public volatile bool Available;
  public int Whea,Display,HardErrors;
  volatile string lastEvent="";
  public string Last{get{return LastFor(Lang.Index);}set{lastEvent=value;}}
  public string LastFor(int language){
   string line=lastEvent;
   int first=line.IndexOf("    ",StringComparison.Ordinal),end=line.IndexOf("  •  ID ",StringComparison.Ordinal);
   if(first<0||end<=first+4)return line;
   return line.Substring(0,first+4)+Lang.T(line.Substring(first+4,end-first-4),language)+line.Substring(end);
  }
  EventLogWatcher watch;
  public EventLogFeed(){
   try{
    string q="*[System[(Provider[@Name='Microsoft-Windows-WHEA-Logger'] and (Level=1 or Level=2 or Level=3)) or (Provider[@Name='Display'] and EventID=4101)]]";
    watch=new EventLogWatcher(new EventLogQuery("System",PathType.LogName,q));
    watch.EventRecordWritten+=Receive;
    watch.Enabled=true;Available=true;
   }catch{Available=false;}
  }
  void Receive(object sender,EventRecordWrittenEventArgs args){
   if(args.EventException!=null){Available=false;return;}
   try{using(var r=args.EventRecord){
    if(r==null)return;
    bool driver=r.ProviderName=="Display";
    bool warning=r.Level==3;
    if(driver)Interlocked.Increment(ref Display);
    else {if(!warning)Interlocked.Increment(ref HardErrors);Interlocked.Increment(ref Whea);}
    Last=(r.TimeCreated??DateTime.Now).ToString("HH:mm:ss")+"    "+(driver?"Сброс видеодрайвера":warning?"Предупреждение об оборудовании":"Аппаратная ошибка")+"  •  ID "+r.Id;
   }}catch{Available=false;}
  }
  public void Reset(){Interlocked.Exchange(ref HardErrors,0);Interlocked.Exchange(ref Whea,0);Interlocked.Exchange(ref Display,0);Last="";}
  public void Dispose(){if(watch!=null)watch.Dispose();}
 }
 internal sealed class Feed:IDisposable{
  public readonly CpuLink Cpu=new CpuLink();
  public readonly EventLogFeed Events=new EventLogFeed();
  public readonly Recorder Games=new Recorder();
  Thread worker;
  public readonly GraphicsProbe Graphics=new GraphicsProbe();
  readonly SystemStats os=new SystemStats();
  readonly ManualResetEvent quit=new ManualResetEvent(false);
  public Sample Latest;
  public void Start(){
   var thread=new Thread(new ThreadStart(delegate {
    try{do{var sw=Stopwatch.StartNew();var s=new Sample();os.Poll(s);Graphics.Poll(s);Cpu.CopyTo(s);Games.SampleGames(s,Events);Cpu.GameId=Games.FrameTarget;
     if(Games.FrameTarget==0||s.FpsPid!=Games.FrameTarget){s.Fps=s.Low=s.Ms=s.P1=s.LowByTime=s.Worst=double.NaN;s.FpsPid=0;s.Frames=s.SlowFrames=0;}
     Interlocked.Exchange(ref Latest,s);
     if(quit.WaitOne((int)Math.Max(0,1000-sw.ElapsedMilliseconds)))break;
    }while(true);}finally{Games.Dispose();Graphics.Dispose();}
   })){IsBackground=true,Name="Pulse readout"};
   worker=thread;thread.Start();
  }
  public void Dispose(){quit.Set();Cpu.Dispose();if(worker!=null)worker.Join(1800);Events.Dispose();}
 }
}
