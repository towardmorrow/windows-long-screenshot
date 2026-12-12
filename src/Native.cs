using System;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Web.Script.Serialization;
using Microsoft.Win32;

static class Win
{
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
    public static void RaisePanel(IntPtr hwnd)
    {
        SetWindowPos(hwnd, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }

    [DllImport("user32.dll")]
    public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, int key);
    [DllImport("user32.dll")]
    public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")]
    public static extern IntPtr WindowFromPoint(Point p);
    [DllImport("user32.dll")]
    public static extern IntPtr GetAncestor(IntPtr h, int flags);
    [DllImport("user32.dll")]
    public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]
    public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")]
    public static extern bool IsWindow(IntPtr h);
    [DllImport("user32.dll")]
    public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")]
    public static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")]
    public static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    public static extern bool SetWindowDisplayAffinity(IntPtr h, uint flags);
    [DllImport("dwmapi.dll")]
    public static extern int DwmFlush();
    [DllImport("dwmapi.dll")]
    static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
    public static void Round(Form f)
    {
        int v = 2;
        DwmSetWindowAttribute(f.Handle, 33, ref v, 4);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Box
    {
        public int x, y, r, b;
    }

    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr h, out Box b);
    public static Rectangle Bounds(IntPtr h)
    {
        Box b;
        GetWindowRect(h, out b);
        return Rectangle.FromLTRB(b.x, b.y, b.r, b.b);
    }

    [DllImport("user32.dll")]
    static extern IntPtr ChildWindowFromPointEx(IntPtr parent, Point p, uint flags);
    [DllImport("user32.dll")]
    static extern bool ScreenToClient(IntPtr h, ref Point pt);
    public static Rectangle RegionAt(IntPtr h, Point p)
    {
        var r = Bounds(h);
        for (int depth = 0; depth < 12; depth++)
        {
            var pt = p;
            if (!ScreenToClient(h, ref pt))
                break;
            var sub = ChildWindowFromPointEx(h, pt, 7);
            if (sub == IntPtr.Zero || sub == h)
                break;
            var box = Rectangle.Intersect(r, Bounds(sub));
            if (box.Width < 120 || box.Height < 100)
                break;
            h = sub;
            r = box;
        }

        return r;
    }

    public static IntPtr Root(Point p)
    {
        return GetAncestor(WindowFromPoint(p), 2);
    }

    [StructLayout(LayoutKind.Sequential)]
    struct Input
    {
        public uint type, padding;
        public int x, y, data, flags, time;
        public IntPtr extra;
    }

    [DllImport("user32.dll")]
    static extern uint SendInput(uint n, Input[] p, int size);
    public static bool Wheel(int d)
    {
        return SendInput(1, new[] { new Input { data = d, flags = 2048 } }, Marshal.SizeOf(typeof(Input))) == 1;
    }

    public static Bitmap Capture(Rectangle r)
    {
        if (r.Width < 1 || r.Height < 1 || (long)r.Width * r.Height > 50000000)
            throw new Exception("选区过大或无效");
        var b = new Bitmap(r.Width, r.Height, PixelFormat.Format32bppRgb);
        try
        {
            using (var g = Graphics.FromImage(b))
                g.CopyFromScreen(r.Location, Point.Empty, r.Size);
            return b;
        }
        catch
        {
            b.Dispose();
            throw;
        }
    }

    public static Frame Grab(Rectangle r, bool horizontal)
    {
        using (var b = Capture(r))
        {
            var f = Frame.Read(b);
            return horizontal ? f.Transpose() : f;
        }
    }
}

public class Options
{
    public string[] Keys =
    {
        "Alt+S",
        "Alt+Shift+S",
        "Alt+Shift+A",
        "Alt+Shift+D",
        "Enter",
        "Escape",
        "Space",
        "Ctrl+Z",
        "Ctrl+S",
        "Ctrl+C"
    };
    public int Theme = 0, Speed = 500, Seconds = 120, Limit = 100000, Quality = 93, Page = 12000, Left = 0, Right = 0, Top = 0, Bottom = 0;
    public bool Fixed = true, KeepTop = true, KeepBottom = true, Up = false, Preview = true, Review = false, Notify = true, AutoSave = false, Jpeg = false, Restore = false, Split = false;
    public string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "ScrollShot"), Prefix = "ScrollShot";
    static string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ScrollShot", "options.json");
    public static Options Load()
    {
        try
        {
            var o = new JavaScriptSerializer().Deserialize<Options>(File.ReadAllText(file));
            if (o.Keys.Length == 10)
                return o;
        }
        catch
        {
        }

        return new Options();
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file));
        File.WriteAllText(file, new JavaScriptSerializer().Serialize(this));
    }

    public bool Dark()
    {
        return Theme == 2 || Theme == 0 && Convert.ToInt32(Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)) == 0;
    }
}

class Hotkeys : NativeWindow, IDisposable
{
    public Action<int> Fire;
    public string Conflicts = "";
    public Hotkeys()
    {
        CreateHandle(new CreateParams());
    }

    public void Clear()
    {
        for (int i = 0; i < 10; i++)
            Win.UnregisterHotKey(Handle, 400 + i);
    }

    public void Bind(Options o, bool session)
    {
        Clear();
        Conflicts = "";
        for (int i = session ? 4 : 0; i < (session ? 10 : 4); i++)
            try
            {
                Keys k = (Keys)new KeysConverter().ConvertFromInvariantString(o.Keys[i]);
                uint m = (uint)(k.HasFlag(Keys.Alt) ? 1 : 0) | (uint)(k.HasFlag(Keys.Control) ? 2 : 0) | (uint)(k.HasFlag(Keys.Shift) ? 4 : 0);
                if ((i < 4 && m == 0) || !Win.RegisterHotKey(Handle, 400 + i, m | 0x4000, (int)(k & Keys.KeyCode)))
                    Conflicts += o.Keys[i] + " ";
            }
            catch
            {
                Conflicts += o.Keys[i] + " ";
            }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 786 && Fire != null)
            Fire(m.WParam.ToInt32() - 400);
        else
            base.WndProc(ref m);
    }

    public void Dispose()
    {
        Clear();
        DestroyHandle();
    }
}
