using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Interop;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Screen=System.Windows.Forms.Screen;
using Rectangle=System.Drawing.Rectangle;
namespace Pulse{
 internal sealed partial class MainWindow{
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int TestWindowStyle(IntPtr hwnd,int index);
  [DllImport("dwmapi.dll")]static extern int DwmGetWindowAttribute(IntPtr hwnd,int attr,out int value,int size);
  void TestSavedPlaces(){
   const string first=@"\\.\PULSE_TEST_1",second=@"\\.\PULSE_TEST_2";
   var source=new Rectangle(-2560,-20,2560,1392);
   places.Clear();preferredScreen="";
   if(StartupScreen().DeviceName!=Second().DeviceName)throw new Exception("default display");
   for(int view=0;view<4;view++){
    panel.Compact=view>=2;panel.Vertical=(view&1)!=0;
    var r=Calculate(source,1.25,panel.Compact,panel.Vertical,Rectangle.Empty);
    r.X=source.Left+(source.Width-r.Width)*view/3;r.Y=source.Bottom-r.Height;
    RememberPlace(first,source,r);
    if(RestorePlace(first,source,1.25)!=r)throw new Exception("same-display placement");
    r.X=source.Right-r.Width;r.Y=source.Top;
    RememberPlace(second,source,r);
   }
   SavePrefs();places.Clear();preferredScreen="";Prefs();
   if(places.Count!=8||preferredScreen!=second)throw new Exception("saved positions");
   if(StartupScreen().DeviceName!=Second().DeviceName||preferredScreen!=second)throw new Exception("missing display fallback");
   foreach(string invalid in new[]{"","4|bad|0|0","0||0|0","1|bad|-1|0","2|bad|0|100001","3|bad|NaN|999"})
    ReadPlace(invalid);
   if(places.Count!=8)throw new Exception("invalid placement accepted");
   int cases=0;
   foreach(var area in new[]{source,new Rectangle(100,-2160,3840,2112),new Rectangle(-1440,100,1440,2500),new Rectangle(0,40,1280,680)})
    foreach(double dpi in new[]{1,1.25,1.5,2})
     for(int view=0;view<4;view++){
      panel.Compact=view>=2;panel.Vertical=(view&1)!=0;
      var preset=Calculate(area,dpi,panel.Compact,panel.Vertical,Rectangle.Empty);
      var a=RestorePlace(first,area,dpi);var b=RestorePlace(second,area,dpi);
      if(!area.Contains(a)||!area.Contains(b)||a.Size!=preset.Size||b.Size!=preset.Size||
         a.Bottom!=area.Bottom||b.Right!=area.Right||b.Top!=area.Top||
         Math.Abs(a.Left-area.Left-(area.Width-a.Width)*view/3.0)>2)
       throw new Exception("placement reflow "+view+" "+dpi+" "+area);
      cases++;
     }
   preferredScreen=Screen.PrimaryScreen.DeviceName;
   if(StartupScreen().DeviceName!=preferredScreen)throw new Exception("explicit display");
   preferredScreen="";places.Clear();
   Console.WriteLine("PASS "+cases+" saved position checks, settings round trip, absent display, four views across DPI and resolution changes");
  }
  internal void TestViews(){
   initialPlacement=true;
   ShowInTaskbar=false;
   TestSavedPlaces();
   panel.Compact=panel.Vertical=panel.Pinned=false;panel.Palette=0;
   ConfigureChrome();
   var hw=new WindowInteropHelper(this).EnsureHandle();
   var scr=Second();double dpi;
   var work=Work(scr,out dpi);Fit(Place(scr));
   Console.WriteLine("DPI "+dpi+" work area "+work+" primary "+Screen.PrimaryScreen.Bounds);
   var sample=new Sample{Gpu=57,Cpu=76,Fps=115,Low=91,Thermal=false,Ram=10,Vram=4};
   for(int j=4;j>0;j--)panel.History.Add(new Sample{At=sample.At.AddSeconds(-j),Cpu=70,Gpu=55});
   panel.History.Add(sample);
   var ev=feed.Events;
   ev.Available=true;
   if(panel.History.Summary(ev,false).Tone!=Tone.Good)throw new Exception("health");
   ev.Whea=1;
   if(panel.History.Summary(ev,false).Tone!=Tone.Warn)throw new Exception("hardware warning");
   ev.HardErrors=1;
   if(panel.History.Summary(ev,false).Title!="Аппаратная ошибка")throw new Exception("equipment error");
   ev.Reset();sample.Thermal=true;
   if(panel.History.Summary(ev,false).Tone!=Tone.Bad)throw new Exception("thermal alert");
   sample.Thermal=false;
   for(int j=1;j<=4;j++){Perform("palette");if(panel.Palette!=j%4)throw new Exception("theme cycle");}
   Perform("night");if(panel.Palette!=3)throw new Exception("night");
   if(Marks.All.Count<24)throw new Exception("icons");
   var vTest=new DrawingVisual();
   using(var dc=vTest.RenderOpen())foreach(var m in Marks.All){
    if(!Marks.Draw(m,dc,Brushes.White,20,20,23))throw new Exception("mark "+m.Title);
   }
   if(Marks.Find("cs2.exe","")!=Marks.Find("","Counter-Strike 2")||Marks.Find("GTA5_Enhanced.exe","")==null||Marks.Find("","Fortnite  +1")==null)throw new Exception("aliases");
   Console.WriteLine("PASS 4 themes, health states, "+Marks.All.Count+" marks");
   int n=0;
   foreach(var area in new[]{new Rectangle(-1920,0,1920,1032), new Rectangle(-231,-1440,2560,1392),new Rectangle(0,0,3840,2090),new Rectangle(4800,-100,1080,1872),new Rectangle(-1440,-30,1440,2510),new Rectangle(0,40,1366,728)})
    foreach(var d in new[]{1,1.25,1.5,2})
     foreach(var v in new[]{false,true})foreach(var c in new[]{false,true}){
      Rectangle x=Calculate(area,d,c,v,new Rectangle(area.Right-32,area.Top-22,815,747));
      if(!area.Contains(x)||v&&x.Height!=area.Height)throw new Exception("rectangle error "+x);
      n++;
     }
   Console.WriteLine("PASS "+n+" geometry checks");
   foreach(int h in new[]{672,926,1020,1392,1860,2500,3780}){
    var area=new Rectangle(0,0,1440,h);
    int w=Calculate(area,1,true,true,Rectangle.Empty).Width;
    foreach(var d in new[]{1.25,1.5,1.75,2}){
     if(w!=Calculate(area,d,true,true,Rectangle.Empty).Width||
        (h>=925&&(h*434.0/w>2700||h*434.0/w<1636)))throw new Exception("sidebar reflow "+h);
    }
   }
   Console.WriteLine("PASS stable sidebar across DPI settings and tall displays");
   var preset=Calculate(work,dpi,false,false,new Rectangle(work.X,work.Y,1218,978));
   if(preset.Size!=Calculate(work,dpi,false,false,Rectangle.Empty).Size||Math.Abs(preset.Height-preset.Width*.625)>1)throw new Exception("old custom size restored");
   Console.WriteLine("PASS old 1218x978 custom size discarded");
   n=0;
   foreach(var area in new[]{new Size(1638,1024),new Size(854,1392),new Size(788,420),new Size(320,1392),new Size(650,388),new Size(1920,1080)}){
    bool mini=area.Width==788||area.Width==320;
    var menu=mini?(area.Width==788?new Size(900,456):new Size(480,888)):new Size(480,672);
    if(!mini){
     Rect key=new Rect(area.Width*.62,area.Height*.86,area.Width*.28,area.Height*.07);
     Rect above=PanelView.PlaceMenu(area,menu,key,null,false);
     if(Math.Abs(key.Y-above.Bottom-8)>.01||above.Left>key.X+key.Width/2||above.Right<key.X+key.Width/2)throw new Exception("button anchor");
     n++;
    }
    for(int q=0;q<7;q++)for(int j=0;j<7;j++){
     var mouse=new Point(q*area.Width/6,j*area.Height/6);
     var box=PanelView.PlaceMenu(area,menu,Rect.Empty,mouse,mini);
     if(box.Left<7.99||box.Top<7.99||box.Right>area.Width-7.99||box.Bottom>area.Height-7.99||
       mouse.X<box.Left-8.01||mouse.X>box.Right+8.01||mouse.Y<box.Top-8.01||mouse.Y>box.Bottom+8.01)throw new Exception("cursor anchor");
     n++;
    }
   }
   Console.WriteLine("PASS "+n+" menu placements");
   foreach(string action in new[]{"","layout","compact","layout","full","full","compact","compact","layout","monitor","monitor","layout","compact"}){
    if(action!="")Perform(action);
    Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
    Screen current=Screen.FromHandle(hw);
    if((TestWindowStyle(hw,-16)&0x00040000)!=0||chrome.ResizeBorderThickness!=new Thickness(0))throw new Exception("resizable window frame");
    int val;int result=DwmGetWindowAttribute(hw,38,out val,4);
    Console.Write("wpfDpi="+HwndSource.FromHwnd(hw).CompositionTarget.TransformToDevice.M11+" ");Rectangle target=panel.Fullscreen?current.Bounds:Place(current,Bounds());
    Console.WriteLine("{0} v={1} c={2} full={3} rect={4} DWM={5} attr={6} val={7} alpha={8}",action,panel.Vertical,panel.Compact,panel.Fullscreen,Bounds(),panel.Acrylic,result,val,HwndSource.FromHwnd(hw).CompositionTarget.BackgroundColor.A);
    if(panel.Acrylic!=panel.Compact||panel.History.Now!=sample||result==0&&val!=(panel.Compact?3:1))throw new Exception("state changed");
    if(Bounds()!=target)throw new Exception("layout error vs "+target);
    if(!panel.Fullscreen){
     panel.Measure(new Size(target.Width/dpi,target.Height/dpi));panel.Arrange(new Rect(0,0,target.Width/dpi,target.Height/dpi));
     panel.UpdateLayout();
     panel.TestMenu();
    }
   }
   // Exercise real per-monitor WPF DPI changes on a hidden HWND, with
   // synthetic deltas. Never move or capture the user's mouse during QA.
   if(Screen.AllScreens.Length>1){
    var dest=Screen.PrimaryScreen;
    int probes=0;
    foreach(string toggle in new[]{"","compact","layout","compact"}){
     if(toggle!="")Perform(toggle);
     Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
     foreach(var display in new[]{dest,scr}){
      moving=true;moveStart=moveTarget=Bounds();
      var to=Work(display,out dpi);
      int dx=to.Left+(to.Width-moveStart.Width)/2-moveStart.X;
      int dy=to.Top+(to.Height-moveStart.Height)/2-moveStart.Y;
      for(int k=1;k<=15;k++){
       MoveBy(dx*k/15,dy*k/15);
       Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
       if(Bounds()!=moveTarget)throw new Exception("in-flight jump "+Bounds()+" vs "+moveTarget);
       probes++;
      }
      var expected=AfterMove(display,moveTarget);
      if(!panel.Vertical&&moveTarget.Width<=to.Width&&moveTarget.Height<=to.Height&&expected!=moveTarget)throw new Exception("resize on drop");
      EndMove();QueueRefit();
      Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
      if(Bounds()!=expected)throw new Exception("drop "+Bounds()+" vs "+expected);
      if(!panel.Vertical){
       Full();Full();Dispatcher.Invoke(DispatcherPriority.ApplicationIdle,new Action(delegate{}));
       if(Bounds()!=expected)throw new Exception("post move fullscreen jump");
      }
     }
    }
    Perform("layout");
    Console.WriteLine("PASS "+probes+" in-flight positions across physical display boundaries, drop and F11");
   }
   Perform("compact");Perform("layout");
   feed.Graphics.Selected=2;feed.Graphics.SavedModel="INTELUHD";SavePrefs();
   var win=new MainWindow();
   if(win.feed.Graphics.Selected!=2||win.feed.Graphics.Model!="INTELUHD")throw new Exception("GPU preferences");
   if(!win.panel.Compact||!win.panel.Vertical||win.panel.Palette!=3)throw new Exception("prefs");
   win.Close();Close();Console.WriteLine("PASS persistence, hit testing, mode changes & shared history");
  }
 }
 internal sealed partial class PanelView {
  byte[] TimerPixels(int w,int h){
   InvalidateVisual();UpdateLayout();
   var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(w,h,96,96,PixelFormats.Pbgra32);
   bmp.Render(this);
   var buf=new byte[w*h*4];bmp.CopyPixels(buf,w*4,0);
   return buf;
  }
  void TestIdle(int w,int h){
   GameName="";GameSince=DateTime.MinValue;
   foreach(bool details in new[]{false,true}){
    Details=details;
    History.Started=DateTime.UtcNow.AddSeconds(-120);
    var idle=TimerPixels(w,h);
    if(Recording||!catVisible||targets.Any(t=>t.Id=="logs"))throw new Exception("idle header");
    History.Started=DateTime.UtcNow.AddHours(-8);
    if(!idle.SequenceEqual(TimerPixels(w,h)))throw new Exception("idle observation clock still visible");
    GameName="Blender";GameSince=DateTime.UtcNow.AddMinutes(-20);
    TimerPixels(w,h);
    if(!Recording||catVisible||catTimer.IsEnabled||!cat.ContentBounds.IsEmpty||!targets.Any(t=>t.Id=="logs"))throw new Exception("recording header");
    LogError="Ошибка CSV";
    var failed=TimerPixels(w,h);
    GameSince=DateTime.UtcNow.AddHours(-4);
    if(Recording||catVisible||!failed.SequenceEqual(TimerPixels(w,h)))throw new Exception("unexpected content on write failure");
    LogError=GameName="";GameSince=DateTime.MinValue;
    if(!idle.SequenceEqual(TimerPixels(w,h)))throw new Exception("recording controls persisted after exit");
   }
   Details=false;
  }
  void TestCat(){
   int savedLanguage=Lang.Index;
   for(int theme=0;theme<4;theme++){
    Palette=theme;Lang.Index=theme%3;
    InvalidateVisual();UpdateLayout();
    if(!catVisible||catInk!=ink||catTimer.IsEnabled)throw new Exception("cat theme or detached timer");
    int start=catStep,turn=catTurn,dir=catDirection;
    bool walkingLeft=false,walkingRight=false,resting=false;
    for(int frame=0;frame<2*(catLimit+restPose.Length);frame++){
     var bounds=cat.Transform.TransformBounds(cat.ContentBounds);
     bounds.Offset(cat.Offset);
     if(bounds.IsEmpty||bounds.X<0||bounds.Right>ActualWidth||bounds.Y<0||bounds.Bottom>catFloor+.01)
      throw new Exception("cat outside header");
     var logical=new Rect((bounds.Left-left)/scale,(bounds.Top-top)/scale,bounds.Width/scale,bounds.Height/scale);
     if(targets.Any(t=>t.Id=="status"&&logical.IntersectsWith(t.Box)))throw new Exception("cat over status");
     int last=catStep;
     StepCat();
     walkingLeft|=catStep<last;walkingRight|=catStep>last;resting|=catTurn==4;
     if(Math.Abs(catStep-last)>1||catStep<0||catStep>catLimit)throw new Exception("cat jumped");
    }
    if(!walkingLeft||!walkingRight||!resting||catStep!=start||catTurn!=turn||catDirection!=dir)
     throw new Exception("cat did not complete a round trip");
   }
   Lang.Index=savedLanguage;
   MenuOpen=true;InvalidateVisual();UpdateLayout();
   if(catVisible||catTimer.IsEnabled)throw new Exception("cat obscured menu");
   MenuOpen=false;InvalidateVisual();UpdateLayout();
   if(!catVisible)throw new Exception("cat missing after menu");
  }
  internal static void TestCharts(){
   // The shortest single-column strip has 224 design units per reading.
   // Leave at least two dot pitches clear, even between row-count changes.
   foreach(bool vertical in new[]{true,false}){
    for(double height=vertical?224:237.5;height<=420;height+=.5){
     var cell=new CellMetrics(height,vertical);
     double gap=height-38-cell.Rows*ChartHistory.Step-(cell.Center+3.5*cell.Pitch);
     if(gap<2*ChartHistory.Step||cell.Rows<6||cell.Rows>18)
      throw new Exception("display clearance at "+height+" vertical="+vertical);
    }
   }
   Console.WriteLine("PASS chart clearance from compact sidebar to full portrait");
   var h=new History();
   var t=new ChartHistory();
   DateTime end=new DateTime(2026,1,2,12,30,0,DateTimeKind.Utc);
   // The worst second and the hottest second belong to the same bucket.
   var dip=new Sample{At=end.AddSeconds(-2),Cpu=62,CpuLoad=21,Gpu=73,Fps=42,FpsPid=1,AdapterId="A"};
   var peak=new Sample{At=end.AddSeconds(-1),Cpu=85,CpuLoad=97,Gpu=76,Fps=144,FpsPid=1,AdapterId="A"};
   var latest=new Sample{At=end,Cpu=72,Gpu=69,Fps=144,FpsPid=1,AdapterId="A"};
   h.Add(new Sample{At=end.AddSeconds(-900),Cpu=95});
   h.Add(new Sample{At=end.AddSeconds(-899),Cpu=57});
   h.Add(new Sample{At=end.AddSeconds(-8),Cpu=52,Gpu=90,Fps=18,FpsPid=1,AdapterId="A"});
   h.Add(new Sample{At=end.AddSeconds(-7),Gpu=99,AdapterId="B"});
   h.Add(new Sample{At=end.AddSeconds(-4),FpsPid=2,Fps=1,AdapterId="A"});
   h.Add(new Sample{At=end.AddSeconds(-3),FpsPid=1,Fps=144,AdapterId="A"});
   h.Add(dip);h.Add(peak);h.Add(latest);
   t.Update(h,60,end.AddSeconds(-5));
   if(t.At(2,57)!=dip||t.At(2,55)!=null||t.At(2,51)!=null||t.At(1,51)!=null||t.At(0,51)==null)
    throw new Exception("per-second PID, session and GPU boundaries");
   foreach(int period in new[]{300,900}){
    t.Update(h,period,end.AddSeconds(-5));
    if(t.At(2,59)!=dip||t.FpsTop(59)!=144||t.At(0,59)!=peak||t.Value(t.At(2,59),3)!=21)
     throw new Exception("lost dip or unrelated peak");
    if(t.At(2,58)!=null||t.At(1,58)!=null||!double.IsNaN(t.Value(h.Items[2],4)))
     throw new Exception("gap or old GPU filled in");
    if(period==900&&t.At(0,0)!=h.Items[1])throw new Exception("oldest 15-minute sample");
   }
   h.Add(new Sample{At=end.AddSeconds(1),WorkPid=8,WorkRam=25});
   var work=new Sample{At=end.AddSeconds(2),WorkPid=9,WorkRam=6};
   h.Add(work);h.Add(new Sample{At=end.AddSeconds(3),WorkPid=9,WorkRam=3});
   t.Update(h,300,DateTime.MinValue);
   if(t.At(2,59)!=work||t.FpsTop(59)!=0||!double.IsNaN(t.Value(dip,2)))throw new Exception("work process history");
   h.Clear();t.Update(h,300,DateTime.MinValue);
   if(t.At(2,59)!=null)throw new Exception("empty history");
   Console.WriteLine("PASS 144-42-144 FPS, aligned samples, 1/5/15 min, missing data, GPU and process changes");
  }
  void TestInspection(int w,int h){
   var now=DateTime.UtcNow;
   var sample=new Sample{At=now.AddSeconds(-1),Cpu=77,Gpu=67,Fps=42,FpsPid=7,CpuLoad=35,GpuLoad=61};
   var active=new Sample{At=now,Cpu=65,Gpu=61,Fps=144,FpsPid=7,CpuLoad=39,GpuLoad=81};
   History.Add(sample);History.Add(active);
   var original=TimerPixels(w,h);
   for(int i=0;i<charts.Length;i++){
    var r=charts[i];
    var p=new Point(left+(r.Left+58.5*ChartHistory.Step)*scale,top+(r.Top+r.Height/2)*scale);
    if(!Inspect(p)||Inspect(p)||focusChart!=i||focusColumn!=58)throw new Exception("column hit test");
    if(TimerPixels(w,h).SequenceEqual(original)||inspected!=sample||History.Now!=active)throw new Exception("live/inspection state");
    var target=Hit(p);
    if((i==1&&(target==null||target.Id!="diagnostics"))||(i==2&&(target==null||target.Id!="status")))
     throw new Exception("chart blocked existing action");
   }
   ClearHover();
   if(!original.SequenceEqual(TimerPixels(w,h)))throw new Exception("chart hover persisted");
   History.Clear();
  }
  internal static void TestTimers(){
   using(var feed=new Feed()){
    int count=0;
    for(int view=0;view<5;view++){
     var p=new PanelView{Live=feed,Vertical=(view&1)!=0,Compact=view>1,GameName="Fortnite",Palette=3};
     if(view==4)p.Vertical=true;
     int w=new[]{1228,633,788,260,460}[view],h=new[]{768,1032,420,1032,672}[view];
     p.Measure(new Size(w,h));p.Arrange(new Rect(0,0,w,h));
     p.TestIdle(w,h);
     p.TestCat();
     p.TestInspection(w,h);
     p.GameName="Fortnite";
     byte[] reference=null;
     foreach(int time in new[]{599,600,3599,3600,3661,319999,360000}){
      p.GameSince=DateTime.UtcNow.AddSeconds(-time-.2);
      var buf=p.TimerPixels(w,h);
      if(reference==null){reference=buf;continue;}
      double r=view==1?154+TimerWidth/2:p.W-(view==3?37:view==4?64:72);
      double cy=view==1?p.H-220:view==3?39:view==4?62:63;
      int changes=0;
      for(int k=0;k<buf.Length;k+=4){
       if(reference[k]==buf[k]&&reference[k+1]==buf[k+1]&&reference[k+2]==buf[k+2])continue;
       double x=(k/4%w-p.left)/p.scale,y=(k/4/w-p.top)/p.scale;
       if(x<r-TimerWidth-4||x>r+4||Math.Abs(y-cy)>20)throw new Exception("timer moved adjacent content "+view+" "+time+" "+x+" "+y);
       changes++;
      }
      if(changes<5)throw new Exception("timer frozen "+view);
      count++;
     }
    }
    Console.WriteLine("PASS 20 cat round trips, four themes, all layouts, sit, turn, menu, recording and error handling");
    GlyphTypeface glyph;
    if(!TimerFont.TryGetGlyphTypeface(out glyph))throw new Exception("timer font not found");
    double width=glyph.AdvanceWidths[glyph.CharacterToGlyphMap['0']];
    foreach(char digit in "123456789:")if(Math.Abs(glyph.AdvanceWidths[glyph.CharacterToGlyphMap[digit]]-width)>.0001)throw new Exception("non-tabular clock");
    Console.WriteLine("PASS {0} timer comparisons in 4 views including short sidebar, no idle/error clock, no adjacent pixel changes",count);
   }
  }

  internal void TestMenu(){
   foreach(var menu in new[]{true,false}){
    MenuOpen=menu;InvalidateVisual();UpdateLayout();
    var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
    bmp.Render(this);
    foreach(var key in menu?new[]{"compact","layout","status","monitor","pin","save","palette","night","logs","lang0","lang1","lang2","github","diagnostics","updates"}:Compact?new[]{"status","diagnostics"}:new[]{"diagnostics","layout","period","palette","menu","min","close","full"}){
     var t=targets.First(i=>i.Id==(menu?"item:":"")+key);
     var p=new Point(left+scale*(t.Box.X+t.Box.Width/2),top+scale*(t.Box.Y+t.Box.Height/2));
     if(Hit(p)!=t||p.X<0||p.X>ActualWidth||p.Y<0||p.Y>ActualHeight)throw new Exception("target "+key+" @ "+p);
    }
   }
  }
 }
 class VerifyLayout{
  [STAThread]static int Main(){
   try{
    RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
    var app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
    PanelView.TestCharts();PanelView.TestTimers();new MainWindow().TestViews();app.Shutdown();return 0;
   }catch(Exception e){Console.WriteLine(e);return 1;}
  }
 }
}
