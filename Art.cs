using System;
using System.IO;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Runtime.InteropServices;
namespace Pulse {
 internal static class Artwork {
  [DllImport("shell32.dll",CharSet=CharSet.Unicode)]static extern uint ExtractIconEx(string file,int index,out IntPtr large,IntPtr small,uint count);
  [DllImport("user32.dll")]static extern bool DestroyIcon(IntPtr icon);
  public static BitmapSource Get(uint id,string file,bool dark){
   IntPtr handle=IntPtr.Zero;
   try{
    if(String.IsNullOrWhiteSpace(file))return null;
    string path=GameScan.Locate(id);
    if(String.IsNullOrEmpty(path)){
     using(var keys=Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")){
      if(keys!=null)foreach(string n in keys.GetSubKeyNames())using(var k=keys.OpenSubKey(n)){
       var p=k==null?null:k.GetValue("MatchedExeFullPath") as string;
       if(!String.IsNullOrWhiteSpace(p)&&String.Equals(Path.GetFileName(p),file,StringComparison.OrdinalIgnoreCase)){path=p;break;}
      }
     }
    }
    if(String.IsNullOrWhiteSpace(path)||path.Length<4||path[1]!=':'||!File.Exists(path))return null;
    if(ExtractIconEx(path,0,out handle,IntPtr.Zero,1)==0||handle==IntPtr.Zero)return null;
    var ico=Imaging.CreateBitmapSourceFromHIcon(handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    var bmp=new FormatConvertedBitmap(ico,PixelFormats.Bgra32,null,0);
    int w=bmp.PixelWidth,h=bmp.PixelHeight;byte[] px=new byte[w*h*4];bmp.CopyPixels(px,w*4,0);
    int min=255,max=0;
    for(int i=0;i<px.Length;i+=4){
     int l=(px[i+2]*54+px[i+1]*183+px[i]*19)/256;
     if(px[i+3]>120){min=Math.Min(l,min);max=Math.Max(l,max);}px[i]=(byte)l;
    }
    for(int i=0;i<px.Length;i+=4){
     double v=max-min>30?Math.Max(0,Math.Min(1,(px[i]-min)/(double)(max-min))):1;
     bool fortnite=file.StartsWith("FortniteClient-",StringComparison.OrdinalIgnoreCase);
     if(fortnite)px[i+3]=(byte)(px[i+3]*Math.Min(1,Math.Max(0,(v-0.815)*7)));
     byte tone=fortnite?(byte)(dark?20:249):(byte)(dark?136-v*125:45+v*205);
     px[i]=px[i+1]=px[i+2]=tone;
    }
    var logo=BitmapSource.Create(w,h,96,96,PixelFormats.Bgra32,null,px,w*4);
    logo.Freeze();return logo;
   }catch{return null;}finally{if(handle!=IntPtr.Zero)DestroyIcon(handle);}
  }
 }
}
