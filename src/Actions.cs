using System;
using System.IO;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Net;
using System.Security.Cryptography;
using Microsoft.Win32;
namespace ZapretDesktop {
partial class Shell {
 bool Locked(){if(!connecting&&session==null&&!updating)return false;Tell(updating?"Дождитесь обновления":"Сначала отключите Zapret");return true;}
 void Disconnect(){
  if(cancel!=null)cancel.Cancel();
  if(session!=null){var s=session;session=null;s.Dispose();}
  active="";mark.Animate(false);Refresh();
 }
 void Metrics(int[] a){
  for(int i=0;i<3;i++){metrics[i].Text=a[i]<0?"Нет ответа":a[i]+" мс";metrics[i].Foreground=B(a[i]<0?red:mint);}
 }
 async void Measure(){
  if(connecting||!check.IsEnabled)return;
  check.IsEnabled=false;check.Content="Проверяю…";
  try{var result=await Probe.All(CancellationToken.None);if(!closing&&!connecting){Metrics(result);Tell("Время ответа HTTPS. Мессенджер и звонки проверяются отдельно.");}}
  finally{check.IsEnabled=true;check.Content="Проверить   ↻";}
 }
 void Toggle(){
  if(preview)return;
  if(connecting){cancel.Cancel();Tell("Завершаю проверку…");return;}
  if(session!=null){Disconnect();Tell("Движок остановлен");return;}
  Connect(false);
 }
 async void Connect(bool all){
  if(connecting||session!=null||closing||preview)return;
  if(Engine.Foreign()){Tell("Другая копия Zapret уже запущена. Остановите её перед подключением.",true);return;}
  connecting=true;cancel=new CancellationTokenSource();var ct=cancel.Token;
  var current=new Session();session=current;Refresh();mark.Animate(true);
  try{
   Tell("Подтвердите запуск Flowseal в окне Windows.");
   await current.Connect(version,game);ct.ThrowIfCancellationRequested();
   int preferred=Array.IndexOf(profiles,Engine.Get("best","general.bat"));
   var order=Enumerable.Range(0,profiles.Length).OrderBy(n=>n==preferred?0:1).ToList();
   bool auto=choice=="auto"||all;
   if(!auto)order=new List<int>{Array.IndexOf(profiles,choice)};
   int winner=-1,score=-1,tries=0,good=0,last=-1;int[] best=null;
   foreach(int i in order){
    ct.ThrowIfCancellationRequested();tries++;
    string label=Engine.Label(profiles[i]);Tell("Запуск  ·  "+label+(auto?"   ·   "+tries+" / "+profiles.Length:""));
    await current.Start(i);ct.ThrowIfCancellationRequested();last=i;
    active=label;Refresh();
    var a=await Probe.All(ct);ct.ThrowIfCancellationRequested();Metrics(a);
    if(!current.Running())throw new IOException("Flowseal не запустился");
    int count=a.Count(n=>n>=0);int rating=count*100000-a.Where(n=>n>=0).Sum();
    Engine.Log(label+"   "+String.Join("  ",a.Select((n,j)=>Probe.Names[j]+" "+(n<0?"—":n+" мс"))));
    if(rating>score){winner=i;score=rating;best=a;}
    if(!auto)break;
    if(a[0]>=0&&a[1]>=0)good++;
    if(!all&&(count==3||good>=2))break;
   }
   if(winner<0)throw new IOException("Не найден рабочий профиль");
   if(winner!=last){await current.Start(winner);ct.ThrowIfCancellationRequested();}
   active=Engine.Label(profiles[winner]);Metrics(best);
   if(auto&&best.Any(n=>n>=0))Engine.Put("best",profiles[winner]);
   Tell("Запущен "+active+"   ·   сайтов доступно "+best.Count(n=>n>=0)+" из 3"+(auto?"   ·   проверено профилей "+tries:""),score==0);
   mark.Animate(true);
  }catch(OperationCanceledException){Disconnect();Tell("Подключение отменено");}
  catch(Exception e){Disconnect();Tell("Подключение не выполнено. "+e.GetBaseException().Message,true);}
  finally{connecting=false;Refresh();}
 }
 void Strategies(StackPanel p){
  Add(p,T("Автоподбор сравнивает доступность сайтов и время ответа. Полная проверка по очереди запустит все профили и оставит лучший включённым.",14,gray));
  var controls=GridOf(-1,12,-1);
  Put(controls,Btn((choice=="auto"?"✓   ":"")+"Автоподбор",()=>Choose("auto"),choice=="auto"),0);
  Put(controls,Btn("Проверить все ("+profiles.Length+")",()=>{if(Locked())return;choice="auto";Engine.Put("profile",choice);ShowPage(0);Connect(true);}),2);
  Add(p,controls,19);
  Add(p,T("ПРОФИЛИ FLOWSEAL     /     "+profiles.Length,12,gray,true),24);
  for(int k=0;k<profiles.Length;k+=2){
   var row=GridOf(-1,12,-1);
   for(int j=0;j<2&&k+j<profiles.Length;j++){
    int idx=k+j;string f=profiles[idx];bool chosen=f==choice;
    var b=Btn((chosen?"✓     ":(idx+1).ToString("00")+"     ")+Engine.Label(f),()=>Choose(f),chosen);
    b.HorizontalContentAlignment=HorizontalAlignment.Left;b.Height=49;b.ToolTip=f;Put(row,b,j*2);
   }Add(p,row,9);
  }
 }
 void Choose(string file){if(Locked())return;choice=file;Engine.Put("profile",file);Refresh();ShowPage(0);Tell("Выбрано  ·  "+selected.Text);}
 static TextBox Input(string text,bool multi){
  return new TextBox{Text=text,AcceptsReturn=multi,Height=multi?270:45,Padding=new Thickness(12,9,12,9),Background=B(nav),Foreground=B(white),CaretBrush=B(mint),
    BorderBrush=B(stroke),FontFamily=new System.Windows.Media.FontFamily("Consolas"),FontSize=14,VerticalScrollBarVisibility=multi?ScrollBarVisibility.Auto:ScrollBarVisibility.Disabled,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto};
 }
 void Rules(StackPanel p){
  Add(p,T("По одной записи на строку. Изменения применятся при следующем подключении. Перед сохранением создаётся копия.",14,gray));
  string[] names={"Сайты","Исключения","Исключения IP"};
  string[] paths=Engine.UserFiles.Select(f=>Path.Combine(Engine.Dir(version),"lists",f)).ToArray();
  var values=paths.Select(f=>File.ReadAllText(f)).ToArray();
  var edit=Input(values[0],true);var row=GridOf(-1,9,-1,9,-1);int idx=0;var buttons=new Button[3];
  Action<int> choose=n=>{values[idx]=edit.Text;idx=n;edit.Text=values[n];for(int i=0;i<3;i++)buttons[i].Foreground=B(i==idx?mint:white);};
  for(int i=0;i<3;i++){int j=i;buttons[i]=Btn(names[i],()=>choose(j));Put(row,buttons[i],i*2);}
  choose(0);Add(p,row,18);Add(p,edit,14);
  Add(p,T("Домены: example.org или ^example.org. IP: 192.0.2.1/32. Комментарии начинаются с #.",13,gray),11);
  Add(p,Btn("Сохранить списки",()=>{
   if(Locked())return;values[idx]=edit.Text;
   try{
    for(int i=0;i<3;i++){
     if(values[i].Length>512000)throw new InvalidDataException("Список слишком большой");
     bool any=false;int num=0;
     foreach(string raw in values[i].Split('\n')){
      num++;var s=raw.Trim();if(s==""||s.StartsWith("#"))continue;any=true;
      IPAddress ip;int prefix;var pieces=s.Split('/');
      bool ok=i<2?Regex.IsMatch(s,@"^\^?([a-zA-Z0-9_-]+\.)+[a-zA-Z0-9-]+$"):
       IPAddress.TryParse(pieces[0],out ip)&&(pieces.Length==1||pieces.Length==2&&int.TryParse(pieces[1],out prefix)&&prefix>=0&&prefix<=ip.GetAddressBytes().Length*8);
      if(!ok)throw new InvalidDataException(names[i]+", строка "+num+" — неверный формат");
     }
     if(!any)values[i]+="\r\n"+(i==2?"203.0.113.113/32":"domain.example.abc")+"\r\n";
    }
    for(int i=0;i<3;i++){
     string tmp=paths[i]+"."+Guid.NewGuid().ToString("N");File.WriteAllText(tmp,values[i],Engine.Utf);
     File.Replace(tmp,paths[i],Path.Combine(Engine.Data,Guid.NewGuid().ToString("N")+"-"+Engine.UserFiles[i]));
    }
    edit.Text=values[idx];Tell("Списки сохранены. Копии находятся в Data.");
   }catch(Exception e){Tell(e.Message,true);}
  },true),17);
 }
 class Server {
  public string host,link;public int port;public int delay=-2;
  public static Server From(string link){
   var m=Regex.Match(link.Trim(),@"^(?:tg://proxy|https://t\.me/proxy)\?server=([A-Za-z0-9.-]{3,253})&port=(\d{1,5})&secret=((?:dd)?[a-fA-F0-9]{32}|ee[a-fA-F0-9]{32}(?:[a-fA-F0-9]{2}){1,253})$");
   if(!m.Success)throw new FormatException("Нужна ссылка MTProxy с параметрами server, port и secret в HEX.");
   var h=m.Groups[1].Value;int p=int.Parse(m.Groups[2].Value);
   if(p<1||p>65535||!h.Contains(".")||h.Contains(".."))throw new FormatException("Проверьте адрес и порт");
   return new Server{host=h,port=p,link="tg://proxy?"+link.Trim().Split('?')[1]};
  }
 }
 List<Server> servers=new List<Server>();
 void LoadServers(){
  try{
   string val=Engine.Get("proxies","");
   if(val.Length>0)servers=Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(val),null,DataProtectionScope.CurrentUser)).Split('\n').Where(x=>x!="").Select(Server.From).ToList();
  }catch{Tell("Список серверов принадлежит другому пользователю Windows или повреждён.",true);}
 }
 void SaveServers(){Engine.Put("proxies",Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(String.Join("\n",servers.Select(s=>s.link))),null,DataProtectionScope.CurrentUser)));}
 void Proxies(StackPanel p){
  Add(p,T("Telegram Desktop",20,white,true));Add(p,T("Сервер выбирается только для Telegram. Подтвердите его в мессенджере. Владелец сервера увидит ваш IP и время подключения. Отключение Flowseal не отключает прокси.",14,gray),8);
  var list=new StackPanel();Add(p,list,16);
  Action render=()=>{
   list.Children.Clear();if(servers.Count==0)Add(list,T("Добавьте ссылку на сервер ниже.",14,gray));
   foreach(var srv in servers.OrderBy(x=>x.delay<0?int.MaxValue:x.delay)){
    var row=GridOf(-1,105,125,44);Put(row,T(srv.host+":"+srv.port,14,white,true),0);Put(row,T(srv.delay==-2?"TCP   —":srv.delay<0?"Нет ответа":srv.delay+" мс",13,srv.delay<0?gray:mint),1);
    Put(row,Btn("Подключить",()=>{try{Process.Start(new ProcessStartInfo(srv.link){UseShellExecute=true});Tell("Подтвердите сервер в Telegram Desktop.");}catch{Tell("Не найден обработчик tg://. Установите Telegram Desktop.",true);}},true),2);
    var del=Btn("×",()=>{if(MessageBox.Show("Убрать "+srv.host+" из списка лаунчера?","Прокси",MessageBoxButton.YesNo)==MessageBoxResult.Yes){servers.Remove(srv);SaveServers();ShowPage(2);}});
    del.Padding=new Thickness(0);del.Margin=new Thickness(6,0,0,0);Put(row,del,3);Add(list,Box(row,card,11),7);
   }
  };
  render();Button test=null;test=Btn("Проверить задержку TCP",async()=>{
   test.IsEnabled=false;var copy=servers.ToArray();
   await Task.WhenAll(copy.Select(async x=>x.delay=await Probe.Tcp(x.host,x.port)));
   render();test.IsEnabled=true;Tell("TCP показывает доступность порта. Статус прокси смотрите в Telegram.");
  });Add(p,test,14);
  Add(p,T("Новый сервер",16,white,true),22);Add(p,T("Вставьте ссылку t.me/proxy или tg://proxy с ключом HEX. Список защищён учётной записью Windows.",13,gray),7);
  var paste=Input("",false);Add(p,paste,10);
  Add(p,Btn("Добавить сервер",()=>{
   try{var srv=Server.From(paste.Text);
    if(servers.Any(s=>s.port==srv.port&&s.host==srv.host))throw new FormatException("Адрес уже добавлен");
    if(servers.Count>=16)throw new FormatException("Не более 16 серверов");
    servers.Add(srv);SaveServers();paste.Clear();render();Tell("Сервер добавлен");
   }catch(Exception e){Tell(e.Message,true);}
  }),10);
 }
 void Journal(StackPanel p){
  var box=Input("",true);box.Height=395;box.IsReadOnly=true;box.TextWrapping=TextWrapping.Wrap;
  Action load=()=>{box.Text=Engine.Get("journal","Пока нет событий");box.ScrollToEnd();};load();Add(p,box);Add(p,Btn("Обновить журнал",load),12);
 }
 void Settings(StackPanel p){
  Action<string,string,bool,Action<bool>> option=(title,hint,value,set)=>{
   var row=GridOf(-1,96);var text=new StackPanel();Add(text,T(title,16,white,true));Add(text,T(hint,13,gray),5);Put(row,text,0);
   Button b=null; b=Btn(value?"Вкл":"Выкл",()=>{
    try{set(!value);ShowPage(6);}catch(Exception e){Tell(e.Message,true);}
   },value);Put(row,b,1);Add(p,Box(row),10);
  };
  option("Игровой фильтр","Диапазон TCP и UDP 1024–65535 из архива.",game,on=>{if(!Locked()){game=on;Engine.Put("game",on?"1":"0");}});
  option("Автообновление Flowseal","Проверять GitHub при запуске. Активный сеанс не прерывается.",autoUpdate,on=>{autoUpdate=on;Engine.Put("updates",on?"1":"0");});
  option("Сворачивать в трей","Двойной щелчок по значку открывает окно.",Engine.Get("tray","1")=="1",on=>Engine.Put("tray",on?"1":"0"));
  const string key=@"Software\Microsoft\Windows\CurrentVersion\Run";
  option("Запуск вместе с Windows","Запускать лаунчер при входе в эту учётную запись.",Registry.GetValue(@"HKEY_CURRENT_USER\"+key,"ZapretDesktop",null)!=null,on=>{
   using(var reg=Registry.CurrentUser.CreateSubKey(key)){if(on)reg.SetValue("ZapretDesktop","\""+Process.GetCurrentProcess().MainModule.FileName+"\"");else reg.DeleteValue("ZapretDesktop",false);}
  });
  option("Подключаться при запуске","Windows запросит разрешение на запуск движка.",Engine.Get("connect","0")=="1",on=>Engine.Put("connect",on?"1":"0"));
 }
 void Updates(StackPanel p){
  Add(p,T("Flowseal   "+version,22,white,true));updateText=T(updateStatus,14,gray);Add(p,updateText,12);
  Add(p,T("Источник — GitHub · Flowseal/zapret-discord-youtube. Обновляется только движок. ZIP проверяется по SHA-256. Предыдущие версии сохраняются.",14,gray),12);
  Add(p,Btn("Проверить и установить обновления",()=>Update(true),true),18);
  Add(p,T("Установленные версии",17,white,true),28);
  foreach(var path in Directory.GetDirectories(Engine.Engines,"zapret-discord-youtube-*")){
   string v=Path.GetFileName(path).Substring("zapret-discord-youtube-".Length);if(!Regex.IsMatch(v,@"^\d+\.\d+\.\d+$"))continue;
   var b=Btn(v==version?v+"    ·    используется":"Перейти на "+v,async()=>{
    if(Locked()||v==version)return;updating=true;
    try{await Task.Run(()=>Engine.Validate(path,v));if(!closing){SwitchVersion(v);autoUpdate=false;Engine.Put("updates","0");Tell("Версия изменена. Автообновление отключено.");}}
    catch(Exception e){Tell(e.Message,true);}finally{updating=false;}
   });b.IsEnabled=v!=version;Add(p,b,10);
  }
 }
 void SwitchVersion(string v){
  if(session!=null||connecting)throw new InvalidOperationException("Для переключения отключите Zapret.");
  Engine.SyncLists(Engine.Dir(version),Engine.Dir(v));var next=Engine.Profiles(Engine.Dir(v));
  Engine.Put("version",v);version=v;profiles=next;if(!profiles.Contains(choice))choice="auto";Refresh();if(page==4)ShowPage(4);
 }
 async void Update(bool manual){
  if(updating)return;
  updating=true;updateStatus="Проверяю GitHub…";if(updateText!=null)updateText.Text=updateStatus;
  try{
   var r=await Engine.Fetch(null);
   if(new Version(r.version)<=new Version(version))updateStatus="Установлена актуальная версия";
   else{
    await Engine.Stage(r);
    if(closing)return;
    if(session==null&&!connecting&&page!=3&&(manual||autoUpdate)){
     SwitchVersion(r.version);updateStatus="Установлена версия "+version;
    }else updateStatus="Версия "+r.version+" загружена. Переключитесь после отключения.";
   }
  }catch(Exception e){updateStatus="Обновление не применено. "+e.GetBaseException().Message;}
  finally{updating=false;Engine.Log(updateStatus);if(page==4&&!closing)ShowPage(4);}
 }
}
}
