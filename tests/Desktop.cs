using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Runtime.InteropServices;
using System.Linq;
using System.IO;
using System.Diagnostics;

class Desktop : Form
{
    [DllImport("user32.dll")]
    static extern void keybd_event(byte k, byte scan, uint flags, UIntPtr v);
    [DllImport("user32.dll")]
    static extern int CountClipboardFormats();
    [DllImport("user32.dll")]
    static extern int GetGuiResources(IntPtr p, int t);
    static void Key(int k, bool up)
    {
        keybd_event((byte)k, 0, up ? 2u : 0u, UIntPtr.Zero);
    }

    static void Press(int k)
    {
        Key(k, false);
        Key(k, true);
    }

    static void Log(string s)
    {
        File.AppendAllText("tests/results/desktop.txt", s + "\r\n");
    }

    static App app;
    int position = 0;
    Frame truth;
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        position = Math.Max(0, Math.Min(1500, position - e.Delta));
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var b = truth.Slice(position, 420).Image())
            e.Graphics.DrawImageUnscaled(b, 0, 0);
    }

    void Check(bool condition, string name)
    {
        if (!condition)
            throw new Exception(name);
        Log("PASS " + name);
    }

    static T Get<T>()
        where T : Form
    {
        return Application.OpenForms.OfType<T>().FirstOrDefault();
    }

    async Task<T> Wait<T>()
        where T : Form
    {
        for (int i = 0; i < 50; i++)
        {
            var f = Get<T>();
            if (f != null && f.Visible)
                return f;
            await Task.Delay(50);
        }

        throw new Exception("Timeout " + typeof(T));
    }

    void Mouse(Selector f, string action, int x, int y)
    {
        var p = f.PointToClient(PointToScreen(new Point(x, y)));
        typeof(Selector).GetMethod("OnMouse" + action, System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(f, new object[] { new MouseEventArgs(MouseButtons.Left, 1, p.X, p.Y, 0) });
    }

    async Task Begin(bool auto, bool cancel, bool plain = false)
    {
        Activate();
        await Task.Delay(350);
        if(Win.GetForegroundWindow()!=Handle){
            Win.SetForegroundWindow(Handle);
            for(int count=0;count<20&&Win.GetForegroundWindow()!=Handle;count++)await Task.Delay(100);
        }
        Log("foreground available "+(Win.GetForegroundWindow()!=IntPtr.Zero));
        Check(Win.GetForegroundWindow() == Handle, "target focus");
        var sw = Stopwatch.StartNew();
        Key(18, false);
        Key(16, false);
        Press(plain ? 68 : auto ? 65 : 83);
        Key(16, true);
        Key(18, true);
        var f = await Wait<Selector>();
        Log("selector ms=" + sw.ElapsedMilliseconds);
        await Task.Delay(120);
        Check(Win.GetForegroundWindow() == f.Handle, "selector focus");
        if (cancel)
        {
            Press(27);
            await Task.Delay(250);
            Check(Get<Selector>() == null, "cancel");
            return;
        }

        Cursor.Position=PointToScreen(new Point(312,205));
        Mouse(f, "Down", 0, 0);
        Mouse(f, "Move", 640, 420);
        Mouse(f, "Up", 640, 420);
        Press(13);
    }

    async void Test(object sender, EventArgs e)
    {
        var old = Cursor.Position;
        try
        {
            using (var g = CreateGraphics())
                Log("dpi=" + g.DpiX + " desktop=" + SystemInformation.VirtualScreen);
            Cursor.Position = PointToScreen(new Point(312, 205));
            await Begin(false, false, true);
            var single = await Wait<Review>();
            await Task.Delay(250);
            Check(single.Text.Contains("640 × 420"), "normal capture");
            single.Close();
            await Task.Delay(300);
            await Begin(false, false);
            var session = await Wait<Session>();
            await Task.Delay(400);
            for (int j = 1; j <= 6; j++)
            {
                Log("focus="+(Win.GetForegroundWindow()==Handle)+" pointer="+(Win.Root(Cursor.Position)==Handle));
                Check(Win.GetForegroundWindow() == Handle && Win.Root(Cursor.Position) == Handle, "target " + j);
                Win.Wheel(-120);
                await Task.Delay(300);
                Check(session.Doc.Pos == position && position == 120 * j, "scroll " + position + " got " + session.Doc.Pos);
            }

            int err = 0;
            var render = session.Doc.Render(0, session.Doc.Height);
            for (int i = 0; i < render.P.Length; i++)
                if (((render.P[i] ^ truth.P[i]) & 0xffffff) != 0)
                    err++;
            Check(err == 0, "pixel errors=" + err + " height=" + render.H);
            Win.Wheel(120);
            await Task.Delay(420);
            var trimmed = session.Doc.Render(0, session.Doc.Height);
            Check(trimmed.H == 1020 && trimmed.P.Select((v,i) => ((v ^ truth.P[i]) & 0xffffff) == 0).All(x=>x), "reverse trim to 1020");
            Win.Wheel(-120);
            await Task.Delay(420);
            Check(session.Doc.Height == 1140, "restore after trim");
            var output = new Output(session.Doc, false, new Options { Folder = Path.GetFullPath("tests/results"), Page = 500 });
            await output.Save(false, true);
            var files = Directory.GetFiles("tests/results", "ScrollShot_*_003.png").OrderBy(s => s).Last();
            int offset = 0;
            for (int j = 1; j <= 3; j++)
                using (var part = new Bitmap(files.Replace("_003.png", "_00" + j + ".png")))
                {
                    var pixels = Frame.Read(part).P;
                    for (int i = 0; i < pixels.Length; i++)
                        if (((pixels[i] ^ truth.P[offset + i]) & 0xffffff) != 0)
                            throw new Exception("split pixel mismatch");
                    offset += pixels.Length;
                }

            Check(offset == render.P.Length, "split pixel round trip");
            using (var other = new Form
            {
                Text = "Focus test"
            }

            )
            {
                other.Show();
                other.Activate();
                await Task.Delay(400);
                using (var probe = new Hotkeys())
                {
                    probe.Bind(new Options(), true);
                    Check(probe.Conflicts == "", "released hotkeys");
                }

                other.Close();
                Activate();
                await Task.Delay(400);
                Check(session.AcceptKeys, "focus returned");
                session.Command(6);await Task.Delay(300);
            }

            bool clip = CountClipboardFormats() == 0;
            Check(Win.GetForegroundWindow() == Handle, "finish target");
            Press(13);
            await Task.Delay(650);
            var review = await Wait<Review>();
            Check(review.Text.Contains("1140"), "Enter review");
            if (clip)
            {
                review.Close();
                await output.Copy();
                using (var image = Clipboard.GetImage())
                    Check(image != null && image.Height == 1140, "clipboard");
            }
            else
            {
                Log("SKIP clipboard occupied");
                review.Close();
            }

            Check(Get<Session>() == null, "session closed");
            await Begin(false, true);
            position = 0;
            Invalidate();
            await Begin(true, false);
            session = await Wait<Session>();
            for (int j = 0; j < 150 && session.Doc.Height < 1920; j++)
                await Task.Delay(100);
            Check(position == 1500 && session.Doc.Height == 1920, "auto wheel " + position + " h=" + session.Doc.Height);
            for (int j = 0; j < 120 && Get<Review>() == null; j++)
                await Task.Delay(100);
            var autoReview = await Wait<Review>();
            await Task.Delay(300);
            Log(autoReview.Text);
            Check(autoReview.Text.Contains("1920"), "auto end");
            autoReview.Close();
            await Task.Delay(250);
            await Begin(false, false);
            session = await Wait<Session>();
            await Task.Delay(400);
            Check(Win.GetForegroundWindow() == Handle && Win.Root(Cursor.Position) == Handle, "up target");
            Win.Wheel(120);
            await Task.Delay(450);
            Check(session.Doc.Lo == -120, "up");
            Win.Wheel(-120);
            await Task.Delay(450);
            Check(session.Doc.Height == 420 && session.Doc.Pos == 0, "backtrack");
            session.Command(5);
            await Task.Delay(250);
            await new Output(session.Doc, false, new Options { Jpeg = true, Folder = Path.GetFullPath("tests/results") }).Save(false, false);
            using (var web = new WebBrowser
            {
                Size = new Size(660, 440),
                ScrollBarsEnabled = true,
                AllowWebBrowserDrop = false
            }

            )
            {
                Controls.Add(web);
                web.DocumentText = "<!doctype html><html><body style='font:18px Arial'>" + String.Join("", Enumerable.Range(1, 100).Select(i => "<p>Row " + i + " Windows HTML " + (i * 493721) + " content " + (i * 54647) + "</p>")) + "</body></html>";
                await Task.Delay(800);
                web.Focus();
                await Begin(false, false);
                session = await Wait<Session>();
                await Task.Delay(350);
                Check(Win.GetForegroundWindow() == Handle && Win.Root(Cursor.Position) == Handle, "html target");
                Win.Wheel(-120);
                await Task.Delay(800);
                Check(session.Doc.Pos > 0, "HTML actual h=" + session.Doc.Height + " pos=" + session.Doc.Pos);
                session.Command(5);
                await Task.Delay(300);
                Controls.Remove(web);
            }

            using (var prefs = new Prefs(new Options()))
            {
                prefs.Show();
                await Task.Delay(150);
                Log("prefs " + prefs.Size);
                using (var b = new Bitmap(prefs.Width, prefs.Height))
                {
                    prefs.DrawToBitmap(b, new Rectangle(Point.Empty, prefs.Size));
                    b.Save("tests/results/prefs.png", System.Drawing.Imaging.ImageFormat.Png);
                }

                prefs.Close();
            }

            Log("GDI=" + GetGuiResources(Process.GetCurrentProcess().Handle, 0) + " peakMB=" + Process.GetCurrentProcess().PeakWorkingSet64 / 1048576);
        }
        catch (Exception ex)
        {
            Log("FAIL " + ex);
            Environment.ExitCode = 1;
        }
        finally
        {
            Cursor.Position = old;
            app.ExitThread();
            Application.Exit();
        }
    }

    [STAThread]
    static void Main()
    {
        File.WriteAllText("tests/results/desktop.txt", "");
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        var d = new Desktop
        {
            Text = "ScrollShot • Desktop test",
            StartPosition = FormStartPosition.CenterScreen,
            ClientSize = new Size(660, 440),
            DoubleBuffered = true
        };
        using (var b = new Bitmap(640, 1920))
        using (var g = Graphics.FromImage(b))
        {
            g.Clear(Color.White);
            var rng = new Random(46);
            for (int y = 0; y < 1920; y += 32)
            {
                g.DrawString(y + "  ScrollShot 中文对齐实验 " + rng.Next() + "   " + rng.Next(), SystemFonts.MenuFont, Brushes.Black, 15, y);
                g.FillRectangle(Brushes.Teal, 450, y, rng.Next(20, 160), 15);
            }

            d.truth = Frame.Read(b);
        }

        app = new App(new Options { Notify = false, Review = true, Speed = 260 });
        d.Shown += d.Test;
        d.Show();
        Application.Run(app);
    }
}



