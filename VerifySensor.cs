using System;
using System.IO;
using System.Diagnostics;
using System.Threading;
using System.Security.Principal;
using System.Security.AccessControl;
using System.Reflection;
using System.IO.Pipes;
using System.Security.Cryptography;
using Pulse;
class VerifySensor{
 static void Require(bool ok,string s){if(!ok)throw new Exception(s);Console.WriteLine("PASS "+s);}
 static void Offline(){
  var exe=Assembly.Load(File.ReadAllBytes("Pulse.Sensor.exe"));
  var owner=WindowsIdentity.GetCurrent().User;
  var acl=new RawSecurityDescriptor("D:P(D;;0x10;;;NU)(A;;0xf01ff;;;SY)(A;;0xf01ff;;;BA)(A;;0x15;;;"+owner.Value+")");
  var ace=(CommonAce)acl.DiscretionaryAcl[3];
  Require(ace.SecurityIdentifier==owner&&ace.AccessMask==21,"user service rights are query and start");
  foreach(string name in new[]{"Pulse.SensorHost.exe","PresentMon.exe","PawnIO_setup.exe"}){
   using(var st=exe.GetManifestResourceStream(name))using(var sha=SHA256.Create())using(var f=File.OpenRead(name))
    Require(st!=null&&BitConverter.ToString(sha.ComputeHash(st))==BitConverter.ToString(sha.ComputeHash(f)),"embedded "+name);
  }
  var host=Assembly.Load(File.ReadAllBytes("Pulse.SensorHost.exe"));
  var ty=host.GetType("Pulse.Sensor");
  var resolver=(ResolveEventHandler)Delegate.CreateDelegate(typeof(ResolveEventHandler),ty.GetMethod("Embedded",BindingFlags.NonPublic|BindingFlags.Static));
  AppDomain.CurrentDomain.AssemblyResolve+=resolver;
  var serve=ty.GetMethod("Serve",BindingFlags.NonPublic|BindingFlags.Instance);
  var token=Guid.NewGuid();
  using(var server=new NamedPipeServerStream("PulseData_"+token.ToString("N"),PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
   var wait=server.BeginWaitForConnection(null,null);
   var thread=new Thread(new ThreadStart(delegate{serve.Invoke(Activator.CreateInstance(ty),new object[]{token});})){IsBackground=true};
   thread.Start();
   Require(wait.AsyncWaitHandle.WaitOne(6000),"local pipe connection");
   server.EndWaitForConnection(wait);
   var read=new StreamReader(server);
   var write=new BinaryWriter(server);
   foreach(uint id in new uint[]{0,UInt32.MaxValue}){
    write.Write(id);write.Flush();var line=read.ReadLineAsync();
    Require(line.Wait(9500),"sensor sample received");
    var s=CpuLink.Decode(line.Result);
    if(s!=null)Console.WriteLine("Local non-service CPU reading {0} C",s.CpuTemp);
    Require(s!=null&&s.FpsPid==0,"telemetry and PID validation");
   }
   server.Dispose();
   Require(thread.Join(4200),"sensor closes when client exits");
  }
  if(!CpuLink.Installed){
   using(var c=new CpuLink()){
    c.Begin();Thread.Sleep(480);
    var s=new Sample();c.CopyTo(s);
    Require(!c.Busy&&s.CpuState=="Нужна настройка","no elevation on launch without service");
   }
  }
 }
 static void Live(){
  Require(CpuLink.Installed,"registered");
  for(int j=0;j<2;j++){
   using(var c=new CpuLink()){
    c.Begin();int samples=0;
    for(int k=0;k<23;k++){
     Thread.Sleep(650);var s=new Sample();c.CopyTo(s);
     Console.WriteLine("{0} sensor {1} {2} C {3} W",j+1,s.CpuState,s.CpuTemp,s.CpuPower);
     if(!double.IsNaN(s.CpuTemp)&&s.CpuTemp>0&&++samples>=3)break;
    }
    Require(samples>=3,"live session "+(j+1));
   }
  }
 }
 static int Main(string[] args){
  try{if(args.Length==1&&args[0]=="--live")Live();else Offline();return 0;}
  catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
