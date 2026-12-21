using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
class IconMake {
 [STAThread]static void Main(){
  var img=new DrawingVisual();
  using(var b=img.RenderOpen()){
   b.DrawRoundedRectangle(new SolidColorBrush(Color.FromRgb(20,21,21)),null,new Rect(0,0,128,128),26,26);
   int[] mask={30,17,17,30,16,16,16};
   for(int i=0;i<7;i++)for(int j=0;j<5;j++)if((mask[i]&(16>>j))>0)b.DrawEllipse(Brushes.White,null,new Point(36+j*12,28+i*12),4.8,4.8);
   b.DrawEllipse(new SolidColorBrush(Color.FromRgb(254,111,46)),null,new Point(92,92),8,8);
  }
  var bmp=new RenderTargetBitmap(128,128,96,96,PixelFormats.Pbgra32);
  bmp.Render(img);var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));
  using(var m=new MemoryStream())using(var ico=new BinaryWriter(File.Create("Pulse.ico"))){
   enc.Save(m);ico.Write((short)0);ico.Write((short)1);ico.Write((short)1);
   ico.Write((byte)128);ico.Write((byte)128);ico.Write((short)0);ico.Write((short)1);ico.Write((short)32);
   ico.Write((int)m.Length);ico.Write(22);ico.Write(m.ToArray());
  }
 }
}
