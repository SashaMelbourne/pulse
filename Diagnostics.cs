using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using Ellipse=System.Windows.Shapes.Ellipse;
using Microsoft.Win32;

namespace Pulse {
 internal sealed class Diagnostics:PulseDialog {
  readonly StackPanel rows=new StackPanel();
  readonly ComboBox gpu=new ComboBox();
  void Row(string name,string result,bool? found,string hint=null){
   var panel=new Grid{Margin=new Thickness(0,10,0,10)};
   panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(20)});
   panel.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(165)});
   panel.ColumnDefinitions.Add(new ColumnDefinition());
   Brush color=found==null?muted:found.Value?good:warn;
   panel.Children.Add(new Ellipse{Width=8,Height=8,Fill=color,HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Center});
   var label=Text(name,14,ink,true);Grid.SetColumn(label,1);panel.Children.Add(label);
   var reading=Text(result,14,found==false?warn:ink);
   reading.TextAlignment=TextAlignment.Right;Grid.SetColumn(reading,2);panel.Children.Add(reading);
   var line=new StackPanel();
   line.Children.Add(panel);
   if(!String.IsNullOrEmpty(hint)){
    var help=Text(hint,13,muted);help.Margin=new Thickness(20,-4,0,10);line.Children.Add(help);
   }
   rows.Children.Add(new Border{BorderBrush=rule,BorderThickness=new Thickness(0,1,0,0),Child=line});
  }
  static object Value(string key,string name){
   try{using(var r=Registry.LocalMachine.OpenSubKey(key))return r==null?null:r.GetValue(name,null,RegistryValueOptions.DoNotExpandEnvironmentNames);}
   catch(Exception){return null;}
  }
  void CheckPlatform(){
   int build=Environment.OSVersion.Version.Build;
   var arch=Value(@"SYSTEM\CurrentControlSet\Control\Session Manager\Environment","PROCESSOR_ARCHITECTURE") as string;
   bool x64=Environment.Is64BitOperatingSystem&&String.Equals(arch,"AMD64",StringComparison.OrdinalIgnoreCase);
   Row("Windows x64",(build>=22000?"Windows 11":"Windows")+"  ·  "+build+"  ·  "+(x64?"x64":arch??"—"),x64?true:(bool?)null,
    x64?null:T("Проверь архитектуру Windows.","Check the Windows architecture.","请检查 Windows 系统架构。"));
   int release=Value(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full","Release") as int? ?? 0;
   bool supported=release>=528040;
   Row(".NET Framework",supported?(release>=533320?"4.8.1+":"4.8")+"  ·  WPF":
    T("Проверь версию 4.8+","Check version 4.8+","请检查是否为 4.8 或更高版本"),supported);
  }
  void CheckDriver(){
   const string key=@"SYSTEM\CurrentControlSet\Services\PawnIO";
   string path=Value(key,"ImagePath") as string;
   if((Value(key,"Type") as int?)!=1||String.IsNullOrWhiteSpace(path)){
    Row("PawnIO",T("Драйвер не найден","Driver not found","未找到驱动程序"),false,ConnectHint());return;
   }
   if((Value(key,"Start") as int?)==4){
    Row("PawnIO",T("Драйвер отключён","Driver disabled","驱动程序已禁用"),false,
     T("Проверь состояние PawnIO в Windows.","Check PawnIO in Windows.","请在 Windows 中检查 PawnIO。"));return;
   }
   // Only probe the local Windows driver directory. Never follow an arbitrary registry path.
   try{
    path=path.Trim().Trim('"');
    if(path.StartsWith(@"\??\",StringComparison.Ordinal))path=path.Substring(4);
    string win=Environment.GetFolderPath(Environment.SpecialFolder.Windows);
    foreach(string prefix in new[]{@"\SystemRoot\",@"%SystemRoot%\",@"%windir%\"}){
     if(path.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)){path=win+@"\"+path.Substring(prefix.Length);break;}
    }
    if(path.StartsWith(@"System32\",StringComparison.OrdinalIgnoreCase))path=Path.Combine(win,path);
    string local=Environment.SystemDirectory+@"\";
    if(path.StartsWith(local,StringComparison.OrdinalIgnoreCase)&&Path.GetFullPath(path).StartsWith(local,StringComparison.OrdinalIgnoreCase)&&
      path.EndsWith(@"\PawnIO.sys",StringComparison.OrdinalIgnoreCase)&&File.Exists(path)){
     Row("PawnIO",T("Драйвер зарегистрирован","Driver registered","驱动程序已注册"),true);return;
    }
   }catch(Exception){}
   Row("PawnIO",T("Есть запись в реестре","Registry entry found","已找到注册表项"),false,
    T("Не удалось проверить файл PawnIO.sys.","Could not verify the PawnIO.sys file.","无法检查 PawnIO.sys 文件。"));
  }
  static string ConnectHint(){
   return T("Нажми «Подключить» в блоке процессора.","Select Connect in the Processor tile.","请在“处理器”下点击“连接”。");
  }
  void CheckSensors(Sample s){
   bool heat=s!=null&&!double.IsNaN(s.Gpu);
   bool load=s!=null&&!double.IsNaN(s.GpuLoad);
   string result=load?s.GpuLoad.ToString("0")+" %":"";
   if(heat)result+=(load?"  ·  ":"")+s.Gpu.ToString("0")+" °C";
   if(!heat&&!load)result=T("Нет показаний","No readings","暂无数据");
   Row(T("Драйвер GPU","GPU driver","显卡驱动"),result,heat?true:load?(bool?)null:false,
    heat?null:load?T("Загрузка доступна, температура недоступна.","Load is available. Temperature is unavailable.","可读取负载，无法读取温度。"):
    T("Проверь выбранную видеокарту и её драйвер.","Check the selected GPU and its driver.","请检查所选显卡及其驱动程序。"));
   CheckDriver();
   bool? registered=null;
   try{registered=CpuLink.Installed;}catch(Exception){}
   bool cpu=s!=null&&!double.IsNaN(s.CpuTemp);
   if(registered==null)Row("Pulse Sensors",T("Служба не проверена","Service not verified","无法检查服务"),null,ConnectHint());
   else if(!registered.Value)Row("Pulse Sensors",T("Служба не найдена","Service not found","未找到服务"),false,ConnectHint());
   else if(cpu)Row("Pulse Sensors","CPU  ·  "+s.CpuTemp.ToString("0")+" °C",true);
   else Row("Pulse Sensors",T("Нет температуры CPU","No CPU temperature","暂无处理器温度"),false,
    T("Служба зарегистрирована. Проверь подключение датчиков.","Service registered. Check the sensor connection.","服务已注册，请检查传感器连接。"));
   if(s!=null&&(s.FrameState=="file"||s.FrameState=="offline")){
    Row("FPS  ·  PresentMon",s.FrameState=="file"?T("Проверь файл","Check file","请检查文件"):T("Нет связи","Offline","连接已断开"),false,
     T("Перезапусти Pulse. Если ошибка осталась, проверь службу.","Restart Pulse. If the problem persists, check the service.","请重启 Pulse。如果仍有问题，请检查服务。"));
   }
  }
  void CheckBundle(){
   bool? match=null;
   try{
    using(var file=File.OpenRead(CpuLink.FileName))
    using(var hash=SHA256.Create()){
     match=BitConverter.ToString(hash.ComputeHash(file)).Replace("-","")==SensorStamp.Hash;
    }
   }catch(Exception){}
   if(match==true)Row("Pulse.Sensor.exe",T("SHA-256 совпадает","SHA-256 matches","SHA-256 一致"),true,
    T("Внутри PresentMon, LibreHardwareMonitor и подписанный установщик PawnIO.",
      "Includes PresentMon, LibreHardwareMonitor and the signed PawnIO installer.",
      "内含 PresentMon、LibreHardwareMonitor 和已签名的 PawnIO 安装程序。"));
   else Row("Pulse.Sensor.exe",match==false?T("Файл изменён","File changed","文件已更改"):T("Файл недоступен","File unavailable","文件不可用"),false,
    T("Восстанови оба EXE из одного выпуска Pulse.","Restore both EXE files from the same Pulse release.","请从同一版本的 Pulse 恢复两个 EXE 文件。"));
  }
  Diagnostics(Window owner,bool dark,Sample current,string[] adapters,int selected,Action<int> onSelect):base(owner,dark,T("Диагностика","Diagnostics","诊断")){
   var palette=dialog.Resources;
   var caption=new DockPanel();
   var shortcut=Text(T("Выбор видеокарты  ·  G","Select GPU  ·  G","选择显卡  ·  G"),13,muted);
   caption.Children.Add(shortcut);body.Children.Add(caption);
   bool any=adapters!=null&&adapters.Length>0;
   gpu.ItemsSource=any?adapters:new[]{T("Нет доступных видеокарт","No available GPUs","无可用显卡")};
   gpu.IsEnabled=any&&adapters.Length>1;
   gpu.SelectedIndex=any&&selected>=0&&selected<adapters.Length?selected:0;
   gpu.Height=40;gpu.FontSize=14;gpu.Foreground=ink;gpu.Margin=new Thickness(0,6,0,18);
   gpu.Template=(ControlTemplate)palette["combo"];
   gpu.ItemContainerStyle=(Style)palette["option"];
   gpu.MaxDropDownHeight=240;
   int initial=gpu.SelectedIndex;
   gpu.SelectionChanged+=delegate{
    int next=gpu.SelectedIndex;
    if(next<0||next==initial||!dialog.IsVisible)return;
    dialog.Close();
    if(onSelect!=null)onSelect(next);
   };
   body.Children.Add(gpu);
   CheckPlatform();CheckSensors(current);CheckBundle();
   body.Children.Add(rows);
  }
  internal static void Show(Window owner,bool dark,Sample current,string[] adapters,int selected,Action<int> onSelect){
   new Diagnostics(owner,dark,current,adapters,selected,onSelect).dialog.ShowDialog();
  }
 }

 internal abstract class PulseDialog {
  protected static string T(string ru,string en,string zh){return Lang.Index==2?zh:Lang.Index==1?en:ru;}
  protected readonly Brush ink,muted,rule,good,warn;
  protected readonly Window dialog;
  protected readonly StackPanel body;
  protected static Brush ColorBrush(string value){
   var b=(SolidColorBrush)new BrushConverter().ConvertFromString("#"+value);b.Freeze();return b;
  }
  protected TextBlock Text(string text,double size,Brush brush,bool strong=false){
   return new TextBlock{Text=text,FontSize=size,Foreground=brush,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,
    VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
  }
  protected PulseDialog(Window owner,bool dark,string title){
   ink=ColorBrush(dark?"ECEDEF":"282928");muted=ColorBrush(dark?"BABBBF":"595B5E");
   rule=ColorBrush(dark?"47484B":"C7C8C7");good=ColorBrush(dark?"A2E3A7":"287540");warn=ColorBrush(dark?"FFB36C":"994015");

   dialog=new Window{Title=title,WindowStyle=WindowStyle.None,ResizeMode=ResizeMode.NoResize,ShowInTaskbar=false,
    WindowStartupLocation=owner==null?WindowStartupLocation.CenterScreen:WindowStartupLocation.CenterOwner,
    Width=482,SizeToContent=SizeToContent.Height,Background=ColorBrush(dark?"28292B":"E8E9E8"),Foreground=ink,
    FontFamily=new FontFamily("Segoe UI"),UseLayoutRounding=true,SnapsToDevicePixels=true};
   if(owner!=null)dialog.Owner=owner;
   var monitor=System.Windows.Forms.Screen.FromHandle(owner==null?IntPtr.Zero:new WindowInteropHelper(owner).Handle);
   var src=owner==null?null:PresentationSource.FromVisual(owner);
   double scale=src==null||src.CompositionTarget==null?1:src.CompositionTarget.TransformToDevice.M11;
   dialog.MaxHeight=Math.Max(220,monitor.WorkingArea.Height/scale-22);
   dialog.Width=Math.Min(dialog.Width,Math.Max(300,monitor.WorkingArea.Width/scale-20));
   var palette=(ResourceDictionary)XamlReader.Parse(Templates);
   palette["surface"]=dialog.Background;palette["ink"]=ink;palette["edge"]=rule;
   palette["fill"]=ColorBrush(dark?"38393C":"F8F9F9");
   palette["hover"]=ColorBrush(dark?"494A4D":"D9DADA");
   palette["focus"]=ColorBrush(dark?"FF9855":"BB540F");
   dialog.Resources=palette;
   body=new StackPanel{Margin=new Thickness(23,16,23,10)};
   var top=new DockPanel{Margin=new Thickness(0,0,0,15)};
   var close=new Button{Content="\ue8bb",FontFamily=new FontFamily("Segoe Fluent Icons"),FontSize=14,
    Width=32,Height=32,Foreground=ink,IsCancel=true,ToolTip=Lang.T("Закрыть")+"  ·  Esc",Template=(ControlTemplate)palette["close"]};
   close.Click+=delegate{dialog.Close();};
   DockPanel.SetDock(close,Dock.Right);top.Children.Add(close);
   top.Children.Add(Text(title,21,ink,true));
   top.MouseLeftButtonDown+=delegate(object sender,MouseButtonEventArgs e){if(!close.IsMouseOver)dialog.DragMove();};
   body.Children.Add(top);
   var scroll=new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled};
   dialog.Content=new Border{BorderBrush=rule,BorderThickness=new Thickness(1),Child=scroll};
  }
  // Only constant control templates are parsed. Adapter names are bound as text.
  const string Templates=@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <ControlTemplate x:Key='switch' TargetType='CheckBox'>
   <StackPanel Orientation='Horizontal' Background='Transparent'>
    <Border x:Name='track' Width='32' Height='18' CornerRadius='9' Margin='0,0,10,0' Background='{DynamicResource hover}' BorderBrush='{DynamicResource edge}' BorderThickness='1'>
     <Ellipse x:Name='thumb' Fill='{DynamicResource ink}' Width='12' Height='12' Margin='2,0' HorizontalAlignment='Left'/>
    </Border>
    <ContentPresenter VerticalAlignment='Center'/>
   </StackPanel>
   <ControlTemplate.Triggers>
    <Trigger Property='IsChecked' Value='True'>
     <Setter TargetName='track' Property='Background' Value='#F57830'/>
     <Setter TargetName='track' Property='BorderBrush' Value='#F57830'/>
     <Setter TargetName='thumb' Property='Fill' Value='#232426'/>
     <Setter TargetName='thumb' Property='HorizontalAlignment' Value='Right'/>
    </Trigger>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='track' Property='Opacity' Value='0.8'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
  <ControlTemplate x:Key='action' TargetType='Button'>
   <Border x:Name='surface' Background='{TemplateBinding Background}' CornerRadius='9'>
    <ContentPresenter Margin='{TemplateBinding Padding}' HorizontalAlignment='Center' VerticalAlignment='Center'/>
   </Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.88'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='surface' Property='Opacity' Value='0.72'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='surface' Property='Opacity' Value='0.55'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
  <ControlTemplate x:Key='close' TargetType='Button'>
   <Border x:Name='b' Background='Transparent' CornerRadius='8'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
   <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource hover}'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
  <Style x:Key='option' TargetType='ComboBoxItem'>
   <Setter Property='Foreground' Value='{DynamicResource ink}'/>
   <Setter Property='Template'>
    <Setter.Value>
     <ControlTemplate TargetType='ComboBoxItem'>
      <Border x:Name='b' CornerRadius='6' Padding='10,8' Background='Transparent'>
       <TextBlock Text='{TemplateBinding Content}' TextTrimming='CharacterEllipsis'/>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource hover}'/></Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </Setter.Value>
   </Setter>
  </Style>
  <ControlTemplate x:Key='combo' TargetType='ComboBox'>
   <Grid>
    <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen,Mode=TwoWay,RelativeSource={RelativeSource TemplatedParent}}'>
     <ToggleButton.Template>
      <ControlTemplate TargetType='ToggleButton'>
       <Border x:Name='b' Background='{DynamicResource fill}' BorderBrush='{DynamicResource edge}' BorderThickness='1' CornerRadius='9'/>
       <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='{DynamicResource hover}'/></Trigger>
        <Trigger Property='IsChecked' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{DynamicResource focus}'/></Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate>
     </ToggleButton.Template>
    </ToggleButton>
    <TextBlock Text='{Binding SelectedItem,RelativeSource={RelativeSource TemplatedParent}}' VerticalAlignment='Center' Margin='13,0,37,0' IsHitTestVisible='False' TextTrimming='CharacterEllipsis'/>
    <Path x:Name='arrow' IsHitTestVisible='False' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,15,0' Data='M0,0 L5,5 10,0' Stroke='{DynamicResource ink}' StrokeThickness='1.3'/>
    <Popup Name='PART_Popup' Placement='Bottom' Focusable='False' AllowsTransparency='True' IsOpen='{TemplateBinding IsDropDownOpen}'>
     <Border Width='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}' Background='{DynamicResource surface}' Padding='5' CornerRadius='9' BorderBrush='{DynamicResource edge}' BorderThickness='1'>
      <ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><ItemsPresenter/></ScrollViewer>
     </Border>
    </Popup>
   </Grid>
   <ControlTemplate.Triggers>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='arrow' Property='Visibility' Value='Collapsed'/></Trigger>
   </ControlTemplate.Triggers>
  </ControlTemplate>
 </ResourceDictionary>";
 }
}
