using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
class AutoCheck : Form {
 int pos;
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
   Activate();Win.SetForegroundWindow(Handle);await Task.Delay(500);
   if(Win.GetForegroundWindow()!=Handle)throw new Exception("focus");
   Cursor.Position=PointToScreen(new Point(320,200));
   var s=new Session(new Options{Speed=260},new Rectangle(PointToScreen(Point.Empty),new Size(640,420)),2);
   s.Show();
   for(int i=0;i<160&&!s.IsDisposed;i++){
    await Task.Delay(100);
    if(!s.IsDisposed&&i%10==0)Console.WriteLine(pos+" "+s.Doc.Height+" "+s.Controls[0].Text);
   }
   Console.WriteLine("auto pos="+pos+" height="+s.Doc.Height+" result="+s.Result);
   if(pos!=1500||s.Doc.Height!=1920||s.Result!=4)Environment.ExitCode=1;
   if(!s.IsDisposed)s.Command(5);
  }catch(Exception ex){Console.WriteLine(ex.Message);Environment.ExitCode=1;}
  finally{Cursor.Position=old;Close();}
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  var d=new AutoCheck{DoubleBuffered=true,StartPosition=FormStartPosition.CenterScreen,ClientSize=new Size(660,440),Text="ScrollShot AutoCheck"};
  d.Shown+=d.Run;Application.Run(d);
 }
}
