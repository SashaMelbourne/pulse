using System;
using System.Diagnostics;
using System.Threading;
using Pulse;
class VerifyGraphics {
 static void Assert(bool test,string name){if(!test)throw new Exception(name);}
 static void Main(string[] args){
  var amd=new GpuReadings();
  amd.Add("Temperature","GPU Hot Spot",99);
  amd.Add("Temperature","GPU Memory",62);
  amd.Add("Temperature","GPU Core",57);
  amd.Add("Power","GPU PPT",178);
  amd.Add("Power","GPU Package",189);
  amd.Add("Power","GPU Core",125);
  amd.Add("Load","GPU Core",66);
  amd.Add("Load","GPU Memory",80);
  amd.Add("Load","D3D 3D",90);
  amd.Add("Clock","GPU Core",2201);
  amd.Add("Control","GPU Fan",41);
  amd.Add("SmallData","GPU Memory Used",4096);
  amd.Add("SmallData","GPU Memory Total",16384);
  var a=new Sample{AdapterId="radeon"};amd.CopyTo(a,false);
  Assert(a.Gpu==57&&a.GpuPower==189&&a.GpuLoad==66&&a.GpuMHz==2201&&a.Fan==41,"Radeon core sensors");
  Assert(a.Vram==4&&a.VramTotal==16&&!a.Shared&&a.Thermal==null,"dedicated");
  var arc=new GpuReadings();
  arc.Add("Temperature","GPU Core",62);
  arc.Add("Power","GPU Package",99);
  arc.Add("Power","GPU Total",125);
  arc.Add("Fan","GPU Fan 1",1190);
  arc.Add("Load","GPU Render/Compute",51);
  arc.Add("Load","GPU Media",38);
  arc.Add("SmallData","GPU Memory Used",6144);
  arc.Add("SmallData","GPU Memory Total",12288);
  var d=new Sample{AdapterId="arc"};arc.CopyTo(d,false);
  Assert(d.Gpu==62&&d.GpuPower==125&&d.FanRpm==1190&&double.IsNaN(d.Fan)&&d.GpuLoad==51&&d.VramPct==50,"Arc");
  var intel=new GpuReadings();
  intel.Add("Temperature","GPU Core",0);
  intel.Add("Load","D3D 3D",32);
  intel.Add("Power","GPU Power",0);
  intel.Add("Load","D3D Copy",7);
  intel.Add("Load","D3D Video Decode",35);
  intel.Add("Load","GPU Memory",90);
  intel.Add("SmallData","D3D Dedicated Memory Used",1);
  intel.Add("SmallData","D3D Shared Memory Used",128);
  intel.Add("SmallData","D3D Shared Memory Total",8192);
  var i=new Sample{AdapterId="uhd"};intel.CopyTo(i,true);
  Assert(i.Shared&&Double.IsNaN(i.GpuPower)&&i.Vram==0.125&&i.VramTotal==8&&i.GpuLoad==35&&Double.IsNaN(i.Gpu)&&i.Thermal==null,"Intel iGPU");
  Assert(a.TemperatureOnly&&a.Thermal==null&&!History.Complete(a,true),"missing CPU");
  a.Cpu=62;a.Ram=17;Assert(History.Complete(a,true)&&!History.Complete(a,false),"temperature verdict and missing event source");
  var history=new History();
  var start=DateTime.UtcNow;
  for(int n=0;n<4;n++)history.Add(new Sample{At=start.AddSeconds(n),Gpu=90,Cpu=50,AdapterId=n==3?"b":"a"});
  Assert(history.Alarm()==null&&!history.TemperaturesReady(),"sampling across adapters");
  i.At=start.AddSeconds(4);history.Add(i);
  Assert(double.IsNaN(history.Peaks[1])&&history.Peaks[0]==50,"adapter peaks");
  Assert(Adapter.From("Intel(R) Arc(TM) A770 Graphics","PCI\\VEN_8086").Rank<Adapter.From("Intel UHD","PCI\\VEN_8086").Rank,"priority");
  var choices=new[]{Adapter.From("Radeon RX 7900 XT","PCI\\VEN_1002"),Adapter.From("Intel UHD","PCI\\VEN_8086")};
  Assert(GraphicsProbe.Restore(choices,1,"INTELUHD")==2&&GraphicsProbe.Restore(choices,2,"RTX")==0,"adapter choice after hardware change");
  Console.WriteLine("PASS Radeon, Arc, Intel iGPU, DDR/VRAM, telemetry gaps, per-adapter history");
  if(args.Length==0||args[0]!="--live")return;
  using(var probe=new GraphicsProbe()){
   probe.Poll(new Sample());
   Console.WriteLine(String.Join(" | ",probe.Names));
   int count=probe.Names.Length;
   for(int k=1;k<=count;k++){
    probe.Selected=k%count;
    for(int j=0;j<3;j++){
     var sw=Stopwatch.StartNew();
     var z=new Sample();probe.Poll(z);
     Console.WriteLine("{0} temp {1} load {2} power {3} clock {4} shared {5} memory {6:0.000}/{7:0.0} elapsed {8}ms",z.GpuName,z.Gpu,z.GpuLoad,z.GpuPower,z.GpuMHz,z.Shared,z.Vram,z.VramTotal,sw.ElapsedMilliseconds);
     Thread.Sleep(1000);
    }
   }
  }
 }
}
