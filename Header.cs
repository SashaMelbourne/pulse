using System;
using System.Windows;
using System.Windows.Media;

namespace Pulse {
 internal sealed partial class PanelView {
  // Timers have their own fixed slot. Neither shaping nor the current digits
  // participate in positioning the separator, recording indicator or title.
  const double TimerWidth=110;
  static readonly Typeface TimerFont=new Typeface("Consolas");
  static string Span(DateTime a){
   TimeSpan t=DateTime.UtcNow-a;
   if(t.TotalSeconds<0)t=TimeSpan.Zero;
   return ((int)t.TotalHours).ToString("00",System.Globalization.CultureInfo.InvariantCulture)+
    t.ToString(@"\:mm\:ss",System.Globalization.CultureInfo.InvariantCulture);
  }
  bool Recording {get{return GameSince!=DateTime.MinValue&&GameName!=""&&LogError=="";}}
  void DrawTimer(double right,double y,Brush brush){
   string value=Span(GameSince);
   var text=new FormattedText(value,System.Globalization.CultureInfo.InvariantCulture,
    FlowDirection.LeftToRight,TimerFont,24,brush,1.0);
   // Very long sessions may have more than two hour digits.
   double factor=Math.Min(1,TimerWidth/(value.Length*13.25));
   dc.PushTransform(new MatrixTransform(factor,0,0,1,right-value.Length*13.25*factor,y-text.Height*.5));
   dc.DrawText(text,new Point(0,0));dc.Pop();
  }


  const double StripSize=22.5;
  static readonly Typeface StripFont=Medium;
  double Label(string s,double x,double y,Brush color,int align=0,double width=0){
   return Txt(s,x,y,StripSize,color,StripFont,align,width);
  }
  string HeaderMessage(){
   int sep=Message.IndexOf(Lang.T(". Обновление"),StringComparison.Ordinal);
   return sep<0?Message:Message.Substring(0,sep);
  }
  void Header(int mode){
   bool portrait=mode==1,slim=mode==2;
   var st=History.Summary(Live.Events,Stale);
   bool notice=MessageUntil>DateTime.UtcNow&&st.Tone==Tone.Good;
   bool detail=notice||st.Tone!=Tone.Good;
   bool recording=Recording,hasLog=recording||LogError!="";
   double x=slim?37:portrait?64:72,right=W-x,y=slim?(hasLog?39:61):portrait?(detail?62:81):63;
   double line=slim?121:portrait?144:103;
   Brush led=st.Tone==Tone.Good?good:st.Tone==Tone.Bad?hot:st.Tone==Tone.Warn?alert:muted;
   double first=x+27;
   Dot(x+6,y+1,6.1,led);
   string title=Lang.T(st.Title);
   if(slim&&title==Lang.T("Аппаратная ошибка"))title=Lang.T("Ошибка ПК");
   if(slim&&title==Lang.T("Сброс видеодрайвера"))title=Lang.T("Сброс драйвера");
   double end=first+Label(title,first,y,ink,0,slim?220:portrait?338:266);
   double catStart=slim?Math.Max(216,end+25):portrait?462:852;
   if(detail&&!slim){
    double cx=portrait?first:end+30;
    double textEnd=cx+Label(notice?HeaderMessage():Lang.T(st.Detail),cx,portrait?106:y,notice?muted:led,0,(portrait?right:800)-cx);
    if(portrait)catStart=Math.Max(catStart,textEnd+26);
   }
   PlaceCat(!hasLog&&GameName==""&&!MenuOpen,catStart,right,line-5,slim?3.5:3.35);
   if(recording&&(!portrait||Compact)){
    DrawTimer(right,y,ink);
    if(!slim){right-=TimerWidth+26;Box(right,y-10,1.3,22,grid);right-=26;}
   }
   double gy=slim?84:y,boundary=slim?x:portrait?end+28:824;
   Register("status",x-10,y-24,slim&&!catVisible?250:detail&&!slim?boundary-x:end-x+21,48,st.Detail+"  ·  I");
   if(portrait&&detail)Register("status",x,88,(catVisible?catStart:right)-x,43,st.Detail+"  ·  I");
   if(LogError!="")Label(LogError,slim?x:right,gy,hot,slim?0:2,right-boundary);
   else if(recording){
    double rec=Label("REC",right,gy,ink,2);
    Dot(right-rec-15,gy+1,6.1,accent);
    double nameEnd=right-rec-44;
    string displayName=slim||portrait?Marks.ShortTitle(GameName):GameName;
    double width=Label(displayName,slim?x+36:nameEnd,gy,ink,slim?0:2,nameEnd-boundary-36);
    double middle=slim?x+12:nameEnd-width-23;
    if(!Marks.Draw(Marks.Find(Live.Games.FirstFile,GameName),dc,ink,middle,gy+1,23)){
     if(Logo!=null)dc.DrawImage(Logo,new Rect(middle-12,gy-11,24,24));
     else if(History.Now.WorkPid!=0){
      Box(middle-10,gy-7,20,16,null,3,ink,1.9);
      Box(middle-10,gy-3,20,1.8,ink);
     }else Txt("\ue7fc",middle,gy+1,23,ink,Icons,1);
    }
   }
   if(hasLog)Register("logs",boundary-6,gy-21,W-x-boundary+15,46,(GameName!=""?GameName+"\n":"")+
    (LogNotice!=""?LogNotice+"\n":"")+Lang.T("Открыть папку с записями  ·  L"));
   if(slim&&notice)Txt(HeaderMessage(),W/2,line,19,muted,Medium,1,W-2*x);
   else Rule(x,line,W-2*x,grid);
  }
 }
}
