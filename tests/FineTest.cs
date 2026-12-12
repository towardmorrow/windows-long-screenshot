using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;
using System.Threading.Tasks;
using System.Reflection;
class FineTest:Form
{
    static void Mouse(Form f,string name, MouseButtons b,int y)
    {
        typeof(FineAdjust).GetMethod("OnMouse"+name, BindingFlags.NonPublic|BindingFlags.Instance).Invoke(f,new object[]{new MouseEventArgs(b,1,200,y,0)});
    }
    static void Check(bool ok,string name)
    {
        if(!ok)throw new Exception(name);
        Console.WriteLine("PASS "+name);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        for(int i=0;i<24;i++) e.Graphics.DrawString("Local test "+i,Font,Brushes.Teal,25,i*26);
    }
    async void Run(object sender,EventArgs ev)
    {
        Session s=null;
        try{
            await Task.Delay(400);
            var box=new Rectangle(PointToScreen(new Point(10,10)),new Size(640,420));
            if(Win.Root(new Point(box.X+320,box.Y+210))!=Handle)throw new Exception("test obscured");
            s=new Session(new Options(),box,1);
            s.Show();
            var btn=s.Controls.OfType<FlowLayoutPanel>().Single().Controls.OfType<Button>().First(b=>b.Text=="微调终点");
            Check(btn.Visible && btn.Bottom<=btn.Parent.ClientSize.Height,"button visible");
            btn.PerformClick();
            var f=Application.OpenForms.OfType<FineAdjust>().Single();
            Check(f.Bounds==box,"physical bounds");
            Mouse(f,"Down",MouseButtons.Left,420);
            Mouse(f,"Move",MouseButtons.Left,389);
            Mouse(f,"Up",MouseButtons.Left,389);
            Check(s.Doc.Height==389,"drag -31");
            Mouse(f,"Down",MouseButtons.Left,389);
            Mouse(f,"Up",MouseButtons.Left,390);
            Check(s.Doc.Height==390,"drag +1");
            Mouse(f,"Down",MouseButtons.Right,260);
            Check(s.Doc.Height==420,"right reset");
            Mouse(f,"Down",MouseButtons.Left,370);
            Mouse(f,"Up",MouseButtons.Left,350);
            s.Command(4);
            Check(s.Result==4&&f.IsDisposed,"finish");
            using(var b=new Output(s.Doc,false,new Options()).Piece(0,s.Doc.Height))
                Check(b.Width==640&&b.Height==350,"output pixels");
        }catch(Exception ex){Console.WriteLine(ex);Environment.ExitCode=1;}
        finally{if(s!=null&&!s.IsDisposed)s.Command(5);Close();}
    }
    [STAThread]static void Main(){
        Application.EnableVisualStyles();
        var t=new FineTest{StartPosition=FormStartPosition.CenterScreen,TopMost=true,ClientSize=new Size(680,460),Text="ScrollShot • Fine drag test"};
        t.Shown+=t.Run;
        Application.Run(t);
    }
}
