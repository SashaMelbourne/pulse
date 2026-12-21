using System;
using System.Windows;
using System.Windows.Media;
namespace Pulse {
 internal sealed partial class PanelView {
  public const double MiniWidth=788,MiniHeight=420;
  public static double SidebarWidth(double height){
   // Follow the physical workspace. Scaling alone should never flip a
   // 1080p or 1440p strip into the two-column low-resolution layout.
   return height<925?height*840/1228:
    Math.Max(height*434/2600,Math.Min(360,Math.Max(Math.Min(260,height*434/1640),height*434/1890)));
  }
  void DrawCompact(){
   if(!Acrylic)Box(0,0,ActualWidth,ActualHeight,B("252629"));
   Box(0,0,ActualWidth,ActualHeight,B(Night?"AB050609":Palette==1?"D6AEC19E":Palette==2?"91544337":"5406090D"));
   if(Palette!=1)grid=B("26FFFFFF");
   bool narrow=Vertical&&ActualWidth/ActualHeight<.42;
   double designW=narrow?434:Vertical?840:1360;
   double minH=narrow?1636:Vertical?1100:635;
   scale=Math.Min(ActualWidth/designW,ActualHeight/minH);
   double h=Math.Max(minH,Math.Min(narrow?2700:Vertical?1450:790,ActualHeight/scale));
   // Reuse the instrument panel's own metrics and hit boxes, minus its chassis.
   double inset=narrow?0:40,trim=narrow?0:21;
   left=(ActualWidth-scale*designW)/2-inset*scale;
   top=(ActualHeight-scale*h)/2-trim*scale;
   W=designW+2*inset;H=h+(narrow?0:Vertical?283:171);
   dc.PushTransform(new MatrixTransform(scale,0,0,scale,left,top));
   Sample s=DisplaySample();
   if(narrow){
    Header(2);
    if(Details)SlimDetails(s);
    else{
     double gap=Math.Min(77,Math.Max(24,(H-1500)*.10));
     double row=(H-172-gap*5)/6;
     for(int i=0;i<6;i++)Cell(verticalOrder[i],37,154+(row+gap)*i,row,s);
    }
   }else if(Vertical){
    PortraitBody(s);
   }else{
    LandscapeBody(s);
   }
   if(MenuOpen)Menu();
   dc.Pop();
  }
  void SlimDetails(Sample s){
   string[] title={"1% low","P1",Lang.T("1% по времени"),Lang.T("Макс. кадр"),Lang.T("Кадры в 1%"),Lang.T("ОЗУ"),Lang.T("Ядро CPU"),Lang.T("Снижение частоты GPU"),Lang.T("События ПК"),Lang.T("Сбросы драйвера"),Lang.T("Пик CPU"),Lang.T("Пик GPU"),Lang.T("Нагрев CPU"),Lang.T("Нагрев GPU"),Lang.T("ОЗУ или VRAM")};
   string[] values={F(s.Low,1)+" FPS",F(s.P1,1)+" FPS",F(s.LowByTime,1)+" FPS",F(s.Worst,1)+Lang.T(" мс"),s.Frames==0?"—":s.SlowFrames+" / "+s.Frames,F(s.Ram,1)+Lang.T(" ГиБ"),F(s.Hot)+" °C",s.Thermal.HasValue?History.Trips+Lang.T(" эп."):"—",Live.Events.Available?Live.Events.Whea.ToString():"—",Live.Events.Available?Live.Events.Display.ToString():"—",F(History.Peaks[0])+" °C",F(History.Peaks[1])+" °C",Lang.T("90 °C  /  5 с"),(s.GpuLimit-4)+Lang.T(" °C  /  5 с"),Lang.T("95 %  /  10 с")};
   if(s.WorkPid!=0){
    Array.Copy(WorkLabels(),title,4);Array.Copy(WorkValues(s),values,4);
    title[4]="PID";values[4]=s.WorkPid.ToString();
   }
   double dy=(H-340)/19.5,y=180;
   for(int i=0;i<title.Length;i++){
    if(i==0||i==5||i==12){
     if(i>0){Rule(37,y-dy*.27,360,grid);y+=dy*.48;}
     Txt(i==0?(s.WorkPid!=0?Lang.T("Процесс"):Lang.T("Кадры за 10 с")):i==5?Lang.T("Система"):Lang.T("Пороги"),37,y,30,ink,Light);
     y+=dy*1.1;
    }
    double valueWidth=Txt(values[i],397,y,21,ink,Medium,2);
    Txt(title[i],37,y,21,muted,Font,0,350-valueWidth);
    if(i==7||i==8)Register("",37,y-20,360,40,i==7?Lang.T("Сколько раз GPU снижал частоту из-за нагрева"):Lang.T("Предупреждения и ошибки оборудования в журнале Windows за время наблюдения"));
    y+=dy;
   }
   Rule(37,y,360,grid);
   var state=History.Summary(Live.Events,Stale);
   if(History.LastMessage!=""&&(state.Tone==Tone.Good||state.Title==Lang.T("Наблюдение"))){
    Txt(Lang.T("Последнее предупреждение    ").TrimEnd(),37,y+24,17.5,muted,Font,0,258);
    Txt(History.LastAlarm.ToLocalTime().ToString("HH:mm:ss"),397,y+24,18.5,muted,TimerFont,2);
    Txt(Lang.T(History.LastMessage),37,y+51,18.5,ink,Font,0,360);
   }else Txt(state.Detail,37,y+49,19,ink,Font,0,360);
   Txt(Lang.T("К показателям    Esc"),397,H-61,21,ink,Medium,2);
   Register("status",21,H-108,396,98,Lang.T("К показателям"));
  }
 }
}
