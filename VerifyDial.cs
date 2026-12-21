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
  byte[] SampleKeys(){
   InvalidateVisual();UpdateLayout();
   var bmp=new RenderTargetBitmap(1440,900,96,96,PixelFormats.Pbgra32);
   bmp.Render(this);
   var pixels=new byte[748*100*4];
   bmp.CopyPixels(new Int32Rect(350,786,748,100),pixels,748*4,0);return pixels;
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
     view.CheckHover();view.Animate();
    }
    return 0;
   }catch(Exception e){Console.WriteLine(e.ToString());return 1;}
  }
 }
}
