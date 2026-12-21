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
    if(i==4)Check(status.Title==(cpu?"Датчик CPU":"Нет данных GPU"),"missing sensor");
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
   Check(rec.FirstId==1&&rec.Since==zero&&rec.Error=="Ошибка CSV"&&!rec.PrimaryRecording,"recording failed but active PID kept");
   File.Delete(blocked);
   games.Insert(0,b);rec.Record(S(1),events,games);
   Check(rec.FirstId==2&&rec.PrimaryRecording&&rec.Error!=""&&Directory.GetFiles(blocked,"*.csv").Length==1,"second can record while first retries");
   rec.Record(S(10),events,games);
   Check(rec.Error==""&&Directory.GetFiles(blocked,"*.csv").Length==2,"per-PID retry");
   games.RemoveAt(0);rec.Record(S(11),events,games);
   Check(rec.FirstId==1&&rec.Since==zero,"timer preserved across retry");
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
 [STAThread]static int Main(){
  try{
   var folder=Directory.CreateDirectory(Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"recording-"+Guid.NewGuid().ToString("N"))).FullName;
   using(var feed=new Feed()){
    var events=feed.Events;events.Reset();events.Available=true;
    HistoryChecks(events);Logs(folder,events);Coverage(folder,events);Snapshots(folder,feed);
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
