using System;
using System.Windows;
using System.Windows.Media;
namespace Pulse {
 internal sealed partial class PanelView {
  const double PortraitWidth=920;
  const double PortraitBaseHeight=1500;
  static readonly int[] verticalOrder={0,1,3,4,2,5};
  public const double PortraitRatio=PortraitWidth/PortraitBaseHeight;
  void DrawPortrait(){
   W=PortraitWidth;
   scale=Math.Min(ActualWidth/W,ActualHeight/1280);
   H=Math.Max(1280,Math.Min(1710,ActualHeight/scale));
   left=(ActualWidth-scale*W)/2;top=(ActualHeight-scale*H)/2;
   Box(0,0,ActualWidth,ActualHeight,Fullscreen?B("101112"):shell);
   dc.PushTransform(new MatrixTransform(scale,0,0,scale,left,top));
   Chassis(290,Fullscreen?34:0);
   Sample s=DisplaySample();
   PortraitBody(s);
   PortraitFooter();
   if(MenuOpen)Menu();
   dc.Pop();
  }
  void PortraitBody(Sample s){
   Header(1);
   if(Details)PortraitDetails(s);
   else {
    double gap=Math.Min(64,Math.Max(25,(H-1190)*.16));
    double rh=(H-300-176-gap*2)/3.0;
    for(int i=0;i<6;i++)Cell(verticalOrder[i],64+432*(i%2),176+(rh+gap)*(i/2),rh,s);
   }
  }
  void PortraitFooter(){
   double cy=H-220;
   Box(41,cy-23,194,48,B(Night?"505154":"F7F7F5"),13);
   Box(41,cy-24,194,48,B(Night?"070809":"161715"),13);
   Txt("\ue916",68,cy,20,B("F4F4F1"),Icons,1);
   DrawTimer(GameName!=""?GameSince:History.Started,154+TimerWidth/2,cy,B("F7F7F5"));
   Register("logs",41,cy-25,194,50,Lang.T("Время наблюдения  ·  Открыть логи"));
   Vent(255,cy,78,5);
   Keys(W/2,H-125,(W-84)/712);
   Nameplate(43,H-34,false);
   WindowButtons(W-293,H-34,77);
  }
  void PortraitDetails(Sample s){
   double step=(H-622)/15.46;
   double y=181;
   string[] heads={Lang.T("Кадры за 10 с"),Lang.T("Состояние системы"),Lang.T("Пороги предупреждений")};
   string[][] names={
    new[]{"1% low","P1",Lang.T("1% по времени кадра"),Lang.T("Макс. кадр")},
    new[]{Lang.T("Оперативная память"),Lang.T("Самое горячее ядро"),Lang.T("Снижений частоты GPU из-за нагрева"),Lang.T("Ошибки и предупреждения оборудования"),Lang.T("Сбросы видеодрайвера")},
    new[]{Lang.T("Нагрев CPU"),Lang.T("Сильный нагрев CPU"),Lang.T("Предел CPU"),Lang.T("Нагрев GPU"),Lang.T("Верхний порог GPU"),Lang.T("ОЗУ или видеопамять")}};
   string[][] values={
    new[]{F(s.Low,1)+" FPS",F(s.P1,1)+" FPS",F(s.LowByTime,1)+" FPS",F(s.Worst,1)+Lang.T(" мс")},
    new[]{F(s.Ram,1)+Lang.T(" из ")+F(s.RamTotal,1)+Lang.T(" ГиБ"),F(s.Hot)+" °C",s.Thermal.HasValue?History.Trips.ToString():"—",Live.Events.Available?Live.Events.Whea.ToString():"—",Live.Events.Available?Live.Events.Display.ToString():"—"},
    new[]{Lang.T("90 °C  /  5 с"),Lang.T("97 °C  /  3 с"),Lang.T("100 °C  /  сразу"),(s.GpuLimit-4)+Lang.T(" °C  /  5 с"),s.GpuLimit+Lang.T(" °C  /  3 с"),Lang.T("95 %  /  10 с")}};
   if(s.WorkPid!=0){
    heads[0]=Lang.T("Процесс");names[0]=WorkLabels();values[0]=WorkValues(s);
   }
   for(int g=0;g<3;g++){
    if(g!=0){Rule(64,y-0.13*step,792,grid);y+=.45*step;}
    Txt(heads[g],64,y,31,ink,Light);
    if(g==0)Txt(s.WorkPid!=0?"PID "+s.WorkPid:s.Frames>0?s.SlowFrames+Lang.T(" из ")+s.Frames:"—",856,y+2,21,muted,Font,2);
    if(g==1)DrawTimer(History.Started,856,y+2,muted);
    y+=step*.84;
    for(int j=0;j<names[g].Length;j++){
     Txt(names[g][j],65,y,21.5,muted);
     Txt(values[g][j],856,y,23,ink,Medium,2,350);y+=step*.86;
    }
   }
   double foot=H-346;
   Rule(64,foot-53,792,grid);
   Txt(History.LastMessage!=""?History.LastAlarm.ToLocalTime().ToString("HH:mm:ss")+"   "+Lang.T(History.LastMessage):Lang.T("Предупреждений датчиков пока нет"),64,foot-15,18,ink,Font,0,560);
   Txt(Live.Events.Last!=""?Live.Events.Last:Lang.T("Учитывается только время наблюдения."),64,foot+18,18,muted,Font,0,560);
   Box(653,foot-32,203,66,hover=="status"?ink:grid,16);
   Txt(Lang.T("К показателям"),755,foot,20,hover=="status"?glass:ink,Medium,1);
   Register("status",653,foot-32,203,66,Lang.T("Вернуться на табло  ·  Esc"));
  }
 }
}
