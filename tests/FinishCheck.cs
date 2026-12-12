using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
class FinishCheck : Form {
 int pos;
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern IntPtr GetWindow(IntPtr h,int cmd);
 [System.Runtime.InteropServices.DllImport("user32.dll")]static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
 protected override void OnPaint(PaintEventArgs e){
  var r=new Random(46);
  for(int y=0;y<1920;y+=32){
   e.Graphics.DrawString(y+"   ScrollShot "+r.Next()+"  "+r.Next(),SystemFonts.MenuFont,Brushes.Black,15,y-pos);
   e.Graphics.FillRectangle(Brushes.Teal,450,y-pos,r.Next(20,160),15);
  }
 }
 protected override void OnMouseWheel(MouseEventArgs e){pos=Math.Max(0,Math.Min(1500,pos-e.Delta));Invalidate();}
 async void Run(object sender,EventArgs args){
  var old=Cursor.Position;
  try{
   await Task.Delay(350);Activate();Win.SetForegroundWindow(Handle);await Task.Delay(500);
   Console.WriteLine("initial focus="+(Win.GetForegroundWindow()==Handle));
   for(int trial=0;trial<2;trial++){
    pos=0;Refresh();Win.DwmFlush();Activate();await Task.Delay(300);
    var s=new Session(new Options(),new Rectangle(PointToScreen(Point.Empty),new Size(640,420)),1);
    s.Show();Activate();Win.SetForegroundWindow(Handle);await Task.Delay(350);
    if(Win.GetForegroundWindow()!=Handle){Console.WriteLine("no focus, stopping");s.Command(5);throw new Exception("focus lost");}
    pos=trial==0?180:900;Refresh();Win.DwmFlush();
    bool warned=false;
    var guard=new Timer{Interval=80};
    guard.Tick+=(a,b)=>{
     var h=Win.GetForegroundWindow();
     if(h!=IntPtr.Zero&&GetWindow(h,4)==s.Handle&&h!=Handle){
       warned=true;PostMessage(h,273,(IntPtr)7,IntPtr.Zero);
     }
    };
    guard.Start();s.Command(4);await Task.Delay(1150);guard.Dispose();
    Console.WriteLine("trial="+trial+" height="+s.Doc.Height+" result="+s.Result+" warned="+warned);
    if(trial==0&&(s.Doc.Height!=600||s.Result!=4||warned))throw new Exception("finish");
    if(trial==1){
     if(!warned||s.Result!=-1||s.Doc.Height!=420)throw new Exception("missing warning");
     Activate();pos=180;Refresh();await Task.Delay(500);
     if(s.Doc.Height!=600)throw new Exception("recovery");
     Console.WriteLine("PASS recovery");s.Command(5);
    }
   }
  }catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}
  finally{Cursor.Position=old;Close();}
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  var d=new FinishCheck{DoubleBuffered=true,StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(660,440),Text="ScrollShot FinishCheck"};
  d.Shown+=d.Run;Application.Run(d);
 }
}


