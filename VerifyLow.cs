using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using Pulse;
class VerifyLow {
 static void Check(bool ok,string detail){if(!ok)throw new Exception(detail);}
 public static void Main(string[] args){
  CultureInfo.CurrentCulture=CultureInfo.InvariantCulture;
  var w=new FrameWindow();
  Check(!w.Push(-1,"a",7)&&!w.Push(2,"a",0)&&!w.Push(double.NaN,"a",7)&&!w.Push(0,"",6),"invalid frame accepted");
  Check(w.Read(1)==null,"no frames");
  for(int i=1;i<=99;i++)w.Push(i*.01,"slow",10);
  Check(double.IsNaN(w.Read(1).Low),"minimum data");
  w.Push(1,"slow",10);w.Push(1,"alt",30);
  Check(Math.Abs(w.Read(1).Low-100)<.00001,"constant");
  for(int i=101;i<=1000;i++)w.Push(i*.01,"slow",i==999?200:10);
  var v=w.Read(10);
  Check(v.Frames==1000&&v.Slow==10&&v.Low==90.5&&v.P1==100&&Math.Abs(v.Legacy-10000.0/290)<1e-8,"known outlier");
  Check(w.Read(12)==null,"stale");
  w.Clear();w.Push(0,"a",3000);
  for(int i=1;i<=100;i++)w.Push(i*.1,"a",10);
  Check(w.Read(10).Low==100,"left boundary");
  Console.WriteLine("OK invalid, constant, insufficient data, multi-swap, long frame, stale, cutoff");
  if(args.Length<2)return;
  var lines=File.ReadAllLines(args[0]);
  var columns=lines[0].Split(',');
  int col=Array.IndexOf(columns,"TimeInSeconds"),address=Array.IndexOf(columns,"SwapChainAddress"),ms=Array.IndexOf(columns,"msBetweenPresents");
  int index=1,pass=0,blanks=0;
  w.Clear();
  foreach(string line in File.ReadAllLines(args[1]).Skip(1)){
   string[] r=line.Trim('"').Split(new[]{"\",\""},StringSplitOptions.None).Select(x=>x.Replace(',','.').Replace("не число","NaN")).ToArray();
   double end=double.Parse(r[0]);
   while(index<lines.Length){
    string[] p=lines[index].Split(',');
    double sec=double.Parse(p[col]);
    if(sec>end)break;
    w.Push(sec,p[address],double.Parse(p[ms]));index++;
   }
   var result=w.Read(end);
   if(result==null){Check(double.IsNaN(double.Parse(r[3])),"missing sample");blanks++;continue;}
   string encoded="S|75|76|80|5000|6500|"+result.Encode();
   var decoded=CpuLink.Decode(encoded);
   Check(decoded.Frames==int.Parse(r[1])&&decoded.SlowFrames==int.Parse(r[2]),"count "+end);
   double[] measured={decoded.Fps,decoded.LowByTime,decoded.Low,decoded.P1};
   for(int a=0;a<measured.Length;a++)Check(Math.Abs(measured[a]-double.Parse(r[3+a]))<.011,"t="+end+", metric="+a+", got="+measured[a]+", expected="+r[3+a]);
   Check(Math.Abs(decoded.Worst-double.Parse(r[8]))<.011,"worst");
   if(end==25||end==49||end==56)Console.WriteLine("t="+end+" "+encoded);
   pass++;
  }
  Console.WriteLine("OK "+pass+" windows incl. IPC decoding, "+blanks+" empty (no new frames in the last second)");
 }
}
