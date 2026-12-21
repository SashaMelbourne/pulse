using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Globalization;
using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using System.Windows.Media.Imaging;
using System.Linq;
namespace Pulse {
 internal sealed partial class PanelView : FrameworkElement {
  internal History History=new History();
  public Feed Live; public Action<string> Act;
  public int Palette,Period;
  public bool Pinned,Fullscreen,Details,Stale,Vertical,Compact,Acrylic;
  public bool DarkLogo {get{return Palette==1;}}
  bool Night{get{return Palette==3;}}
  public string GameName="",LogError="",LogNotice="";
  public DateTime GameSince;
  public string Message="";
  public DateTime MessageUntil;
  public int[] Range={60,300,900};
  CultureInfo uiCulture{get{return Lang.Culture(Lang.Index);}}
  static Typeface Font=new Typeface("Segoe UI");
  static Typeface Light=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.Light,FontStretches.Normal);
  static Typeface Medium=new Typeface(new FontFamily("Segoe UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
  static Typeface Icons=new Typeface("Segoe Fluent Icons");
  static readonly Dictionary<string,Brush> brushes=new Dictionary<string,Brush>();
  static Brush B(string hex){Brush b;if(!brushes.TryGetValue(hex,out b)){b=new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex));b.Freeze();brushes[hex]=b;}return b;}
  DrawingContext dc;
  double W=1440,H=860,scale,left,top;
  Brush ink,muted,grid,glass,accent,alert,shell,key,metal,edge,good,hot;
  class Target{public string Id,Hint;public Rect Box;}
  List<Target> targets=new List<Target>();
  string hover="",down="";
  public PanelView(){
   InitCat();
   Focusable=true; SnapsToDevicePixels=false;
   TextOptions.SetTextFormattingMode(this,TextFormattingMode.Ideal);
   ToolTipService.SetInitialShowDelay(this,420);
   ToolTipService.SetShowDuration(this,5000);
  }
  void Colors(){
   bool green=Palette==1,warm=Palette==2;
   glass=B(green?"9DAF8D":warm?"403833":"08090A");
   ink=B(green?"131C14":warm?"F8E8D8":"F6F6F4");
   muted=B(green?"374631":warm?"CCBBAE":"A0A1A4");
   grid=B(green?"839675":warm?"594E47":"292A2B");
   accent=B(green?"283F22":warm?"FFBA6C":"FF7238");
   alert=B(green?"71350B":"FFB458");hot=B(green?"771407":"FF654D");
   good=B(green?"1B431B":warm?"D2EAA6":"A2E3A7");
   shell=B(warm?"D6CBC1":"E2E2E0");key=B(warm?"E6DCD2":"F0F0EE");metal=B("282928");edge=B("A5A5A2");
   if(Night){
    shell=B("28292B");key=B("414245");metal=B("E1E2E4");edge=B("434446");
    glass=B("090A0B");ink=B("F0F1F1");muted=B("A8A9AE");grid=B("26272A");
   }
  }
  void Box(double x,double y,double w,double h,Brush b,double r=0,Brush stroke=null,double weight=1){
   if(w>0&&h>0)dc.DrawRoundedRectangle(b,stroke==null?null:new Pen(stroke,weight),new Rect(x,y,w,h),r,r);
  }
  void Dot(double cx,double cy,double r,Brush b){dc.DrawEllipse(b,null,new Point(cx,cy),r,r);}
  void Rule(double x,double y,double w,Brush col){Box(x,y,w,1,col);}
  double Txt(string s,double x,double cy,double sz,Brush b,Typeface f=null,int align=0,double max=0){
   if(String.IsNullOrEmpty(s))return 0;
   var text=new FormattedText(s,uiCulture,FlowDirection.LeftToRight,f??Font,sz,b,1.0);
   if(max>0&&text.Width>max){text.MaxTextWidth=max;text.MaxLineCount=1;text.Trimming=TextTrimming.CharacterEllipsis;}
   double width=text.Width;
   dc.DrawText(text,new Point(x-(align==1?width/2:align==2?width:0),cy-text.Height/2));
   return width;
  }
  void Register(string id,double x,double y,double w,double h,string hint){
   targets.Add(new Target{Id=id,Box=new Rect(x,y,w,h),Hint=hint});
  }
  static readonly int[][] digits=new[]{
   new[]{14,17,17,17,17,17,14},new[]{4,12,4,4,4,4,14},new[]{14,17,1,2,4,8,31},new[]{30,1,1,14,1,1,30},
   new[]{2,6,10,18,31,2,2},new[]{31,16,16,30,1,1,30},new[]{14,16,16,30,17,17,14},new[]{31,1,2,4,8,8,8},
   new[]{14,17,17,14,17,17,14},new[]{14,17,17,15,1,1,14},new[]{0,0,0,31,0,0,0},new[]{0,0,0,0,0,0,1}};
  const double DotRadius=.397;
  static readonly Dictionary<int,Geometry> fontDots=new Dictionary<int,Geometry>();
  double Matrix(string value,double x,double y,double pitch,Brush c){
   foreach(char ch in value){
    int n=ch=='-'?10:(ch==','||ch=='.')?11:ch-'0';if(n<0||n>11)continue;
    Geometry g;
    if(!fontDots.TryGetValue(n,out g)){
     GeometryGroup group=new GeometryGroup();
     for(int row=0;row<7;row++)for(int col=0;col<5;col++)
      if((digits[n][row]&(16>>col))!=0)group.Children.Add(new EllipseGeometry(new Point((n==11?0:col)+0.5,row+0.5),DotRadius,DotRadius));
     group.Freeze();fontDots[n]=g=group;
    }
    dc.PushTransform(new MatrixTransform(pitch,0,0,pitch,x,y));dc.DrawGeometry(c,null,g);dc.Pop();
    x+=(n==11?2:6)*pitch;
   }
   return x;
  }
  readonly Dictionary<string,DrawingBrush> tiles=new Dictionary<string,DrawingBrush>();
  DrawingBrush Pattern(Brush b,double p,double radius){
   string k=b.ToString()+"_"+p+"_"+radius;
   DrawingBrush db;
   if(tiles.TryGetValue(k,out db))return db;
   var dot=new GeometryDrawing(b,null,new EllipseGeometry(new Point(p/2,p/2),radius,radius));
   db=new DrawingBrush(dot){ViewportUnits=BrushMappingMode.Absolute,ViewboxUnits=BrushMappingMode.Absolute,
    Viewport=new Rect(0,0,p,p),Viewbox=new Rect(0,0,p,p),TileMode=TileMode.Tile,Stretch=Stretch.None};
   db.Freeze();tiles[k]=db;return db;
  }
  string F(double v,int dec=0){return double.IsNaN(v)?"—":v.ToString("F"+dec,uiCulture);}
  Sample DisplaySample(){
   var s=History.Now;
   return Stale?new Sample{CpuState=Lang.T("Пауза"),WorkPid=s.WorkPid}:s;
  }
  string[] WorkLabels(){
   return new[]{Lang.T("ОЗУ"),Lang.T("Пик ОЗУ"),Lang.T("Загрузка CPU"),Lang.T("Пик CPU")};
  }
  string[] WorkValues(Sample s){
   string unit=Lang.T(" ГиБ");
   return new[]{F(s.WorkRam,1)+unit,F(s.WorkPeak,1)+unit,F(s.WorkCpu,1)+" %",F(s.WorkPeakCpu,1)+" %"};
  }
  void Graph(int idx,double x,double y,Brush b,double cap,int rows=8){
   const int cols=60,step=6;
   int[] heights=new int[cols];double sec=Range[Period];
   var current=History.Now;
   for(int i=History.Items.Count-1;i>=0;i--){
    var a=History.Items[i];double elapsed=(current.At-a.At).TotalSeconds;
    int col=cols-1-(int)Math.Floor(elapsed/(sec/cols)+.1);
    if(col<0)break;if(col>=cols)continue;
    double v;
    if((idx==1||idx==4)&&a.AdapterId!=current.AdapterId)break;
    if(idx!=2)v=History.Value(a,idx);
    else if(current.WorkPid!=0){
     if(a.WorkPid!=current.WorkPid)continue;
     v=a.WorkRam;
    }else{
     if(a.WorkPid!=0||a.FpsPid!=current.FpsPid)continue;
     v=a.Fps;
    }
    if(double.IsNaN(v)||!(cap>0))continue;
    int n=(int)Math.Min(rows,Math.Max(1,Math.Round(rows*v/cap)));
    heights[col]=Math.Max(heights[col],n);
   }
   dc.PushTransform(new TranslateTransform(x,y));
   Box(0,0,cols*step,rows*step,Pattern(grid,step,1.65));
   var path=new StreamGeometry();
   using(var c=path.Open()){
    for(int col=0;col<cols;col++){
     if(heights[col]==0)continue;
     int l=col*step,r=l+step,bottom=rows*step,hi=bottom-heights[col]*step;
     c.BeginFigure(new Point(l,hi),true,true);c.LineTo(new Point(r,hi),true,false);c.LineTo(new Point(r,bottom),true,false);c.LineTo(new Point(l,bottom),true,false);
    }
   }
   path.Freeze();dc.DrawGeometry(Pattern(b,step,1.96),null,path);dc.Pop();
  }
  void Gauge(double x,double y,double pct,Brush c){
   int value=double.IsNaN(pct)?-1:(int)Math.Round(59*pct/100);
   for(int a=0;a<60;a++){
    bool here=a==value;
    double h=here?32:a%5==0?22:14;
    Box(x+6*a,y+24-h/2,here?5:3,h,a<=value?c:grid,1);
   }
  }
  void Cell(int i,double x,double y,double rowH,Sample s) {
   string[] title={Lang.T("Процессор"),Lang.T("Видеокарта"),"FPS",Lang.T("Загрузка CPU"),Lang.T("Загрузка GPU"),Lang.T("Видеопамять")};
   string fpsHint=GameName==""?Lang.T("Ожидание игры"):s.FrameState=="file"?Lang.T("Проверь PresentMon.exe"):s.FrameState=="offline"?Lang.T("Нет связи с PresentMon"):double.IsNaN(s.Fps)?Lang.T("Ожидание кадров"):Lang.T("Частота кадров");
   string[] sub={Lang.T(s.CpuName),s.GpuName,fpsHint, Lang.T("Все логические ядра"),Lang.T("Графический процессор"),Lang.T("Выделенная память")};
   if(s.Shared){title[5]=Lang.T("Общая память GPU");sub[5]=Lang.T("Из оперативной памяти");}
   string[] unit={"°C","°C",Lang.T("ГиБ"),"%","%",Lang.T("ГиБ")};
   double[] limits={100,100,s.RamTotal,100,100,s.VramTotal};
   double v=History.Value(s,i),peak=History.Peaks[i],cap=limits[i];
   bool mem=i==5,work=i==2&&s.WorkPid!=0;
   if(work){
    title[i]=Lang.T("ОЗУ процесса");
    int extra=GameName.IndexOf("  +",StringComparison.Ordinal);
    sub[i]=extra<0?GameName:GameName.Substring(0,extra);
    v=s.WorkRam;peak=s.WorkPeak;
    if(peak>0)cap=Math.Max(1,Math.Ceiling(peak*1.1));
   }else if(i==2){v=s.Fps;cap=160;peak=double.NaN;unit[i]="";
    for(int k=History.Items.Count-1;k>=0;k--){var a=History.Items[k];if((s.At-a.At).TotalSeconds>Range[Period])break;
     if(a.FpsPid==s.FpsPid&&!double.IsNaN(a.Fps)&&(double.IsNaN(peak)||peak<a.Fps))peak=a.Fps;}
    if(peak>cap+3)cap=Math.Ceiling(peak/60)*60;
   }
   double pitch=Math.Min(mem||work?12.4:13.65,Math.Max(9.6,(rowH-169)/7.0));
   string value=double.IsNaN(v)?"--":F(v,mem||(work&&v<99.95)?1:0);
   if(work||mem){
    // Reserve room for the unit and the two right-aligned rows on large-memory PCs.
    int dots=value.Length*6-((value.Contains(",")||value.Contains("."))?4:0);
    pitch=Math.Min(pitch,196.0/dots);
   }else if(i==2&&v>=999.5)pitch=Math.Min(9.7,pitch);
   double valY=y+(Vertical?Math.Min(84,Math.Max(68,68+(rowH-260)*.18)):68);
   var c=ink;
   if((i==0&&v>=90)||(i==1&&v>=s.GpuLimit-4)||(mem&&v/cap>=0.95))c=alert;
   if((i==0&&v>=97)||(i==1&&(v>=s.GpuLimit||s.Thermal==true)))c=hot;
   Txt(title[i],x,y+13,Vertical?35:33,ink,Light);
   if(i==1)Register("diagnostics",x,y-6,366,rowH+6,Lang.T("Диагностика и выбор GPU  ·  F1"));
   if(i<=1)HardwareLabel(sub[i],x+1,y+44,Vertical?19:18.3,365,muted);
   else Txt(sub[i],x+1,y+44,Vertical?19:18.3,muted,Font,0,365);
   double end=Matrix(value,x,valY,pitch,c);
   Txt(unit[i],end+1,valY+12,21,c,Medium);
   double mid=valY+pitch*3.5;
   if(i==0&&double.IsNaN(v)){
    if(!Live.Cpu.Busy){
     Box(x+208,mid-20,152,42,hover=="connect"?ink:grid,10);
     Txt(Lang.T("Подключить"),x+284,mid,19,hover=="connect"?glass:ink,Medium,1);
     Register("connect",x+206,mid-24,158,49,CpuLink.Installed?Lang.T("Повторить подключение датчиков"):Lang.T("Настроить датчики один раз с разрешения Windows"));
    }else Txt(s.CpuState==CpuLink.SettingUp?Lang.T("Настройка"):s.CpuState==CpuLink.Empty?Lang.T("Нет данных"):Lang.T("Подключение"),x+360,mid,18,muted,Font,2);
   }else{
    string r1="",r2="";
    switch(i){
     case 0:r1=F(s.CpuPower)+Lang.T(" Вт");r2=F(s.CpuMHz/1000,2)+Lang.T(" ГГц");break;
     case 1:r1=F(s.GpuPower)+Lang.T(" Вт");r2=F(s.GpuMHz/1000,2)+Lang.T(" ГГц");break;
     case 2:
      if(work){r1=F(s.Ram,s.Ram<999.95?1:0)+Lang.T(" ГиБ");r2=Lang.T("вся система");}
      else {r1=F(s.Low)+" FPS";r2=Lang.T("1% low · 10 с");}
      break;
     case 5:r1=F(v/cap*100)+" %";r2=Lang.T("из ")+F(cap)+Lang.T(" ГиБ");break;
     case 3:r1=F(s.Hot)+" °C";r2=Lang.T("макс. ядро");break;
     case 4:r1=double.IsNaN(s.Fan)&&!double.IsNaN(s.FanRpm)?F(s.FanRpm)+Lang.T(" об/мин"):F(s.Fan)+" %";r2=Lang.T("вентилятор");break;
    }
    Txt(r1,x+360,mid-14,21.5,ink,Font,2);
    Txt(r2,x+360,mid+14,17.4,muted,Font,2);
   }
   if(i==2)Register("status",x,y-6,366,rowH+6,work?Lang.T("ОЗУ и загрузка CPU этого процесса  ·  I"):Lang.T("1% low, P1 и самый длинный кадр за 10 секунд  ·  I"));
   double gy=y+rowH-86;
   int rows=Vertical?Math.Max(7,Math.Min(18,(int)((rowH-215)/6))):8;
   if(mem)Gauge(x+1,gy-(rows-8)*3,v/cap*100,c);else Graph(i,x,gy-(rows-8)*6,c,cap,rows);
   double suffix=Txt(mem?Lang.T("Пик  ")+F(peak,1)+Lang.T(" ГиБ"):Range[Period]/60+Lang.T(" мин"),x+360,gy+65,17.5,muted,Font,2);
   Txt(i==2&&!work?Lang.T("Кадр  ")+F(s.Ms,1)+Lang.T(" мс"):i==0&&double.IsNaN(v)?Lang.T(s.CpuState):mem?Lang.T("Свободно  ")+F(cap-v,1)+Lang.T(" ГиБ"):Lang.T("Пик  ")+F(peak,work?1:0)+" "+unit[i],x+1,gy+65,17.5,muted,Font,0,344-suffix);
  }
  protected override void OnRender(DrawingContext d){
   if(ActualWidth<2||ActualHeight<2||Live==null)return;
   dc=d;targets.Clear(); Colors();
   if(Compact){DrawCompact();dc=null;return;}
   if(Vertical){DrawPortrait();dc=null;return;}
   W=1440;
   scale=Math.Min(ActualWidth/W,ActualHeight/810);
   H=Math.Max(810,Math.Min(970,ActualHeight/scale));left=(ActualWidth-scale*W)/2;top=(ActualHeight-scale*H)/2;
   Box(0,0,ActualWidth,ActualHeight,shell);
   dc.PushTransform(new MatrixTransform(scale,0,0,scale,left,top));
   Chassis(176,0);
   Sample s=DisplaySample();
   LandscapeBody(s);
   Footer();if(MenuOpen)Menu();dc.Pop();dc=null;
  }
  void Chassis(double inset,double radius){
   Box(0,0,W,H,shell,radius,B(Night?"454649":"B3B4B1"),2);
   Box(18,18,W-36,H-inset+16,B(Night?"505154":"F7F7F5"),40);
   Box(19,17,W-38,H-inset+12,B(Night?"101113":"747573"),39);
   Box(21,20,W-42,H-inset+8,B(Night?"060607":"202121"),37);
   Box(25,24,W-50,H-inset,glass,33);
  }
  void LandscapeBody(Sample s){
   Header(0);
   if(Details)DetailPage(s);
   else{
    double rh=(H-162-133-36)/2;
    for(int i=0;i<6;i++)Cell(i,73+(i%3)*467,128+(i/3)*(rh+25),rh,s);
   }
  }
  Target Hit(Point p){return targets.FindLast(t=>t.Box.Contains(new Point((p.X-left)/scale,(p.Y-top)/scale)));}
  public void ClearHover(){
   ToolTip=null;hover="";Cursor=Cursors.Arrow;
  }
  protected override void OnMouseMove(MouseEventArgs e){
   if(down=="palette"&&!MenuOpen&&IsMouseCaptured){TrackTurn(e.GetPosition(this));return;}
   var t=Hit(e.GetPosition(this));string id=t==null?"":t.Id;
   string hint=t==null?null:t.Hint;
   if((ToolTip as string)!=hint)ToolTip=hint;
   if(hover!=id){hover=id;Cursor=id==""||id=="dismiss"||id=="popup"?Cursors.Arrow:Cursors.Hand;InvalidateVisual();}
  }
  protected override void OnMouseLeave(MouseEventArgs e){ClearHover();InvalidateVisual();}
  protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e){
   var t=Hit(e.GetPosition(this));if(t==null||t.Id==""){if(Act!=null)Act(e.ClickCount==2?"full":"drag");return;}
   if(t.Id=="palette"&&!MenuOpen)StartTurn(e.GetPosition(this),t.Box);
   down=t.Id;CaptureMouse();InvalidateVisual();
  }
  protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e){
   var t=Hit(e.GetPosition(this));string id=down;bool commit=draggingDial&&id=="palette";
   draggingDial=false;down="";ReleaseMouseCapture();InvalidateVisual();
   if(commit&&Act!=null){Act("dial");return;}
   if(t!=null&&id!=""&&id!="popup"&&id==t.Id&&Act!=null)
    Act(id.StartsWith("item:",StringComparison.Ordinal)?id.Substring(5):id=="dismiss"?"menu":id);
  }
  partial void DrawDetails(Sample s); void DetailPage(Sample s){DrawDetails(s);}
  PngBitmapEncoder CapturePanel(){
   var bmp=new RenderTargetBitmap((int)ActualWidth,(int)ActualHeight,96,96,PixelFormats.Pbgra32);
   // Acrylic lives in DWM outside the WPF visual. Keep captures local to this app.
   if(Compact){
    var backdrop=new DrawingVisual();
    using(var paper=backdrop.RenderOpen())paper.DrawRectangle(B("252629"),null,new Rect(0,0,ActualWidth,ActualHeight));
    bmp.Render(backdrop);
   }
   bmp.Render(this);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bmp));
   return png;
  }
  public void SaveImage(string path){
   var png=CapturePanel();
   using(var file=File.Create(path))png.Save(file);
  }
  internal static readonly string SnapshotDirectory=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Screenshots");
  internal void SaveSnapshot(string dir,DateTime at){
   string stem=Path.Combine(dir,"Pulse "+at.ToString("yyyy-MM-dd HH-mm-ss.fff",CultureInfo.InvariantCulture));
   var png=CapturePanel();
   for(int suffix=0;;suffix++){
    string path=stem+(suffix==0?"":" ("+suffix+")")+".png";
    FileStream file;
    try{file=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.None);}
    catch(IOException ex){
     int error=ex.HResult&0xffff;
     if(error==80||error==183)continue; // ERROR_FILE_EXISTS, ERROR_ALREADY_EXISTS
     throw;
    }
    using(file)png.Save(file);
    return;
   }
  }
 }
}
