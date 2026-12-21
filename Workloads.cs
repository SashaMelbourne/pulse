using System;
using System.IO;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
namespace Pulse {
 internal static class Workloads {
  sealed class Entry {public string Name,Path;}
  static readonly Dictionary<string,Entry> apps=new Dictionary<string,Entry>(StringComparer.OrdinalIgnoreCase);
  static Workloads(){
   using(var stream=typeof(Workloads).Assembly.GetManifestResourceStream("Pulse.WorkApps"))
   using(var reader=new StreamReader(stream)){
    string line;
    while((line=reader.ReadLine())!=null){
     if(line.StartsWith("#")||line.Length==0)continue;
     var p=line.Split('|');
     var app=new Entry{Name=p[0],Path=p.Length>2?p[2]:""};
     foreach(var file in p[1].Split(','))apps.Add(file+".exe",app);
    }
   }
  }
  // null means "not a work app". Empty means the name is ambiguous and the path did not match.
  public static string Match(string file,string path){
   Entry app;
   if(!apps.TryGetValue(file,out app))return null;
   if(app.Path.Length==0)return app.Name;
   if(String.IsNullOrWhiteSpace(path))return "";
   var dir=Path.GetDirectoryName(path)??"";
   return dir.IndexOf(app.Path,StringComparison.OrdinalIgnoreCase)>=0?app.Name:"";
  }
  public static bool Known(string file){return apps.ContainsKey(file);}
  public static string Csv(int language){
   if(language==2)return "时间;进程内存 GiB;进程 CPU %;内存 GiB;内存 %;处理器 °C;最高核心温度 °C;CPU %;CPU W;CPU MHz;显卡 °C;GPU %;GPU W;GPU MHz;显卡风扇 %;显存 GiB;显存 %;显卡过热降频;WHEA;显卡驱动重置;状态;备注";
   if(language==1)return "Time;Process RAM GiB;Process CPU %;RAM GiB;RAM %;CPU °C;Hottest core °C;CPU %;CPU W;CPU MHz;GPU °C;GPU %;GPU W;GPU MHz;GPU fan %;VRAM GiB;VRAM %;GPU thermal throttling;WHEA;Display driver resets;Status;Note";
   return "Время;ОЗУ процесса ГиБ;CPU процесса %;ОЗУ ГиБ;ОЗУ %;CPU °C;Макс. ядро °C;CPU %;CPU Вт;CPU МГц;GPU °C;GPU %;GPU Вт;GPU МГц;Вентилятор GPU %;VRAM ГиБ;VRAM %;Троттлинг GPU;WHEA;Сбросы видеодрайвера;Состояние;Примечание";
  }
 }
 // One handle per recognized work process per sample. No global performance-counter polling.
 internal sealed class WorkMeter {
  [StructLayout(LayoutKind.Sequential)]struct Memory {
   public uint cb,Faults;
   public UIntPtr PeakWorkingSet,WorkingSet,PeakPaged,Paged,PeakNonPaged,NonPaged,Pagefile,PeakPagefile;
  }
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint id);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr handle);
  [DllImport("kernel32.dll")]static extern bool K32GetProcessMemoryInfo(IntPtr handle,ref Memory memory,uint size);
  [DllImport("kernel32.dll")]static extern bool GetProcessTimes(IntPtr handle,out long created,out long exited,out long kernel,out long user);
  long previous=-1,stamp;
  public double Ram=double.NaN,Peak=double.NaN,Cpu=double.NaN,PeakCpu=double.NaN;
  public void Poll(uint id){
   Ram=Cpu=double.NaN;
   var h=OpenProcess(0x1000,false,id);
   if(h==IntPtr.Zero){previous=-1;return;}
   try{
    var m=new Memory{cb=(uint)Marshal.SizeOf(typeof(Memory))};
    if(K32GetProcessMemoryInfo(h,ref m,m.cb)){
     Ram=m.WorkingSet.ToUInt64()/1073741824.0;
     if(double.IsNaN(Peak)||Peak<Ram)Peak=Ram;
    }
    long created,exit,kernel,user;
    if(GetProcessTimes(h,out created,out exit,out kernel,out user)){
     long now=Stopwatch.GetTimestamp(),total=kernel+user;
     if(previous>=0&&previous<=total&&stamp<now){
      Cpu=Math.Min(100,(total-previous)*1e-5*Stopwatch.Frequency/(now-stamp)/Environment.ProcessorCount);
      if(double.IsNaN(PeakCpu)||PeakCpu<Cpu)PeakCpu=Cpu;
     }
     previous=total;stamp=now;
    }else previous=-1;
   }finally{CloseHandle(h);}
  }
 }
}
