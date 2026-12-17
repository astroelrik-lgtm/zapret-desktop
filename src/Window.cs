using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using Forms=System.Windows.Forms;
using Microsoft.Win32;
using System.Security.Cryptography;
namespace ZapretDesktop {
partial class Shell:Window {
 [System.Runtime.InteropServices.DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr window,int attribute,ref int value,int size);
 const string bg="#0B111C",nav="#101825",card="#151F2E",stroke="#243345",mint="#6DF1C4",white="#F1F6FF",gray="#99ABC0",red="#FF8993";
 static Brush B(string hex){var b=(SolidColorBrush)new BrushConverter().ConvertFromString(hex);b.Freeze();return b;}
 static Thickness M(double top){return new Thickness(0,top,0,0);}
 static TextBlock T(string s,double size=14,string color=white,bool bold=false){
  return new TextBlock{Text=s,FontSize=size,Foreground=B(color),FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,VerticalAlignment=VerticalAlignment.Center,TextWrapping=TextWrapping.Wrap};
 }
 static Border Box(UIElement child,string color=card,double pad=16,double radius=14){
  return new Border{Child=child,Padding=new Thickness(pad),CornerRadius=new CornerRadius(radius),Background=B(color),BorderBrush=B(stroke),BorderThickness=new Thickness(1)};
 }
 static Grid GridOf(params double[] sizes){
  var g=new Grid();foreach(double v in sizes)g.ColumnDefinitions.Add(new ColumnDefinition{Width=v>0?new GridLength(v):new GridLength(-v,GridUnitType.Star)});return g;
 }
 static void Put(Grid g,UIElement item,int col){Grid.SetColumn(item,col);g.Children.Add(item);}
 static void Add(Panel p,FrameworkElement child,double gap=0){child.Margin=M(gap);p.Children.Add(child);}
 static Button Btn(object content,Action click,bool primary=false){
  var button=new Button{Content=content,Foreground=B(primary?bg:white),FontSize=14,FontWeight=FontWeights.SemiBold,
   Height=42,Padding=new Thickness(16,0,16,0),Background=B(primary?mint:"#223247"),Cursor=Cursors.Hand,BorderThickness=new Thickness(0)};
  var template=new ControlTemplate(typeof(Button));var outer=new FrameworkElementFactory(typeof(Border));
  outer.SetValue(Border.CornerRadiusProperty,new CornerRadius(10));
  outer.SetValue(Border.BackgroundProperty,new TemplateBindingExtension(Button.BackgroundProperty));
  outer.SetValue(Border.PaddingProperty,new TemplateBindingExtension(Button.PaddingProperty));
  var inner=new FrameworkElementFactory(typeof(ContentPresenter));
  inner.SetValue(VerticalAlignmentProperty,VerticalAlignment.Center);
  inner.SetValue(HorizontalAlignmentProperty,new TemplateBindingExtension(Button.HorizontalContentAlignmentProperty));
  outer.AppendChild(inner);template.VisualTree=outer;button.Template=template;
  button.MouseEnter+=(s,e)=>button.Opacity=.81;button.MouseLeave+=(s,e)=>button.Opacity=1;
  button.IsEnabledChanged+=(s,e)=>button.Opacity=button.IsEnabled?1:.48;
  button.Click+=(s,e)=>click();return button;
 }
 static TextBlock Glyph(string s,string color){var g=T(s,17,color);g.FontFamily=new FontFamily("Segoe MDL2 Assets");return g;}
 static string[] titles={"Подключение","Стратегии","Прокси","Правила","Обновления","Журнал","Настройки"};
 static string[] glyphs={"\uE80F","\uE8FD","\uE774","\uE70F","\uE895","\uE9D5","\uE713"};
 static string[] hints={"Управление локальным подключением","Выбор профиля Flowseal","Внешние серверы для Telegram","Списки доменов и IP-адресов","Версии движка Flowseal","События лаунчера","Параметры запуска и подключения"};
 readonly Button[] tabs=new Button[7];readonly TextBlock[] labels=new TextBlock[7],icons=new TextBlock[7];
 TextBlock header,sub,versionText,footer,notice,state,selected,updateText;
 Grid body;StackPanel home;Button power;Mark mark;Border statusPill;
 TextBlock[] metrics=new TextBlock[3];Button check;
 int page=-1;
 string version,choice,active="",updateStatus="Ожидание проверки";
 string[] profiles;
 bool game,autoUpdate,closing,connecting,updating,preview;
 Session session;
 CancellationTokenSource cancel;
 Forms.NotifyIcon tray;
 DispatcherTimer heartbeat=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};
 public Shell(bool test){
  preview=test;
  version=Engine.Get("version",Engine.Builtin);profiles=Engine.Profiles(Engine.Dir(version));
  choice=Engine.Get("profile","auto");if(!profiles.Contains(choice))choice="auto";
  game=Engine.Get("game","1")=="1";autoUpdate=Engine.Get("updates","1")=="1";
  Title="Zapret Desktop";Width=Math.Min(1090,SystemParameters.WorkArea.Width-30);
  Height=Math.Min(790,SystemParameters.WorkArea.Height-20);MinWidth=760;MinHeight=570;
  WindowStartupLocation=WindowStartupLocation.CenterScreen;Background=B(bg);FontFamily=new FontFamily("Segoe UI");
  UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
  var root=GridOf(222,-1);root.Background=B(bg);Content=root;
  SourceInitialized+=(s,e)=>{int enabled=1;DwmSetWindowAttribute(new System.Windows.Interop.WindowInteropHelper(this).Handle,20,ref enabled,4);};
  SizeChanged+=(s,e)=>{if(mark!=null)mark.Height=Math.Max(162,Math.Min(340,ActualHeight-509));};
  var side=new DockPanel{Margin=new Thickness(15,27,15,20)};
  var brand=GridOf(46,-1);brand.Height=48;brand.Margin=new Thickness(9,0,0,31);
  var logo=new System.Windows.Shapes.Path{Data=Geometry.Parse("M27,25 L72,25 45,60 70,60 65,71 22,71 49,36 22,36 Z"),Fill=B(mint),Width=35,Height=33,Stretch=Stretch.Fill,HorizontalAlignment=HorizontalAlignment.Left};
  Put(brand,logo,0);var brandText=new StackPanel{VerticalAlignment=VerticalAlignment.Center};Add(brandText,T("Zapret",23,white,true));Add(brandText,T("D E S K T O P",10,gray,true));Put(brand,brandText,1);
  DockPanel.SetDock(brand,Dock.Top);side.Children.Add(brand);
  var end=new StackPanel{Margin=new Thickness(8,0,8,2)};
  Add(end,new Border{Background=B(stroke),Height=1});versionText=T("",13,gray);Add(end,versionText,17);Add(end,GiftFooter(root),2);DockPanel.SetDock(end,Dock.Bottom);side.Children.Add(end);
  var links=new StackPanel();
  for(int n=0;n<tabs.Length;n++){
   int i=n;var line=GridOf(33,-1);icons[i]=Glyph(glyphs[i],gray);labels[i]=T(titles[i],14,gray,true);Put(line,icons[i],0);Put(line,labels[i],1);
   tabs[i]=Btn(line,()=>ShowPage(i));tabs[i].Height=46;tabs[i].HorizontalContentAlignment=HorizontalAlignment.Stretch;Add(links,tabs[i],i==4?24:5);
  }
  side.Children.Add(links);Put(root,new Border{Background=B(nav),Child=side,BorderThickness=new Thickness(0,0,1,0),BorderBrush=B(stroke)},0);
  var right=new DockPanel{Margin=new Thickness(29,23,29,14)};Put(root,right,1);
  var top=GridOf(-1,152);var topText=new StackPanel();header=T("",26,white,true);sub=T("",13,gray);Add(topText,header);Add(topText,sub,3);Put(top,topText,0);
  footer=T("",13,mint,true);footer.HorizontalAlignment=HorizontalAlignment.Center;statusPill=Box(footer,"#142731",7,18);statusPill.VerticalAlignment=VerticalAlignment.Center;Put(top,statusPill,1);
  top.Margin=new Thickness(0,0,0,18);DockPanel.SetDock(top,Dock.Top);right.Children.Add(top);
  notice=T("",12,gray);notice.Margin=new Thickness(0,9,0,0);notice.MinHeight=20;DockPanel.SetDock(notice,Dock.Bottom);right.Children.Add(notice);
  body=new Grid();right.Children.Add(new ScrollViewer{Content=body,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled});
  Home();LoadServers();ShowPage(0);Refresh();
  if(!test){
   tray=new Forms.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName),Text=Title,Visible=true};
   tray.DoubleClick+=(s,e)=>Restore();
   var menu=new Forms.ContextMenuStrip();
   menu.Items.Add("Открыть",null,(s,e)=>Restore());
   menu.Items.Add("Подключить / отключить",null,(s,e)=>Toggle());
   menu.Items.Add("Выход",null,(s,e)=>Close());tray.ContextMenuStrip=menu;
   StateChanged+=(s,e)=>{if(WindowState==WindowState.Minimized&&Engine.Get("tray","1")=="1")Hide();};
   heartbeat.Tick+=(s,e)=>{if(!connecting&&session!=null&&!session.Running()){Disconnect();Tell("Процесс Flowseal завершился",true);}};
   heartbeat.Start();
   Loaded+=async(s,e)=>{
    Engine.Log("Запуск лаунчера");await Task.Delay(750);if(closing)return;
    if(autoUpdate)Update(false);
    var args=Environment.GetCommandLineArgs();
    if(!args.Contains("--no-connect")&&(Engine.Get("connect","0")=="1"||args.Contains("--connect")))Toggle();
   };
   Closing+=(s,e)=>{closing=true;heartbeat.Stop();Disconnect();tray.Visible=false;tray.Dispose();};
  }
 }
 public void Restore(){Show();WindowState=WindowState.Normal;Activate();}
 void Home(){
  home=new StackPanel();
  var panel=new StackPanel();
  mark=new Mark{Height=310,Cursor=Cursors.Hand,ToolTip="Подключить или отключить Zapret"};
  mark.MouseLeftButtonUp+=(s,e)=>Toggle();Add(panel,mark);
  state=T("",16,white,true);state.HorizontalAlignment=HorizontalAlignment.Center;Add(panel,state,-3);
  power=Btn("Подключить",Toggle,true);power.Width=222;power.Height=45;power.HorizontalAlignment=HorizontalAlignment.Center;Add(panel,power,13);
  var hero=Box(panel,"#101D2A",0,20);hero.Padding=new Thickness(0,1,0,21);
  hero.Background=new LinearGradientBrush(Color.FromRgb(17,34,48),Color.FromRgb(14,22,36),55);
  Add(home,hero);
  var row=GridOf(44,-1,36);Put(row,Glyph("\uE8FD",mint),0);
  var info=new StackPanel();Add(info,T("Стратегия",12,gray));selected=T("",15,white,true);Add(info,selected,2);Put(row,info,1);
  Put(row,Glyph("\uE76C",gray),2);var sel=Btn(row,()=>ShowPage(1));sel.Height=70;sel.HorizontalContentAlignment=HorizontalAlignment.Stretch;sel.Background=B(card);Add(home,sel,13);
  var title=GridOf(-1,140);Put(title,T("Доступность сайтов",16,white,true),0);check=Btn("Проверить   ↻",Measure);check.Foreground=B(mint);check.Height=32;check.Background=B(bg);Put(title,check,1);Add(home,title,12);
  var services=GridOf(-1,12,-1,12,-1);
  for(int i=0;i<3;i++){
   var g=GridOf(42,-1);
   string[] shapes={"M 2,4 Q 2,1 6,1 L 24,1 Q 28,1 28,5 L 28,16 Q 28,20 24,20 L 6,20 Q 2,20 2,16 Z M 12,6 L 12,15 20,10.5 Z",
    "M5,3 Q8,1 12,1 L13,4 17,4 18,1 Q22,1 25,3 Q30,11 29,19 L23,22 20,19 Q15,21 10,19 L7,22 1,19 Q0,11 5,3 Z M8,12 A2.7,3 0 1 1 13.4,12 A2.7,3 0 1 1 8,12 M17,12 A2.7,3 0 1 1 22.4,12 A2.7,3 0 1 1 17,12",
    "M1,10 L29,0 24,24 14,17 10,21 10,15 24,4 8,13 Z"};
   Put(g,new System.Windows.Shapes.Path{Data=Geometry.Parse(shapes[i]),Fill=B(new[]{"#FF596C","#929BFF","#49BAF5"}[i]),Stretch=Stretch.Uniform,Width=26,Height=23,HorizontalAlignment=HorizontalAlignment.Left},0);
   var data=new StackPanel();Add(data,T(Probe.Names[i],14,white,true));metrics[i]=T("Нет замера",12,gray);Add(data,metrics[i],3);Put(g,data,1);Put(services,Box(g,card,15,12),2*i);
  }Add(home,services,8);
 }
 void Tell(string s,bool error=false){notice.Text=s;notice.Foreground=B(error?red:gray);Engine.Log(s);}
 void Refresh(){
  bool live=session!=null&&!connecting;
  state.Text=connecting?"Идёт подключение…":live?"Zapret работает":"Готов к подключению";
  power.Content=connecting?"Отменить":live?"Отключить":"Подключить";
  power.Background=B(live?"#433040":mint);power.Foreground=B(live?red:bg);
  mark.Moving=connecting;
  footer.Text=connecting?"◌   Подключение":live?"●   Подключено":"○   Отключено";footer.Foreground=B(live?mint:gray);
  selected.Text=choice=="auto"?"Автоподбор"+(active==""?"":"   ·   "+active):Engine.Label(choice);
  versionText.Text="Flowseal  "+version;
 }
 public void ShowPage(int i){
  page=i;body.Children.Clear();header.Text=titles[i];sub.Text=hints[i];
  for(int k=0;k<tabs.Length;k++){tabs[k].Background=B(i==k?"#193739":nav);icons[k].Foreground=labels[k].Foreground=B(i==k?mint:gray);}
  var content=new StackPanel();
  if(i==0)content=home;else if(i==1)Strategies(content);else if(i==2)Proxies(content);else if(i==3)Rules(content);
  else if(i==4)Updates(content);else if(i==5)Journal(content);else Settings(content);
  body.Children.Add(content);((ScrollViewer)body.Parent).ScrollToTop();
  if(!preview)body.BeginAnimation(OpacityProperty,new DoubleAnimation(.25,1,TimeSpan.FromMilliseconds(210)));
 }
}
}
