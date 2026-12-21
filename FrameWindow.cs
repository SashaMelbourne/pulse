using System;
using System.Collections.Generic;
using System.Globalization;
namespace Pulse {
 internal sealed class FrameResult {
  public double Fps,Ms,Worst;
  public double Low=double.NaN,Legacy=double.NaN,P1=double.NaN;
  public int Frames,Slow;
  static string F(double d){return double.IsNaN(d)?"":d.ToString("0.##",CultureInfo.InvariantCulture);}
  public string Encode(){return String.Join("|",F(Fps),F(Low),F(Ms),"live",F(P1),F(Legacy),F(Worst),Frames.ToString(CultureInfo.InvariantCulture),Slow.ToString(CultureInfo.InvariantCulture));}
 }
 // No sampling by wall-clock arrival: PresentMon may deliver many events at once.
 internal sealed class FrameWindow {
  struct Frame {
   public double At,Ms; public string Swap;
   public Frame(double t,string swap,double ms){At=t;Ms=ms;Swap=swap;}
  }
  readonly List<Frame> active=new List<Frame>(4096);
  readonly List<double> samples=new List<double>(4096);
  readonly Dictionary<string,int> chains=new Dictionary<string,int>();
  public double Latest {get;private set;}
  public void Clear(){active.Clear();samples.Clear();chains.Clear();Latest=0;}
  public bool Push(double timestamp,string swap,double ms){
   if(!(ms>0)||double.IsInfinity(ms)||!(timestamp>=0)||double.IsInfinity(timestamp)||String.IsNullOrEmpty(swap))return false;
   if(timestamp<=Latest-10)return false;
   if(active.Count>=50000)active.RemoveRange(0,1000);
   active.Add(new Frame(timestamp,swap,ms));
   if(timestamp>Latest)Latest=timestamp;
   return true;
  }
  public FrameResult Read(double end){
   double start=end-10,one=end-1,total=0;
   int count=0,keep=0,most=0;
   string main=null;
   samples.Clear();chains.Clear();
   for(int i=0;i<active.Count;i++){
    Frame f=active[i];
    if(f.At<=start)continue;
    if(keep!=i)active[keep]=f;
    keep++;
    if(f.At<=one||f.At>end)continue;
    int seen;chains.TryGetValue(f.Swap,out seen);chains[f.Swap]=++seen;
    if(seen>most){main=f.Swap;most=seen;}
   }
   if(keep<active.Count)active.RemoveRange(keep,active.Count-keep);
   if(main==null)return null;
   for(int i=0;i<active.Count;i++){
    Frame f=active[i];
    if(f.Swap!=main||f.At>end)continue;
    samples.Add(f.Ms);
    if(f.At>one){count++;total+=f.Ms;}
   }
   if(count==0||total<=0)return null;
   int size=samples.Count;
   samples.Sort();
   var r=new FrameResult{Frames=size,Ms=total/count,Fps=1000.0*count/total,Worst=samples[size-1]};
   if(size<100)return r;
   // Same slowest 1% for both definitions. Preserve real stalls, including very long ones.
   r.Slow=(size+99)/100;
   double fpsSum=0,msSum=0;
   for(int j=0;j<r.Slow;j++){double v=samples[size-1-j];fpsSum+=1000.0/v;msSum+=v;}
   r.Low=fpsSum/r.Slow;
   r.Legacy=1000.0*r.Slow/msSum;
   // Linear P99 of frame times, expressed as FPS.
   double q=(size-1)*0.99;int left=(int)q;
   r.P1=1000.0/(samples[left]+(samples[left+1]-samples[left])*(q-left));
   return r;
  }
 }
}
