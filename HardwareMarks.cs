using System;
using System.Windows.Media;

namespace Pulse {
 internal sealed partial class PanelView {
  // Simple Icons 16.41.0, CC0-1.0. Names and marks belong to their respective owners.
  // Keep the 24-unit viewBoxes and nonzero winding of the published monochrome paths.
  static class HardwareArt {
   static Geometry Shape(string path){
    var shape=Geometry.Parse("F1 "+path);shape.Freeze();return shape;
   }
   internal static readonly Geometry Intel=Shape("M20.42 7.345v9.18h1.651v-9.18zM0 7.475v1.737h1.737V7.474zm9.78.352v6.053c0 .513.044.945.13 1.292.087.34.235.618.44.828.203.21.475.359.803.451.334.093.754.136 1.255.136h.216v-1.533c-.24 0-.445-.012-.593-.037a.672.672 0 0 1-.39-.173.693.693 0 0 1-.173-.377 4.002 4.002 0 0 1-.037-.606v-2.182h1.193v-1.416h-1.193V7.827zm-3.505 2.312c-.396 0-.76.08-1.082.241-.327.161-.6.384-.822.668l-.087.117v-.902H2.658v6.256h1.639v-3.214c.018-.588.16-1.02.433-1.299.29-.297.642-.445 1.044-.445.476 0 .841.149 1.082.433.235.284.359.686.359 1.2v3.324h1.663V12.97c.006-.89-.229-1.595-.686-2.09-.458-.495-1.1-.742-1.917-.742zm10.065.006a3.252 3.252 0 0 0-2.306.946c-.29.29-.525.637-.692 1.033a3.145 3.145 0 0 0-.254 1.273c0 .452.08.878.241 1.274.161.395.39.742.674 1.032.284.29.637.526 1.045.693.408.173.86.26 1.342.26 1.397 0 2.262-.637 2.782-1.23l-1.187-.904c-.248.297-.841.699-1.583.699-.464 0-.847-.105-1.138-.321a1.588 1.588 0 0 1-.593-.872l-.019-.056h4.915v-.587c0-.451-.08-.872-.235-1.267a3.393 3.393 0 0 0-.661-1.033 3.013 3.013 0 0 0-1.02-.692 3.345 3.345 0 0 0-1.311-.248zm-16.297.118v6.256h1.651v-6.256zm16.278 1.286c1.132 0 1.664.797 1.664 1.255l-3.32.006c0-.458.525-1.255 1.656-1.261zm7.073 3.814a.606.606 0 0 0-.606.606.606.606 0 0 0 .606.606.606.606 0 0 0 .606-.606.606.606 0 0 0-.606-.606zm-.008.105a.5.5 0 0 1 .002 0 .5.5 0 0 1 .5.501.5.5 0 0 1-.5.5.5.5 0 0 1-.5-.5.5.5 0 0 1 .498-.5zm-.233.155v.699h.13v-.285h.093l.173.285h.136l-.18-.297a.191.191 0 0 0 .118-.056c.03-.03.05-.074.05-.136 0-.068-.02-.117-.063-.154-.037-.038-.105-.056-.185-.056zm.13.099h.154c.019 0 .037.006.056.012a.064.064 0 0 1 .037.031c.013.013.012.031.012.056a.124.124 0 0 1-.012.055.164.164 0 0 1-.037.031c-.019.006-.037.013-.056.013h-.154Z");
   internal static readonly Geometry Amd=Shape("M18.324 9.137l1.559 1.56h2.556v2.557L24 14.814V9.137zM2 9.52l-2 4.96h1.309l.37-.982H3.9l.408.982h1.338L3.432 9.52zm4.209 0v4.955h1.238v-3.092l1.338 1.562h.188l1.338-1.556v3.091h1.238V9.52H10.47l-1.592 1.845L7.287 9.52zm6.283 0v4.96h2.057c1.979 0 2.88-1.046 2.88-2.472 0-1.36-.937-2.488-2.747-2.488zm1.237.91h.792c1.17 0 1.63.711 1.63 1.57 0 .728-.372 1.572-1.616 1.572h-.806zm-10.985.273l.791 1.932H2.008zm17.137.307l-1.604 1.603v2.25h2.246l1.604-1.607h-2.246z");
   internal static readonly Geometry Nvidia=Shape("M8.948 8.798v-1.43a6.7 6.7 0 0 1 .424-.018c3.922-.124 6.493 3.374 6.493 3.374s-2.774 3.851-5.75 3.851c-.398 0-.787-.062-1.158-.185v-4.346c1.528.185 1.837.857 2.747 2.385l2.04-1.714s-1.492-1.952-4-1.952a6.016 6.016 0 0 0-.796.035m0-4.735v2.138l.424-.027c5.45-.185 9.01 4.47 9.01 4.47s-4.08 4.964-8.33 4.964c-.37 0-.733-.035-1.095-.097v1.325c.3.035.61.062.91.062 3.957 0 6.82-2.023 9.593-4.408.459.371 2.34 1.263 2.73 1.652-2.633 2.208-8.772 3.984-12.253 3.984-.335 0-.653-.018-.971-.053v1.864H24V4.063zm0 10.326v1.131c-3.657-.654-4.673-4.46-4.673-4.46s1.758-1.944 4.673-2.262v1.237H8.94c-1.528-.186-2.73 1.245-2.73 1.245s.68 2.412 2.739 3.11M2.456 10.9s2.164-3.197 6.5-3.533V6.201C4.153 6.59 0 10.653 0 10.653s2.35 6.802 8.948 7.42v-1.237c-4.84-.6-6.492-5.936-6.492-5.936z");
  }
  static bool BrandPrefix(string name,string prefix){
   return name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)&&
    (name.Length==prefix.Length||!char.IsLetterOrDigit(name[prefix.Length]));
  }
  void HardwareLabel(string name,double x,double y,double size,double width,Brush ink){
   if(String.IsNullOrWhiteSpace(name)||width<=0)return;
   string model=name;
   Geometry mark=null;
   // Optical sizes yield equal filled area for the wordmarks and the denser eye.
   double em=0;
   if(BrandPrefix(name,"Intel")||BrandPrefix(name,"Core Ultra")||name.StartsWith("Core i",StringComparison.OrdinalIgnoreCase)||BrandPrefix(name,"Xeon")||
      name.IndexOf(" Gen Intel ",StringComparison.OrdinalIgnoreCase)>=0){
    mark=HardwareArt.Intel;em=1.83;
    int pos=name.IndexOf("Intel",StringComparison.OrdinalIgnoreCase);
    if(pos>=0)model=(name.Substring(0,pos)+name.Substring(pos+5).TrimStart()).TrimEnd();
   }else if(BrandPrefix(name,"AMD")||BrandPrefix(name,"Radeon")||BrandPrefix(name,"Ryzen")||BrandPrefix(name,"EPYC")){
    mark=HardwareArt.Amd;em=2.21;
    if(BrandPrefix(name,"AMD"))model=name.Substring(3).TrimStart();
   }else if(BrandPrefix(name,"NVIDIA")||BrandPrefix(name,"GeForce")||BrandPrefix(name,"Quadro")||
      BrandPrefix(name,"RTX")||BrandPrefix(name,"GTX")){
    mark=HardwareArt.Nvidia;em=1.205;
    if(BrandPrefix(name,"NVIDIA")&&name.Length>6)model=name.Substring(6).TrimStart();
   }
   if(mark==null||width<(em+3)*size){
    Txt(name,x,y,size,ink,Font,0,width);
    return;
   }
   if(model.StartsWith("(R)",StringComparison.OrdinalIgnoreCase))model=model.Substring(3).TrimStart();
   if(model.StartsWith("®",StringComparison.Ordinal))model=model.Substring(1).TrimStart();
   var bounds=mark.Bounds;
   double factor=em*size/bounds.Width;
   dc.PushTransform(new MatrixTransform(factor,0,0,factor,x-bounds.X*factor,y-(bounds.Y+bounds.Height/2)*factor));
   dc.DrawGeometry(ink,null,mark);dc.Pop();
   double inset=(em+.46)*size;
   Txt(model,x+inset,y,size,ink,Font,0,width-inset);
  }
 }
}
