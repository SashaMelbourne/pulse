using System;
using System.IO;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Pulse {
 internal static class Marks {
  internal sealed class Mark {
   public string Title,Path;
   public Geometry Shape;
  }
  static readonly Dictionary<string,Mark> map=new Dictionary<string,Mark>(StringComparer.OrdinalIgnoreCase);
  internal static readonly List<Mark> All=new List<Mark>();
  static Marks(){
   using(var file=typeof(Marks).Assembly.GetManifestResourceStream("Pulse.GameMarks")){
    if(file==null)return;
    using(var reader=new StreamReader(file)){
     string line;
     while((line=reader.ReadLine())!=null){
      string[] cols=line.Split('|');if(cols.Length!=3)continue;
      var m=new Mark{Title=cols[0],Path=cols[2]};All.Add(m);map[m.Title]=m;
      foreach(string name in cols[1].Split(','))map[name+".exe"]=m;
     }
    }
   }
   Aliases("Grand Theft Auto V","Grand Theft Auto V Enhanced","GTA V","GTA V Enhanced","GTA 5","GTA 5 Enhanced");
   Aliases("World of Warcraft","World of Warcraft Classic","WoW Classic");
   Aliases("Call of Duty","Call of Duty Modern Warfare","Call of Duty Black Ops Cold War","Call of Duty Warzone");
   Aliases("Forza Horizon 5","Forza Horizon 4","Forza Horizon 6","Forza Motorsport");
   Aliases("Counter-Strike 2","CS2","Counter Strike 2");
  }
  static void Aliases(string title,params string[] names){
   Mark m;
   if(map.TryGetValue(title,out m))foreach(string name in names)map[name]=m;
  }
  internal static string ShortTitle(string name){
   if(name.StartsWith("Grand Theft Auto V",StringComparison.OrdinalIgnoreCase))return "GTA V"+name.Substring("Grand Theft Auto V".Length);
   if(name.StartsWith("World of Warcraft Classic",StringComparison.OrdinalIgnoreCase))return "WoW Classic"+name.Substring("World of Warcraft Classic".Length);
   if(name.StartsWith("Call of Duty ",StringComparison.OrdinalIgnoreCase))return "CoD "+name.Substring("Call of Duty ".Length);
   return name;
  }
  internal static Mark Find(string file,string title){
   Mark mark;
   if(!string.IsNullOrEmpty(file)&&map.TryGetValue(file,out mark))return mark;
   if(string.IsNullOrEmpty(title))return null;
   int extra=title.LastIndexOf("  +",StringComparison.Ordinal);
   map.TryGetValue(extra>0?title.Substring(0,extra):title,out mark);return mark;
  }
  internal static bool Draw(Mark m,DrawingContext dc,Brush ink,double x,double y,double size){
   if(m==null)return false;
   if(m.Shape==null){
    try{m.Shape=Geometry.Parse(m.Path);m.Shape.Freeze();}
    catch{m.Shape=Geometry.Empty;}
   }
   var b=m.Shape.Bounds;
   if(b.IsEmpty||b.Width<=0||b.Height<=0)return false;
   double scale=Math.Min(size/b.Height,1.22*size/b.Width);
   dc.PushTransform(new MatrixTransform(scale,0,0,scale,x-(b.X+.5*b.Width)*scale,y-(b.Y+.5*b.Height)*scale));
   dc.DrawGeometry(ink,null,m.Shape);dc.Pop();return true;
  }
 }
}
