using System;
using System.IO;
using System.Reflection;

// Run in the source directory after Rebuild.ps1. Exercise the reducer in the
// actual host binary with its embedded LHM version, without touching a driver.
class VerifyAmdCpu {
 static Type readings;
 static MethodInfo add;
 static object temp,watts,mhz;
 static void Put(object cpu,object kind,string name,double value){
  add.Invoke(cpu,new object[]{kind,name,value});
 }
 static void Check(object cpu,string label,double temperature,double hot,double power,double clock){
  string[] fields={"Temperature","Hot","Power","Clock"};
  double[] expected={temperature,hot,power,clock};
  for(int n=0;n<fields.Length;n++){
   double value=(double)readings.GetProperty(fields[n]).GetValue(cpu,null);
   if(!value.Equals(expected[n]))throw new Exception(label+" "+fields[n]+" expected "+expected[n]+" got "+value);
  }
  Console.WriteLine("PASS "+label);
 }
 static void Test(){
  const double none=double.NaN;
  object cpu=Activator.CreateInstance(readings);
  Put(cpu,temp,"Core (Tctl)",87);
  Put(cpu,temp,"Core (Tdie)",67);
  Put(cpu,temp,"Core (Tctl)",90);
  Put(cpu,watts,"Package",81);
  Put(cpu,watts,"Core #1 (SMU)",14);
  Put(cpu,mhz,"Core #1",3950);
  Check(cpu,"Ryzen offset is already applied to Tdie",67,none,81,3950);

  cpu=Activator.CreateInstance(readings);
  Put(cpu,temp,"CCD2 (Tdie)",78);
  Put(cpu,temp,"CCD1 (Tdie)",61);
  Put(cpu,temp,"CCDs Average (Tdie)",69.5);
  Put(cpu,temp,"L3 (CCD1)",90);
  Put(cpu,temp,"IOD Hotspot",92);
  Put(cpu,temp,"SoC",69);
  Put(cpu,temp,"GFX",96);
  Check(cpu,"Ryzen chiplet fallback is not a hot core",78,none,none,none);
  Put(cpu,temp,"Core (Tctl)",80);
  Check(cpu,"Tctl-only processor",80,none,none,none);
  Put(cpu,temp,"Package",71);
  Put(cpu,watts,"CPU PPT",110);
  Check(cpu,"Ryzen SMU fallback",71,none,110,none);
  Put(cpu,temp,"Core (Tctl/Tdie)",73.5);
  Put(cpu,temp,"CCDs Max (Tdie)",85);
  Put(cpu,watts,"Package",103.25);
  Put(cpu,watts,"CPU PPT",119);
  Put(cpu,mhz,"Core #17",5225);
  Put(cpu,mhz,"Core #2",4620);
  Put(cpu,mhz,"Core #1 (Effective)",6000);
  Put(cpu,mhz,"Cores (Average)",6200);
  Put(cpu,mhz,"Uncore",6900);
  Check(cpu,"Ryzen Tctl/Tdie, package power and core frequency",73.5,none,103.25,5225);
  Put(cpu,temp,"Core #1",49);
  Put(cpu,temp,"Core #4",64);
  Check(cpu,"Ryzen real SMU core temperatures",73.5,64,103.25,5225);

  cpu=Activator.CreateInstance(readings);
  Put(cpu,temp,"CPU Package",72);
  Put(cpu,temp,"Core Max",71);
  Put(cpu,temp,"P-Core #2",69);
  Put(cpu,temp,"E-Core #3 Distance to TjMax",88);
  Put(cpu,watts,"CPU Package",130);
  Put(cpu,watts,"CPU Cores",98);
  Put(cpu,mhz,"P-Core #1",5400);
  Put(cpu,mhz,"E-Core #5",4100);
  Check(cpu,"Intel hybrid",72,71,130,5400);

  cpu=Activator.CreateInstance(readings);
  Put(cpu,temp,"CPU Core #1",55.25);
  Put(cpu,mhz,"CPU Core #1",4100);
  Check(cpu,"Intel legacy per-core fallback",none,55.25,none,4100);
  cpu=Activator.CreateInstance(readings);
  Put(cpu,temp,"Core (Tctl/Tdie)",none);
  Put(cpu,temp,"Core (Tdie)",0);
  Put(cpu,temp,"CCD1 (Tdie)",126);
  Put(cpu,temp,"Core Max",-1);
  Put(cpu,watts,"Package",double.PositiveInfinity);
  Put(cpu,mhz,"Core #9",10000);
  Check(cpu,"Invalid values and fresh sample",none,none,none,none);
 }
 static int Main(){
  try{
   var host=Assembly.Load(File.ReadAllBytes("Pulse.SensorHost.exe"));
   var resolve=host.GetType("Pulse.Sensor",true).GetMethod("Embedded",BindingFlags.NonPublic|BindingFlags.Static);
   AppDomain.CurrentDomain.AssemblyResolve+=(ResolveEventHandler)Delegate.CreateDelegate(typeof(ResolveEventHandler),resolve);
   readings=host.GetType("Pulse.CpuReadings",true);
   add=readings.GetMethod("Add");
   Type kind=add.GetParameters()[0].ParameterType;
   temp=Enum.Parse(kind,"Temperature");watts=Enum.Parse(kind,"Power");mhz=Enum.Parse(kind,"Clock");
   Test();return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
