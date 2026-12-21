using System;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Pulse {
 // Keep WPF types out of the entry point, including its exception handlers.
 internal static class Bootstrap {
  const string VersionKey=@"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
  const string FrameworkKey=@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full";
  [DllImport("user32.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
  static extern int MessageBoxW(IntPtr parent,string message,string caption,uint flags);
  [DllImport("kernel32.dll",ExactSpelling=true)]
  static extern bool IsWow64Process2(IntPtr process,out ushort emulated,out ushort native);

  static bool SupportedWindows(){
   try{
    using(var key=Registry.LocalMachine.OpenSubKey(VersionKey)){
     int build;
     if(key==null||!int.TryParse(key.GetValue("CurrentBuildNumber") as string,out build)||build<22000||
        !String.Equals(key.GetValue("InstallationType") as string,"Client",StringComparison.OrdinalIgnoreCase))return false;
    }
    ushort emulated,native;
    return Environment.Is64BitProcess&&IsWow64Process2(new IntPtr(-1),out emulated,out native)&&native==0x8664;
   }catch(Exception){return false;}
  }
  static bool SupportedFramework(){
   try{
    using(var key=Registry.LocalMachine.OpenSubKey(FrameworkKey)){
     return key!=null&&(key.GetValue("Release") as int? ?? 0)>=528040;
    }
   }catch(Exception){return false;}
  }
  static void LoadWpf(){
   const string identity=", Version=4.0.0.0, Culture=neutral, PublicKeyToken=";
   Assembly.Load("System.Xaml"+identity+"b77a5c561934e089");
   foreach(string name in new[]{"WindowsBase","PresentationCore","PresentationFramework"})
    Assembly.Load(name+identity+"31bf3856ad364e35");
  }
  static int Error(string ru,string en,string zh){
   int lang=Lang.Detect(CultureInfo.CurrentUICulture);
   MessageBoxW(IntPtr.Zero,lang==0?ru:lang==2?zh:en,"Pulse",0x30);
   return 1;
  }
  static int WpfError(){
   return Error("Не удалось загрузить WPF. Восстанови компоненты .NET Framework в Windows.",
    "Could not load WPF. Repair the Windows .NET Framework components.",
    "无法加载 WPF。请修复 Windows 中的 .NET Framework 组件。");
  }
  // The JIT must not resolve the MainWindow base class until LoadWpf succeeds.
  [MethodImpl(MethodImplOptions.NoInlining)]
  static void Launch(string[] args){MainWindow.RunUI(args);}
  [STAThread]static int Main(string[] args){
   if(!SupportedWindows())return Error("Для Pulse нужна Windows 11 x64.",
    "Pulse requires Windows 11 x64.","Pulse 需要 Windows 11 x64。");
   if(!SupportedFramework())return Error("Для Pulse нужен .NET Framework 4.8 или новее. Проверь обновления Windows.",
    "Pulse requires .NET Framework 4.8 or later. Check Windows Update.",
    "Pulse 需要 .NET Framework 4.8 或更高版本。请检查 Windows 更新。");
   try{LoadWpf();}catch(Exception){return WpfError();}
   if(args.Length!=0&&args[0]=="--apply-update")return ApplyUpdate.Run(args);
   try{Launch(args);return 0;}
   catch(FileNotFoundException){return WpfError();}
   catch(FileLoadException){return WpfError();}
   catch(BadImageFormatException){return WpfError();}
   catch(TypeLoadException){return WpfError();}
  }
 }
}
