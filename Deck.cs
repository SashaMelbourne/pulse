using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Input;

namespace Pulse {
 internal sealed partial class PanelView {
  public BitmapSource Logo;
  public bool MenuOpen;
  public bool UpdateAvailable;
  public Point? MenuOrigin;
  // The key and the click are in client DIPs. Keep the menu close to either
  // anchor, then map back once into the instrument's drawing coordinates.
  internal static Rect PlaceMenu(Size viewport,Size design,Rect key,Point? click,bool compact){
   double gap=Math.Min(8,Math.Min(viewport.Width,viewport.Height)/12);
   bool onKey=!click.HasValue&&!key.IsEmpty;
   double space=onKey?key.Top:viewport.Height;
   double zoom=Math.Min((compact?14.5:15.5)/22,
    Math.Min((viewport.Width-2*gap)/design.Width,(space-2*gap)/design.Height));
   double w=design.Width*zoom,h=design.Height*zoom;
   double x=(viewport.Width-w)/2,y=(viewport.Height-h)/2;
   if(onKey){
    x=key.Left+(key.Width-w)/2;y=key.Top-h-gap;
   }else if(click.HasValue){
    Point p=click.Value;
    x=p.X+gap+w<=viewport.Width-gap?p.X+gap:p.X-w-gap;
    y=p.Y+gap+h<=viewport.Height-gap?p.Y+gap:p.Y-h-gap;
    if(x<gap)x=p.X<viewport.Width/2?p.X+gap:p.X-w-gap;
    if(y<gap)y=p.Y<viewport.Height/2?p.Y+gap:p.Y-h-gap;
   }
   return new Rect(Math.Max(gap,Math.Min(x,viewport.Width-w-gap)),Math.Max(gap,Math.Min(y,viewport.Height-h-gap)),w,h);
  }
  static Brush Metal(string a,string b,double angle=90){
   var brush=new LinearGradientBrush(((SolidColorBrush)B(a)).Color,((SolidColorBrush)B(b)).Color,angle);
   brush.Freeze();return brush;
  }
  void Round(double x,double y,double r,Brush brush){dc.DrawEllipse(brush,null,new Point(x,y),r,r);}
  // Two individual keycaps and a freestanding rotary control.
  void Keys(double cx,double cy,double factor){
   double ox=cx-720*factor;
   dc.PushTransform(new MatrixTransform(factor,0,0,factor,ox,cy));
   for(int i=0;i<2;i++){
    string id=i==0?"period":"menu";
    double x=i==0?364:824;
    double y=Keycap(x,252,id);
    if(i==0){
     Txt("\ue81c",x+70,y,25,metal,Icons,1);
     Txt(Lang.T("За ")+Range[Period]/60+Lang.T(" мин"),x+150,y-1,24,metal,Font,1);
    }else{
     Txt("\ue712",x+126,y,41,metal,Icons,1);
     if(UpdateAvailable)Round(x+218,y-15,5.5,B("F57830"));
    }
    if(i==0||MenuOpen){
     Box(x+112,y+30,28,4,B("A6A7A0"),2);Box(x+113,y+31,26,2.7,B("FA792B"),1.4);
    }
    Register(id,ox+x*factor,cy-46*factor,252*factor,92*factor,i==0?
     Lang.T("История за 1, 5 или 15 мин. Обновление каждую секунду  ·  T"):Lang.T("Меню и настройки  ·  Esc"));
   }
   Dial();
   Register("palette",cx-54*factor,cy-54*factor,108*factor,108*factor,Lang.T("Тема  ·  Нажми, потяни или прокрути колёсико  ·  C"));
   dc.Pop();
  }
  double Keycap(double x,double w,string id){
   bool warm=Palette==2,pressed=!MenuOpen&&down==id;
   double y=pressed?1.5:-2;
   Box(x-3,-45,w+6,95,B(Night?"2DFFFFFF":"78FFFFFF"),18);
   Box(x-3,-47,w+6,95,B(Night?"66000000":"18807C70"),18);
   Box(x-1.6,-46,w+3.2,93,B(Night?"080809":"424340"),16.8);
   Box(x,-45,w,90,Night?Metal("353637","141518"):Metal("B1B0AD",warm?"8E847A":"A2A29E"),15.4);
   Box(x,y-42.8,w,85.6,Night?Metal("696B6E","27282C"):Metal("FFFFFF",warm?"C7B7A8":"CDCDCA"),15.1);
   Box(x+1.6,y-41.2,w-3.2,82.4,Night?Metal("404144","303133",84):Metal(warm?"EAE0D7":"F0F0EE",warm?"D9CEC2":"DEDEDC",84),13.5);
   if(!MenuOpen&&hover==id)Box(x+1.5,y-41,w-3,82,pressed?B("23000000"):B(Night?"16FFFFFF":"42FFFFFF"),13.5);
   return y;
  }
  static Brush Rim(bool dark){
   var br=new LinearGradientBrush{StartPoint=new Point(0,.5),EndPoint=new Point(1,.5)};
   string[] stops=dark?new[]{"1D1D1F","3E4042","656669","38393B","1B1C1D","3B3D40","151617"}:new[]{"93928E","DBDAD6","F6F6F5","CDCBC8","A8A8A5","C1C1BD","8C8B89"};
   double[] xs={0,.07,.18,.4,.72,.93,1};
   for(int i=0;i<xs.Length;i++)br.GradientStops.Add(new GradientStop(((SolidColorBrush)B(stops[i])).Color,xs[i]));
   br.Freeze();return br;
  }
  static readonly Brush brightRim=Rim(false),blackRim=Rim(true);
  void Dial(){
   bool warm=Palette==2,pressed=!MenuOpen&&down=="palette";
   var rim=Night?blackRim:brightRim;
   double x=720,k=pressed?-.5:-3.5,r=42;
   for(int i=0;i<7;i++)
    dc.DrawEllipse(B(Night?"19000000":"0A130F09"),null,new Point(x+1,8-i*.33),r+9-i*1.35,r+7-i);
   Round(x,4,r+1.6,B("473A3530"));
   Round(x,3,r+1,B(Night?"050607":"696966"));
   Round(x,2,r+.5,rim);
   Box(x-r-.5,k,2*r+1,2.3-k,rim);
   for(int i=-27;i<=27;i++){
    double a=i*Math.PI/56,px=x+Math.Sin(a)*r,py=Math.Cos(a)*r;
    Box(px-.38,k+py,.8,2.6-k,B("300E1011"));
    Box(px+.42,k+py,.61,2.5-k,B(Night?"25FFFFFF":"52FFFFFF"));
   }
   Round(x,k,r+.5,Night?Metal("97999B","151518",65):Metal("FFFFFF","A09F9C",65));
   Round(x,k,r-.55,Night?Metal("727376","242527",75):Metal("FFFFFF",warm?"DACCC0":"CECFCA",75));
   Round(x,k,r-2,Night?Metal("4D4F52","303134",70):Metal(warm?"EFE5D9":"F5F5F3",warm?"D5C9BC":"D9DAD7",70));
   if(!MenuOpen&&hover=="palette")Round(x,k,r-2,pressed?B("0D000000"):B("3AFFFFFF"));
   if(pointer==null)pointer=new RotateTransform(StopAngle(Palette));
   dc.PushTransform(new TranslateTransform(x,k));dc.PushTransform(pointer);
   Box(-2.2,-r+4.4,4.4,16.3,B("5B726961"),2);
   Box(-1.7,-r+5,3.4,15.3,B("F5732A"),1.7);
   dc.Pop();dc.Pop();
   for(int i=0;i<4;i++){
    double a=StopAngle(i)*Math.PI/180;
    double px=x+Math.Sin(a)*53,py=k-Math.Cos(a)*53;
    Dot(px,py+.7,2.1,B(Night?"A0000000":"70FFFFFF"));Dot(px,py,2,i==Palette?metal:B(Night?"717274":"A4A59F"));
   }
  }

  void Nameplate(double x,double cy,bool grille){
   Brush mark=B(Night?"BBBDC0":"535552");
   int[] levels={1,3,7,3,1,5,1};
   for(int i=0;i<levels.Length;i++)
    for(int j=0;j<levels[i];j++)
     Dot(x+2+i*4.6,cy+(j-(levels[i]-1)*.5)*4.6,1.8,mark);
   Txt("pulse",x+44,cy-2,32,mark,Medium);
   if(grille)Vent(x+160,cy,14,4);
  }
  void Vent(double x,double cy,int cols,int rows){
   dc.PushTransform(new TranslateTransform(x,cy-4*rows));
   Box(0,.8,cols*8,rows*8,Pattern(B(Night?"454649":"F9F9F8"),8,2.1));
   Box(0,0,cols*8,rows*8,Pattern(B(Night?"0B0B0C":"4C4D4A"),8,2.05));
   dc.Pop();
  }

  void Footer(){
   double cy=H-73;
   Keys(720,cy,1);
   Nameplate(47,cy,true);
   WindowButtons(1143,cy,72);
  }
  void WindowButtons(double start,double cy,double step){
   string[] items={"layout","full","min","close"};
   string[] guide={Vertical?Lang.T("Горизонтальный вид  ·  V"):Lang.T("Вертикальный вид  ·  V"),Lang.T("Во весь экран  ·  F11"),Lang.T("Свернуть"),Lang.T("Закрыть  ·  Alt+F4")};
   var pen=new Pen(B(Night?"D2D3D5":"464744"),2.35){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
   pen.Freeze();
   for(int i=0;i<4;i++){
    double px=start+step*i;
    if(hover==items[i])Round(px,cy,Vertical?26:30,i==3?B(Night?"AA3829":"FF8353"):B(Night?"424448":"F6F6F3"));
    dc.PushTransform(new TranslateTransform(px,cy));
    if(i==0){
     if(Vertical)dc.PushTransform(new RotateTransform(90));
     dc.DrawRoundedRectangle(null,pen,new Rect(-10,-2,16,11),1.6,1.6);
     dc.DrawGeometry(null,pen,RotatePath);
     if(Vertical)dc.Pop();
    }else if(i==1)dc.DrawGeometry(null,pen,Fullscreen?RestorePath:ExpandPath);
    else if(i==2)dc.DrawLine(pen,new Point(-10,0),new Point(10,0));
    else dc.DrawGeometry(null,pen,ClosePath);
    dc.Pop();
    Register(items[i],px-step/2,cy-(Vertical?32:42),step,Vertical?64:84,guide[i]);
   }
  }
  static Geometry Stroke(string data){var g=Geometry.Parse(data);g.Freeze();return g;}
  static readonly Geometry RotatePath=Stroke("M -5,-8 L 4,-8 Q 11,-8 11,-1 M -1,-12 L -5,-8 L -1,-4");
  static readonly Geometry ExpandPath=Stroke("M -9,9 L 9,-9 M -9,0 L -9,9 L 0,9 M 0,-9 L 9,-9 L 9,0");
  static readonly Geometry RestorePath=Stroke("M -10,10 L -3,3 M -10,3 L -3,3 L -3,10 M 10,-10 L 3,-3 M 10,-3 L 3,-3 L 3,-10");
  static readonly Geometry ClosePath=Stroke("M -8.5,-8.5 L 8.5,8.5 M -8.5,8.5 L 8.5,-8.5");
  // All layouts share command order, labels, icons, keyboard hints and hit bounds.
  void Menu(){
   string[] ids={"compact","layout","palette","night","status","logs","monitor","pin","save","period","full","min","close"};
   string[] names={Compact?Lang.T("Обычный вид"):Lang.T("Компактный вид"),Vertical?Lang.T("Горизонтальный вид"):Lang.T("Вертикальный вид"),
    Lang.T("Сменить тему"),Night?Lang.T("Светлая тема"):Lang.T("Тёмная тема"),Details?Lang.T("К показателям"):Lang.T("Показатели и события"),Lang.T("Папка с логами"),
    Lang.T("На другой монитор"),Pinned?Lang.T("Снять закрепление"):Lang.T("Поверх окон"),Lang.T("Сохранить снимок"),Lang.T("Графики за ")+Range[Period]/60+Lang.T(" мин"),
    Fullscreen?Lang.T("Выйти из полного экрана"):Lang.T("На весь экран"),Lang.T("Свернуть"),Lang.T("Закрыть")};
   string[] glyph={Compact?"\ue740":"\ue73f","\ue8b4","\ue7a1",Night?"\ue706":"\ue708","\ue946","\ue8b7","\uebc6",Pinned?"\ue77a":"\ue718","\ue722","\ue81c",Fullscreen?"\ue73f":"\ue740","\ue921","\ue8bb"};
   string[] shortcut={"B","V","C","D","I","L","M","P","F8","T","F11","","Alt+F4"};
   bool split=Compact&&!Vertical;
   int[] order=split?new[]{0,1,9,2,3,4,5,6,7,8,13,10,11,12}:
    Compact?new[]{0,1,9,2,3,4,5,6,7,8,14,13,10,11,12}:new[]{0,1,2,3,4,5,6,7,8,14,13};
   double col=Vertical?480:450,step=54,rows=split?7:order.Length;
   double w=col*(split?2:1),h=rows*step+78;
   var keyTarget=targets.FindLast(t=>t.Id=="menu");
   Rect anchor=Rect.Empty;
   if(keyTarget!=null){
    Rect b=keyTarget.Box;
    anchor=new Rect(left+b.X*scale,top+b.Y*scale,b.Width*scale,b.Height*scale);
   }
   Rect box=PlaceMenu(RenderSize,new Size(w,h),anchor,MenuOrigin,Compact);
   double factor=box.Width/w/scale,x=(box.X-left)/scale,y=(box.Y-top)/scale;
   double sw=ActualWidth/scale,sh=ActualHeight/scale,ox=-left/scale,oy=-top/scale;
   targets.Clear();
   // The scrim, popup surface and toolbar are different hit targets.
   Register("dismiss",ox,oy,sw,sh,null);
   Register("popup",x,y,w*factor,h*factor,null);
   Box(ox,oy,sw,sh,Compact?B("99000000"):B("61000000"));
   dc.PushTransform(new MatrixTransform(factor,0,0,factor,x,y));
   bool dim=Night||(Compact&&Palette==0);
   Brush bg=dim?B("28292B"):shell,fg=dim?B("ECEDEF"):metal;
   Brush sub=dim?B("B8BABF"):B("61625D"),over=dim?B("414245"):key;
   Box(-4,0,w+8,h+9,B("22000000"),26);Box(0,4,w,h,B("40000000"),23);
   Box(0,0,w,h,bg,23,B(dim?"565759":"FFFFFF"),1.1);
   if(split){
    Box(col-0.7,22,1.4,h-97,B(dim?"565759":"B6B6B3"));

   }
   for(int row=0;row<order.Length;row++){
    int i=order[row];
    bool second=split&&row>=7;
    double sx=second?col:0,ty=38+step*(second?row-7:row);
    if(i==14)continue;
    if(i==13){
     Txt("\ue774",sx+39,ty,21,fg,Icons,1);
     string[] labels={"RU","EN","简中"};
     double slot=(col-100)/3;
     for(int n=0;n<3;n++){
      double px=sx+69+n*slot;
      string id="item:lang"+n;
      if(hover==id||Lang.Index==n)Box(px,ty-21,slot-5,42,over,11);
      Txt(labels[n],px+slot/2-2.5,ty-1,20,Lang.Index==n?fg:sub,Medium,1);
      if(Lang.Index==n)Box(px+slot/2-12,ty+16,19,2.5,B("F57830"),1);
      Register(id,x+px*factor,y+(ty-24)*factor,(slot-5)*factor,48*factor,null);
     }
     continue;
    }
    if(hover=="item:"+ids[i])Box(sx+9,ty-26,col-18,52,over,12);
    Txt(glyph[i],sx+39,ty,21,fg,Icons,1);
    Txt(names[i],sx+72,ty-1,22,fg,Font,0,col-150);
    Txt(shortcut[i],sx+col-32,ty-1,20,sub,Font,2);
    Register("item:"+ids[i],x+(sx+9)*factor,y+(ty-27)*factor,(col-18)*factor,54*factor,null);
   }
   // The wide compact menu has room for this shortcut in its footer.
   double ux=split?col-160:9,uy=split?h-29:38+step*Array.IndexOf(order,14),uw=split?320:col-18;
   if(hover=="item:updates")Box(ux,uy-(split?22:26),uw,split?44:52,over,12);
   Txt("\ue895",ux+30,uy,split?18:21,fg,Icons,1);
   if(UpdateAvailable)Round(ux+42,uy-10,4.6,B("F57830"));
   Txt(Lang.T(UpdateAvailable?"Доступно обновление":"Обновления"),ux+63,uy-1,split?18:22,fg,Font,0,uw-108);
   Txt("U",ux+uw-23,uy-1,split?17:20,sub,Font,2);
   Register("item:updates",x+ux*factor,y+(uy-(split?23:27))*factor,uw*factor,(split?46:54)*factor,null);
   Rule(24,h-57,w-48,B(dim?"565759":"B6B6B3"));
   var link=hover=="item:github"?fg:sub;
   var check=hover=="item:diagnostics"?fg:sub;
   Txt("\ue9d9",32,h-29,17,check,Icons,1);
   Txt(Lang.T("Проверка")+"  F1",50,h-29,17,check,Font);
   Register("item:diagnostics",x+8*factor,y+(h-53)*factor,158*factor,47*factor,Lang.T("Диагностика и выбор GPU  ·  F1"));
   Txt("Sasha Kovalev   ·   GitHub",w-54,h-29,18,link,Medium,2);
   Txt("\ue8a7",w-34,h-29,16,link,Icons,1);
   Register("item:github",x+(w-273)*factor,y+(h-53)*factor,262*factor,47*factor,null);
   dc.Pop();
  }
  void Stat(double x,double y,string label,string value){
   Txt(label,x,y,20,muted);Txt(value,x+555,y,21.5,ink,Medium,2,300);
  }
  partial void DrawDetails(Sample s){
   double start=255,step=(H-564)/5;
   if(s.WorkPid!=0){
    Txt(Lang.T("Процесс"),74,138,21,ink,Medium);
    Txt("PID "+s.WorkPid,184,138,18,muted,Font,0,152);
    string[] labels=WorkLabels(),values=WorkValues(s);
    for(int j=0;j<4;j++){
     double x=361+255*j;
     double used=Txt(values[j],x+241,138,20.5,ink,Medium,2);
     Txt(labels[j],x,138,19,muted,Font,0,231-used);
    }
   }else{
    Txt(Lang.T("Кадры за 10 с"),74,138,21,ink,Medium);
    Txt(s.Frames>0?s.SlowFrames+Lang.T(" из ")+s.Frames:"—",230,138,18,muted,Font,0,120);
    Txt("1% low",362,138,19,muted);Txt(F(s.Low,1)+" FPS",439,138,20.5,ink,Medium,0,118);
    Txt("P1",576,138,19,muted);Txt(F(s.P1,1)+" FPS",613,138,20.5,ink,Medium,0,118);
    Txt(Lang.T("1% по времени кадра"),749,138,19,muted);Txt(F(s.LowByTime,1)+" FPS",952,138,20.5,ink,Medium,0,118);
    Txt(Lang.T("Макс. кадр"),1091,138,19,muted);Txt(F(s.Worst,1)+Lang.T(" мс"),1367,138,20.5,ink,Medium,2,159);
   }
   Rule(74,171,1292,grid);
   Txt(Lang.T("Состояние системы"),74,207,32,ink,Light);
   Txt(Lang.T("Пороги предупреждений"),754,207,32,ink,Light);
   Stat(74,start,Lang.T("Оперативная память"),F(s.Ram,1)+Lang.T(" из ")+F(s.RamTotal,1)+Lang.T(" ГиБ"));
   Stat(74,start+step,Lang.T("Самое горячее ядро"),F(s.Hot)+" °C");
   Stat(74,start+step*2,Lang.T("Снижений частоты GPU из-за нагрева"),s.Thermal.HasValue?History.Trips.ToString():"—");
   Stat(74,start+step*3,Lang.T("Ошибки и предупреждения оборудования"),Live.Events.Available?Live.Events.Whea.ToString():"—");
   Stat(74,start+step*4,Lang.T("Сбросы видеодрайвера"),Live.Events.Available?Live.Events.Display.ToString():"—");
   Txt(Lang.T("Наблюдение"),74,start+step*5,20,muted);DrawTimer(History.Started,629,start+step*5,ink);
   Stat(754,start,Lang.T("Нагрев CPU"),Lang.T("90 °C  /  5 с"));
   Stat(754,start+step,Lang.T("Сильный нагрев CPU"),Lang.T("97 °C  /  3 с"));
   Stat(754,start+step*2,Lang.T("Предел CPU"),Lang.T("100 °C  /  сразу"));
   Stat(754,start+step*3,Lang.T("Нагрев GPU"),(s.GpuLimit-4)+Lang.T(" °C  /  5 с"));
   Stat(754,start+step*4,Lang.T("Верхний порог GPU"),s.GpuLimit+Lang.T(" °C  /  3 с"));
   Stat(754,start+step*5,Lang.T("ОЗУ или видеопамять"),Lang.T("95 %  /  10 с"));
   Rule(74,H-263,1292,grid);
   string detail=History.LastMessage!=""?History.LastAlarm.ToLocalTime().ToString("HH:mm:ss")+"   "+Lang.T(History.LastMessage):Lang.T("Предупреждений датчиков пока нет");
   Txt(detail,74,H-230,19.5,ink,Font,0,1000);
   Txt(Live.Events.Last!=""?Live.Events.Last:Lang.T("Оценка относится только ко времени наблюдения."),74,H-194,18.5,muted);
   Box(1171,H-247,193,65,hover=="status"?ink:grid,16);
   Txt(Lang.T("К показателям"),1267,H-215,20,hover=="status"?glass:ink,Medium,1);
   Register("status",1171,H-247,193,65,Lang.T("Вернуться на табло  ·  Esc"));
  }
 }
}
