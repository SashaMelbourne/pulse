using System;
using System.IO;
using System.Reflection;
using System.Security.AccessControl;
using System.Security.Principal;
using System.ServiceProcess;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;
[assembly:AssemblyTitle("Pulse Sensors")]
[assembly:AssemblyProduct("Pulse")]
[assembly:AssemblyCompany("Sasha Kovalev")]
[assembly:AssemblyVersion("1.4.0.0")]
[assembly:DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

internal static class SensorSetup {
 const string Name="PulseSensors";
 const string Reg=@"SYSTEM\CurrentControlSet\Services\PulseSensors";
 const string Host="Pulse.SensorHost.exe";
 const string Tool="PresentMon.exe";
 static readonly string Root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Pulse Sensors");
 static string Image{get{return "\""+Path.Combine(Root,Host)+"\"";}}
 const string Adv="advapi32.dll";
 [DllImport(Adv,CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenSCManager(string host,string db,uint access);
 [DllImport(Adv,CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr OpenService(IntPtr scm,string name,uint access);
 [DllImport(Adv,CharSet=CharSet.Unicode,SetLastError=true)]static extern IntPtr CreateService(IntPtr scm,string name,string display,uint access,uint type,uint start,uint error,string path,string group,IntPtr tag,string deps,string account,string password);
 [DllImport(Adv,SetLastError=true)]static extern bool SetServiceObjectSecurity(IntPtr handle,uint fields,byte[] buffer);
 [DllImport(Adv,CharSet=CharSet.Unicode,SetLastError=true)]static extern bool ChangeServiceConfig2(IntPtr h,int info,ref IntPtr data);
 [DllImport(Adv,SetLastError=true)]static extern bool DeleteService(IntPtr h);
 [DllImport(Adv)]static extern bool CloseServiceHandle(IntPtr h);
 static void Check(bool success){if(!success)throw new Win32Exception(Marshal.GetLastWin32Error());}
 static void Config(IntPtr h,int what,string value){
  IntPtr s=Marshal.StringToHGlobalUni(value);
  try{Check(ChangeServiceConfig2(h,what,ref s));}finally{Marshal.FreeHGlobal(s);}
 }
 const string Driver="PawnIO_setup.exe";
 static bool DriverPresent(){
  using(var k=Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\PawnIO"))return k!=null;
 }
 static void EnsureDriver(){
  if(DriverPresent())return;
  // Stage under a fresh admin-only directory, never in the caller's writable folder.
  string stage=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"PulseSetup-"+Guid.NewGuid().ToString("N"));
  CreateProtected(stage);
  var path=Path.Combine(stage,Driver);
  try{
   Extract(Driver,stage);
   using(var file=File.OpenRead(path))using(var sha=System.Security.Cryptography.SHA256.Create()){
    if(BitConverter.ToString(sha.ComputeHash(file)).Replace("-","")!="1F519A22E47187F70A1379A48CA604981C4FCF694F4E65B734AAA74A9FBA3032")
     throw new InvalidDataException(Lang.T("Проверка PawnIO не пройдена."));
    using(var p=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(path,"-install -silent"){UseShellExecute=false,WorkingDirectory=stage})){
     p.WaitForExit();
     if(p.ExitCode!=0||!DriverPresent())throw new InvalidOperationException(Lang.T("Не удалось подключить PawnIO. Код ")+p.ExitCode+Lang.T(". Проверьте драйверы в параметрах Windows."));
    }
   }
  }finally{if(File.Exists(path))File.Delete(path);Directory.Delete(stage,false);}
 }
 static void Extract(string file,string location=null){
  using(var src=Assembly.GetExecutingAssembly().GetManifestResourceStream(file)){
   if(src==null)throw new FileNotFoundException(file);
   using(var dest=new FileStream(Path.Combine(location??Root,file),FileMode.CreateNew,FileAccess.Write,FileShare.None))src.CopyTo(dest);
  }
 }
 static bool Exists(){
  using(var k=Registry.LocalMachine.OpenSubKey(Reg)){
   if(k==null)return false;
   if(!string.Equals(k.GetValue("ImagePath") as string,Image,StringComparison.OrdinalIgnoreCase))throw new InvalidOperationException(Lang.T("Служба с этим именем принадлежит другой программе."));
   return true;
  }
 }
 static void Cleanup(){
  if(!Directory.Exists(Root))return;
  if((File.GetAttributes(Root)&FileAttributes.ReparsePoint)!=0)throw new InvalidOperationException(Lang.T("Неожиданный путь к службе."));
  foreach(string name in new[]{Host,Tool}){
   var p=Path.Combine(Root,name);
   if(File.Exists(p))File.Delete(p);
  }
  if(Directory.GetFileSystemEntries(Root).Length==0)Directory.Delete(Root,false);
 }
 static void Install(IntPtr scm,SecurityIdentifier owner){
  if(Exists())return;
  if(Directory.Exists(Root)||File.Exists(Root))throw new IOException(Lang.T("Папка службы уже занята. Проверьте ")+Root);
  CreateProtected(Root);
  Register(scm,owner);
 }
 static void CreateProtected(string path){
  var acl=new DirectorySecurity();
  acl.SetAccessRuleProtection(true,false);
  foreach(var id in new[]{WellKnownSidType.LocalSystemSid,WellKnownSidType.BuiltinAdministratorsSid}){
   acl.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(id,null),FileSystemRights.FullControl,InheritanceFlags.ContainerInherit|InheritanceFlags.ObjectInherit,PropagationFlags.None,AccessControlType.Allow));
  }
  acl.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid,null));
  Directory.CreateDirectory(path,acl);
 }
 static void Register(IntPtr scm,SecurityIdentifier owner){
  IntPtr service=IntPtr.Zero;
  try{
   Extract(Host);Extract(Tool);
   service=CreateService(scm,Name,"Pulse Sensors",0xF01FF,0x10,3,1,Image,null,IntPtr.Zero,null,null,null);
   Check(service!=IntPtr.Zero);
   Config(service,1,Lang.T("Пульс — датчики процессора и статистика кадров. Запускается по запросу и завершается вместе с окном."));
   Config(service,6,"SeChangeNotifyPrivilege\0SeSystemProfilePrivilege\0SeProfileSingleProcessPrivilege\0\0");
   // Grant the installing user only local start and status/config queries.
   var descriptor=new RawSecurityDescriptor("D:P(D;;0x10;;;NU)(A;;0xf01ff;;;SY)(A;;0xf01ff;;;BA)(A;;0x15;;;"+owner.Value+")");
   var data=new byte[descriptor.BinaryLength];descriptor.GetBinaryForm(data,0);
   Check(SetServiceObjectSecurity(service,4,data));
  }catch{
   if(service!=IntPtr.Zero)DeleteService(service);
   Cleanup();throw;
  }finally{if(service!=IntPtr.Zero)CloseServiceHandle(service);}
 }
 static void Remove(IntPtr scm){
  if(!Exists())return;
  using(var sc=new ServiceController(Name)){
   if(sc.Status!=ServiceControllerStatus.Stopped){
    if(sc.Status!=ServiceControllerStatus.StopPending)sc.Stop();
    sc.WaitForStatus(ServiceControllerStatus.Stopped,TimeSpan.FromSeconds(15));
   }
  }
  var service=OpenService(scm,Name,0x10000);
  Check(service!=IntPtr.Zero);
  try{Check(DeleteService(service));}finally{CloseServiceHandle(service);}
  Cleanup();
 }
 [STAThread]static int Main(string[] args){
  try{
   Lang.Index=Lang.Detect(System.Globalization.CultureInfo.CurrentUICulture);
   int lang;if(args.Length==3&&int.TryParse(args[2],out lang)&&lang>=0&&lang<=2)Lang.Index=lang;
   bool prompt=args.Length==0;
   bool remove=prompt?Exists():args[0]=="--remove";
   if(args.Length>3||!prompt&&!remove&&args[0]!="--install")return 87;
   SecurityIdentifier owner=args.Length>=2?new SecurityIdentifier(args[1]):WindowsIdentity.GetCurrent().User;
   if(!owner.IsAccountSid())return 87;
   if(prompt&&MessageBox.Show(remove?Lang.T("Удалить службу датчиков «Пульса»? Драйвер PawnIO и игровые логи сохранятся."):Lang.T("Установить Pulse Sensors и при необходимости драйвер PawnIO для температуры CPU и FPS?"), "Pulse Sensors",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return 1223;
   var scm=OpenSCManager(null,null,remove?1u:3u);
   Check(scm!=IntPtr.Zero);
   try{if(remove)Remove(scm);else {Exists();EnsureDriver();Install(scm,owner);}}finally{CloseServiceHandle(scm);}
   if(prompt)MessageBox.Show(remove?Lang.T("Служба удалена."):Lang.T("Датчики готовы. Откройте «Пульс»."),"Pulse Sensors");
   return 0;
  }catch(Exception e){
   MessageBox.Show(Lang.T("Не удалось настроить службу.\n")+e.Message,"Pulse Sensors",MessageBoxButtons.OK,MessageBoxIcon.Warning);
   return e is Win32Exception?((Win32Exception)e).NativeErrorCode:1;
  }
 }
}
