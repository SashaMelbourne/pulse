using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
namespace Pulse {
 internal sealed partial class PanelView {
  RotateTransform pointer;
  TranslateTransform periodLight;
  static double PeriodOffset(int period){return (period-1)*20;}
  public void NextPeriod(){
   Period=(Period+1)%Range.Length;
   if(periodLight==null)return;
   double start=periodLight.X,end=PeriodOffset(Period);
   periodLight.BeginAnimation(TranslateTransform.XProperty,null);
   periodLight.X=end;
   if(Compact||!SystemParameters.ClientAreaAnimation)return;
   var slide=new DoubleAnimation(start,end,TimeSpan.FromMilliseconds(155)){
    EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop
   };
   Timeline.SetDesiredFrameRate(slide,60);
   periodLight.BeginAnimation(TranslateTransform.XProperty,slide);
  }
  Point grab,dialCenter;
  bool draggingDial,angularDrag,verticalDrag;
  double startAngle,lastBearing,trackingAngle;
  public int SelectedStop{get;private set;}
  static double StopAngle(int stop){return (stop-1.5)*50;}
  internal static double Travel(double start,double end,int direction){
   double d=(end-start)%360;
   if(direction>0&&d<0)d+=360;
   if(direction<0&&d>0)d-=360;
   if(direction==0&&Math.Abs(d)>180)d-=360*Math.Sign(d);
   return d;
  }
  static DoubleAnimation TurnMotion(double start,double delta){
   var anim=new DoubleAnimation(start,start+delta,TimeSpan.FromMilliseconds(Math.Min(420,155+Math.Abs(delta)*1.6))){
    EasingFunction=new SineEase{EasingMode=EasingMode.EaseInOut},FillBehavior=FillBehavior.Stop
   };
   Timeline.SetDesiredFrameRate(anim,60);
   return anim;
  }
  public void SetTheme(int next,int direction){
   Palette=next;
   if(pointer==null)return;
   double start=pointer.Angle,end=StopAngle(next);
   double delta=Travel(start,end,direction);
   pointer.BeginAnimation(RotateTransform.AngleProperty,null);
   pointer.Angle=end;
   if(!Compact&&Math.Abs(delta)>.1)
    pointer.BeginAnimation(RotateTransform.AngleProperty,TurnMotion(start,delta),HandoffBehavior.SnapshotAndReplace);
  }
  void StartTurn(Point p,Rect area){
   grab=p;draggingDial=false;
   dialCenter=new Point(left+(area.Left+area.Width/2)*scale,top+(area.Top+area.Height/2)*scale);
   lastBearing=Math.Atan2(p.Y-dialCenter.Y,p.X-dialCenter.X)*180/Math.PI;
   angularDrag=(p-dialCenter).Length>area.Width*scale*.20;
   startAngle=trackingAngle=StopAngle(Palette);
   SelectedStop=Palette;
  }
  void TrackTurn(Point p){
   if(pointer==null)return;
   var d=p-grab;
   if(!draggingDial){
    if(d.Length<4)return;
    draggingDial=true;ToolTip=null;Cursor=Cursors.Hand;
    verticalDrag=Math.Abs(d.Y)>Math.Abs(d.X);
    pointer.BeginAnimation(RotateTransform.AngleProperty,null);
   }
   if(angularDrag){
    if((p-dialCenter).Length<6)return;
    double bearing=Math.Atan2(p.Y-dialCenter.Y,p.X-dialCenter.X)*180/Math.PI;
    trackingAngle+=Travel(lastBearing,bearing,0);lastBearing=bearing;
   }else trackingAngle=startAngle+(verticalDrag?-d.Y:d.X)*50/26;
   trackingAngle=Math.Max(-75,Math.Min(75,trackingAngle));
   pointer.Angle=trackingAngle;
   int nearest=(int)Math.Round((trackingAngle+75)/50,MidpointRounding.AwayFromZero);
   if(nearest!=SelectedStop){SelectedStop=nearest;InvalidateVisual();}
  }
  protected override void OnMouseWheel(MouseWheelEventArgs e){
   var t=Hit(e.GetPosition(this));
   if(!MenuOpen&&down==""&&t!=null&&t.Id=="palette"&&e.Delta!=0&&Act!=null){
    e.Handled=true;Act(e.Delta>0?"palette":"previous");return;
   }
   base.OnMouseWheel(e);
  }
  protected override void OnLostMouseCapture(MouseEventArgs e){
   if(down!=""){
    if(draggingDial)SetTheme(Palette,0);
    down="";draggingDial=false;InvalidateVisual();
   }
   base.OnLostMouseCapture(e);
  }
 }
}
