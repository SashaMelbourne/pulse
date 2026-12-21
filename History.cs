using System;
using System.Collections.Generic;
using System.Diagnostics;
namespace Pulse {
 internal enum Tone{Good,Info,Warn,Bad}
 internal class State {
  public string Title,Detail;
  public Tone Tone;
  public State(Tone tone,string title,string text){Tone=tone;Title=title;Detail=text;}
 }
 internal sealed class History {
  public readonly List<Sample> Items=new List<Sample>();
  public readonly double[] Peaks={double.NaN,double.NaN,double.NaN,double.NaN,double.NaN,double.NaN};
  public bool Aggregate;
  public int Trips;
  public DateTime Started=DateTime.UtcNow;
  public DateTime LastAlarm;
  public string LastMessage="";
  public Sample Now {get{return Items.Count>0?Items[Items.Count-1]:new Sample();}}
  public static double Value(Sample s,int idx){
   switch(idx){case 0:return s.CpuTemp;case 1:return s.Gpu;case 2:return s.Ram;case 3:return s.CpuLoad;case 4:return s.GpuLoad;default:return s.Vram;}
  }
  public void Clear(){Items.Clear();for(int i=0;i<6;i++)Peaks[i]=double.NaN;Trips=0;Started=DateTime.UtcNow;LastMessage="";LastAlarm=DateTime.MinValue;}
  public void Add(Sample s){
   if(s==null)return;
   if(Items.Count>0&&s.At<=Now.At)Items.Clear();
   if(Items.Count>0&&Now.AdapterId!=s.AdapterId){
    if(!Aggregate){Peaks[1]=Peaks[4]=Peaks[5]=double.NaN;Trips=0;}
    LastAlarm=DateTime.MinValue;LastMessage="";
   }
   if(s.Thermal==true&&(Items.Count==0||Now.AdapterId!=s.AdapterId||Now.Thermal!=true))Trips++;
   Items.Add(s);
   if(Items.Count>925)Items.RemoveRange(0,Items.Count-925);
   for(int i=0;i<6;i++){double v=Value(s,i);if(!double.IsNaN(v)&&(double.IsNaN(Peaks[i])||Peaks[i]<v))Peaks[i]=v;}
   var a=Alarm();
   if(a!=null){LastAlarm=s.At;LastMessage=a.Detail;}
  }
  bool Sustained(int seconds,Func<Sample,bool> test){
   var end=Now.At;var prev=end;
   for(int i=Items.Count-1;i>=0;i--){
    var s=Items[i];
    if((prev-s.At).TotalSeconds>2.5||!test(s))return false;
    if((end-s.At).TotalSeconds>=seconds-0.1)return true;
    prev=s.At;
   }
   return false;
  }
  public State Alarm(){
   if(Items.Count==0)return null;
   Sample z=Now;
   if(z.Thermal==true)return new State(Tone.Bad,"GPU снизил частоту","Видеокарта замедлилась из-за нагрева");
   if(z.CpuTemp>=100||z.Hot>=100||Sustained(3,s=>s.CpuTemp>=97||s.Hot>=97))return new State(Tone.Bad,"Горячий CPU","Температура у предела. Проверь охлаждение");
   if(Sustained(3,s=>s.AdapterId==z.AdapterId&&s.Gpu>=s.GpuLimit))return new State(Tone.Bad,"Горячий GPU","Достигнут температурный порог GPU");
   if(Sustained(5,s=>s.CpuTemp>=90||s.Hot>=90))return new State(Tone.Warn,"Нагрев CPU","90 °C и выше дольше пяти секунд");
   if(Sustained(5,s=>s.AdapterId==z.AdapterId&&s.Gpu>=s.GpuLimit-4))return new State(Tone.Warn,"Нагрев GPU","Осталось 4 °C или меньше до порога");
   if(Sustained(10,s=>s.RamPct>=95))return new State(Tone.Warn,"Мало ОЗУ","Занято 95 % или больше оперативной памяти");
   if(Sustained(10,s=>s.AdapterId==z.AdapterId&&s.VramPct>=95))return new State(Tone.Warn,"Мало VRAM","Занято 95 % или больше видеопамяти");
   return null;
  }
  internal static bool Complete(Sample s,bool eventsAvailable){
   return !double.IsNaN(s.CpuTemp)&&!double.IsNaN(s.Gpu)&&!double.IsNaN(s.Ram)&&
    !double.IsNaN(s.Vram)&&(s.Thermal.HasValue||s.TemperatureOnly)&&eventsAvailable;
  }
  internal bool TemperaturesReady(){
   if(Items.Count<4)return false;
   for(int i=Items.Count-4;i<Items.Count;i++){
    var s=Items[i];
    if(s.AdapterId!=Now.AdapterId||double.IsNaN(s.CpuTemp)||double.IsNaN(s.Gpu))return false;
    if(i>Items.Count-4&&(s.At-Items[i-1].At).TotalSeconds>2.5)return false;
   }
   return true;
  }
  public State Summary(EventLogFeed log,bool stale){
   if(stale)return new State(Tone.Warn,Lang.T("Нет данных"),Lang.T("Показания устарели. Жду датчики"));
   if(Items.Count==0)return new State(Tone.Info,Lang.T("Запуск"),Lang.T("Подключаю датчики"));
   var a=Alarm();if(a!=null)return new State(a.Tone,Lang.T(a.Title),Lang.T(a.Detail));
   if(log.Whea>0)return new State(Tone.Warn,log.HardErrors>0?Lang.T("Аппаратная ошибка"):Lang.T("Сигнал Windows"),
    Lang.T("События оборудования за сеанс  ")+log.Whea);
   if(log.Display>0)return new State(Tone.Warn,Lang.T("Сброс видеодрайвера"),Lang.T("Сбросов за сеанс  ")+log.Display);
   Sample z=Now;
   if(double.IsNaN(z.Gpu)&&!double.IsNaN(z.GpuLoad))return new State(Tone.Info,Lang.T("Датчик GPU"),Lang.T("Драйвер не передаёт температуру  ·  F1"));
   if(double.IsNaN(z.Gpu))return new State(Tone.Warn,Lang.T("Нет данных GPU"),Lang.T("Проверь драйвер GPU  ·  F1"));
   if(double.IsNaN(z.CpuTemp))return new State(Tone.Info,Lang.T("Датчик CPU"),z.CpuState==CpuLink.SettingUp?Lang.T("Ожидаю разрешения Windows"):z.CpuState==CpuLink.Connecting||z.CpuState==CpuLink.Reconnecting?Lang.T("Подключаю датчики"):z.CpuState==CpuLink.Empty?Lang.T("Нет показаний процессора"):Lang.T("Нажми «Подключить» в блоке процессора"));
   if(!Complete(z,log.Available))return new State(Tone.Info,Lang.T("Неполные данные"),Lang.T("Часть показателей недоступна"));
   if((z.At-LastAlarm).TotalSeconds<15)return new State(Tone.Info,Lang.T("Наблюдение"),Lang.T("Недавнее предупреждение. Нажми для деталей"));
   if(!TemperaturesReady())return new State(Tone.Info,Lang.T("Сбор данных"),Lang.T("Проверяю показания датчиков"));
   if(z.TemperatureOnly)return new State(Tone.Good,Lang.T("Нагрев в норме"),Lang.T("Данных о троттлинге GPU нет"));
   return new State(Tone.Good,Lang.T("Всё в норме"),Lang.T("Температуры в норме, ошибок не видно"));
  }
 }
}
