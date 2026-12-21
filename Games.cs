using System;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Globalization;
using Microsoft.Win32;

namespace Pulse {
 internal sealed class Game {
  public string Name,File; public uint Id;
  public readonly WorkMeter Work;
  public Game(uint id,string name,string file,bool work=false){Name=name;Id=id;File=file;if(work)Work=new WorkMeter();}
 }
 // Battle.net can run the game executable just to populate its shader cache.
 // Verify the window belongs to this PID. Focus, caption and FPS are not required.
 internal sealed class GameWindow {
  delegate bool WindowVisitor(IntPtr hwnd,IntPtr data);
  [StructLayout(LayoutKind.Sequential)]struct Rect {public int left,top,right,bottom;}
  [DllImport("user32.dll")]static extern bool EnumWindows(WindowVisitor visitor,IntPtr data);
  [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
  [DllImport("user32.dll")]static extern bool IsWindowVisible(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")]static extern bool GetClientRect(IntPtr hwnd,out Rect rect);
  [DllImport("user32.dll",EntryPoint="GetWindowLongW")]static extern int GetWindowLong(IntPtr hwnd,int field);
  [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr hwnd,StringBuilder name,int size);
  readonly uint pid;
  readonly WindowVisitor visit;
  IntPtr window;
  long lastSeen=-1;
  public GameWindow(uint process){pid=process;visit=Find;}
  internal static bool Required(string file,string title){
   return file.Equals("cod.exe",StringComparison.OrdinalIgnoreCase)||
    file.Equals("cod22-cod.exe",StringComparison.OrdinalIgnoreCase)||
    file.Equals("ModernWarfare.exe",StringComparison.OrdinalIgnoreCase)||
    file.Equals("BlackOpsColdWar.exe",StringComparison.OrdinalIgnoreCase)||
    title.StartsWith("Call of Duty",StringComparison.OrdinalIgnoreCase);
  }
  bool Candidate(IntPtr hwnd){
   uint id;Rect rect;
   if(GetWindowThreadProcessId(hwnd,out id)==0||id!=pid||!IsWindowVisible(hwnd))return false;
   const int extendedStyle=-20,toolWindow=0x80;
   if((GetWindowLong(hwnd,extendedStyle)&toolWindow)!=0)return false;
   return IsIconic(hwnd)||(GetClientRect(hwnd,out rect)&&rect.right>=320&&rect.bottom>=180);
  }
  bool Find(IntPtr hwnd,IntPtr data){
   if(!Candidate(hwnd))return true;
   var name=new StringBuilder(128);
   if(GetClassName(hwnd,name,name.Capacity)==0)return true;
   string kind=name.ToString();
   if(kind=="#32770"||kind=="ConsoleWindowClass")return true;
   window=hwnd;return false;
  }
  internal bool Active(long now){
   if(window==IntPtr.Zero||!Candidate(window)){
    window=IntPtr.Zero;
    EnumWindows(visit,IntPtr.Zero);
   }
   if(window!=IntPtr.Zero){lastSeen=now;return true;}
   // Allow a short gap while switching display modes, only after a real window.
   return lastSeen>=0&&now-lastSeen<3*Stopwatch.Frequency;
  }
 }
 internal sealed class GameScan {
  [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
  struct Entry {
   public uint size,used,id;public UIntPtr heap;public uint module,threads,parent;public int priority;public uint flags;
   [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)]public string exe;
  }
  [DllImport("kernel32.dll")]static extern IntPtr CreateToolhelp32Snapshot(uint flags,uint id);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32FirstW(IntPtr h,ref Entry e);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool Process32NextW(IntPtr h,ref Entry e);
  [DllImport("kernel32.dll")]static extern IntPtr OpenProcess(uint access,bool inherit,uint pid);
  [DllImport("kernel32.dll",CharSet=CharSet.Unicode)]static extern bool QueryFullProcessImageName(IntPtr process,uint flags,StringBuilder name,ref int length);
  [DllImport("kernel32.dll")]static extern bool CloseHandle(IntPtr h);
  public static string Locate(uint id){
   var h=OpenProcess(0x1000,false,id);if(h==IntPtr.Zero)return "";
   try{int n=1024;var s=new StringBuilder(n);return QueryFullProcessImageName(h,0,s,ref n)?s.ToString():"";}finally{CloseHandle(h);}
  }
  readonly Dictionary<string,string> known=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  readonly HashSet<string> byWindows=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  readonly Dictionary<uint,string> previous=new Dictionary<uint,string>();
  readonly HashSet<uint> workIds=new HashSet<uint>();
  readonly Dictionary<uint,string> titles=new Dictionary<uint,string>();
  readonly Dictionary<uint,GameWindow> windows=new Dictionary<uint,GameWindow>();
  static readonly Regex skip=new Regex(@"launcher|installer|modmanager|crash|helper|bootstrap|anticheat|easyanti|reporter|overlay|unins|updater|setup|redist|service|server|_be\.|_eac|eac_eos|eosoverlay|battleye|battle\.net|wallpaper|benchmark|webview|diagnostic|prereq|browser|unitycrash|cef|subprocess|bugreport|^start_|^steam|^epicgames|^inputs?ervice|editor|^vrmonitor|^vrcompositor|^vrwebhelper|streaming|^python|^cmd\.|^conhost\.|^rundll32\.|^pulse(\.|$)|^node\.|^powershell\.|^javaw?\.|^msedge|^error|^unrealcef|^splash",RegexOptions.IgnoreCase|RegexOptions.Compiled);
  static readonly Regex dirs=new Regex(@"\\(?:steamapps\\common|epic games|epic|gog games|xboxgames|riot games|ubisoft game launcher\\games|ea games|battle\.net\\games|games)\\([^\\]+)\\",RegexOptions.IgnoreCase|RegexOptions.Compiled);
  // A single lookup for a known process. Read the path only for ambiguous names.
  static bool NeedsPath(string file){
   return file.Equals("bg3.exe",StringComparison.OrdinalIgnoreCase)||
    file.Equals("monsterhunterwilds.exe",StringComparison.OrdinalIgnoreCase);
  }
  readonly Dictionary<string,string> overrides=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  internal static IEnumerable<KeyValuePair<string,string>> Catalog(){
   using(var stream=typeof(GameScan).Assembly.GetManifestResourceStream("Pulse.GameCatalog")){
    if(stream==null)throw new InvalidDataException("GameCatalog.txt");
    using(var reader=new StreamReader(stream,Encoding.UTF8)){
     string row;
     while((row=reader.ReadLine())!=null){
      if(row.Length==0||row[0]=='#')continue;
      var pair=row.Split('|');
      if(pair.Length!=2||pair[0].Trim().Length==0)throw new InvalidDataException(row);
      foreach(var alias in pair[1].Split(',')){
       var file=alias.Trim()+".exe";
       if(file.Length==4||skip.IsMatch(file)||file.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
        throw new InvalidDataException(row);
       yield return new KeyValuePair<string,string>(file,pair[0].Trim());
      }
     }
    }
   }
  }
  public GameScan():this(null){}
  internal GameScan(string[] userRules){
   string maps=@"FortniteClient-Win64-Shipping=Fortnite
cod=Call of Duty
cod22-cod=Call of Duty
ModernWarfare=Call of Duty Modern Warfare
AlanWake2=Alan Wake 2
SandFall-Win64-Shipping=Clair Obscur · Expedition 33
cs2=Counter-Strike 2
dota2=Dota 2
r5apex=Apex Legends
r5apex_dx12=Apex Legends
VALORANT-Win64-Shipping=Valorant
League of Legends=League of Legends
GTA5=Grand Theft Auto V
GTA5_Enhanced=Grand Theft Auto V Enhanced
RDR2=Red Dead Redemption 2
RainbowSix=Rainbow Six Siege
RainbowSix_DX11=Rainbow Six Siege
RainbowSix_DX12=Rainbow Six Siege
RainbowSix_Vulkan=Rainbow Six Siege
tf_win64=Team Fortress 2
destiny2=Destiny 2
ForzaHorizon4=Forza Horizon 4
ForzaHorizon6=Forza Horizon 6
ForzaMotorsport=Forza Motorsport
DeadByDaylight-WinGDK-Shipping=Dead by Daylight
BlackOpsColdWar=Call of Duty Black Ops Cold War
Overwatch=Overwatch 2
Diablo IV=Diablo IV
Wow=World of Warcraft
WowClassic=World of Warcraft Classic
TslGame=PUBG
eldenring=Elden Ring
Cyberpunk2077=Cyberpunk 2077
witcher3=The Witcher 3
bf6=Battlefield 6
BF2042=Battlefield 2042
RustClient=Rust
EscapeFromTarkov=Escape from Tarkov
ForzaHorizon5=Forza Horizon 5
Starfield=Starfield
Warframe.x64=Warframe
RobloxPlayerBeta=Roblox
Minecraft.Windows=Minecraft
aces=War Thunder
WorldOfTanks=World of Tanks
DeadByDaylight-Win64-Shipping=Dead by Daylight
RocketLeague=Rocket League
helldivers2=Helldivers 2
PathOfExileSteam=Path of Exile
PathOfExile=Path of Exile
PathOfExile2=Path of Exile 2
PathOfExileSteam2=Path of Exile 2
HogwartsLegacy=Hogwarts Legacy
genshinimpact=Genshin Impact
ArcRaiders=ARC Raiders
PioneerGame=ARC Raiders";
   foreach(var line in maps.Split('\n'))Map(line);
   foreach(var pair in Catalog())known.Add(pair.Key,pair.Value);
   if(userRules!=null){foreach(string line in userRules)Map(line,true);return;}
   try{string f=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"games.txt");if(!File.Exists(f))File.Copy(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"games.example.txt"),f,false);foreach(var line in File.ReadAllLines(f))Map(line,true);}catch{}
   try{using(var keys=Registry.CurrentUser.OpenSubKey(@"System\GameConfigStore\Children")){
    if(keys!=null)foreach(string n in keys.GetSubKeyNames())using(var key=keys.OpenSubKey(n)){
     if(key!=null){var p=key.GetValue("MatchedExeFullPath") as string;if(!String.IsNullOrEmpty(p))byWindows.Add(p);}
    }
   }}catch{}
  }
  void Map(string s,bool custom=false){
   int i=s.IndexOf('=');if(i<=0||s.TrimStart().StartsWith("#"))return;
   var k=s.Substring(0,i).Trim();if(!k.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))k+=".exe";
   var target=custom?overrides:known;target[k]=s.Substring(i+1).Trim();
  }
  public string Match(string file,string path){
   string result;
   if(overrides.TryGetValue(file,out result))return result;
   if(known.TryGetValue(file,out result)){
    if(!String.IsNullOrEmpty(path)&&NeedsPath(file)){
     string dir=path.Replace('/','\\');
     if(file.Equals("bg3.exe",StringComparison.OrdinalIgnoreCase)&&
       dir.IndexOf(@"\Battle Grounds III\",StringComparison.OrdinalIgnoreCase)>=0)return "Battle Grounds III";
     if(file.Equals("MonsterHunterWilds.exe",StringComparison.OrdinalIgnoreCase)&&
       dir.IndexOf("MonsterHunterWildsBenchmark",StringComparison.OrdinalIgnoreCase)>=0)return "";
    }
    return result;
   }
   var app=Workloads.Match(file,path);if(app!=null)return app;
   if(skip.IsMatch(file)||file.Equals("CODSecureAttestationWizard.exe",StringComparison.OrdinalIgnoreCase)||
    file.Equals("ccsdownloader.exe",StringComparison.OrdinalIgnoreCase))return "";
   if(file.EndsWith("-Win64-Shipping.exe",StringComparison.OrdinalIgnoreCase)||file.EndsWith("-WinGDK-Shipping.exe",StringComparison.OrdinalIgnoreCase))return file.Substring(0,file.LastIndexOf("-Win",StringComparison.OrdinalIgnoreCase));
   if(String.IsNullOrEmpty(path))return "";
   var match=dirs.Match(path);
   if(match.Success&&path.IndexOf(@"\Engine\",StringComparison.OrdinalIgnoreCase)<0&&path.IndexOf(@"\_CommonRedist\",StringComparison.OrdinalIgnoreCase)<0)return match.Groups[1].Value;
   if(byWindows.Contains(path))return Path.GetFileNameWithoutExtension(file);
   return "";
  }
  public List<Game> Read(){return Read(Stopwatch.GetTimestamp());}
  internal List<Game> Read(long now){
   var list=new List<Game>();var seen=new HashSet<uint>();
   var snap=CreateToolhelp32Snapshot(2,0);
   if(snap==new IntPtr(-1))return null;
   try{
    Entry e=new Entry();e.size=(uint)Marshal.SizeOf(e);
    if(!Process32FirstW(snap,ref e))return null;
    do{
     if(e.id==0||String.IsNullOrEmpty(e.exe)||!e.exe.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))continue;
     string old,title;
     seen.Add(e.id);
     if(!previous.TryGetValue(e.id,out old)||old!=e.exe){
      previous[e.id]=e.exe;
      workIds.Remove(e.id);
      windows.Remove(e.id);
      if(Workloads.Known(e.exe)){
       title=Match(e.exe,Locate(e.id));
       if(!String.IsNullOrEmpty(title))workIds.Add(e.id);
      }else if(!overrides.TryGetValue(e.exe,out title)&&(NeedsPath(e.exe)||!known.TryGetValue(e.exe,out title)))
       title=skip.IsMatch(e.exe)?"":Match(e.exe,Locate(e.id));
      titles[e.id]=title;
      if(!String.IsNullOrWhiteSpace(title)&&!workIds.Contains(e.id)&&GameWindow.Required(e.exe,title))
       windows[e.id]=new GameWindow(e.id);
     }
     if(!titles.TryGetValue(e.id,out title)||String.IsNullOrWhiteSpace(title))continue;
     GameWindow gameWindow;
     if(windows.TryGetValue(e.id,out gameWindow)&&!gameWindow.Active(now))continue;
     list.Add(new Game(e.id,title,e.exe,workIds.Contains(e.id)));
    }while(Process32NextW(snap,ref e));
    foreach(uint id in new List<uint>(previous.Keys))if(!seen.Contains(id)){previous.Remove(id);titles.Remove(id);workIds.Remove(id);windows.Remove(id);}
   } finally {CloseHandle(snap);}
   return list;
  }
 }
 // A blocked text file must not affect its CSV or keep sample history alive
 // after the game exits. Only the final text needs to survive a short lock.
 internal sealed class PendingSummary {
  readonly string path,text;
  internal DateTime RetryAt;
  internal int Attempts;
  internal PendingSummary(string path,string text){this.path=path;this.text=text;}
  public bool TryWrite(DateTime now){
   try{File.WriteAllText(path,text,new UTF8Encoding(true));return true;}
   catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   RetryAt=now.AddSeconds(10);Attempts++;return false;
  }
 }
 internal sealed class GameLog : IDisposable {
  public readonly Game Game;
  public readonly History Data=new History{Aggregate=true};
  readonly List<string> adapters=new List<string>();
  public readonly string FileBase;
  readonly StreamWriter csv;
  readonly int w0,d0;
  readonly int language=Lang.Index;
  int count,hasCpu,hasGpu,whea,displays,alerts,thermalSamples,thermalKnown,eventsKnown;
  internal PendingSummary Pending {get;private set;}
  double csum,gsum,thermalSec;
  double fpsSum,fpsMax,fpsMin;int fpsCount;
  string minimumDetails;
  DateTime last;
  bool prevThermal;
  string notice="";
  string Num(double v){return double.IsNaN(v)?"":v.ToString("0.##",Lang.Culture(language));}
  static string Q(string text){return "\""+text.Replace("\"","\"\"")+"\"";}
  public GameLog(Game g,string folder,EventLogFeed events,Sample first){
   Game=g;Directory.CreateDirectory(folder);
   // Keep the original display title in the log. Only the filename needs an ASCII label.
   string source=g.Name;
   if(Regex.IsMatch(source,@"[^\x00-\x7f]"))source=Path.GetFileNameWithoutExtension(g.File??"");
   string name=Regex.Replace(source,@"[^a-zA-Z0-9._ -]+","_").Trim(' ','.','_','-');
   if(name.Length==0)name=g.Work==null?"Game":"App";
   if(name.Length>56)name=name.Substring(0,56);
   FileBase=Path.Combine(folder,DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff_",CultureInfo.InvariantCulture)+name+"_"+g.Id.ToString(CultureInfo.InvariantCulture));
   csv=new StreamWriter(new FileStream(FileBase+".csv",FileMode.CreateNew,FileAccess.Write,FileShare.ReadWrite),new UTF8Encoding(true));
   if(g.Work!=null)csv.WriteLine(Workloads.Csv(language));
   else csv.WriteLine(Lang.T("Время;FPS;1% low (10 с);Кадр мс;CPU °C;Макс. ядро °C;CPU %;CPU Вт;CPU МГц;GPU °C;GPU %;GPU Вт;GPU МГц;Вентилятор GPU %;VRAM ГиБ;VRAM %;ОЗУ ГиБ;ОЗУ %;Троттлинг GPU;WHEA;Сбросы видеодрайвера;Состояние;Примечание;P1 FPS (10 с);1% по времени кадра FPS (10 с);Макс. кадр мс (10 с);Всего кадров (10 с);Худших кадров (10 с)",language));
   w0=events.Whea;d0=events.Display;Data.Started=first.At;
  }
  public void Append(Sample s,EventLogFeed feed){
   bool changed=count==0||Data.Now.AdapterId!=s.AdapterId;
   if(changed&&!adapters.Contains(s.GpuName))adapters.Add(s.GpuName);
   Data.Add(s);count++;
   bool fps=Game.Work==null&&Game.Id==s.FpsPid&&!double.IsNaN(s.Fps);
   if(fps){
    // The feed may clear FPS on this shared sample after a target switch.
    // Capture the first occurrence of the minimum before that happens.
    if(fpsCount==0||s.Fps<fpsMin){fpsMin=s.Fps;minimumDetails=MinimumDetails(s);}
    fpsSum+=s.Fps;fpsMax=Math.Max(fpsMax,s.Fps);fpsCount++;
   }
   if(!double.IsNaN(s.CpuTemp)){csum+=s.CpuTemp;hasCpu++;}
   if(!double.IsNaN(s.Gpu)){gsum+=s.Gpu;hasGpu++;}
   bool available=feed.Available;
   if(available)eventsKnown++;
   if(s.Thermal.HasValue)thermalKnown++;
   if(s.Thermal==true)thermalSamples++;
   if(!changed&&prevThermal&&s.Thermal.HasValue)thermalSec+=Math.Min(2,Math.Max(0,(s.At-last).TotalSeconds));
   prevThermal=s.Thermal==true;last=s.At;
   whea=Math.Max(0,feed.Whea-w0);displays=Math.Max(0,feed.Display-d0);
   var a=Data.Alarm();
   if(a!=null){alerts++;notice=Lang.T(a.Title,language)+" — "+Lang.T(a.Detail,language);}
   string comment=a!=null?Lang.T(a.Detail,language):whea+displays>0?feed.LastFor(language):"";
   if(changed&&s.GpuName!="GPU")comment+=(comment==""?"":"  ·  ")+"GPU  "+s.GpuName+(s.Shared?"  ·  "+Lang.T("Общая память GPU",language):"");
   string status=a!=null?Lang.T(a.Title,language):whea+displays>0?Lang.T("События Windows",language):
    !History.Complete(s,available)?Lang.T("Неполные данные",language):!Data.TemperaturesReady()?Lang.T("Сбор данных",language):Lang.T(s.TemperatureOnly?"Нагрев в норме":"В норме",language);
   if(Game.Work!=null){
    csv.WriteLine(String.Join(";",s.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff"),
     Num(Game.Work.Ram),Num(Game.Work.Cpu),Num(s.Ram),Num(s.RamPct),
     Num(s.CpuTemp),Num(s.Hot),Num(s.CpuLoad),Num(s.CpuPower),Num(s.CpuMHz),
     Num(s.Gpu),Num(s.GpuLoad),Num(s.GpuPower),Num(s.GpuMHz),Num(s.Fan),Num(s.Vram),Num(s.VramPct),
     s.Thermal.HasValue?(s.Thermal.Value?"1":"0"):"",available?whea.ToString():"",available?displays.ToString():"",
     Q(status),Q(comment)));
   }else csv.WriteLine(String.Join(";",s.At.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss.fff"),fps?Num(s.Fps):"",fps?Num(s.Low):"",fps?Num(s.Ms):"",Num(s.CpuTemp),Num(s.Hot),Num(s.CpuLoad),Num(s.CpuPower),Num(s.CpuMHz),Num(s.Gpu),Num(s.GpuLoad),Num(s.GpuPower),Num(s.GpuMHz),Num(s.Fan),Num(s.Vram),Num(s.VramPct),Num(s.Ram),Num(s.RamPct),s.Thermal.HasValue?(s.Thermal.Value?"1":"0"):"",available?whea.ToString():"",available?displays.ToString():"",Q(status),Q(comment),fps?Num(s.P1):"",fps?Num(s.LowByTime):"",fps?Num(s.Worst):"",fps?s.Frames.ToString():"",fps?s.SlowFrames.ToString():""));
   if(count%5==1)csv.Flush();
   if(Pending==null?count%60==1:s.At>=Pending.RetryAt)Summarize(Lang.T("Запись продолжается",language));
  }
  string Reading(double value,string unit){return (double.IsNaN(value)?"—":Num(value))+" "+unit;}
  string MinimumDetails(Sample s){
   return Lang.T("Минимум по секундным замерам",language)+"  "+Num(s.Fps)+" FPS    ·    "+
    s.At.ToLocalTime().ToString("HH:mm:ss",CultureInfo.InvariantCulture)+Environment.NewLine+
    "CPU  "+Reading(s.CpuLoad,"%")+"  /  "+Reading(s.CpuTemp,"°C")+"    ·    "+
    "GPU  "+Reading(s.GpuLoad,"%")+"  /  "+Reading(s.Gpu,"°C")+"    ·    "+
    (s.Shared?Lang.T("Общая память GPU",language):"VRAM")+"  "+Reading(s.Vram,Lang.T("ГиБ",language));
  }
  string Coverage(int known){return known==count?"":Lang.T("    ·    данные за ",language)+known+Lang.T(" из ",language)+count+Lang.T(" замеров",language);}
  string Peak(int i,string unit){return double.IsNaN(Data.Peaks[i])?Lang.T("нет данных",language):Num(Data.Peaks[i])+" "+unit;}
  void Summarize(string title){
   var t=new StringBuilder();
   t.AppendLine(Game.Name).AppendLine(title);
   if(adapters.Count>0)t.AppendLine("GPU  "+String.Join("  /  ",adapters));
   t.AppendLine(Lang.T("Начало наблюдения  ",language)+Data.Started.ToLocalTime().ToString(language==0?"dd.MM.yyyy HH:mm:ss":"yyyy-MM-dd HH:mm:ss"));
   t.AppendLine(Lang.T("Последняя запись   ",language)+last.ToLocalTime().ToString(language==0?"dd.MM.yyyy HH:mm:ss":"yyyy-MM-dd HH:mm:ss"));
   t.AppendLine(Lang.T("Замеров  ",language)+count+Lang.T("     ·     с температурой CPU  ",language)+hasCpu+Lang.T("     ·     с температурой GPU  ",language)+hasGpu).AppendLine();
   t.AppendLine(Lang.T("CPU    пик  ",language)+Peak(0,"°C")+Lang.T("    средняя  ",language)+(hasCpu>0?Num(csum/hasCpu)+" °C":Lang.T("нет данных",language)));
   if(Game.Work!=null){
    string na=Lang.T("нет данных",language);
    t.AppendLine((language==0?"Пик ОЗУ процесса":language==1?"Peak process RAM":"进程内存峰值")+"  "+
     (double.IsNaN(Game.Work.Peak)?na:Num(Game.Work.Peak)+" "+Lang.T("ГиБ",language)));
    t.AppendLine((language==0?"Пик CPU процесса":language==1?"Peak process CPU":"进程 CPU 峰值")+"  "+
     (double.IsNaN(Game.Work.PeakCpu)?na:Num(Game.Work.PeakCpu)+" %"));
   }else t.AppendLine(fpsCount>0?Lang.T("FPS    среднее по замерам  ",language)+Num(fpsSum/fpsCount)+Lang.T("    пик  ",language)+Num(fpsMax)+Lang.T("    замеров  ",language)+fpsCount:Lang.T("FPS    нет данных",language));
   t.AppendLine(Lang.T("GPU    пик  ",language)+Peak(1,"°C")+Lang.T("    средняя  ",language)+(hasGpu>0?Num(gsum/hasGpu)+" °C":Lang.T("нет данных",language)));
   t.AppendLine(Lang.T("ОЗУ    пик  ",language)+Peak(2,Lang.T("ГиБ",language))+Lang.T("     ·     VRAM    пик  ",language)+Peak(5,Lang.T("ГиБ",language)));
   t.AppendLine(Lang.T("Тепловой троттлинг GPU    ",language)+(thermalKnown==0?Lang.T("нет данных",language):
    Data.Trips+Lang.T(" эп.    ~",language)+Num(thermalSec)+Lang.T(" с    (",language)+thermalSamples+Lang.T(" зам.)",language)+Coverage(thermalKnown)));
   t.AppendLine("WHEA    "+(eventsKnown==0?Lang.T("нет данных",language):whea.ToString())+Lang.T("     ·     Сбросы видеодрайвера    ",language)+
    (eventsKnown==0?Lang.T("нет данных",language):displays+Coverage(eventsKnown)));
   t.AppendLine(Lang.T("Замеров с предупреждениями по датчикам    ",language)+alerts);
   if(notice!="")t.AppendLine(Lang.T("Последнее предупреждение    ",language)+notice);
   if(minimumDetails!=null)t.AppendLine().AppendLine(minimumDetails)
    .AppendLine(Lang.T("В замеры могут попасть меню и загрузочные экраны.",language));
   t.AppendLine().AppendLine(Lang.T("Пустые поля CSV означают, что показания недоступны. Учитывается только время наблюдения.",language));
   var summary=new PendingSummary(FileBase+".txt",t.ToString());
   Pending=summary.TryWrite(last)?null:summary;
  }
  public void Dispose(){try{csv.Dispose();}finally{if(count>0)Summarize(Lang.T("Запись завершена",language));}}
 }
 internal sealed class Recorder:IDisposable {
  public static readonly string Folder=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Logs");
  readonly GameScan scan=new GameScan();
  sealed class Session {
   public Game Game;public DateTime RetryAt;
   public GameLog Log;
  }
  readonly Dictionary<uint,Session> sessions=new Dictionary<uint,Session>();
  readonly List<PendingSummary> pending=new List<PendingSummary>();
  readonly string folder;
  public Recorder():this(Folder){}
  internal Recorder(string dir){folder=dir;}
  public volatile string Name="",Error="";
  public volatile bool PrimaryRecording;
  public volatile uint FirstId,FrameTarget;
  public volatile string FirstFile="";
  public DateTime Since;
  public void SampleGames(Sample s,EventLogFeed events){
   List<Game> list;
   try{list=scan.Read();}catch{list=null;}
   if(list==null){Since=DateTime.MinValue;PrimaryRecording=false;Error=Lang.T("Нет списка игр");return;}
   Record(s,events,list);
  }
  bool Finish(Session session,DateTime closedAt){
   var log=session.Log;session.Log=null;
   if(log==null)return true;
   try{log.Dispose();return true;}
   catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   finally{
    if(log.Pending!=null){
     log.Pending.RetryAt=closedAt.AddSeconds(10);
     pending.Add(log.Pending);
    }
   }
   return false;
  }
  void RetrySummaries(DateTime now){
   for(int i=pending.Count-1;i>=0;i--){
    var file=pending[i];
    if(file.RetryAt<=now&&(file.TryWrite(now)||file.Attempts>=7))pending.RemoveAt(i);
   }
  }
  bool Write(Session session,Sample s,EventLogFeed events){
   if(s.At<session.RetryAt)return false;
   try{
    if(session.Log==null)session.Log=new GameLog(session.Game,folder,events,s);
    session.Log.Append(s,events);return true;
   }catch(IOException){}catch(UnauthorizedAccessException){}catch(System.Security.SecurityException){}
   catch(ArgumentException){}catch(NotSupportedException){}
   Finish(session,s.At);session.RetryAt=s.At.AddSeconds(10);return false;
  }
  // Prefer a running game. Among work apps keep the current process unless
  // another is substantially busier. This avoids switching on every sample.
  bool Prefer(Session candidate,Session current){
   if(current==null)return true;
   WorkMeter a=candidate.Game.Work,b=current.Game.Work;
   if(a==null||b==null)return a==null&&b!=null;
   double ac=double.IsNaN(a.Cpu)?0:a.Cpu,bc=double.IsNaN(b.Cpu)?0:b.Cpu;
   if(Math.Abs(ac-bc)>=4)return ac>bc;
   double am=double.IsNaN(a.Ram)?0:a.Ram,bm=double.IsNaN(b.Ram)?0:b.Ram;
   if(Math.Abs(am-bm)>.5)return am>bm;
   return candidate.Game.Id==FirstId;
  }
  internal void Record(Sample s,EventLogFeed events,List<Game> list){
   // FPS targeting follows detected processes even if a log cannot be opened.
   var found=new HashSet<uint>();
   Session first=null;
   List<Session> replaced=null;
   foreach(var game in list){
    if(!found.Add(game.Id))continue;
    Session session;
    if(!sessions.TryGetValue(game.Id,out session)||session.Game.File!=game.File||(session.Game.Work==null)!=(game.Work==null)){
     if(session!=null){
      if(replaced==null)replaced=new List<Session>();
      replaced.Add(session);
     }
     session=new Session{Game=game};sessions[game.Id]=session;
    }
    if(session.Game.Work!=null)session.Game.Work.Poll(game.Id);
    if(Prefer(session,first))first=session;
   }
   FirstFile=first==null?"":first.Game.File;
   FirstId=first==null?0:first.Game.Id;
   WorkMeter work=first==null?null:first.Game.Work;
   FrameTarget=work==null?FirstId:0;
   s.WorkPid=work==null?0:FirstId;
   s.WorkRam=work==null?double.NaN:work.Ram;s.WorkPeak=work==null?double.NaN:work.Peak;
   s.WorkCpu=work==null?double.NaN:work.Cpu;s.WorkPeakCpu=work==null?double.NaN:work.PeakCpu;
   Name=first==null?"":first.Game.Name+(found.Count>1?"  +"+(found.Count-1):"");
   RetrySummaries(s.At);
   bool csvError=false,summaryError=false,primaryOk=false;
   if(replaced!=null)foreach(var old in replaced)if(!Finish(old,s.At))csvError=true;
   if(found.Count!=sessions.Count)foreach(uint id in new List<uint>(sessions.Keys)){
    if(found.Contains(id))continue;
    var old=sessions[id];sessions.Remove(id);
    if(!Finish(old,s.At))csvError=true;
   }
   foreach(var game in list){
    if(!found.Remove(game.Id))continue;
    var session=sessions[game.Id];
    if(!Write(session,s,events))csvError=true;
    else{
     if(session==first)primaryOk=true;
     if(session.Log.Pending!=null)summaryError=true;
    }
   }
   // Count from the first sample in this CSV, including after a write retry.
   Since=primaryOk?first.Log.Data.Started:DateTime.MinValue;
   PrimaryRecording=primaryOk;
   Error=csvError?(primaryOk?Lang.T("Сбой записи другого лога"):Lang.T("Ошибка CSV")):summaryError||pending.Count>0?Lang.T("Сводка отложена"):"";
  }
  public void Dispose(){
   foreach(var file in pending)file.TryWrite(DateTime.UtcNow);
   foreach(var session in sessions.Values)Finish(session,DateTime.UtcNow);
   sessions.Clear();pending.Clear();
   Since=DateTime.MinValue;FirstId=FrameTarget=0;PrimaryRecording=false;Name=FirstFile=Error="";
  }
 }
}
