using System;
using System.Drawing;
class Replay {
 static int failures;
 static Frame View(Frame f,int p,int h,bool overlay){
  var b=f.Slice(p,h);
  if(overlay)for(int y=h-110;y<h-46;y++)for(int x=-32;x<32;x++)
   if(x*x+(y-h+78)*(y-h+78)<1024)b.P[y*f.W+f.W/2+x]=Math.Abs(x)<2?0xffffff:0x222222;
  return b;
 }
 static void Run(Frame f,int h,int step,bool overlay){
  var s=new Stitch(View(f,0,h,overlay)){Fixed=true};
  int p=0;
  while(p<f.H-h){
   int d=Math.Min(step,f.H-h-p);int got=s.Add(View(f,p+d,h,overlay));
   if(d!=got){Console.WriteLine("FAIL h={0} step={1} overlay={2} y={3} got={4} score={5:F2}",h,step,overlay,p,got,s.Match.Score);failures++;return;}
   p+=d;
  }
  if(s.Height!=f.H)throw new Exception("height");
  if(!overlay)for(int y=0;y<f.H;y+=128){
   var z=s.Render(y,Math.Min(128,f.H-y));
   for(int i=0;i<z.P.Length;i++)if(z.P[i]!=f.P[y*f.W+i])throw new Exception("pixel");
  }
  Console.WriteLine("PASS h={0} step={1} overlay={2} height={3}",h,step,overlay,s.Height);
 }
 static int Main(string[] args){
  foreach(string file in args)using(var bmp=new Bitmap(file)){
   var a=Frame.Read(bmp);Console.WriteLine(a.W+"x"+a.H);
   foreach(int h in new[]{960,1081,1280})foreach(int step in new[]{200,600,750}){
    Run(a,h,step,false);Run(a,h,step,true);
   }
  }
  return failures;
 }
}

