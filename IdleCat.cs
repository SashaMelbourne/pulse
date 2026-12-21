using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace Pulse {
 internal sealed partial class PanelView {
  // Animate only this small retained visual. The dashboard still renders at
  // its sensor cadence, and never needs to know which paw is on the ground.
  readonly DrawingVisual cat=new DrawingVisual();
  readonly DispatcherTimer catTimer=new DispatcherTimer(DispatcherPriority.Background);
  protected override int VisualChildrenCount {get{return 1;}}
  protected override Visual GetVisualChild(int index){
   if(index!=0)throw new ArgumentOutOfRangeException("index");
   return cat;
  }
  void InitCat(){
   AddVisualChild(cat);
   catTimer.Tick+=delegate{StepCat();};
   IsVisibleChanged+=delegate{SyncCatTimer();};
  }
  internal void SyncCatTimer(){
   var window=Window.GetWindow(this);
   catTimer.IsEnabled=catVisible&&IsVisible&&window!=null&&window.WindowState!=WindowState.Minimized;
  }

  const int CatWidth=23,CatHeight=15,Stride=12;
  // Each walk frame advances exactly one dot. At the ends, fold the hind
  // legs, look forward, blink, flick the tail and turn before setting off.
  static readonly int[] restPose={12,13,14,15,16,15,14,13,12};
  static readonly int[] restDelay={135,170,690,360,145,470,800,195,135};
  int catStep,catLimit,catTurn=2,catDirection=1;
  double catRight,catFloor,catPitch;
  bool catVisible;
  Brush catInk,catShade;
  readonly Geometry[,] catShapes=new Geometry[17,2];
  void PlaceCat(bool show,double start,double right,double floor,double pitch){
   int limit=(int)Math.Floor((right-start)/pitch)-CatWidth;
   if(!show||limit<6){
    if(catVisible){catVisible=false;catTimer.Stop();using(cat.RenderOpen()){}}
    return;
   }
   right=left+right*scale;floor=top+floor*scale;pitch*=scale;
   if(catVisible&&catRight==right&&catFloor==floor&&catPitch==pitch&&catLimit==limit&&catInk==ink)return;
   catStep=catLimit==0?limit:(int)Math.Round((double)catStep*limit/catLimit);
   if(catTurn<0)catStep=Math.Max(1,Math.Min(limit-1,catStep));
   catLimit=limit;catRight=right;catFloor=floor;catPitch=pitch;
   catInk=ink;catShade=muted;catVisible=true;
   PaintCat();SyncCatTimer();
  }
  void StepCat(){
   if(!catVisible)return;
   if(catTurn>=0){
    if(++catTurn==5)catDirection=-catDirection;
    if(catTurn==restPose.Length)catTurn=-1;
   }else{
    catStep+=catDirection;
    if(catStep<=0||catStep>=catLimit)catTurn=0;
   }
   PaintCat();
  }
  void PaintCat(){
   int pose=catTurn<0?(catDirection>0?catStep:catLimit-catStep)%Stride:restPose[catTurn];
   if(catShapes[pose,0]==null)MakeCat(pose);
   double p=catPitch;
   cat.Offset=new Vector(catRight-(catLimit-catStep+CatWidth)*p,catFloor-CatHeight*p);
   if(cat.Transform==null||cat.Transform.Value.M11!=p*catDirection)
    cat.Transform=new MatrixTransform(catDirection*p,0,0,p,catDirection<0?CatWidth*p:0,0);
   using(var d=cat.RenderOpen()){
    d.DrawGeometry(catShade,null,catShapes[pose,1]);
    d.DrawGeometry(catInk,null,catShapes[pose,0]);
   }
   catTimer.Interval=TimeSpan.FromMilliseconds(catTurn<0?75:restDelay[catTurn]);
  }

  // The numerals and the cat share the same circular dot profile.
  void MakeCat(int pose){
   var pixels=new char[CatHeight,CatWidth];
   if(pose<Stride){
    int bob=pose%6==2||pose%6==3?0:1;
    Paw(pixels,7,pose+6,'+');Paw(pixels,16,pose+11,'+');
    Paw(pixels,6,pose,'#');Paw(pixels,17,pose+5,'#');
    if(pose<3||pose>9)Stamp(pixels,0,2,".##","#..#","#",".#","..#","...##");
    else if(pose<5||pose>7)Stamp(pixels,1,1,".##","#..#","#","#",".#",".#","..##");
    else Stamp(pixels,1,1,"..##",".#..#",".#","#","#",".#","..##");
    Stamp(pixels,4,6,"..############",".###############","################","###############",".##############",".####......####");
    Stamp(pixels,14,bob,"#......#","##....##","########","#########","###.###.#","###.###.#","#####.###",".#######");
   }else if(pose==12){
    Stamp(pixels,1,4,".##","#..#","#",".#","..#..##########","...##############","....#############","....#############","...######...##.##","...#####....##.##","....#####...##.###");
    Stamp(pixels,12,1,"#......#","##....##","########","#########","##.###.##","##.###.##","####.####",".#######");
   }else{
    bool rise=pose==13,blink=pose==16;
    if(rise)Stamp(pixels,5,7,"....######","...########","..#########",".###########","#########.##","#####.###.##","#####.###.###",".#####.##.###");
    else Stamp(pixels,5,7,"....#####","...#######","..#########",".###########","#############","###.##.##.###","###.##.##.###","##.###.###.##");
    Stamp(pixels,rise?9:7,rise?1:0,"#.......#","##.....##","#########","#########",
     blink?"#########":"##.###.##",blink?"#..###..#":"##.###.##","####.####",".#######.");
    if(rise)Stamp(pixels,1,9,".#","#","#",".#","..##","....###");
    else if(pose==14)Stamp(pixels,0,12,"##",".##","..#####");
    else if(!blink)Stamp(pixels,1,10,"#","#","#",".##","..####");
   }
   var dots=new[]{new GeometryGroup(),new GeometryGroup()};
   for(int y=0;y<CatHeight;y++)for(int x=0;x<CatWidth;x++){
    char c=pixels[y,x];if(c=='\0')continue;
    dots[c=='+'?1:0].Children.Add(new EllipseGeometry(new Point(x+.5,y+.5),DotRadius,DotRadius));
   }
   for(int i=0;i<2;i++){dots[i].Freeze();catShapes[pose,i]=dots[i];}
  }
  static void Stamp(char[,] pixels,int x,int y,params string[] rows){
   for(int j=0;j<rows.Length;j++)for(int i=0;i<rows[j].Length;i++)
    if(rows[j][i]=='#')pixels[y+j,x+i]='#';
  }
  static void Paw(char[,] pixels,int x,int phase,char c){
   phase%=Stride;
   int swing=Math.Abs(phase-6)-3,foot=phase>6?13:14;
   for(int y=11;y<=foot;y++){
    int col=x+(int)Math.Round((double)swing*(y-11)/(foot-11));
    pixels[y,col]=pixels[y,col+1]=c;
   }
   pixels[foot,x+swing+2]=c;
  }
 }
}
