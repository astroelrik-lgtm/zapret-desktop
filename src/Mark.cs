using System;
using System.Windows;
using System.Windows.Media;
using System.Diagnostics;
using System.Collections.Generic;
namespace ZapretDesktop {
sealed class Mark:FrameworkElement {
 struct Pixel {public double x,y,dx,dy,delay,a;}
 List<Pixel> cells=new List<Pixel>(),dust=new List<Pixel>();
 Stopwatch clock=Stopwatch.StartNew();
 double start,hover,oldState,goal;
 bool intro=true;
 public bool Moving,Connected;
 public Mark(){
  Random r=new Random(122);
  var z=Geometry.Parse("M27,25 L72,25 45,60 70,60 65,71 22,71 49,36 22,36 Z");
  for(int j=0;j<23;j++)for(int i=0;i<25;i++){
   double x=23+i*2,y=26+j*2;if(!z.FillContains(new Point(x,y)))continue;
   double dir=Math.Atan2(y-48,x-47)+r.NextDouble()*1.8-0.9;
   double d=50+r.NextDouble()*118;
   cells.Add(new Pixel{x=(x-47)*3.05,y=(y-48)*3.05,dx=Math.Cos(dir)*d,dy=Math.Sin(dir)*d,delay=r.NextDouble()*.16,a=r.NextDouble()});
  }
  for(int i=0;i<224;i++)dust.Add(new Pixel{x=r.NextDouble()*780-390,y=r.NextDouble()*310-155,a=r.NextDouble(),delay=r.NextDouble()*5});
  Loaded+=(s,e)=>{start=clock.Elapsed.TotalSeconds;CompositionTarget.Rendering+=Draw;};
  Unloaded+=(s,e)=>CompositionTarget.Rendering-=Draw;
 }
 double last;
 void Draw(object s,EventArgs e){
  double t=clock.Elapsed.TotalSeconds;
  if(t-last<((t-start<1.6||Moving||IsMouseOver)?.016:.06))return;
  last=t;hover+=( (IsMouseOver?1.0:0)-hover)*.22;InvalidateVisual();
 }
 public void Animate(bool on){intro=false;oldState=goal;goal=on?1:0;Connected=on;start=clock.Elapsed.TotalSeconds;InvalidateVisual();}
 static SolidColorBrush Ink(double a,double r,double g,double b){
  return new SolidColorBrush(Color.FromArgb((byte)(Math.Max(0,Math.Min(1,a))*255),(byte)r,(byte)g,(byte)b));
 }
 protected override void OnRender(DrawingContext dc){
  double w=ActualWidth,h=ActualHeight,t=clock.Elapsed.TotalSeconds,u=t-start;
  dc.DrawRectangle(Brushes.Transparent,null,new Rect(0,0,w,h));
  dc.PushClip(new RectangleGeometry(new Rect(0,0,w,h)));
  dc.PushTransform(new TranslateTransform(w/2,h/2));
  double scale=Math.Min(1,Math.Min(h/317,w/360));
  dc.PushTransform(new ScaleTransform(scale,scale));
  double state=oldState+(goal-oldState)*Math.Min(1,Math.Max(0,(u-.34)*2.5));
  var glow=new RadialGradientBrush(Color.FromArgb((byte)(65+hover*22),24,206,(byte)(220-68*state)),Colors.Transparent);
  dc.DrawEllipse(glow,null,new Point(),290,152);
  foreach(Pixel p in dust){
   if(p.x*p.x+p.y*p.y<150*150)continue;
   double a=.25+.18*Math.Sin(t*1.1+p.delay*3),size=p.a>.92?3:1.55;
   dc.DrawRectangle(Ink(a,65,215,203),null,new Rect(p.x,p.y+4*Math.Sin(t*.5+p.delay),size,size));
  }
  for(int i=0;i<100;i++){
   double ang=Math.PI*i/50,r=140,length=i%5==0?6:2.5;
   double c=Math.Cos(ang),s=Math.Sin(ang);
   dc.DrawLine(new Pen(Ink(i%5==0?.5:.2,80,209,204),1),new Point(c*r,s*r),new Point(c*(r+length),s*(r+length)));
  }
  dc.DrawEllipse(null,new Pen(Ink(.23,71,193,201),1),new Point(),130,130);
  dc.DrawEllipse(Ink(.76,14,30,43),new Pen(Ink(.65+hover*.25,76,217,197),1.6),new Point(),114+hover*3,114+hover*3);
  dc.DrawEllipse(glow,null,new Point(),107,107);
  dc.PushTransform(new RotateTransform((Moving?110:10)*t));
  var arc=new Pen(Ink(.94,113,255,215),2.7){DashStyle=new DashStyle(new double[]{21,130.26},0),DashCap=PenLineCap.Round};
  dc.DrawEllipse(null,arc,new Point(),130,130);dc.Pop();
  foreach(Pixel p in cells){
   double q=Math.Max(0,Math.Min(1,(u-p.delay)/(intro?1.1:.94)));
   double f=intro?Math.Pow(1-q,3):Math.Pow(Math.Sin(Math.PI*q),2);
   double angle=f*(.75+p.a),c=Math.Cos(angle),s=Math.Sin(angle);
   double x=p.x*(1+hover*.045)+f*p.dx,y=p.y*(1+hover*.045)+f*p.dy;
   double side=5.68-f*(2+p.a*2);
   double k=(p.y+72)/145;
   bool red=!intro&&goal==0&&f>.12;
   var ink=red?Ink(1-f*.47,255,116,132):Ink(1-f*(intro?.98:.56),84+state*13+p.a*23,177+k*66+state*10,248-k*48-state*34);
   dc.DrawRoundedRectangle(ink,null,new Rect(x*c-y*s-side/2,x*s+y*c-side/2,side,side),.6,.6);
  }
  dc.Pop();dc.Pop();dc.Pop();
 }
}
}
