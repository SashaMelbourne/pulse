using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Collections.Generic;
using System.Linq;
using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Media.Animation;
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace Pulse {
 internal sealed partial class PanelView {
  const int KeyLeft=350,KeyTop=766,KeyWidth=748,KeyHeight=120;
  byte[] SampleKeys(bool redraw=true){
   if(redraw)InvalidateVisual();
   UpdateLayout();
   var bmp=new RenderTargetBitmap(1440,900,96,96,PixelFormats.Pbgra32);
   bmp.Render(this);
   var pixels=new byte[KeyWidth*KeyHeight*4];
   bmp.CopyPixels(new Int32Rect(KeyLeft,KeyTop,KeyWidth,KeyHeight),pixels,KeyWidth*4,0);return pixels;
  }
  static int Pixel(int x,int y){return 4*((y-KeyTop)*KeyWidth+x-KeyLeft);}
  static bool Lit(byte[] pixels,int x,int y){
   int k=Pixel(x,y);
   return pixels[k+2]>225&&pixels[k+1]<165&&pixels[k]<90;
  }
  static void WaitForFrame(int ms){
   var frame=new DispatcherFrame();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(ms)};
   timer.Tick+=delegate{timer.Stop();frame.Continue=false;};
   timer.Start();Dispatcher.PushFrame(frame);
  }
  void CheckPeriodLight(int expected){
   var pixels=SampleKeys();
   if(Period!=expected||periodLight==null||Math.Abs(periodLight.X-20*(expected-1))>.01)
    throw new Exception("period stop "+expected);
   for(int i=0;i<3;i++)
    if(Lit(pixels,470+20*i,855)!=(i==expected))throw new Exception("period lens "+i+" for "+expected);
  }
  void CheckPeriods(){
   CheckPeriodLight(0);
   foreach(int expected in new[]{1,2,0}){
    NextPeriod();WaitForFrame(280);CheckPeriodLight(expected);
   }
   // Change the target partway through a slide, then wrap twice before repainting.
   NextPeriod();WaitForFrame(55);
   for(int i=0;i<7;i++)NextPeriod();
   WaitForFrame(280);CheckPeriodLight(2);
   Compact=true;NextPeriod();
   if(Period!=0||Math.Abs(periodLight.X+20)>.01)throw new Exception("compact period");
   Compact=false;CheckPeriodLight(0);
   Console.WriteLine("PASS period lenses, 3 to 1 wrap, rapid changes and compact mode");
  }
  static void CheckStops(byte[] pixels,int active,byte[] beforePress=null){
   for(int i=0;i<4;i++){
    double a=StopAngle(i)*Math.PI/180;
    int x=(int)Math.Floor(720+53*Math.Sin(a)),y=(int)Math.Floor(827-3.5-53*Math.Cos(a));
    if(Lit(pixels,x,y)!=(i==active))throw new Exception("dial light "+i+" for "+active);
    if(beforePress==null)continue;
    for(int row=y-3;row<=y+3;row++)
     for(int k=Pixel(x-3,row);k<Pixel(x+4,row);k++)
      if(pixels[k]!=beforePress[k])throw new Exception("dial stop moved on press "+i);
   }
  }
  void CheckDialStops(){
   var original=SampleKeys();CheckStops(original,3);
   down="palette";StartTurn(new Point(720,827),new Rect(666,773,108,108));
   var pressed=SampleKeys();
   if(original.SequenceEqual(pressed))throw new Exception("dial did not depress");
   CheckStops(pressed,3,original);
   foreach(int stop in new[]{2,1,0,1,2,3}){
    TrackTurn(new Point(720+(stop-3)*26,827));
    if(Palette!=3||SelectedStop!=stop||Math.Abs(pointer.Angle-StopAngle(stop))>.01)
     throw new Exception("dial preview "+stop);
    // Let TrackTurn request its own redraw, as it must during a live drag.
    CheckStops(SampleKeys(false),stop);
   }
   draggingDial=false;down="";
   Console.WriteLine("PASS stationary dial marks, live drag selection and pointer alignment");
  }
  void CheckHover(){
   Palette=3;MenuOpen=true;Measure(new Size(1440,900));Arrange(new Rect(0,0,1440,900));
   var reference=SampleKeys();
   foreach(string target in new[]{"item:compact","item:palette","item:layout","item:status","popup","dismiss","item:night","item:logs","item:monitor","item:pin","item:save","item:lang0","item:lang1","item:lang2","item:github"}){
    var z=targets.First(i=>i.Id==target);
    if(z.Hint!=null)throw new Exception("tooltip");
    hover=target;
    if(!SampleKeys().SequenceEqual(reference))throw new Exception("key flicker "+target);
   }
   Console.WriteLine("PASS 15 menu hover targets, same key pixels");
   MenuOpen=false;hover="";SampleKeys();
   StartTurn(new Point(720,827),new Rect(666,773,108,108));TrackTurn(new Point(641,827));
   if(SelectedStop!=0)throw new Exception("drag");
   draggingDial=false;SetTheme(0,0);StartTurn(new Point(720,827),new Rect(666,773,108,108));TrackTurn(new Point(720,740));
   if(SelectedStop!=3)throw new Exception("drag 2");
   draggingDial=false;SetTheme(3,0);
   if(Travel(75,-75,1)!=210||Travel(-75,75,-1)!=-210)throw new Exception("wrap");
   Console.WriteLine("PASS drag, forward/reverse");
  }
  void Animate(){
   var times=new List<double>();
   SetTheme(0,1);InvalidateVisual();UpdateLayout();
   var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
   var frame=new DispatcherFrame();var sw=Stopwatch.StartNew();
   timer.Tick+=delegate{
    times.Add(pointer.Angle);
    if(sw.ElapsedMilliseconds>650){timer.Stop();frame.Continue=false;}
   };
   timer.Start();Dispatcher.PushFrame(frame);
   Console.WriteLine("WPF angles: "+string.Join(" ",times.Select(t=>t.ToString("F1"))));
   if(times.Distinct().Count()<4||Math.Abs(times.Last()+75)>.01)throw new Exception("animation frozen");
  }
  [STAThread]static int Main(){
   try{
    RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
    using(var feed=new Feed()){
     var view=new PanelView{Live=feed};
     view.CheckHover();view.CheckDialStops();view.CheckPeriods();view.Animate();
    }
    return 0;
   }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
  }
 }
}
