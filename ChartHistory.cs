using System;
using System.Windows;
using System.Windows.Media;

namespace Pulse {
 // Each column keeps the actual sample that drew it. Looking at a dip in
 // FPS must not pair it with the peak CPU load from a different second.
 internal sealed class ChartHistory {
  internal const int Columns=60,Step=6,Charts=5;
  readonly Sample[] points=new Sample[Columns*Charts];
  readonly double[] tops=new double[Columns];
  Sample latest;
  DateTime gpuStart,recordingStart;
  int period;
  internal double FpsCap {get;private set;}
  internal Sample At(int chart,int column){return points[chart*Columns+column];}
  internal double FpsTop(int column){return tops[column];}
  internal double Value(Sample s,int chart){
   if(s==null)return double.NaN;
   if(chart==1||chart==4||chart==5){
    if(s.At<gpuStart||s.AdapterId!=latest.AdapterId)return double.NaN;
   }
   if(chart!=2)return History.Value(s,chart);
   if(s.At<recordingStart)return double.NaN;
   if(latest.WorkPid!=0)return s.WorkPid==latest.WorkPid?s.WorkRam:double.NaN;
   return s.WorkPid==0&&s.FpsPid!=0&&s.FpsPid==latest.FpsPid?s.Fps:double.NaN;
  }
  internal void Update(History history,int seconds,DateTime since){
   Sample now=history.Items.Count==0?null:history.Now;
   if(now==latest&&period==seconds&&recordingStart==since)return;
   latest=now;period=seconds;recordingStart=since;
   Array.Clear(points,0,points.Length);
   Array.Clear(tops,0,tops.Length);
   FpsCap=160;
   if(now==null)return;
   bool fps=now.WorkPid==0;
   double max=0;
   gpuStart=DateTime.MinValue;
   for(int i=history.Items.Count-1;i>=0;i--){
    var s=history.Items[i];
    // Tolerate small sampling jitter without rounding away an entire
    // second at the left edge of a 15-second column.
    double age=(now.At-s.At).TotalSeconds;
    int column=Columns-1-(int)Math.Floor((age+.1)*Columns/seconds);
    if(column<0)break;
    if(gpuStart==DateTime.MinValue&&s.AdapterId!=now.AdapterId)gpuStart=history.Items[i+1].At;
    for(int chart=0;chart<Charts;chart++){
     double v=Value(s,chart);
     if(double.IsNaN(v))continue;
     int idx=chart*Columns+column;
     bool low=chart==2&&fps;
     if(low){
      tops[column]=Math.Max(tops[column],v);max=Math.Max(max,v);
     }
     var prev=points[idx];
     // Keep the first occurrence of a tied FPS low, as in the log.
     if(prev==null||(low?v<=prev.Fps:v>Value(prev,chart)))points[idx]=s;
    }
   }
   if(max>FpsCap+3)FpsCap=Math.Ceiling(max/60)*60;
  }
 }

 internal sealed partial class PanelView {
  readonly ChartHistory timeline=new ChartHistory();
  readonly Rect[] charts=new Rect[ChartHistory.Charts];
  int focusChart=-1,focusColumn=-1;
  Sample inspected;
  bool chartVertical,chartCompact;
  Size chartSize;
  void BeginCharts(){
   if(Details||MenuOpen||chartSize!=RenderSize||chartVertical!=Vertical||chartCompact!=Compact)ClearInspection();
   chartSize=RenderSize;chartVertical=Vertical;chartCompact=Compact;
   if(Details){Array.Clear(charts,0,charts.Length);return;}
   timeline.Update(History,Range[Period],GameSince);
   inspected=focusChart<0?null:timeline.At(focusChart,focusColumn);
  }
  void ClearInspection(){
   if(focusChart>=0)Cursor=System.Windows.Input.Cursors.Arrow;
   focusChart=focusColumn=-1;inspected=null;
  }
  bool Inspect(Point p){
   int id=-1,col=-1;
   if(!MenuOpen&&!Details&&scale>0){
    var pos=new Point((p.X-left)/scale,(p.Y-top)/scale);
    for(int i=0;i<charts.Length;i++){
     if(!charts[i].Contains(pos))continue;
     int column=Math.Min(ChartHistory.Columns-1,(int)((pos.X-charts[i].X)/ChartHistory.Step));
     if(timeline.At(i,column)!=null){id=i;col=column;}
     break;
    }
   }
   if(id==focusChart&&col==focusColumn)return false;
   focusChart=id;focusColumn=col;return true;
  }
  static int DotCount(double v,double cap,int rows){
   return double.IsNaN(v)||!(cap>0)?0:(int)Math.Min(rows,Math.Max(1,Math.Round(rows*v/cap)));
  }
  static void Column(StreamGeometryContext c,int col,int rows,int height){
   if(height==0)return;
   int l=col*ChartHistory.Step,r=l+ChartHistory.Step,bottom=rows*ChartHistory.Step,hi=bottom-height*ChartHistory.Step;
   c.BeginFigure(new Point(l,hi),true,true);c.LineTo(new Point(r,hi),true,false);
   c.LineTo(new Point(r,bottom),true,false);c.LineTo(new Point(l,bottom),true,false);
  }
  void Graph(int idx,double x,double y,Brush b,double cap,int rows){
   const int step=ChartHistory.Step,cols=ChartHistory.Columns;
   charts[idx]=new Rect(x,y,cols*step,rows*step);
   dc.PushTransform(new TranslateTransform(x,y));
   Box(0,0,cols*step,rows*step,Pattern(grid,step,1.65));
   // In a compressed FPS trace keep the spread visible behind the lows.
   var spread=idx==2&&Period>0&&History.Now.WorkPid==0?new StreamGeometry():null;
   var path=new StreamGeometry();
   using(var c=path.Open())
   using(var hi=spread==null?null:spread.Open()){
    for(int col=0;col<cols;col++){
     var s=timeline.At(idx,col);
     if(s==null)continue;
     int n=DotCount(timeline.Value(s,idx),cap,rows);
     Column(c,col,rows,n);
     if(hi!=null){
      int max=DotCount(timeline.FpsTop(col),cap,rows);
      if(max>n)Column(hi,col,rows,max);
     }
    }
   }
   if(spread!=null){
    spread.Freeze();dc.PushOpacity(.42);dc.DrawGeometry(Pattern(b,step,1.96),null,spread);dc.Pop();
   }
   path.Freeze();dc.DrawGeometry(Pattern(b,step,1.96),null,path);
   if(inspected!=null){
    double cx=step*(focusColumn+.5);
    int h=DotCount(timeline.Value(inspected,idx),cap,rows);
    if(h>0){
     Brush mark=Palette==1?ink:accent;
     // Keep the high end of a compressed FPS interval visible. Only
     // the chart under the pointer gets a filled cursor and index mark.
     if(idx==focusChart){
      for(int j=0;j<h-1;j++){
       double cy=step*(rows-j-.5);
       Dot(cx,cy,2.6,glass);Dot(cx,cy,2.1,mark);
      }
      Box(cx-5.5,rows*step+1.6,11,2.8,mark,1.4);
     }else if(Palette==1)Box(cx-3.5,rows*step+1.75,7,2.5,mark,1.25);
     double top=step*(rows-h+.5);
     Dot(cx,top,4.7,glass);Dot(cx,top,3.55,mark);Dot(cx,top,1.45,glass);
    }
   }
   dc.Pop();
  }
  void ChartCaption(int i,double x,double y){
   double value=timeline.Value(inspected,i);
   bool ram=i==2&&inspected.WorkPid!=0;
   string unit=i<2?" °C":i==2?(ram?Lang.T(" ГиБ"):" FPS"):" %";
   string text=double.IsNaN(value)?"—":F(value,ram?1:0)+unit;
   if(i==2&&focusChart==2&&Period>0&&!ram)text=Lang.T("Мин.  ")+text;
   Txt(text,x+1,y,CaptionSize,double.IsNaN(value)?muted:ink,Medium);
   if(i==focusChart){
    string time=inspected.At.ToLocalTime().ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
    double width=Txt(time,x+360,y,CaptionSize+1,ink,TimerFont,2);
    Txt("\ue823",x+343-width,y,17,Palette==1?ink:accent,Icons,1);
   }
  }
 }
}
