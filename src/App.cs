using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Threading;
using System.Linq;

class App : ApplicationContext
{
    Options o = Options.Load();
    NotifyIcon tray = new NotifyIcon();
    Hotkeys keys = new Hotkeys();
    Session live;
    bool active, quit;
    static string[] names =
    {
        "智能截图",
        "手动长截图",
        "自动长截图",
        "普通截图"
    };
    [STAThread]
    public static void Main(string[] args)
    {
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        bool owner;
        using (var signal = new EventWaitHandle(false, EventResetMode.AutoReset, "Local\\ScrollShot_Invite", out owner))
        {
            if (!owner)
            {
                signal.Set();
                return;
            }

            var app = new App();
            using (var smoke = new System.Windows.Forms.Timer
            {
                Interval = 5200
            }

            )
            {
                if (args.Contains("--smoke"))
                {
                    smoke.Tick += (s, e) => app.ExitThread();
                    smoke.Start();
                }

                var wait = ThreadPool.RegisterWaitForSingleObject(signal, (s, t) => WinPost(app.keys.Handle, 786, (IntPtr)400, IntPtr.Zero), null, -1, false);
                Application.Run(app);
                wait.Unregister(null);
            }
        }
    }

    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")]
    static extern bool WinPost(IntPtr h, int m, IntPtr w, IntPtr l);
    public App(Options custom = null)
    {
        if (custom != null)
            o = custom;
        if (SynchronizationContext.Current == null)
            SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
        tray.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        tray.Text = "ScrollShot  ·  " + o.Keys[0];
        tray.Visible = true;
        var menu = new ContextMenuStrip();
        for (int j = 0; j < 4; j++)
        {
            int i = j;
            menu.Items.Add(names[i], null, (s, e) => Start(i));
        }

        menu.Items.Add("打开保存目录", null, (s, e) =>
        {
            try
            {
                Directory.CreateDirectory(o.Folder);
                Process.Start("explorer.exe", "\"" + o.Folder + "\"");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        });
        menu.Items.Add("设置", null, (s, e) => Settings());
        menu.Items.Add("检查快捷键", null, (s, e) => MessageBox.Show(keys.Conflicts == "" ? "启动快捷键已注册。会话键在截图时检测。" : "冲突 " + keys.Conflicts));
        menu.Items.Add("关于", null, (s, e) => MessageBox.Show("ScrollShot   0.9.4  /  x64\n本地处理 · 无网络上传 · 无第三方运行库"));
        menu.Items.Add("退出", null, (s, e) =>
        {
            if (live != null)
            {
                quit = true;
                live.Command(5);
            }
            else if (!active)
                ExitThread();
            else
                MessageBox.Show("请先结束当前操作");
        });
        tray.ContextMenuStrip = menu;
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == MouseButtons.Left)
                Start(0);
        };
        keys.Fire = i =>
        {
            if (i < 4)
                Start(i);
            else if (live != null && live.AcceptKeys)
                live.Command(i);
        };
        Bind();
        Notify("已就绪  ·  " + o.Keys[0] + " 框选，右键托盘可设置");
    }

    void Bind()
    {
        keys.Bind(o, false);
        if (keys.Conflicts != "")
            MessageBox.Show("快捷键已占用，请在托盘设置中修改 " + keys.Conflicts);
    }

    void Notify(string s)
    {
        if (o.Notify)
            tray.ShowBalloonTip(1800, "ScrollShot", s, ToolTipIcon.Info);
    }

    void Settings()
    {
        if (active)
            return;
        active = true;
        keys.Clear();
        try
        {
            using (var f = new Prefs(Options.Load()))
                if (f.ShowDialog() == DialogResult.OK)
                    o = Options.Load();
            tray.Text = "ScrollShot  ·  " + o.Keys[0];
        }
        finally
        {
            active = false;
            Bind();
        }
    }

    async void Start(int id)
    {
        if (active)
            return;
        active = true;
        Output output = null;
        try
        {
            await Task.Delay(60);
            int mode = id == 3 ? 0 : id;
            Rectangle area;
            using (var select = new Selector(o, mode))
            {
                select.ShowDialog();
                area = select.Area;
                mode = select.Mode;
            }

            if (mode < 0)
                return;
            Win.DwmFlush();
            await Task.Delay(95);
            bool save = mode == 4, copy = false;
            if (mode == 0 || save)
                output = new Output(new Stitch(Win.Grab(area, false)), false, o);
            else
            {
                keys.Bind(o, true);
                if (keys.Conflicts != "")
                {
                    MessageBox.Show("会话键冲突，请修改 " + keys.Conflicts);
                    return;
                }

                live = new Session(o, area, mode);
                var done = new TaskCompletionSource<int>();
                live.FormClosed += (s, e) => done.TrySetResult(live.Result);
                live.FocusChanged = focused =>
                {
                    if (!focused)
                        keys.Clear();
                    else
                    {
                        keys.Bind(o, true);
                        if (keys.Conflicts != "")
                            Notify("快捷键冲突，请使用面板按钮 " + keys.Conflicts);
                    }
                };
                live.Show();
                int result = await done.Task;
                keys.Clear();
                var session = live;
                live = null;
                if (result < 0 || result == 5)
                    return;
                save = result == 8;
                copy = result == 9;
                output = new Output(session.Doc, session.Horizontal, o);
            }

            keys.Clear();
            if (save)
            {
                if (await output.Save(true, o.Split))
                    Notify("已保存");
                else
                    ShowImage(output);
                return;
            }

            if (o.AutoSave)
                await output.Save(false, o.Split);
            if (o.Review && !copy)
                ShowImage(output);
            else
            {
                await output.Copy();
                Notify("已复制  " + output.Crop.Width + " × " + output.Crop.Height + " px");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, "ScrollShot");
            if (output != null)
                ShowImage(output);
        }
        finally
        {
            if (live != null)
            {
                live.Dispose();
                live = null;
            }

            active = false;
            if (quit)
                ExitThread();
            else
                Bind();
        }
    }

    void ShowImage(Output output)
    {
        using (var f = new Review(output, o))
            f.ShowDialog();
    }

    protected override void ExitThreadCore()
    {
        keys.Dispose();
        tray.Visible = false;
        tray.Dispose();
        base.ExitThreadCore();
    }
}
