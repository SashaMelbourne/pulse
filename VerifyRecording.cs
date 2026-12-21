using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Collections.Generic;
using Pulse;

class VerifyRecording {
 static readonly DateTime zero=new DateTime(2026,1,1,0,0,0,DateTimeKind.Utc);
 static Sample S(double t){
  return new Sample{At=zero.AddSeconds(t),Cpu=55,Gpu=50,Thermal=false,Vram=4,VramTotal=12,Ram=10,RamTotal=32,
   CpuLoad=20,GpuLoad=90,Fps=118,Ms=8.47,Low=90,FpsPid=1};
 }
 static void Check(bool success,string label){if(!success)throw new Exception(label);}
 static void HistoryChecks(EventLogFeed events){
  foreach(bool cpu in new[]{true,false}){
   var history=new History();
   for(int i=0;i<9;i++){
    var s=S(i);
    if(i==4){if(cpu)s.Cpu=double.NaN;else s.Gpu=double.NaN;}
    history.Add(s);
    var status=history.Summary(events,false);
    Check((status.Tone==Tone.Good)==(i==3||i==8),"unstable state after sample "+i);
    if(i==4)Check(status.Title==(cpu?"Датчик CPU":"Датчик GPU"),"missing sensor");
   }
   history.Add(S(10.5));Check(history.Summary(events,false).Tone==Tone.Good,"2.5 s boundary");
   for(int i=0;i<4;i++){
    history.Add(S(350+i));Check((history.Summary(events,false).Tone==Tone.Good)==(i==3),"resume "+i);
   }
   var alarm=S(500);alarm.Cpu=100;history.Add(alarm);
   Check(history.Summary(events,false).Tone==Tone.Bad,"immediate alarm after gap");
  }
  Console.WriteLine("PASS four consecutive CPU/GPU samples, resume, immediate alarm");
 }
 static void Logs(string folder,EventLogFeed events){
  var a=new Game(1,"First","First.exe");var b=new Game(2,"Second","Second.exe");
  var games=new List<Game>{a,b};
  using(var rec=new Recorder(folder)){
   rec.Record(S(0),events,games);
   string first=Directory.GetFiles(folder,"*First_1.txt").Single();
   using(var hold=File.Open(first,FileMode.Open,FileAccess.Read,FileShare.Read)){
    for(int k=1;k<=60;k++)rec.Record(S(k),events,games);
    Check(rec.PrimaryRecording&&rec.FirstId==1&&rec.Name=="First  +1"&&rec.Error=="Сводка отложена","active despite locked summary");
    games.RemoveAt(0);rec.Record(S(61),events,games);
    Check(rec.PrimaryRecording&&rec.FirstId==2&&rec.FirstFile=="Second.exe"&&rec.Name=="Second"&&rec.Since==zero,"switch to second");
   }
   rec.Record(S(70),events,games);
   Check(rec.Error!=""&&!File.ReadAllText(first).Contains("Запись завершена"),"retry timer measured from close");
   rec.Record(S(71),events,games);
   Check(rec.Error==""&&File.ReadAllText(first).Contains("Запись завершена"),"final TXT retry");
   games.Clear();rec.Record(S(72),events,games);
   Check(!rec.PrimaryRecording&&rec.FirstId==0&&rec.Name==""&&rec.FirstFile==""&&rec.Since==DateTime.MinValue,"exit reset");
   Check(File.ReadAllLines(Path.ChangeExtension(first,"csv")).Length==62,"first CSV complete");
   Check(File.ReadAllLines(Directory.GetFiles(folder,"*Second_2.csv").Single()).Length==65,"second CSV complete");
  }
  string blocked=Path.Combine(folder,"blocked");
  File.WriteAllText(blocked,"test");
  using(var rec=new Recorder(blocked)){
   games.Add(a);rec.Record(S(0),events,games);
   Check(rec.FirstId==1&&rec.Since==DateTime.MinValue&&rec.Error=="Ошибка CSV"&&!rec.PrimaryRecording,"recording failed but active PID kept without timer");
   File.Delete(blocked);
   games.Insert(0,b);rec.Record(S(1),events,games);
   Check(rec.FirstId==2&&rec.PrimaryRecording&&rec.Since==zero.AddSeconds(1)&&rec.Error!=""&&Directory.GetFiles(blocked,"*.csv").Length==1,"second can record while first retries");
   rec.Record(S(10),events,games);
   Check(rec.Error==""&&Directory.GetFiles(blocked,"*.csv").Length==2,"per-PID retry");
   games.RemoveAt(0);rec.Record(S(11),events,games);
   Check(rec.PrimaryRecording&&rec.FirstId==1&&rec.Since==zero.AddSeconds(10),"timer starts with first successful write");
   rec.Record(S(15),events,games);
   Check(rec.FirstId==1&&rec.Since==zero.AddSeconds(10),"timer stable after retry");
  }
  Console.WriteLine("PASS locked TXT at sample 61, two concurrent CSVs, active PID/timer, isolated retry");
 }
 static void Coverage(string folder,EventLogFeed events){
  string file;
  events.Whea=2;events.Display=1;events.Last="Before the game";
  using(var log=new GameLog(new Game(3,"Coverage","Coverage.exe"),folder,events,S(0))){
   file=log.FileBase;
   for(int i=0;i<4;i++)log.Append(S(i),events);
   using(var hold=File.Open(file+".txt",FileMode.Open,FileAccess.Read,FileShare.Read)){
    for(int i=4;i<=60;i++)log.Append(S(i),events);
   }
   Check(log.Pending!=null,"missing pending TXT");
   var v=S(61);v.Vram=double.NaN;log.Append(v,events);
   Check(log.Pending!=null&&log.Data.Summary(events,false).Title=="Сигнал Windows","dashboard keeps pre-game alert");
   events.Whea=0;events.Display=0;
   Check(log.Data.Summary(events,false).Title=="Неполные данные","missing VRAM");
   var m=S(70);m.Ram=double.NaN;log.Append(m,events);
   Check(log.Pending==null&&File.ReadAllText(file+".txt").Contains("Запись продолжается"),"active TXT retry");
   var u=S(71);u.Thermal=null;events.Available=false;log.Append(u,events);
  }
  var csv=File.ReadAllLines(file+".csv");
  Check(csv.All(line=>line.Split(';').Length==28),"CSV column count");
  Check(csv[4].Split(';')[21]=="\"В норме\""&&!csv[4].Contains("Before the game"),"no pre-game events in CSV");
  Check(csv.Skip(62).All(line=>line.Split(';')[21]=="\"Неполные данные\""),"missing RAM, VRAM and telemetry in CSV");
  var txt=File.ReadAllText(file+".txt");
  Check(txt.Contains("WHEA    0")&&txt.Split(new[]{"63 из 64"},StringSplitOptions.None).Length==3,"partial event and thermal coverage");
  using(var none=new GameLog(new Game(4,"None","None.exe"),folder,events,S(0))){
   var u=S(0);u.Thermal=null;none.Append(u,events);
   txt=File.ReadAllText(none.FileBase+".txt");
   Check(txt.Contains("троттлинг GPU    нет данных")&&txt.Contains("WHEA    нет данных")&&txt.Contains("видеодрайвера    нет данных"),"unavailable counters");
  }
  events.Available=true;events.Reset();
  Console.WriteLine("PASS 28 CSV columns, missing metrics, unknown vs zero and partial coverage, game-scoped events");
 }
 static void MinimumFps(string folder,EventLogFeed events){
  int saved=Lang.Index;
  try{
   for(int lang=0;lang<3;lang++){
    Lang.Index=lang;
    string label=new[]{"Минимум по секундным замерам","Lowest one-second sample","最低单秒帧率"}[lang];
    string file;
    using(var log=new GameLog(new Game(1,"Minimum"+lang,"Game.exe"),folder,events,S(0))){
     file=log.FileBase;Lang.Index=(lang+1)%3;
     var other=S(0);other.FpsPid=2;other.Fps=2;log.Append(other,events);
     Check(!File.ReadAllText(file+".txt").Contains(label),"no minimum for a different game");
     var unavailable=S(1);unavailable.Fps=double.NaN;log.Append(unavailable,events);
     log.Append(S(2),events);
     var low=S(3);low.Fps=39.5;low.CpuLoad=41;low.GpuLoad=98;low.Cpu=double.NaN;low.Hot=72;
     low.Gpu=lang==2?double.NaN:69;low.Shared=lang==2;low.Vram=6.25;
     log.Append(low,events);low.Fps=double.NaN;low.FpsPid=0;
     var tie=S(4);tie.Fps=39.5;log.Append(tie,events);
     if(lang==0)for(int i=5;i<940;i++)log.Append(S(i),events);
    }
    string txt=File.ReadAllText(file+".txt");
    string at=zero.AddSeconds(3).ToLocalTime().ToString("HH:mm:ss",System.Globalization.CultureInfo.InvariantCulture);
    Check(txt.Contains(label+"  "+(lang==0?"39,5":"39.5")+" FPS    ·    "+at),"first minimum retained beyond history in recording language");
    Check(txt.Contains("CPU  41 %  /  72 °C")&&txt.Contains("GPU  98 %  /  "+(lang==2?"—":"69")+" °C"),"minimum sample CPU and GPU");
    Check(txt.Contains(new[]{"VRAM  6,25 ГиБ","VRAM  6.25 GiB","共享显存  6.25 GiB"}[lang]),"minimum sample memory");
    Check(txt.Contains(new[]{"загрузочные экраны","loading screens","加载画面"}[lang]),"menu and loading caveat");
   }
  }finally{Lang.Index=saved;}
  Console.WriteLine("PASS per-game minimum FPS, local time, context, ties, missing sensors and recording language");
 }
 static void Snapshots(string folder,Feed feed){
  var panel=new PanelView{Live=feed};
  panel.History.Add(S(0));panel.Measure(new Size(720,450));panel.Arrange(new Rect(0,0,720,450));panel.UpdateLayout();
  panel.SaveSnapshot(folder,zero);
  string first=Directory.GetFiles(folder,"*.png").Single();
  using(var hold=File.Open(first,FileMode.Open,FileAccess.Read,FileShare.Read)){
   panel.SaveSnapshot(folder,zero);panel.SaveSnapshot(folder,zero.AddMilliseconds(10));
  }
  string preview=Path.Combine(folder,"preview.png");
  File.WriteAllText(preview,"replace me");panel.SaveImage(preview);
  var images=Directory.GetFiles(folder,"*.png");
  Check(images.Length==4&&images.All(p=>File.ReadAllBytes(p)[0]==137),"manual snapshot collision");
  Console.WriteLine("PASS unique snapshots at identical timestamp and preview replacement");
 }
 static void PathChecks(string root,EventLogFeed events){
  int saved=Lang.Index;
  try{for(int i=0;i<3;i++){
   Lang.Index=i;
   Check(Path.GetFileName(Recorder.Folder)=="Logs"&&Path.GetFileName(PanelView.SnapshotDirectory)=="Screenshots","fixed directories");
   string title=new[]{"Моя игра","My Game","游戏"}[i];
   var game=new Game((uint)(25+i),title,i==2?"游戏.exe":"MyGame.exe");
   string path;
   using(var log=new GameLog(game,root,events,S(0))){path=log.FileBase;log.Append(S(1),events);}
   Check(Path.GetFileName(path).All(c=>c<128)&&File.Exists(path+".csv"),"ASCII filename");
   Check(File.ReadAllText(path+".txt").Contains(title),"original title in summary");
  }}finally{Lang.Index=saved;}
  Console.WriteLine("PASS ASCII paths and original display titles in all languages");
 }
 static void CatalogChecks(string root,EventLogFeed events){
  var scan=new GameScan(new string[0]);
  var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var aliases=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  string dir=Directory.CreateDirectory(Path.Combine(root,"catalog")).FullName;
  using(var log=new Recorder(dir)){
   uint id=300;
   foreach(var row in GameScan.Catalog()){
    Check(aliases.Add(row.Key),"duplicate "+row.Key);
    string name=scan.Match(row.Key.ToUpperInvariant(),"");
    Check(name==row.Value&&name==scan.Match(row.Key,@"D:\Custom\"+row.Key),"game alias "+row.Key);
    if(!names.Add(name))continue;
    var game=new Game(++id,name,row.Key);
    var s=S(id);s.FpsPid=id;s.Fps=123;s.Low=97;s.Ms=1000.0/123;
    log.Record(s,events,new List<Game>{game});
    Check(log.FirstId==id&&log.FirstFile==row.Key&&log.PrimaryRecording&&log.Name==name,"selected game "+name);
    log.Record(S(id+.5),events,new List<Game>());
   }
  }
  var files=Directory.GetFiles(dir,"*.csv");
  Check(aliases.Count==115&&names.Count==100&&files.Length==100&&Directory.GetFiles(dir,"*.txt").Length==100,"catalog size and logs");
  foreach(string path in files)Check(File.ReadAllLines(path)[1].Contains(";123;97;"),"FPS in "+path);
  foreach(string exe in new[]{"LariLauncher.exe","MarvelRivals_Launcher.exe","DayZUninstaller.exe","DayZServer_x64.exe","CrashReportClient.exe","EasyAntiCheat_EOS.exe","ffxivlauncher.exe","MHW_ModManager.exe","uplayinstaller.exe","Steam.exe","EpicGamesLauncher.exe"})
   Check(scan.Match(exe,@"D:\SteamApps\common\Title\"+exe)=="","helper "+exe);
  Check(scan.Match("bg3.exe",@"D:\SteamApps\common\Battle Grounds III\bg3.exe")=="Battle Grounds III","ambiguous bg3");
  Check(scan.Match("MonsterHunterWilds.exe",@"D:\Games\MonsterHunterWildsBenchmark\MonsterHunterWilds.exe")=="","benchmark");
  var custom=new GameScan(new[]{"HADES.exe=My Hades","VALHEIM.exe=","bg3=Custom"});
  Check(custom.Match("hades.exe","")=="My Hades"&&custom.Match("Valheim.exe","")==""&&custom.Match("bg3.exe","")=="Custom","override");
  Check(scan.Match("cs2.exe","")=="Counter-Strike 2"&&scan.Match("FortniteClient-Win64-Shipping.exe","")=="Fortnite","existing games");
  Console.WriteLine("PASS 100 titles, 115 EXEs, 100 simulated recordings with FPS, 11 helpers, collision handling and overrides");
 }

 static void GameWindowChecks(string folder,EventLogFeed events){
  foreach(string exe in new[]{"CoD.Exe","cod22-cod.exe","ModernWarfare.exe","BlackOpsColdWar.exe"})
   Check(GameWindow.Required(exe,"My custom title"),"custom title "+exe);
  Check(GameWindow.Required("other.exe","Call of Duty HQ"),"folder match");
  Check(!GameWindow.Required("cs2.exe","Counter-Strike 2"),"independent game");
  var regular=new GameScan(new string[0]);
  foreach(string exe in new[]{"codCrashHandler.exe","CODBrokerService.exe","CODSecureAttestationWizard.exe","ccsdownloader.exe"})
   Check(regular.Match(exe,@"D:\Games\Call of Duty\_retail_\"+exe)=="","CoD utility "+exe);

  uint pid;
  string file;
  using(var self=System.Diagnostics.Process.GetCurrentProcess()){
   pid=(uint)self.Id;file=Path.GetFileName(self.MainModule.FileName);
  }
  // Only the test process is mapped. No game, launcher or driver is started.
  string[] rules={file+"=Call of Duty"};
  var scan=new GameScan(rules);
  var gate=new GameWindow(pid);
  long second=System.Diagnostics.Stopwatch.Frequency;
  var win=new Window{Width=640,Height=360,WindowStyle=WindowStyle.None,ShowActivated=false,
   Opacity=0,ShowInTaskbar=true,Title=""};
  using(var rec=new Recorder(folder)){
    Func<int,List<Game>> own=t=>scan.Read(t*second).Where(g=>g.Id==pid).ToList();
   try{
    for(int i=0;i<3;i++){
     rec.Record(S(i),events,own(i));
     Check(!gate.Active(i*second)&&!rec.PrimaryRecording&&rec.FrameTarget==0&&rec.Name=="","shader preloading");
    }
    Check(Directory.GetFiles(folder).Length==0,"no shader log");
    win.Width=96;win.Height=64;win.Show();win.UpdateLayout();
    Check(!gate.Active(3*second)&&own(3).Count==0,"tiny helper window");
    win.Width=640;win.Height=360;win.UpdateLayout();
    var play=S(4);play.Fps=double.NaN;play.FpsPid=0;
    rec.Record(play,events,own(4));
    Check(gate.Active(4*second)&&rec.FirstId==pid&&rec.PrimaryRecording&&rec.FrameTarget==pid,"game window without FPS");
    Check(!new GameWindow(pid+1).Active(4*second),"unrelated window");
    win.WindowState=WindowState.Minimized;
    Check(gate.Active(20*second)&&new GameScan(rules).Read().Any(g=>g.Id==pid),"minimized on startup");
    rec.Record(S(20),events,own(20));
    win.WindowState=WindowState.Normal;win.Hide();
    Check(gate.Active(22*second),"brief display transition");
    rec.Record(S(22),events,own(22));
    win.Show();
    Check(gate.Active(23*second),"window returned");
    rec.Record(S(23),events,own(23));
    Check(rec.PrimaryRecording&&rec.Since==play.At&&Directory.GetFiles(folder,"*.csv").Length==1,"continuous recording");
    win.Close();
    Check(!new GameScan(rules).Read().Any(g=>g.Id==pid),"start Pulse after closing game");
    Check(!gate.Active(26*second),"orphan process timeout");
    rec.Record(S(26),events,own(26));
    Check(!rec.PrimaryRecording&&rec.FirstId==0&&rec.FrameTarget==0&&rec.Name=="","no stale REC or frame target");
   }finally{if(win.IsLoaded)win.Close();}
  }
  Console.WriteLine("PASS CoD shader preload, live window, minimize, window recreation, late launch and background exit");
 }

 static void WorkChecks(string root,EventLogFeed events){
  var scan=new GameScan(new string[0]);
  int products=0,files=0;
  using(var reader=new StreamReader(typeof(GameScan).Assembly.GetManifestResourceStream("Pulse.WorkApps"))){
   string line;
   while((line=reader.ReadLine())!=null){
    if(line.Length==0||line.StartsWith("#"))continue;
    var fields=line.Split('|');products++;
    foreach(string alias in fields[1].Split(',')){
     string file=alias+".exe";
     string path=@"D:\Applications\"+(fields.Length==3?fields[2]:"Portable")+"\\"+file;
     Check(scan.Match(file.ToUpperInvariant(),path)==fields[0],"work executable "+file);
     if(fields.Length==3)Check(scan.Match(file,"")==""&&scan.Match(file,@"D:\Unrelated\"+file)=="","work path "+file);
     files++;
    }
   }
  }
  Check(products==53&&files==79,"work catalog size");
  Console.WriteLine("PASS {0} work products and renderers, {1} executables and path guards",products,files);

  Check(scan.Match("CINEMA 4D.EXE","")=="Cinema 4D"&&scan.Match("Blender.exe","")=="Blender","3D editor detection");
  Check(scan.Match("AfterFX.exe","")=="After Effects"&&scan.Match("aerender.exe","").Contains("After Effects"),"After Effects and render process");
  Check(scan.Match("Commandline.exe",@"D:\Maxon\Cinema 4D 2026\Commandline.exe").Contains("Cinema 4D"),"Cinema 4D command-line render");
  foreach(var file in new[]{"Commandline.exe","Render.exe","AdobeIPCBroker.exe","Adobe Crash Reporter.exe","BlenderLauncher.exe","AfterFXHelper.exe","Unity Hub.exe"})
   Check(scan.Match(file,@"C:\Tools\"+file)=="","unexpected work process "+file);
  Check(new GameScan(new[]{"blender.exe="}).Match("BLENDER.EXE","")=="","work exclusion");

  uint pid;
  using(var self=System.Diagnostics.Process.GetCurrentProcess())pid=(uint)self.Id;
  var meter=new WorkMeter();
  meter.Poll(pid);Check(meter.Ram>0,"own process working set");
  meter.Poll(uint.MaxValue);
  Check(double.IsNaN(meter.Ram)&&double.IsNaN(meter.Cpu),"missing PID does not reuse stale readings");
  int original=Lang.Index;
  try{
   for(int lang=0;lang<3;lang++){
    Lang.Index=lang;
    string dir=Directory.CreateDirectory(Path.Combine(root,"work-"+lang)).FullName;
    var jobs=new List<Game>{new Game(pid,"Blender","blender.exe",true)};
    using(var rec=new Recorder(dir)){
     var a=S(0);rec.Record(a,events,jobs);
     Check(rec.PrimaryRecording&&rec.FirstId==pid&&rec.FrameTarget==0&&a.WorkPid==pid&&a.WorkRam>0,"work session start");
     var game=new Game(1,"Counter-Strike 2","cs2.exe");
     jobs.Add(game);
     var b=S(1);rec.Record(b,events,jobs);
     Check(rec.FirstId==game.Id&&rec.FrameTarget==game.Id&&b.WorkPid==0&&rec.Since==b.At,"game takes priority after editor");
     jobs.Reverse();
     var c=S(2);rec.Record(c,events,jobs);
     Check(rec.FrameTarget==game.Id&&c.WorkPid==0&&rec.Since==b.At,"game retains priority after list reorder");
     jobs.Remove(game);
     Lang.Index=(lang+1)%3;
     var d=S(3);rec.Record(d,events,jobs);
     Check(rec.FirstId==pid&&rec.FrameTarget==0&&d.WorkPid==pid&&rec.Since==a.At&&rec.PrimaryRecording,"resume original editor timer");
     Check(d.WorkRam>0&&d.WorkPeak>=d.WorkRam&&d.WorkPeak>=a.WorkRam&&d.WorkCpu>=0&&d.WorkPeakCpu>=d.WorkCpu&&d.WorkPeakCpu<=100,"work samples and peaks");
     jobs.Clear();
     var e=S(4);rec.Record(e,events,jobs);
     Check(!rec.PrimaryRecording&&rec.FirstId==0&&rec.FrameTarget==0&&e.WorkPid==0&&rec.Since==DateTime.MinValue,"work process exit");
    }
    string path=Directory.GetFiles(dir,"*Blender_*.csv").Single();
    var lines=File.ReadAllLines(path);
    string prefix=new[]{"Время;ОЗУ процесса ГиБ;CPU процесса %;","Time;Process RAM GiB;Process CPU %;","时间;进程内存 GiB;进程 CPU %;"}[lang];
    Check(lines.Length==5&&lines[0].StartsWith(prefix)&&!lines[0].Contains("FPS")&&lines.All(line=>line.Split(';').Length==22),"one uninterrupted localized work CSV");
    Check(lines.Skip(1).All(line=>line.Split(';')[1]!="")&&lines.Last().Split(';')[2]!="","process memory recorded throughout game, CPU after sampling");
    string text=File.ReadAllText(Path.ChangeExtension(path,"txt"));
    Check(!text.Contains("FPS")&&text.Contains(new[]{"Запись завершена","Recording finished","记录结束"}[lang]),"final work summary language");
    var gameCsv=File.ReadAllLines(Directory.GetFiles(dir,"*Counter-Strike*.csv").Single());
    Check(gameCsv.Length==3&&gameCsv.All(line=>line.Split(';').Length==28)&&gameCsv.Skip(1).All(line=>line.Split(';')[1]=="118"),"concurrent game FPS preserved");
   }
  }finally{Lang.Index=original;}
  Console.WriteLine("PASS work detection, render paths, missing PID, concurrent game priority, continuous work logs and three languages");
 }

 [STAThread]static int Main(){
  try{
   var folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"recording-"+Guid.NewGuid().ToString("N"))).FullName;
   using(var feed=new Feed()){
    var events=feed.Events;events.Reset();events.Available=true;
    GameWindowChecks(Directory.CreateDirectory(Path.Combine(folder,"windows")).FullName,events);
    MinimumFps(folder,events);
    PathChecks(Directory.CreateDirectory(Path.Combine(folder,"paths")).FullName,events);CatalogChecks(folder,events);WorkChecks(folder,events);HistoryChecks(events);Logs(folder,events);Coverage(folder,events);Snapshots(folder,feed);
    Check(Lang.Detect(System.Globalization.CultureInfo.GetCultureInfo("zh-CN"))==2&&Lang.Detect(System.Globalization.CultureInfo.GetCultureInfo("en-US"))==1&&Lang.Detect(System.Globalization.CultureInfo.GetCultureInfo("ru-RU"))==0,"UI culture");
    for(int n=0;n<3;n++){
     Lang.Index=n;events.Reset();events.Available=true;
     string path;
     using(var log=new GameLog(new Game((uint)(8+n),"Locale","Locale.exe"),folder,events,S(0))){
      path=log.FileBase;Lang.Index=(n+1)%3;
      var sample=S(1);sample.Cpu=100.25;log.Append(sample,events);
     }
     var lines=File.ReadAllLines(path+".csv");
     Check(lines[0].StartsWith(new[]{"Время;","Time;","时间;"}[n])&&lines[0].Split(';').Length==28&&lines[1].Split(';').Length==28,"localized CSV header");
     Check(lines[1].Contains(new[]{"Горячий CPU","CPU too hot","处理器过热"}[n])&&lines[1].Contains(n==0?"100,25":"100.25"),"recording language lock");
     Check(File.ReadAllText(path+".txt").Contains(new[]{"Запись завершена","Recording finished","记录结束"}[n]),"localized summary");
    }
    Lang.Index=0;Console.WriteLine("PASS RU, EN, zh-CN detection, logs, decimals and warning translations");
   }
   return 0;
  }catch(Exception e){Console.WriteLine(e);return 1;}
 }
}
