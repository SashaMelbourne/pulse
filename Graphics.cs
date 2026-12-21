using System;
using System.Collections.Generic;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using LibreHardwareMonitor.Hardware;

namespace Pulse {
 internal interface IGraphicsSource:IDisposable { void Poll(Sample s); }
 internal sealed class Adapter {
  public string Name,Vendor,Id;
  public int Rank;
  public static Adapter From(string name,string id){
   if(String.IsNullOrWhiteSpace(name)||String.IsNullOrEmpty(id))return null;
   string p=id.ToUpperInvariant(),n=name.ToUpperInvariant();
   string vendor=p.Contains("VEN_10DE")?"NVIDIA":p.Contains("VEN_1002")?"AMD":p.Contains("VEN_8086")?"Intel":null;
   if(vendor==null)return null;
   int rank=vendor=="NVIDIA"?0:vendor=="AMD"?(n.Contains(" RX ")||n.Contains(" PRO ")?1:3):n.Contains("ARC")?2:4;
   return new Adapter{Name=name.Trim(),Id=id,Vendor=vendor,Rank=rank};
  }
  public static string Key(string name){
   var b=new StringBuilder();
   foreach(char c in name.ToUpperInvariant().Replace("(R)","").Replace("(TM)",""))
    if(Char.IsLetterOrDigit(c))b.Append(c);
   return b.ToString();
  }
 }
 internal sealed class GraphicsProbe:IDisposable {
  // WMI is queried once on the readout thread, never once per sample.
  volatile Adapter[] list;
  volatile int wanted;
  public string SavedModel="";
  public string Model {
   get{var a=list;int n=wanted;return a==null?SavedModel:n>0&&n<=a.Length?Adapter.Key(a[n-1].Name):"";}
  }
  internal static int Restore(Adapter[] options,int index,string key){
   if(index<=0)return 0;
   if(index<=options.Length&&(String.IsNullOrEmpty(key)||Adapter.Key(options[index-1].Name)==key))return index;
   for(int i=0;i<options.Length;i++)if(Adapter.Key(options[i].Name)==key)return i+1;
   return 0;
  }
  Adapter active;
  IGraphicsSource reader;
  DateTime retry;
  static readonly Dictionary<string,Assembly> libs=new Dictionary<string,Assembly>(StringComparer.OrdinalIgnoreCase);
  static GraphicsProbe(){AppDomain.CurrentDomain.AssemblyResolve+=Resolve;}
  static Assembly Resolve(object sender,ResolveEventArgs e){
   string name=new AssemblyName(e.Name).Name;
   if(String.IsNullOrEmpty(name)||name.EndsWith(".resources"))return null;
   lock(libs){
    Assembly a;if(libs.TryGetValue(name,out a))return a;
    using(var st=typeof(GraphicsProbe).Assembly.GetManifestResourceStream("lib."+name+".dll")){
     if(st==null)return null;
     using(var br=new BinaryReader(st))return libs[name]=Assembly.Load(br.ReadBytes((int)st.Length));
    }
   }
  }
  public int Selected {
   get{return wanted;}
   set{var a=list;wanted=value>=0&&(a==null||value<=a.Length)?value:0;}
  }
  public string[] Names {
   get{
    var a=list;
    if(a==null||a.Length==0)return new string[0];
    string[] names=new string[a.Length+1];names[0]=Lang.T("Автоматически")+"  ·  "+a[0].Name;
    for(int i=0;i<a.Length;i++)names[i+1]=a[i].Name;
    return names;
   }
  }
  static Adapter[] Discover(){
   var all=new List<Adapter>();
   try{
    using(var query=new ManagementObjectSearcher("SELECT Name, PNPDeviceID FROM Win32_VideoController"))
    using(var rows=query.Get()){
     foreach(ManagementObject row in rows)using(row){
      Adapter a=Adapter.From(row["Name"] as string,row["PNPDeviceID"] as string);
      if(a!=null)all.Add(a);
     }
    }
   }catch{}
   all.Sort(delegate(Adapter x,Adapter y){
    int byRank=x.Rank.CompareTo(y.Rank);return byRank!=0?byRank:String.CompareOrdinal(x.Id,y.Id);
   });
   return all.ToArray();
  }
  [MethodImpl(MethodImplOptions.NoInlining)]
  static IGraphicsSource Open(Adapter a,int ordinal,bool onlyVendorDevice){
   if(a==null||a.Vendor=="NVIDIA")return new Nvidia(a==null?null:a.Name,ordinal,onlyVendorDevice);
   return new DriverGraphics(a,ordinal,onlyVendorDevice);
  }
  public void Poll(Sample s){
   if(list==null){var found=Discover();wanted=Restore(found,wanted,SavedModel);list=found;}
   int i=Math.Max(0,wanted-1);
   Adapter a=list.Length==0?null:list[Math.Min(i,list.Length-1)];
   if(active!=a){Dispose();active=a;retry=DateTime.MinValue;}
   if(a!=null){s.GpuName=a.Name;s.AdapterId=a.Id;}
   if(DateTime.UtcNow<retry)return;
   try{
    if(reader==null){
     int ordinal=0;
     for(int j=0;j<i&&j<list.Length;j++)if(list[j].Name==a.Name)ordinal++;
     int count=0;
     if(a!=null)foreach(var device in list)if(device.Vendor==a.Vendor)count++;
     reader=Open(a,ordinal,count==1);
    }
    reader.Poll(s);
   }catch{Dispose();retry=DateTime.UtcNow.AddSeconds(15);}
  }
  public void Dispose(){
   if(reader!=null)try{reader.Dispose();}catch{}finally{reader=null;}
  }
 }
 // Units are explicit. Never treat a hotspot as core temperature, RPM as
 // percent, memory-controller load as GPU load, or shared RAM as VRAM.
 internal struct GpuReadings {
  double? temp,core,engine,total,pkg,ppt,power,clock,fan,rpm,vram,capacity,dedicated,dedicatedTotal,shared,sharedTotal;
  internal void Add(string kind,string name,double value){
   if(value<0||Double.IsNaN(value)||Double.IsInfinity(value))return;
   switch(kind){
    case "Temperature":if(name=="GPU Core"&&value>0&&value<130)temp=value;break;
    case "Power":
     if(value==0||value>2500)break;
     if(name=="GPU Total")total=value;
     else if(name=="GPU Package"||name=="GPU Power")pkg=value;
     else if(name=="GPU PPT")ppt=value;
     else if(name=="GPU Core")power=value;
     break;
    case "Clock":if(name=="GPU Core"&&value<10000)clock=value;break;
    case "Control":if(name=="GPU Fan"&&value<=100)fan=value;break;
    case "Fan":if(!rpm.HasValue&&value<50000)rpm=value;break;
    case "Load":
     if(value>100)break;
     if(name=="GPU Core")core=value;
     else if(name.StartsWith("D3D ",StringComparison.Ordinal)||name=="GPU Render/Compute"||name=="GPU Media")
      engine=Math.Max(engine??0,value);
     break;
    case "SmallData":
     if(name=="GPU Memory Used")vram=value;
     else if(name=="GPU Memory Total")capacity=value;
     else if(name=="D3D Dedicated Memory Used")dedicated=value;
     else if(name=="D3D Dedicated Memory Total")dedicatedTotal=value;
     else if(name=="D3D Shared Memory Used")shared=value;
     else if(name=="D3D Shared Memory Total")sharedTotal=value;
     break;
   }
  }
  internal void CopyTo(Sample s,bool integrated){
   s.Gpu=temp??double.NaN;s.GpuPower=total??pkg??ppt??power??double.NaN;
   s.GpuMHz=clock??double.NaN;s.GpuLoad=core??engine??double.NaN;
   s.Fan=fan??double.NaN;s.FanRpm=rpm??double.NaN;
   s.Shared=integrated;
   // This source has no hardware throttling flag. Limit the verdict to measured temperatures.
   s.TemperatureOnly=true;
   double? used=integrated?shared:vram??dedicated;
   double? size=integrated?sharedTotal:capacity??dedicatedTotal;
   if(used.HasValue&&(!size.HasValue||size<=0||used<=size))s.Vram=used.Value/1024;
   if(size>0)s.VramTotal=size.Value/1024;
  }
 }
 internal sealed class DriverGraphics:IGraphicsSource {
  readonly Computer pc;
  readonly IHardware gpu;
  readonly bool integrated;
  public DriverGraphics(Adapter target,int ordinal,bool onlyVendorDevice){
   pc=new Computer{IsGpuEnabled=true,IsCpuEnabled=target.Vendor=="Intel"};
   try{
    pc.Open();
    var kind=target.Vendor=="Intel"?HardwareType.GpuIntel:HardwareType.GpuAmd;
    var devices=new List<IHardware>();
    string key=Adapter.Key(target.Name);
    foreach(var hw in pc.Hardware)if(hw.HardwareType==kind){
     devices.Add(hw);
     if(Adapter.Key(hw.Name)==key&&ordinal--==0){gpu=hw;break;}
    }
    if(gpu==null&&onlyVendorDevice&&devices.Count==1&&ordinal==0)gpu=devices[0];
    if(gpu==null)throw new InvalidOperationException("GPU unavailable");
    integrated=gpu.GetType().Name=="IntelIntegratedGpu";
   }catch{Dispose();throw;}
  }
  public void Poll(Sample s){
   gpu.Update();
   var data=new GpuReadings();
   foreach(var v in gpu.Sensors){
    var value=v.Value;if(value.HasValue)data.Add(v.SensorType.ToString(),v.Name,value.Value);
   }
   data.CopyTo(s,integrated);
  }
  public void Dispose(){pc.Close();}
 }
}
