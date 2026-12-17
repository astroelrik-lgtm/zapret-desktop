using System;
using System.IO;
using System.Threading;
using System.Net;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ZapretDesktop {
static class Program {
 [STAThread] static int Main(string[] args){
  ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
  try{
   if(args.Length>0&&args[0]=="--worker")return Session.Worker(args);
   Directory.CreateDirectory(Engine.Data);
   if(args.Length==2&&args[0]=="--check-zip"){
    var r=Engine.Fetch(null).GetAwaiter().GetResult();
    string path=Path.Combine(Engine.Data,"verify-"+Guid.NewGuid().ToString("N"));
    Engine.Unpack(args[1],path,r);Engine.Validate(path,r.version);
    File.WriteAllText(Path.Combine(Engine.Data,"update-test.log"),r.version+" SHA-256 + extraction + file check OK");return 0;
   }
   bool test=args.Length>0&&args[0]=="--test";
   if(test){
    var d=Engine.Dir(Engine.Builtin);Engine.Validate(d,Engine.Builtin);
    int n=0;foreach(string f in Engine.Profiles(d)){
     foreach(bool game in new[]{true,false}){
      string a=Engine.Args(d,f,game);
      if(!a.Contains("--wf-udp-out=")||a.Contains("%")||!a.Contains("list-general-user.txt"))throw new Exception(f);
      n++;
     }
    }
    File.WriteAllText(Path.Combine(Engine.Data,"tests.log"),n+" profiles OK");
   }
   bool first;
   using(var mutex=new Mutex(true,test?"ZapretDesktop.Tests":"ZapretDesktop.Main",out first)){
    if(!first){MessageBox.Show("Лаунчер уже открыт. Дважды щёлкните значок в трее.");return 0;}
    var app=new Application();
    app.DispatcherUnhandledException+=(s,e)=>{Engine.Log(e.Exception.ToString());MessageBox.Show(e.Exception.Message,"Zapret Desktop");e.Handled=true;};
    var w=new Shell(test);
    if(test){
     w.ShowInTaskbar=false;w.WindowStartupLocation=WindowStartupLocation.Manual;w.Left=-8000;w.Top=-8000;
     w.Loaded+=async(s,e)=>{
      try{
       for(int i=0;i<7;i++){
        w.ShowPage(i);await System.Threading.Tasks.Task.Delay(i==0?1500:90);
        w.CaptureView("view"+i);
       }
       await w.TestGift();
       File.AppendAllText(Path.Combine(Engine.Data,"tests.log")," / UI OK / GV OK");
      }catch(Exception ex){File.AppendAllText(Path.Combine(Engine.Data,"tests.log"),ex.ToString());}finally{w.Close();}
     };
    }
    return app.Run(w);
   }
  }catch(Exception e){
   if(args.Length>0&&args[0]=="--worker")return 3;
   try{Engine.Log(e.ToString());}catch{}
   if(args.Length==0)MessageBox.Show(e.Message,"Zapret Desktop");return 1;
  }
 }
}
partial class Shell {
 public void CaptureView(string name){
  var root=(FrameworkElement)Content;root.UpdateLayout();
  var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
  bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
  using(var file=File.Create(Path.Combine(Engine.Data,name+".png")))png.Save(file);
 }
 public async System.Threading.Tasks.Task TestGift(){
  ShowPage(0);
  int count=((Grid)Content).Children.Count;
  for(int i=0;i<2;i++){
   if(i==1){Width=MinWidth;Height=MinHeight;}
   gvButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
   await System.Threading.Tasks.Task.Delay(380);
   if(gift==null||picture.Progress<=0)throw new Exception("GV did not open");
   if(i==0){
    CaptureView("gv-motion");
    await System.Threading.Tasks.Task.Delay(750);
    if(picture.Progress<1)throw new Exception("GV animation incomplete");
    CaptureView("gv");
    if(!gift.IsKeyboardFocusWithin)throw new Exception("GV focus missing");
    Keyboard.FocusedElement.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice,PresentationSource.FromVisual(this),
     Environment.TickCount,Key.Escape){RoutedEvent=Keyboard.PreviewKeyDownEvent});
   }else{
    gift.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice,Environment.TickCount,MouseButton.Left){
     RoutedEvent=Mouse.MouseUpEvent});
   }
   await System.Threading.Tasks.Task.Delay(750);
   if(gift!=null||((Grid)Content).Children.Count!=count||page!=0)throw new Exception("GV did not close");
  }
 }
}
}
