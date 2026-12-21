using System;
using System.Collections.Generic;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Screen=System.Windows.Forms.Screen;
using Rectangle=System.Drawing.Rectangle;
using Anchor=System.Drawing.Point;

namespace Pulse {
 internal sealed partial class MainWindow {
  [StructLayout(LayoutKind.Sequential)]struct MonitorInfo{public int size;public NativeRect bounds,work;public uint flags;}
  [DllImport("user32.dll")]static extern IntPtr MonitorFromRect(ref NativeRect r,uint flags);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern bool GetMonitorInfo(IntPtr monitor,ref MonitorInfo info);
  [DllImport("shcore.dll")]static extern int GetDpiForMonitor(IntPtr monitor,int kind,out uint dx,out uint dy);
  [StructLayout(LayoutKind.Sequential)]struct Margins{public int l,r,t,b;}
  [DllImport("dwmapi.dll")]static extern int DwmExtendFrameIntoClientArea(IntPtr hwnd,ref Margins margins);
  readonly WindowChrome chrome=new WindowChrome {CaptionHeight=0,CornerRadius=new CornerRadius(0),UseAeroCaptionButtons=false};
  // Only an explicit move selects the startup display. If a monitor is
  // unplugged, automatic Windows repositioning must not replace its slots.
  string preferredScreen="";
  readonly Dictionary<string,Anchor> places=new Dictionary<string,Anchor>(StringComparer.OrdinalIgnoreCase);
  int ViewId{get{return (panel.Vertical?1:0)+(panel.Compact?2:0);}}
  string PlaceKey(string device){return ViewId.ToString(CultureInfo.InvariantCulture)+"|"+device;}
  Screen StartupScreen(){
   return Array.Find(Screen.AllScreens,s=>String.Equals(s.DeviceName,preferredScreen,StringComparison.OrdinalIgnoreCase))??Second();
  }
  // Store fractions of the available travel, never the old size in pixels.
  // This keeps either edge flush across resolution and DPI changes.
  const int Fraction=100000;
  static int OffsetFraction(int offset,int travel){
   return travel<=0?Fraction/2:(int)Math.Round(Math.Min(1,Math.Max(0,(double)offset/travel))*Fraction);
  }
  void RememberPlace(string device,Rectangle area,Rectangle bounds){
   preferredScreen=device;
   places[PlaceKey(device)]=new Anchor(OffsetFraction(bounds.Left-area.Left,area.Width-bounds.Width),
                                       OffsetFraction(bounds.Top-area.Top,area.Height-bounds.Height));
  }
  Rectangle RestorePlace(string device,Rectangle area,double dpi){
   var r=Calculate(area,dpi,panel.Compact,panel.Vertical,Rectangle.Empty);
   Anchor p;
   if(places.TryGetValue(PlaceKey(device),out p)){
    r.X=area.Left+(int)Math.Round((area.Width-r.Width)*(double)p.X/Fraction);
    r.Y=area.Top+(int)Math.Round((area.Height-r.Height)*(double)p.Y/Fraction);
   }
   return r;
  }
  IEnumerable<string> PlacePrefs(){
   if(preferredScreen!="")yield return "monitor="+preferredScreen;
   foreach(var pair in places)
    yield return String.Format(CultureInfo.InvariantCulture,"position={0}|{1}|{2}",pair.Key,pair.Value.X,pair.Value.Y);
  }
  void ReadPlace(string value){
   string[] p=value.Split('|');
   int x,y;
   if(p.Length!=4||p[0].Length!=1||p[0][0]<'0'||p[0][0]>'3'||p[1].Length==0||p[1].Length>64||
      !int.TryParse(p[2],NumberStyles.None,CultureInfo.InvariantCulture,out x)||x>Fraction||
      !int.TryParse(p[3],NumberStyles.None,CultureInfo.InvariantCulture,out y)||y>Fraction)return;
   places[p[0]+"|"+p[1]]=new Anchor(x,y);
  }
  bool arranging,refitQueued,interacting;
  [DllImport("user32.dll")]static extern bool GetCursorPos(out System.Drawing.Point p);
  [StructLayout(LayoutKind.Sequential)]struct WindowPos{
   public IntPtr hwnd,after;
   public int x,y,cx,cy;
   public uint flags;
  }
  bool moving;
  Rectangle moveStart,moveTarget;
  System.Drawing.Point pointerStart;
  // Keep the grab point and the dimensions in physical pixels. WPF is free
  // to update its DPI transform as we cross displays, but not the outer rect.
  void BeginMove(){
   if(moving||!GetCursorPos(out pointerStart)||!Mouse.Capture(this))return;
   panel.ClearHover();moveStart=moveTarget=Bounds();moving=true;
  }
  void FollowPointer(){
   System.Drawing.Point p;
   if(!GetCursorPos(out p))return;
   MoveBy(p.X-pointerStart.X,p.Y-pointerStart.Y);
  }
  void MoveBy(int dx,int dy){
   var r=moveStart;r.Offset(dx,dy);
   if(r==moveTarget)return;
   moveTarget=r;
   SetWindowPos(handle,IntPtr.Zero,r.Left,r.Top,0,0,0x15);
  }
  void EndMove(){
   moving=false;
   if(Mouse.Captured==this)Mouse.Capture(null);
   if(closing||moveTarget==moveStart)return;
   var monitor=Screen.FromHandle(handle);
   Rectangle dropped=AfterMove(monitor,moveTarget);
   Fit(dropped);
   double dpi;
   RememberPlace(monitor.DeviceName,Work(monitor,out dpi),dropped);
   SavePrefs();
  }
  // Preserve the actual drop position, including a partial overhang.
  // A full-height strip follows the destination work area. Shrink a wide
  // panel only if the new screen is too small to contain it.
  Rectangle AfterMove(Screen monitor,Rectangle r){
   double dpi;
   Rectangle b=Work(monitor,out dpi);
   if(panel.Vertical||r.Width>b.Width||r.Height>b.Height)
    return Calculate(b,dpi,panel.Compact,panel.Vertical,r);
   if(Rectangle.Intersect(b,r).Width>=48&&Rectangle.Intersect(b,r).Height>=48)return r;
   return new Rectangle(b.Left+(b.Width-r.Width)/2,b.Top+(b.Height-r.Height)/2,r.Width,r.Height);
  }
  void ConfigureChrome(){
   MinWidth=108;MinHeight=100;
   ResizeMode=panel.Fullscreen?ResizeMode.NoResize:ResizeMode.CanMinimize;
   chrome.GlassFrameThickness=new Thickness(panel.Compact?-1:0);
   chrome.ResizeBorderThickness=new Thickness(0);
   if(WindowChrome.GetWindowChrome(this)!=chrome)WindowChrome.SetWindowChrome(this,chrome);
   Background=panel.Compact?Brushes.Transparent:new SolidColorBrush(Color.FromRgb(226,226,224));
   if(handle!=IntPtr.Zero)ApplyBackdrop();
  }
  void ApplyBackdrop(){
   if(closing||handle==IntPtr.Zero)return;
   bool enabled=false;
   try{
    int rounded=panel.Fullscreen?1:2,dark=panel.Compact||panel.Palette==3?1:0;
    DwmSetWindowAttribute(handle,33,ref rounded,4);
    DwmSetWindowAttribute(handle,20,ref dark,4);
    int kind=panel.Compact?3:1; // DWMWA_SYSTEMBACKDROP_TYPE: Desktop Acrylic or none
    int ext=panel.Compact?-1:0;
    var m=new Margins{l=ext,r=ext,t=ext,b=ext};
    var source=HwndSource.FromHwnd(handle);
    if(source!=null&&source.CompositionTarget!=null)
     source.CompositionTarget.BackgroundColor=panel.Compact?Colors.Transparent:Color.FromRgb(226,226,224);
    bool ok=DwmExtendFrameIntoClientArea(handle,ref m)==0;
    enabled=DwmSetWindowAttribute(handle,38,ref kind,4)==0&&ok&&panel.Compact;
   }catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
   if(enabled!=panel.Acrylic){panel.Acrylic=enabled;panel.InvalidateVisual();}
  }
  static Rectangle Work(Screen monitor,out double dpi){
   Rectangle b=monitor.Bounds;
   var r=new NativeRect{l=b.Left,t=b.Top,r=b.Right,b=b.Bottom};
   IntPtr id=MonitorFromRect(ref r,2);dpi=1;
   uint dx,dy;
   try{if(GetDpiForMonitor(id,0,out dx,out dy)==0&&dx>0)dpi=dx/96.0;}catch(EntryPointNotFoundException){}catch(DllNotFoundException){}
   var info=new MonitorInfo{size=Marshal.SizeOf(typeof(MonitorInfo))};
   if(!GetMonitorInfo(id,ref info))return monitor.WorkingArea;
   return Rectangle.FromLTRB(info.work.l,info.work.t,info.work.r,info.work.b);
  }
  internal static Rectangle Calculate(Rectangle b,double dpi,bool compact,bool vertical,Rectangle previous){
   int w,h;
   if(vertical){
    h=b.Height;
    double desired=compact?PanelView.SidebarWidth(h):h*PanelView.PortraitRatio;
    w=Math.Max(1,Math.Min(b.Width,(int)Math.Round(desired)));
   }else if(compact){
    double factor=Math.Min(dpi,Math.Min(b.Width/PanelView.MiniWidth,b.Height/PanelView.MiniHeight));
    w=(int)Math.Round(PanelView.MiniWidth*factor);h=(int)Math.Round(PanelView.MiniHeight*factor);
   }else{
    // A previous window contributes its center only. Each view always
    // derives the size from the destination monitor, including after F11.
    w=Math.Min((int)(b.Width*.94),Math.Min((int)(b.Height*1.48),Math.Max(1180,(int)(b.Width*.64))));
    h=(int)Math.Round(w*.625);
   }
   bool reuse=previous.Width>0&&previous.IntersectsWith(b);
   int x=reuse?previous.Left+(previous.Width-w)/2:vertical&&compact?b.Right-w:b.Left+(b.Width-w)/2;
   int y=reuse?previous.Top+(previous.Height-h)/2:b.Top+(b.Height-h)/2;
   return new Rectangle(Math.Max(b.Left,Math.Min(x,b.Right-w)),Math.Max(b.Top,Math.Min(y,b.Bottom-h)),w,h);
  }
  Rectangle Place(Screen monitor,Rectangle previous=default(Rectangle)){
   double dpi;Rectangle b=Work(monitor,out dpi);
   return previous.IsEmpty?RestorePlace(monitor.DeviceName,b,dpi):Calculate(b,dpi,panel.Compact,panel.Vertical,previous);
  }
  void Fit(Rectangle r){
   if(handle==IntPtr.Zero||closing||WindowState==WindowState.Minimized||r.IsEmpty||Bounds()==r)return;
   arranging=true;
   try{SetWindowPos(handle,IntPtr.Zero,r.Left,r.Top,r.Width,r.Height,0x14);}finally{arranging=false;}
  }
  Rectangle Bounds(){
   NativeRect r;GetWindowRect(handle,out r);return Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
  }
  void Full(){
   var scr=Screen.FromHandle(handle);
   if(!panel.Fullscreen)saved=Bounds();
   panel.Fullscreen=!panel.Fullscreen;
   ConfigureChrome();
   Fit(panel.Fullscreen?scr.Bounds:AfterMove(scr,saved));QueueRefit();
  }
  void ChangeLayout(bool compact){
   var scr=Screen.FromHandle(handle);
   if(compact)panel.Compact=!panel.Compact;
   else panel.Vertical=!panel.Vertical;
   panel.Fullscreen=false;
   ConfigureChrome();
   Fit(Place(scr));QueueRefit();SavePrefs();
  }
  void Switch(){
   var arr=Screen.AllScreens;
   if(arr.Length<2){Notify(Lang.T("Подключён один монитор"));return;}
   int i=Array.FindIndex(arr,a=>a.DeviceName==Screen.FromHandle(handle).DeviceName);
   var next=arr[(i+1)%arr.Length];
   saved=Place(next);
   Fit(panel.Fullscreen?next.Bounds:saved);
   preferredScreen=next.DeviceName;SavePrefs();
   Dispatcher.BeginInvoke(new Action(delegate{
    if(!closing){Fit(panel.Fullscreen?next.Bounds:Place(next));QueueRefit();}
   }),DispatcherPriority.Loaded);
  }
  IntPtr OnNativeMessage(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
   if(moving&&msg==0x0046&&lp!=IntPtr.Zero){ // WM_WINDOWPOSCHANGING
    var pos=(WindowPos)Marshal.PtrToStructure(lp,typeof(WindowPos));
    if((pos.flags&1)==0){
     pos.x=moveTarget.X;pos.y=moveTarget.Y;pos.cx=moveTarget.Width;pos.cy=moveTarget.Height;
     Marshal.StructureToPtr(pos,lp,false);
    }
   }
   if(msg==0x231)interacting=true; // WM_ENTERSIZEMOVE
   if(msg==0x232){interacting=false;QueueRefit();}
   if(msg==0x02e0||msg==0x007e||(msg==0x001a&&wp.ToInt64()==47))QueueRefit();
   if(msg==0x031e||msg==0x031a)Dispatcher.BeginInvoke(new Action(ApplyBackdrop));
   return IntPtr.Zero;
  }
  void ScreenChange(object sender,EventArgs e){Dispatcher.BeginInvoke(new Action(QueueRefit));}
  void QueueRefit(){
   if(closing||refitQueued||interacting||arranging||moving||handle==IntPtr.Zero)return;
   refitQueued=true;
   Dispatcher.BeginInvoke(new Action(delegate{
    refitQueued=false;
    if(closing||interacting||moving||WindowState==WindowState.Minimized)return;
    var b=Bounds();var monitor=Screen.FromHandle(handle);
    if(panel.Fullscreen)Fit(monitor.Bounds);
    else Fit(AfterMove(monitor,b));
   }),DispatcherPriority.Background);
  }
 }
}
