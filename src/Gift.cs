using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace ZapretDesktop {
partial class Shell {
 Button gvButton;
 Grid gift;
 GiftPixels picture;

 Grid GiftFooter(Grid root){
  var line=GridOf(-1,34);
  Put(line,T("Лаунчер  1.0.0",12,"#8296AF"),0);
  gvButton=Btn("GV",()=>ShowGift(root));
  gvButton.Height=24;gvButton.Padding=new Thickness(0);gvButton.FontSize=12;
  gvButton.Background=Brushes.Transparent;gvButton.Foreground=B(gray);
  gvButton.MouseEnter+=(s,e)=>gvButton.Foreground=B(mint);
  gvButton.MouseLeave+=(s,e)=>gvButton.Foreground=B(gray);
  Put(line,gvButton,1);
  return line;
 }

 void ShowGift(Grid root){
  if(gift!=null)return;
  var layer=new Grid{Background=B("#EE070C15"),ClipToBounds=true,Cursor=Cursors.Hand};
  Grid.SetColumnSpan(layer,root.ColumnDefinitions.Count);
  KeyboardNavigation.SetTabNavigation(layer,KeyboardNavigationMode.Cycle);
  KeyboardNavigation.SetDirectionalNavigation(layer,KeyboardNavigationMode.Cycle);
  KeyboardNavigation.SetControlTabNavigation(layer,KeyboardNavigationMode.Cycle);
  Panel.SetZIndex(layer,10);

  picture=new GiftPixels();
  var stack=new StackPanel();
  stack.Children.Add(picture);
  var title=T("для GV",25,mint,true);
  title.Opacity=0;
  title.HorizontalAlignment=HorizontalAlignment.Center;
  Add(stack,title,16);
  layer.Children.Add(new Viewbox{Child=stack,Margin=new Thickness(50,44,50,36),
   Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly});

  bool hiding=false;
  Action hide=()=>{
   if(hiding)return;
   hiding=true;
   title.BeginAnimation(OpacityProperty,new DoubleAnimation(title.Opacity,0,TimeSpan.FromMilliseconds(140)));
   layer.BeginAnimation(OpacityProperty,new DoubleAnimation(layer.Opacity,0,
    TimeSpan.FromMilliseconds(560*picture.Progress)){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}});
   picture.Play(false,()=>{
    root.Children.Remove(layer);
    gift=null;picture=null;
    gvButton.Focus();
   });
  };
  var close=Btn("×",hide);
  close.HorizontalAlignment=HorizontalAlignment.Right;close.VerticalAlignment=VerticalAlignment.Top;
  close.Width=close.Height=36;close.Padding=new Thickness(0);close.Margin=new Thickness(12);
  close.FontSize=23;close.ToolTip="Закрыть (Esc)";
  System.Windows.Automation.AutomationProperties.SetName(close,"Закрыть");
  layer.Children.Add(close);
  layer.PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape){e.Handled=true;hide();}};
  layer.MouseUp+=(s,e)=>{if(e.ChangedButton==MouseButton.Left){e.Handled=true;hide();}};
  layer.Loaded+=(s,e)=>close.Focus();
  gift=layer;root.Children.Add(layer);
  picture.Play(true,null);
  layer.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(190)));
  title.BeginAnimation(OpacityProperty,new DoubleAnimation(0,1,TimeSpan.FromMilliseconds(260)){
   BeginTime=TimeSpan.FromMilliseconds(470),FillBehavior=FillBehavior.HoldEnd});
 }
}

// The same progress value drives both directions, including early dismissal.
sealed class GiftPixels:FrameworkElement {
 const int cols=24,rows=27;
 struct Tile {public ImageBrush ink;public double x,y,dx,dy,delay;}
 readonly Tile[] tiles=new Tile[cols*rows];
 readonly BitmapImage source=new BitmapImage();
 static readonly DependencyProperty ProgressProperty=DependencyProperty.Register("Progress",typeof(double),
  typeof(GiftPixels),new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
 public double Progress {get{return (double)GetValue(ProgressProperty);}}

 public GiftPixels(){
  using(var stream=typeof(GiftPixels).Assembly.GetManifestResourceStream("gv.picture")){
   source.BeginInit();source.CacheOption=BitmapCacheOption.OnLoad;
   source.StreamSource=stream;source.EndInit();source.Freeze();
  }
  Width=460;Height=Width*source.PixelHeight/source.PixelWidth;
  var random=new Random(71);
  for(int j=0;j<rows;j++)for(int i=0;i<cols;i++){
   double x=(i+.5)/cols,y=(j+.5)/rows;
   double angle=Math.Atan2(y-.5,x-.5)+random.NextDouble()*1.7-.85;
   double distance=110+random.NextDouble()*330;
   var ink=new ImageBrush(source){ViewboxUnits=BrushMappingMode.RelativeToBoundingBox,
    Viewbox=new Rect((double)i/cols,(double)j/rows,1.0/cols,1.0/rows),Stretch=Stretch.Fill};
   ink.Freeze();
   tiles[j*cols+i]=new Tile{ink=ink,x=x*Width,y=y*Height,dx=Math.Cos(angle)*distance,
    dy=Math.Sin(angle)*distance,delay=.26*random.NextDouble()+.15*y};
  }
 }
 public void Play(bool opening,Action done){
  double from=Progress,to=opening?1:0;
  var motion=new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(Math.Max(1,Math.Abs(to-from)*(opening?920:560))));
  if(done!=null)motion.Completed+=(s,e)=>done();
  BeginAnimation(ProgressProperty,motion);
 }
 protected override void OnRender(DrawingContext dc){
  double p=Progress;
  var bounds=new Rect(0,0,Width,Height);
  if(p>=1){
   dc.PushClip(new RectangleGeometry(bounds,16,16));
   dc.DrawImage(source,bounds);
   dc.Pop();
   dc.DrawRoundedRectangle(null,new Pen(new SolidColorBrush(Color.FromArgb(85,109,241,196)),1),bounds,16,16);
   return;
  }
  foreach(var t in tiles){
   double u=(p-t.delay)/(1-t.delay);
   if(u<=0)continue;
   double drift=(1-u)*(1-u)*(1-u);
   double size=1-(1-u)*(1-u);
   double w=(Width/cols+.5)*size,h=(Height/rows+.5)*size;
   double arc=Math.Sin(drift*Math.PI)*.17;
   dc.DrawRectangle(t.ink,null,new Rect(t.x+t.dx*drift-t.dy*arc-w/2,t.y+t.dy*drift+t.dx*arc-h/2,w,h));
  }
 }
}
}
