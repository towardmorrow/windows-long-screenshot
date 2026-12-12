using System;
using System.Drawing;
using System.Windows.Forms;
using System.Linq;

class PanelForm : Form
{
    public Color Ink, Surface, Accent = Color.FromArgb(0, 109, 117);
    ToolTip tips = new ToolTip();
    public PanelForm(Options o)
    {
        bool dark = o.Dark();
        Ink = dark ? Color.WhiteSmoke : Color.FromArgb(22, 35, 47);
        BackColor = Surface = dark ? Color.FromArgb(34, 38, 43) : Color.FromArgb(247, 249, 251);
        ForeColor = Ink;
        Font = new Font("Microsoft YaHei UI", 9);
        DoubleBuffered = true;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
    }

    public Button Btn(Control host, string label, Action act, bool main = false, string tip = null)
    {
        Button b = new Button
        {
            Text = label,
            FlatStyle = FlatStyle.Flat,
            Height = host.Parent is Selector ? Math.Max(36, Font.Height + 18) : 34,
            Width = Math.Max(50, 22 + (int)(TextRenderer.MeasureText(label, Font).Width / (host.Parent is Selector ? 1.0 : Math.Max(1, Font.Height / 17.0)))),
            BackColor = main ? Accent : Surface,
            ForeColor = main ? Color.White : Ink,
            Cursor = Cursors.Hand,
            Margin = new Padding(2)
        };
        b.FlatAppearance.BorderSize = 0;
        b.Click += (s, e) => act();
        host.Controls.Add(b);
        if (tip != null)
            tips.SetToolTip(b, tip);
        return b;
    }

    protected override void Dispose(bool d)
    {
        if (d)
            tips.Dispose();
        base.Dispose(d);
    }
}

class Selector : PanelForm
{
    Rectangle desk, sel, was, hover;
    Bitmap bg;
    Point origin;
    int edges;
    bool drag;
    FlowLayoutPanel bar;
    int defaultMode;
    public int Mode = -1;
    public Rectangle Area;
    public Selector(Options o, int mode) : base(o)
    {
        defaultMode = mode;
        IntPtr previous = Win.GetForegroundWindow();
        desk = SystemInformation.VirtualScreen;
        bg = Win.Capture(desk);
        FormBorderStyle = FormBorderStyle.None;
        Bounds = desk;
        TopMost = true;
        KeyPreview = true;
        Cursor = Cursors.Cross;
        bar = new FlowLayoutPanel
        {
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(5),
            BackColor = Surface,
            Cursor = Cursors.Default
        };
        Controls.Add(bar);
        Btn(bar, "窗口", () =>
        {
            sel = Local(Win.Bounds(previous));
            Reposition();
        }, false, "单击窗口内部也可选择");
        Btn(bar, "本屏", () =>
        {
            sel = Local(Screen.FromPoint(Cursor.Position).Bounds);
            Reposition();
        });
        Btn(bar, "全屏", () =>
        {
            sel = ClientRectangle;
            Reposition();
        });
        Btn(bar, "复制", () => Done(0), mode == 0, "Enter");
        Btn(bar, "长截", () => Done(1), mode == 1, "上下滚动均可");
        Btn(bar, "自动", () => Done(2), mode == 2);
        Btn(bar, "横截", () => Done(3));
        Btn(bar, "保存", () => Done(4));
        Btn(bar, "×", Close, false, "Esc");
        Shown += (s, e) =>
        {
            Bounds = desk;
            Activate();
            Reposition();
        };
        foreach (Button b in bar.Controls)
        {
            b.Height = Math.Max(38, Font.Height + 16);
            b.Width = TextRenderer.MeasureText(b.Text, Font).Width + 30;
        }

        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
            if (e.KeyCode == Keys.Enter)
                Done(mode);
            if (e.Control && e.KeyCode == Keys.S)
                Done(4);
            if (e.Control && e.KeyCode == Keys.C)
                Done(0);
        };
        FormClosed += (s, e) => bg.Dispose();
    }

    protected override bool ProcessCmdKey(ref Message m, Keys k)
    {
        if (k == Keys.R)
        {
            sel = Rectangle.Empty;
            hover = sel;
            Reposition();
            return true;
        }

        if (k == Keys.Enter)
        {
            Done(defaultMode);
            return true;
        }

        if (!sel.IsEmpty && k >= Keys.Left && k <= Keys.Down)
        {
            var r = sel;
            r.Offset(k == Keys.Left ? -1 : k == Keys.Right ? 1 : 0, k == Keys.Up ? -1 : k == Keys.Down ? 1 : 0);
            if (ClientRectangle.Contains(r))
                sel = r;
            Reposition();
            return true;
        }

        return base.ProcessCmdKey(ref m, k);
    }

    Rectangle Local(Rectangle r)
    {
        r.Intersect(desk);
        r.Offset(-desk.X, -desk.Y);
        return r;
    }

    void Done(int m)
    {
        if (sel.Width < 4 || sel.Height < 4)
        {
            System.Media.SystemSounds.Beep.Play();
            return;
        }

        Area = sel;
        Area.Offset(desk.Location);
        Mode = m;
        Close();
    }

    void Reposition()
    {
        var a = Local(Screen.FromPoint(Cursor.Position).Bounds);
        int x = sel.IsEmpty ? a.Left + (a.Width - bar.Width) / 2 : sel.Right - bar.Width;
        int y = sel.IsEmpty ? a.Y + 30 : sel.Bottom + 10;
        if (y + bar.Height > a.Bottom)
            y = sel.Top - bar.Height - 10;
        bar.Location = new Point(Math.Max(a.Left, Math.Min(x, a.Right - bar.Width)), Math.Max(a.Top, y));
        bar.Visible = true;
        Invalidate();
    }

    int Hit(Point p)
    {
        var r = sel;
        r.Inflate(7, 7);
        if (sel.IsEmpty || !r.Contains(p))
            return 0;
        int a = (Math.Abs(p.X - sel.Left) < 7 ? 1 : Math.Abs(p.X - sel.Right) < 7 ? 2 : 0) | (Math.Abs(p.Y - sel.Top) < 7 ? 4 : Math.Abs(p.Y - sel.Bottom) < 7 ? 8 : 0);
        return a == 0 ? 16 : a;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right)
        {
            Close();
            return;
        }

        origin = e.Location;
        was = sel;
        edges = Hit(origin);
        drag = Capture = true;
        bar.Hide();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!drag)
        {
            if (sel.IsEmpty)
            {
                for (IntPtr h = Win.GetWindow(Handle, 2); h != IntPtr.Zero; h = Win.GetWindow(h, 2))
                {
                    if (!Win.IsWindowVisible(h))
                        continue;
                    var r = Local(Win.Bounds(h));
                    if (r.Contains(e.Location))
                    {
                        hover = Local(Win.RegionAt(h, Cursor.Position));
                        break;
                    }
                }

                Invalidate();
            }

            int a = Hit(e.Location);
            Cursor = a == 16 ? Cursors.SizeAll : a == 0 ? Cursors.Cross : a < 4 ? Cursors.SizeWE : a == 4 || a == 8 ? Cursors.SizeNS : a == 5 || a == 10 ? Cursors.SizeNWSE : Cursors.SizeNESW;
            return;
        }

        if (edges == 16)
        {
            var r = was;
            r.Offset(e.X - origin.X, e.Y - origin.Y);
            if (ClientRectangle.Contains(r))
                sel = r;
        }
        else
        {
            int l = edges == 0 ? origin.X : (edges & 1) > 0 ? e.X : was.Left, t = edges == 0 ? origin.Y : (edges & 4) > 0 ? e.Y : was.Top;
            int r = edges == 0 || (edges & 2) > 0 ? e.X : was.Right, b = edges == 0 || (edges & 8) > 0 ? e.Y : was.Bottom;
            sel = Rectangle.FromLTRB(Math.Min(l, r), Math.Min(t, b), Math.Max(l, r), Math.Max(t, b));
            sel.Intersect(ClientRectangle);
        }

        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!drag)
            return;
        OnMouseMove(e);
        drag = Capture = false;
        if (sel.Width < 4 || sel.Height < 4)
            sel = hover;
        Reposition();
        Focus();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(bg, 0, 0);
        Rectangle r = sel.IsEmpty && !drag ? hover : sel;
        using (var b = new SolidBrush(Color.FromArgb(99, 5, 14, 23)))
        {
            g.ExcludeClip(r);
            g.FillRectangle(b, ClientRectangle);
            g.ResetClip();
        }

        if (r.Width <= 0)
            return;
        using (var p = new Pen(Color.Turquoise, 2))
            g.DrawRectangle(p, r);
        if (!sel.IsEmpty)
            foreach (int x in new[]
            {
                r.Left,
                r.Left + r.Width / 2,
                r.Right
            }

            )
                foreach (int y in new[]
                {
                    r.Top,
                    r.Top + r.Height / 2,
                    r.Bottom
                }

                )
                    if (x != r.Left + r.Width / 2 || y != r.Top + r.Height / 2)
                        g.FillEllipse(Brushes.White, x - 4, y - 4, 8, 8);
        TextRenderer.DrawText(g, "  " + r.Width + " × " + r.Height + " px  ", Font, new Point(r.X, Math.Max(0, r.Y - 24)), Color.White, Accent);
    }
}
