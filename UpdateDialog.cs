using System;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Pulse {
 internal sealed partial class MainWindow {
  readonly UpdatePrefs updatePrefs=new UpdatePrefs(Release.Root);
  readonly DispatcherTimer updateTimer=new DispatcherTimer(DispatcherPriority.Background);
  CancellationTokenSource background;
  bool updateOpen;
  bool Monitoring(){return feed.Games.FirstId!=0||feed.Games.PrimaryRecording;}
  void StartUpdateChecks(){
   panel.UpdateAvailable=updatePrefs.Latest!=null&&updatePrefs.Latest>Release.Current;
   updateTimer.Interval=TimeSpan.FromSeconds(20);
   updateTimer.Tick+=BackgroundCheck;updateTimer.Start();
  }
  void StopUpdateChecks(){
   updateTimer.Stop();
   if(background!=null)background.Cancel();
  }
  void Remember(Release release){
   updatePrefs.Latest=release.Version;updatePrefs.Checked=DateTime.UtcNow;updatePrefs.Save();
   panel.UpdateAvailable=release.Version>Release.Current;
   panel.InvalidateVisual();
  }
  async void BackgroundCheck(object sender,EventArgs e){
   updateTimer.Interval=TimeSpan.FromMinutes(10);
   if(updateOpen||background!=null||closing||Monitoring()||!updatePrefs.Due(DateTime.UtcNow))return;
   var request=background=new CancellationTokenSource();
   updatePrefs.Checked=DateTime.UtcNow;updatePrefs.Save();
   try{
    var release=await Task.Run(()=>Release.Check(Release.IsInstalled(Release.Root),request.Token));
    if(request.IsCancellationRequested||closing)return;
    Remember(release);
    if(panel.UpdateAvailable&&!Monitoring()&&WindowState!=WindowState.Minimized)
     Notify(Lang.T("Доступно обновление")+"  ·  "+release.Version+"  ·  U");
   }catch(Exception){/* Offline monitoring stays silent. The dialog offers a retry. */}
   finally{background=null;request.Dispose();}
  }
  void ShowUpdates(){
   if(updateOpen)return;
   updateOpen=true;
   if(background!=null)background.Cancel();
   try{
    var view=new UpdateDialog(this,panel.Palette==3||panel.Compact&&panel.Palette==0,updatePrefs,Remember,Monitoring);
    if(view.Show())Close();
   }finally{updateOpen=false;}
  }
 }

 internal sealed class UpdateDialog:PulseDialog {
  readonly TextBlock status,detail;
  readonly Button action;
  readonly CancellationTokenSource cancel=new CancellationTokenSource();
  readonly Func<bool> monitoring;
  readonly Action<Release> remember;
  readonly string installText=T("Обновить и перезапустить","Update and restart","更新并重启");
  Release release;
  bool restart;
  internal UpdateDialog(Window owner,bool dark,UpdatePrefs prefs,Action<Release> onChecked,Func<bool> busy)
   :base(owner,dark,Lang.T("Обновления")){
   monitoring=busy;remember=onChecked;
   var version=Text("Pulse  "+Release.Current,14,muted);
   body.Children.Add(version);
   status=Text("",19,ink,true);status.Margin=new Thickness(0,6,0,6);
   detail=Text("",14,muted);detail.MinHeight=44;
   body.Children.Add(status);body.Children.Add(detail);
   // Center the visible ink, compensating for the different ascents of Segoe UI and the CJK fallback.
   action=new Button{Foreground=dialog.Background,Background=ink,Height=42,FontSize=14,FontWeight=FontWeights.SemiBold,
    Padding=new Thickness(0,0,0,Lang.Index==2?0:4),
    Cursor=Cursors.Hand,Margin=new Thickness(0,13,0,19),Template=(ControlTemplate)dialog.Resources["action"]};
   action.Click+=delegate{if(release!=null&&release.Version>Release.Current)Install();else Check();};
   body.Children.Add(action);
   var box=new CheckBox{IsChecked=prefs.Enabled,Foreground=ink,FontSize=14,Template=(ControlTemplate)dialog.Resources["switch"],
    Content=Text(T("Проверять раз в сутки","Check once a day","每天检查一次"),14,ink),Cursor=Cursors.Hand};
   box.Click+=delegate{
    prefs.Enabled=box.IsChecked==true;
    if(!prefs.Save()){
     prefs.Enabled=!prefs.Enabled;box.IsChecked=prefs.Enabled;
     detail.Text=T("Не удалось сохранить выбор. Проверь права на папку Pulse.","Cannot save this setting. Check folder permissions.","无法保存设置，请检查文件夹权限。");
    }
   };
   var bottom=new DockPanel();
   var link=new Button{Content=T("Все версии ↗","Releases ↗","发行版本 ↗"),Template=(ControlTemplate)dialog.Resources["close"],
    Cursor=Cursors.Hand,Foreground=muted,FontSize=13,Height=32,Width=109};
   link.Click+=delegate{
    try{Process.Start(new ProcessStartInfo(Lang.Project+"/releases"){UseShellExecute=true});}
    catch(Exception){detail.Text=Lang.Project+"/releases";}
   };
   DockPanel.SetDock(link,Dock.Right);bottom.Children.Add(link);bottom.Children.Add(box);
   body.Children.Add(new Border{BorderBrush=rule,BorderThickness=new Thickness(0,1,0,0),Padding=new Thickness(0,9,0,2),Child=bottom});
   dialog.Loaded+=delegate{Check();};
   dialog.Closed+=delegate{cancel.Cancel();};
  }
  internal bool Show(){dialog.ShowDialog();return restart;}
  void State(string heading,string description,string command,bool enabled=true){
   status.Text=heading;detail.Text=description;action.Content=command;action.IsEnabled=enabled;
  }
  async void Check(){
   release=null;
   State(T("Проверяем версию…","Checking for updates…","正在检查更新…"),
    T("Ищем последний стабильный выпуск на GitHub.","Looking for the latest stable release on GitHub.","正在 GitHub 上查找最新稳定版本。"),
    T("Проверяем…","Checking…","正在检查…"),false);
   try{
    var found=await Task.Run(()=>Release.Check(Release.IsInstalled(Release.Root),cancel.Token));
    if(cancel.IsCancellationRequested)return;
    remember(found);Display(found);
   }catch(Exception){
    if(!cancel.IsCancellationRequested)State(T("Не удалось проверить версию","Could not check for updates","无法检查更新"),
     T("Проверь подключение или открой список версий на GitHub.","Check your connection or open Releases on GitHub.","请检查网络连接，或查看 GitHub 上的发行版本。"),
     T("Повторить","Try again","重试"));
   }
  }
  internal void Display(Release found){
   release=found;
   if(found.Version>Release.Current){
    State(Lang.T("Доступно обновление")+"  "+found.Version,
     T("Pulse сохранит настройки и логи и откроется снова после установки.",
       "Your settings and logs will be kept. Pulse will reopen after the update.","将保留设置和日志。更新完成后 Pulse 会自动重新打开。"),installText);
    if(monitoring())WaitForLog();
   }else{
    State(found.Version==Release.Current?T("Установлена последняя версия","Pulse is up to date","已是最新版本"):
      T("Установлена более новая версия","This build is newer","本机版本较新"),
     found.Version==Release.Current?T("Проверено в ","Checked at ","上次检查时间 ")+DateTime.Now.ToString("HH:mm"):
      T("Последний выпуск на GitHub","Latest release on GitHub","GitHub 最新版本")+"  ·  "+found.Version,
     T("Проверить ещё раз","Check again","重新检查"));
   }
  }
  void WaitForLog(){
   detail.Text=T("Идёт запись сеанса. Заверши игру или рабочую программу, затем нажми кнопку обновления.",
    "Recording a session. Close the game or monitored app, then try updating again.","正在记录会话。请退出游戏或被监测的程序，然后重试更新。");
   action.IsEnabled=true;action.Content=installText;
  }
  async void Install(){
   if(monitoring()){WaitForLog();return;}
   State(T("Загружаем Pulse","Downloading Pulse","正在下载 Pulse")+"  "+release.Version,
    T("До перезапуска можно отменить обновление, закрыв это окно.","Close this window to cancel before restart.","重启前可关闭此窗口取消更新。"),"0 %",false);
   try{
    bool committed=await ApplyUpdate.Start(release,cancel.Token,delegate(int pct){
     dialog.Dispatcher.BeginInvoke(new Action(delegate{
      if(!action.IsEnabled)action.Content=pct<100?pct+" %":T("Проверяем файлы…","Verifying files…","正在校验文件…");
     }));
    },()=>!cancel.IsCancellationRequested&&!monitoring());
    if(committed){restart=true;dialog.Close();}
    else if(!cancel.IsCancellationRequested)WaitForLog();
   }catch(Exception){
    if(cancel.IsCancellationRequested)return;
    release=null;
    State(T("Обновление не установлено","Update not installed","未安装更新"),
     T("Проверь подключение и доступ к папке Pulse. Текущая версия продолжает работать.",
     "Check your connection and folder permissions. The current version is still running.","请检查网络连接和文件夹权限。当前版本仍可使用。"),
     T("Повторить","Try again","重试"));
   }
  }
 }
}
