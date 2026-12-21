using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using Screen=System.Windows.Forms.Screen;
using Rectangle=System.Drawing.Rectangle;
[assembly:AssemblyTitle("Pulse")]
[assembly:AssemblyCompany("Sasha Kovalev")]
[assembly:AssemblyDescription("https://github.com/SashaMelbourne/pulse")]
[assembly:System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
[assembly:AssemblyProduct("Pulse")]
[assembly:AssemblyVersion("1.6.2.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
namespace Pulse {
 internal sealed partial class MainWindow:Window {
  [DllImport("user32.dll")]static extern bool SetWindowPos(IntPtr hwnd,IntPtr z,int x,int y,int w,int h,uint flags);
  [DllImport("user32.dll")]static extern bool GetWindowRect(IntPtr hwnd,out NativeRect r);
  [StructLayout(LayoutKind.Sequential)]struct NativeRect{public int l,t,r,b;}
  [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
  [DllImport("user32.dll")]static extern bool ShowWindow(IntPtr hwnd,int cmd);
  [DllImport("user32.dll")]static extern bool SetForegroundWindow(IntPtr hwnd);
  readonly string settings=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"pulse.ini");
  readonly PanelView panel=new PanelView();
  readonly Feed feed=new Feed();
  readonly DispatcherTimer timer=new DispatcherTimer(DispatcherPriority.Background);
  IntPtr handle;
  Sample last;
  Rectangle saved;
  bool closing;
  bool offered;
  string artKey="";
  BitmapSource whiteBadge,darkBadge;


  bool initialPlacement;
  void SavePrefs(){
   try{File.WriteAllLines(settings,new[]{"language="+Lang.Index,"gpu="+feed.Graphics.Selected,"gpuModel="+feed.Graphics.Model,"sensorsOffered="+(offered?1:0),"theme="+panel.Palette,"period="+panel.Period,"pin="+(panel.Pinned?1:0),
    "vertical="+(panel.Vertical?1:0),"compact="+(panel.Compact?1:0)}.Concat(PlacePrefs()));}catch{}
  }
  void Prefs(){
   try{
    if(!File.Exists(settings))return;
    foreach(var item in File.ReadAllLines(settings)){
     string[] a=item.Split('=');int i;
     if(a.Length==2&&a[0]=="gpuModel")feed.Graphics.SavedModel=a[1];
     if(a.Length==2&&a[0]=="monitor"&&a[1].Length<=64)preferredScreen=a[1];
     if(a.Length==2&&a[0]=="position")ReadPlace(a[1]);
     if(a.Length==2&&int.TryParse(a[1],out i)&&i>=0&&i<(a[0]=="theme"?4:a[0]=="gpu"?128:3)){
      if(a[0]=="gpu")feed.Graphics.Selected=i;
      if(a[0]=="sensorsOffered")offered=i==1;
      if(a[0]=="theme")panel.Palette=i;
      if(a[0]=="period")panel.Period=i;
      if(a[0]=="pin")panel.Pinned=i==1;
      if(a[0]=="compact")panel.Compact=i==1;
      if(a[0]=="vertical")panel.Vertical=i==1;
     }
    }
   }catch{}
  }
  static Screen Second(){return Screen.AllScreens.FirstOrDefault(b=>!b.Primary)??Screen.PrimaryScreen;}
  public MainWindow(){
   Title=Lang.T("Пульс");WindowStartupLocation=WindowStartupLocation.Manual;
   WindowStyle=WindowStyle.None;Width=1270;Height=794;
   ShowActivated=false;
   panel.Live=feed;panel.Act=Perform;
   Prefs();Topmost=panel.Pinned;ConfigureChrome();
   Content=panel;
   SourceInitialized+=delegate{
    handle=new WindowInteropHelper(this).Handle;
    HwndSource.FromHwnd(handle).AddHook(OnNativeMessage);
    ApplyBackdrop();
    Fit(Place(StartupScreen()));
   };
   Loaded+=delegate{
    if(initialPlacement)return;initialPlacement=true;
    Fit(Place(StartupScreen()));ApplyBackdrop();
    SystemEvents.DisplaySettingsChanged+=ScreenChange;
    feed.Start();
    timer.Interval=TimeSpan.FromMilliseconds(250);
    timer.Tick+=Tick;timer.Start();
    StartUpdateChecks();
    Dispatcher.BeginInvoke(new Action(delegate{
     if(closing)return;
     if(!offered&&!CpuLink.Ready){
      offered=true;SavePrefs();
      if(MessageBox.Show(this,Lang.T("Подключить температуру процессора и FPS?")+Environment.NewLine+Environment.NewLine+
       Lang.T("Windows запросит разрешение на установку службы Pulse Sensors и, если нужно, подписанного драйвера PawnIO. Все компоненты уже в комплекте.")+
       Environment.NewLine+Environment.NewLine+Lang.T("Если выбрать «Нет», подключить датчики можно позже в блоке «Процессор»."),
       Lang.T("Пульс"),MessageBoxButton.YesNo,MessageBoxImage.Question)==MessageBoxResult.Yes){feed.Cpu.Begin(true);return;}
     }
     feed.Cpu.Begin();
    }));
   };
   StateChanged+=delegate{panel.SyncCatTimer();if(WindowState!=WindowState.Minimized){QueueRefit();panel.InvalidateVisual();}};
   Closed+=delegate{closing=true;timer.Stop();StopUpdateChecks();SystemEvents.DisplaySettingsChanged-=ScreenChange;feed.Dispose();};
   PreviewKeyDown+=KeyDownHandler;
   PreviewMouseMove+=delegate(object sender,MouseEventArgs e){
    if(!moving)return;
    if(e.LeftButton==MouseButtonState.Pressed)FollowPointer();else EndMove();
    e.Handled=true;
   };
   PreviewMouseLeftButtonUp+=delegate(object sender,MouseButtonEventArgs e){
    if(!moving)return;
    FollowPointer();EndMove();e.Handled=true;
   };
   LostMouseCapture+=delegate{if(moving)EndMove();};
   MouseRightButtonUp+=delegate{Perform("context");};
   Deactivated+=delegate{if(panel.MenuOpen){panel.MenuOpen=false;panel.ClearHover();panel.InvalidateVisual();}};
  }
  void UpdateLogo(){
   var id=feed.Games.FirstId;var file=feed.Games.FirstFile;
   var k=id+"_"+file;if(k==artKey)return;
   artKey=k;panel.Logo=whiteBadge=darkBadge=null;if(id==0||Marks.Find(file,panel.GameName)!=null)return;
   ThreadPool.QueueUserWorkItem(delegate{
    var a=Artwork.Get(id,file,false);var b=Artwork.Get(id,file,true);
    if(closing)return;
    Dispatcher.BeginInvoke(new Action(delegate{if(artKey!=k||closing)return;whiteBadge=a;darkBadge=b;panel.Logo=panel.DarkLogo?b:a;panel.InvalidateVisual();}));
   });
  }
  void Tick(object sender,EventArgs e){
   var s=Interlocked.CompareExchange(ref feed.Latest,null,null);
   bool stale=s!=null&&(DateTime.UtcNow-s.At).TotalSeconds>4;
   if(s!=null&&(last!=s||panel.Stale!=stale)){
    if(last!=s){panel.History.Add(s);last=s;}
    bool recording=feed.Games.PrimaryRecording;
    panel.GameName=feed.Games.Name;
    panel.GameSince=recording?feed.Games.Since:DateTime.MinValue;
    string issue=feed.Games.Error;
    if(recording&&issue!=""&&issue!=panel.LogNotice)Notify(issue);
    panel.LogNotice=recording?issue:"";
    panel.LogError=recording?"":issue;
    UpdateLogo();panel.Stale=stale;
    if(WindowState!=WindowState.Minimized)panel.InvalidateVisual();
   }
  }
  void Notify(string msg){panel.Message=msg;panel.MessageUntil=DateTime.UtcNow.AddSeconds(4);}
  void KeyDownHandler(object sender,KeyEventArgs e){
   if(moving){if(e.Key==Key.Escape)EndMove();e.Handled=true;return;}
   if(e.IsRepeat)return;
   switch(e.Key){
    case Key.F1:case Key.G:Perform("diagnostics");break;
    case Key.F11:Perform("full");break;
    case Key.F8:Perform("save");break;
    case Key.U:Perform("updates");break;
    case Key.V:Perform("layout");break;
    case Key.B:Perform("compact");break;
    case Key.M:Perform("monitor");break;
    case Key.J:Perform("lang"+((Lang.Index+1)%3));break;
    case Key.L:Perform("logs");break;
    case Key.I:Perform("status");break;
    case Key.C:Perform("palette");break;
    case Key.D:Perform("night");break;
    case Key.P:Perform("pin");break;
    case Key.T:Perform("period");break;
    case Key.Escape:Perform(panel.MenuOpen?"menu":panel.Details?"status":panel.Fullscreen?"full":"menu");break;
    default:return;
   }
   e.Handled=true;
  }
  void Perform(string id){
   if(panel.MenuOpen||id=="menu"||id=="context")panel.ClearHover();
   if(id!="menu"&&id!="context")panel.MenuOpen=false;
   try{
    switch(id){
     case "context":case "menu":
      panel.MenuOrigin=id=="context"?(Point?)Mouse.GetPosition(panel):null;
      panel.MenuOpen=!panel.MenuOpen;panel.ToolTip=null;break;
     case "diagnostics":
      panel.InvalidateVisual();
      Diagnostics.Show(this,panel.Palette==3||panel.Compact&&panel.Palette==0,feed.Latest,feed.Graphics.Names,feed.Graphics.Selected,delegate(int selected){
       feed.Graphics.Selected=selected;SavePrefs();
       var names=feed.Graphics.Names;if(selected<names.Length)Notify(names[selected]);
      });break;
     case "github":Process.Start(new ProcessStartInfo(Lang.Project){UseShellExecute=true});break;
     case "updates":panel.InvalidateVisual();ShowUpdates();break;
     case "lang0":case "lang1":case "lang2":
      Lang.Index=id[4]-'0';Title=Lang.T("Пульс");panel.MessageUntil=DateTime.MinValue;SavePrefs();break;
     case "connect":feed.Cpu.Begin(true);break;
     case "full":Full();break;
     case "layout":ChangeLayout(false);break;
     case "compact":ChangeLayout(true);break;
     case "monitor":Switch();break;
     case "status":panel.Details=!panel.Details;break;
     case "logs":
      Directory.CreateDirectory(Recorder.Folder);
      Process.Start(new ProcessStartInfo(Recorder.Folder){UseShellExecute=true});break;
     case "pin":panel.Pinned=Topmost=!Topmost;Notify(Topmost?Lang.T("Поверх других окон"):Lang.T("Обычный режим окна"));SavePrefs();break;
     case "close":Close();return;
     case "min":WindowState=WindowState.Minimized;break;
     case "drag":if(!panel.Fullscreen&&Mouse.LeftButton==MouseButtonState.Pressed)BeginMove();break;
     case "period":panel.Period=(panel.Period+1)%3;Notify(Lang.T("График за ")+(panel.Range[panel.Period]/60)+Lang.T(" мин. Обновление каждую секунду"));SavePrefs();break;
     case "night":case "palette":case "previous":case "dial":
      int direction=id=="palette"?1:id=="previous"?-1:0;
      panel.SetTheme(id=="night"?(panel.Palette==3?0:3):id=="dial"?panel.SelectedStop:(panel.Palette+4+direction)%4,direction);
      panel.Logo=panel.DarkLogo?darkBadge:whiteBadge;ApplyBackdrop();SavePrefs();break;
     case "save":
      string dir=PanelView.SnapshotDirectory;Directory.CreateDirectory(dir);
      panel.InvalidateVisual();Dispatcher.BeginInvoke(new Action(delegate{
       try{panel.SaveSnapshot(dir,DateTime.Now);Notify(Lang.T("Снимок сохранён в Screenshots"));}
       catch{Notify(Lang.T("Не удалось сохранить снимок"));}
      }),DispatcherPriority.ApplicationIdle);break;
    }
   }catch{Notify(Lang.T("Действие недоступно"));}
   panel.InvalidateVisual();
  }
  internal static void RunUI(string[] args){
   Guid update;
   if(args.Length==2&&args[0]=="--updated"&&Guid.TryParseExact(args[1],"N",out update))
    ThreadPool.QueueUserWorkItem(delegate{ApplyUpdate.Cleanup(update);});
   // A dashboard refreshes once per second. Avoid loading the D3D rendering
   // back ends of both adapters on a mixed Intel/NVIDIA desktop.
   RenderOptions.ProcessRenderMode=RenderMode.SoftwareOnly;
   bool first;
   using(var m=new Mutex(true,@"Local\Pulse01_Monitor_11badd83",out first)){
    if(!first){
     int current=Process.GetCurrentProcess().Id;
     foreach(var p in Process.GetProcessesByName("Pulse"))try{if(p.Id!=current&&p.MainWindowHandle!=IntPtr.Zero){ShowWindow(p.MainWindowHandle,9);SetForegroundWindow(p.MainWindowHandle);return;}}catch{}
     return;
    }
    try{Lang.Initialize();var app=new Application();app.Run(new MainWindow());}
    catch(Exception e){try{File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Pulse-error.txt"),DateTime.Now.ToString()+Environment.NewLine+e);}catch{}}
   }
  }
 }
}
