using System;
using System.Drawing;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Diagnostics;

class Session : PanelForm
{
    public Stitch Doc;
    public bool Horizontal;
    public int Result = -1;
    Options o;
    Rectangle rect;
    IntPtr target;
    bool auto, busy, paused, closing, recover, waiting, started;
    int still, idle, wheels, step = 1, delay, max, requested = -1;
    long due, lastChange, previewTime;
    Stopwatch time = Stopwatch.StartNew();
    Timer timer = new Timer
    {
        Interval = 40
    };
    Form outline;
    FineAdjust adjust;
    Button fine;
    bool finishing;
    FlowLayoutPanel row;
    public Action<bool> FocusChanged;
    bool suspended;
    readonly AlignmentNotice notice = new AlignmentNotice();
    public bool AcceptKeys
    {
        get
        {
            return Win.GetForegroundWindow() == target && !suspended;
        }
    }

    Label status;
    PictureBox thumb;
    Button pause;
    Point anchor;
    bool dragging;
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21)
        {
            m.Result = (IntPtr)3;
            return;
        }

        base.WndProc(ref m);
    }

    protected override bool ShowWithoutActivation
    {
        get
        {
            return true;
        }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var p = base.CreateParams;
            p.ExStyle |= 0x08000000 | 0x80;
            return p;
        }
    }

    public Session(Options opt, Rectangle area, int mode) : base(opt)
    {
        o = opt;
        rect = Rectangle.FromLTRB(area.Left + o.Left, area.Top + o.Top, area.Right - o.Right, area.Bottom - o.Bottom);
        if (rect.Height < 64 || rect.Width < 64)
            throw new Exception("滚动选区扣除裁边后至少 64 × 64 像素");
        auto = mode == 2;
        Horizontal = mode == 3;
        delay = o.Speed;
        Point center = new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
        target = Win.Root(center);
        if (target == IntPtr.Zero)
            throw new Exception("未找到目标窗口");
        Win.SetForegroundWindow(target);
        var f = Win.Grab(rect, Horizontal);
        int lit = 0;
        for (int j = 0; j < f.P.Length; j += 41)
            lit |= f.P[j] & 0xffffff;
        if (lit == 0)
            throw new Exception("画面全黑，窗口可能不支持截图");
        Doc = new Stitch(f)
        {
            Fixed = o.Fixed,
            KeepTop = o.KeepTop,
            KeepBottom = o.KeepBottom
        };
        max = Math.Min(o.Limit, Math.Max(1, 512 * 1024 * 1024 / 4 / f.W));
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        Width = 232;
        status = new Label
        {
            Location = new Point(12, 9),
            Size = new Size(208, 64),
            Cursor = Cursors.SizeAll
        };
        Controls.Add(status);
        status.MouseDown += (s, e) =>
        {
            anchor = e.Location;
            dragging = true;
        };
        status.MouseMove += (s, e) =>
        {
            if (dragging)
                Location = new Point(Left + e.X - anchor.X, Top + e.Y - anchor.Y);
        };
        status.MouseUp += (s, e) => dragging = false;
        thumb = new PictureBox
        {
            Bounds = new Rectangle(10, 78, 212, 215),
            SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.FromArgb(38, 47, 56),
            Visible = o.Preview
        };
        Controls.Add(thumb);
        row = new FlowLayoutPanel
        {
            Size = new Size(224, Horizontal ? 80 : 119),
            Left = 5
        };
        Controls.Add(row);
        Btn(row, "完成", () => Command(4), true);
        pause = Btn(row, "暂停", () => Command(6));
        Btn(row, "撤销", () => Command(7));
        Btn(row, "预览", () =>
        {
            thumb.Visible = !thumb.Visible;
            row.Top = thumb.Visible ? thumb.Bottom + 6 : thumb.Top;
            Height = row.Bottom + 6;
            Position();
            if (!busy)
                UpdateThumb();
        });
        Btn(row, "保存", () => Command(8));
        Btn(row, "取消", () => Command(5));
        if (!Horizontal)
        {
            fine = Btn(row, "微调终点", () => Command(10), true, "点击后，在选区按住左键上下拖动");
            fine.Width = 208;
        }
        row.Top = o.Preview ? 300 : 78;
        Height = row.Bottom + 6;
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
        {
            float z = g.DpiX / 96f;
            Scale(new SizeF(z, z));
        }

        Position();
        Shown += (s, e) =>
        {
            outline = new Outline(rect);
            outline.Show(this);
            Win.Round(this);
            bool excluded = Win.SetWindowDisplayAffinity(Handle, 17);
            if (!excluded && Bounds.IntersectsWith(rect))
            {
                Info("请把面板拖到选区外");
            }

            Win.SetForegroundWindow(target);
            UpdateThumb();
            timer.Start();
        };
        timer.Tick += Tick;
        FormClosed += (s, e) =>
        {
            timer.Dispose();
            if (adjust != null) adjust.Dispose();
            if (outline != null)
                outline.Dispose();
            if (thumb.Image != null)
                thumb.Image.Dispose();
        };
        FormClosing += (s, e) =>
        {
            if (busy)
            {
                e.Cancel = true;
                requested = 5;
            }
            else
                closing = true;
        };
    }

    void Position()
    {
        var a = Screen.FromRectangle(rect).WorkingArea;
        Left = rect.Right + 12 + Width <= a.Right ? rect.Right + 12 : rect.Left - 12 - Width >= a.Left ? rect.Left - 12 - Width : a.Right - Width - 8;
        Top = Math.Max(a.Top, Math.Min(rect.Top, a.Bottom - Height));
        if (Bounds.IntersectsWith(rect) && rect.Top - Height > a.Top)
            Top = rect.Top - Height - 5;
        if (Bounds.IntersectsWith(rect) && rect.Bottom + Height < a.Bottom)
            Top = rect.Bottom + 4;
    }

    void UpdateThumb()
    {
        if (!thumb.Visible)
            return;
        var old = thumb.Image;
        var b = Doc.Thumb();
        if (Horizontal)
            b.RotateFlip(RotateFlipType.Rotate90FlipX);
        thumb.Image = b;
        if (old != null)
            old.Dispose();
    }

    void Info(string msg)
    {
        status.Text = (Horizontal ? Doc.Height + " × " + Doc.Width : Doc.Width + " × " + Doc.Height) + " px   ·   " + (auto ? "自动" : "手动") + "\n" + msg;
    }

    void Pause(string reason)
    {
        notice.Reset();
        status.ForeColor = Ink;
        paused = true;
        pause.Text = "继续";
        Info(reason);
    }

    // 完成前补采最后一帧。失配、暂停、窗口切换时禁止静默输出旧终点。
    async void Finish(int k)
    {
        finishing = true;
        busy = true;
        bool aligned = false;
        try
        {
            if (!paused && !suspended)
            {
                for (int attempt = 0; attempt < 5 && requested != 5; attempt++)
                {
                    if (attempt != 0) await Task.Delay(75);
                    if (requested == 5 || paused || Win.GetForegroundWindow() != target) break;
                    var center = new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2);
                    if (Win.Root(center) != target && !Bounds.Contains(center)) break;
                    if (Bounds.IntersectsWith(rect) && !Win.SetWindowDisplayAffinity(Handle, 17)) break;
                    int d = await Task.Run(() =>
                    {
                        var frame = Win.Grab(rect, Horizontal);
                        return Win.GetForegroundWindow() == target ? Doc.Add(frame, max) : Matcher.Miss;
                    });
                    if (d == 0 && attempt > 0 && Win.GetForegroundWindow() == target)
                    {
                        aligned = true;
                        break;
                    }
                }
            }
            if (requested == 5) return;
            UpdateThumb();
            if (!aligned)
            {
                auto = false;
                recover = true;
                Info("终点未确认，请回滚到有重叠的位置");
                if (FocusChanged != null) FocusChanged(false);
                DialogResult choice;
                try
                {
                    choice = MessageBox.Show(this, "当前画面未确认接入长图，末尾可能缺失。\n\n选择“否”继续截图，向回慢滚直到预览恢复。\n选择“是”仅导出已截取的 " + Doc.Height + " 像素。", "仅导出已截部分？", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2);
                }
                finally
                {
                    if (FocusChanged != null && !suspended) FocusChanged(true);
                }
                if (choice != DialogResult.Yes)
                {
                    if (Win.IsWindow(target)) Win.SetForegroundWindow(target);
                    if (paused) Info("已暂停，按继续后回滚对齐");
                    return;
                }
            }
            if (auto && o.Restore && wheels != 0 && Safe()) Win.Wheel(-wheels);
            Result = k;
        }
        catch (Exception ex)
        {
            Pause("终点检查失败，请重试：" + ex.Message);
        }
        finally
        {
            finishing = false;
            busy = false;
            if (requested == 5) Result = 5;
            requested = -1;
            if (Result >= 0) Close();
        }
    }

    void RefreshAdjust()
    {
        Info((Doc.Pos < 0 ? "顶部" : "底部") + "收起 " + Doc.Trim + " px · 左键拖动");
        UpdateThumb();
    }

    void ToggleAdjust()
    {
        if (adjust != null)
        {
            adjust.Dispose();
            adjust = null;
            Doc.SetTrim(0);
            fine.Text = "微调终点";
            pause.Enabled = true;
            Win.SetForegroundWindow(target);
            UpdateThumb();
            return;
        }
        if (recover || suspended || !Win.IsWindow(target))
        {
            Info("请先回到目标窗口并滚回对齐");
            return;
        }
        auto = false;
        paused = false;
        pause.Enabled = false;
        pause.Text = "暂停";
        fine.Text = "返回滚动（取消微调）";
        Rectangle body = new Rectangle(rect.X, rect.Y + Doc.Top, rect.Width, Doc.ViewRows);
        adjust = new FineAdjust(body, Doc, RefreshAdjust);
        adjust.Show();
        Win.RaisePanel(Handle);
        RefreshAdjust();
    }

    public void Command(int k)
    {
        if (closing)
            return;
        if (adjust != null)
        {
            if (k == 10 || k == 6) ToggleAdjust();
            else if (k == 7) adjust.ResetTrim();
            else if (k == 4 || k == 5 || k == 8 || k == 9)
            {
                Result = k;
                Close();
            }
            return;
        }
        if (k == 10 && !Horizontal && !finishing)
        {
            if (busy) { if (requested < 0) requested = k; return; }
            ToggleAdjust();
            return;
        }
        if (k == 6)
        {
            if (paused)
            {
                paused = false;
                pause.Text = "暂停";
                due = time.ElapsedMilliseconds + 600;
                Win.SetForegroundWindow(target);
            }
            else
                Pause("已暂停");
            return;
        }

        if (busy)
        {
            if (requested != 5) requested = k;
            return;
        }

        if (k == 7)
        {
            if (Doc.Undo())
            {
                UpdateThumb();
                Pause("已撤销，请回滚后继续");
            }

            return;
        }

        if (k == 5)
        {
            Result = k;
            Close();
        }
        else if (k == 4 || k == 8 || k == 9)
            Finish(k);
    }

    bool Safe()
    {
        return Win.GetForegroundWindow() == target && rect.Contains(Cursor.Position) && Win.Root(Cursor.Position) == target && Control.ModifierKeys == Keys.None;
    }

    async void Tick(object sender, EventArgs e)
    {
        if (closing || busy)
            return;
        bool lost = Win.GetForegroundWindow() != target;
        if (lost != suspended)
        {
            suspended = lost;
            if (FocusChanged != null)
                FocusChanged(!lost);
            if (lost)
                Pause(Win.IsWindow(target) ? "已切换窗口，返回后继续" : "目标已关闭，请导出已截部分");
        }

        if (adjust != null)
        {
            if (lost && adjust.Visible) adjust.Hide();
            if (!lost && !adjust.Visible)
            {
                adjust.Show();
                Win.RaisePanel(Handle);
                RefreshAdjust();
            }
            return;
        }
        if (lost || paused)
            return;
        busy = true;
        try
        {
            long now = time.ElapsedMilliseconds;
            if (!Win.IsWindow(target))
            {
                Pause("目标已关闭，请导出已截部分");
                return;
            }

            if (Win.Root(new Point(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2)) != target && !Bounds.Contains(rect.Left + rect.Width / 2, rect.Top + rect.Height / 2))
            {
                Pause("选区被遮挡，请恢复窗口后继续");
                return;
            }

            if (Win.GetForegroundWindow() != target)
            {
                if (started)
                    Pause("已切换窗口，返回后按空格");
                else
                    Info("请点击目标窗口");
                return;
            }

            if (Bounds.IntersectsWith(rect) && !Win.SetWindowDisplayAffinity(Handle, 17))
            {
                Info("请将面板拖出选区");
                return;
            }

            if (auto && !Safe())
            {
                Info("将指针移入选区并松开修饰键");
                due = now + 450;
                return;
            }

            if (auto && now > o.Seconds * 1000L)
            {
                auto = false;
                Pause("达到时间上限，已转为手动");
                return;
            }

            started = true;
            int sample = 0;
            int d = await Task.Run(() =>
            {
                var frame = Win.Grab(rect, Horizontal);
                int result = Win.GetForegroundWindow() == target ? Doc.Add(frame, max) : Matcher.Miss;
                if (result == Matcher.Miss) sample = AlignmentNotice.Sample(frame);
                return result;
            });
            if (closing || paused) return;
            bool failed = d == Matcher.Miss;
            var level = notice.Observe(time.ElapsedMilliseconds, failed, sample);
            if (failed)
            {
                if (!recover)
                {
                    step = 1;
                    delay = Math.Min(2000, delay + 100);
                }
                recover = true;
                still = 0;
                if (level == AlignmentNotice.State.Warning)
                {
                    status.ForeColor = Color.OrangeRed;
                    Info(Doc.Height >= max - rect.Height ? "接近长度限制，请完成" : "未对齐，请慢慢回滚到已截内容");
                }
                else if (level == AlignmentNotice.State.Checking)
                    Info("正在校准，请稍候");
                return;
            }
            if (recover)
            {
                due = now + 500;
                recover = false;
            }
            if (level == AlignmentNotice.State.Quiet) status.ForeColor = Ink;
            if (requested >= 0) return;

            if (d != 0)
            {
                // 自动滚动中主动反向时交还控制权，避免自动滚轮再次越过终点。
                if (auto && (o.Up ? d > 0 : d < 0))
                    auto = false;
                still = idle = 0;
                waiting = false;
                lastChange = now;
                if (Doc.Retracting || now - previewTime > 130)
                {
                    UpdateThumb();
                    previewTime = now;
                }

                delay = Math.Max(o.Speed, delay - 40);
                step = Math.Abs(d) < rect.Height / 7 ? 2 : 1;
            }
            else
            {
                still++;
                if (still == 2)
                    UpdateThumb();
            }

            if (level != AlignmentNotice.State.Quiet) return;
            Info((Doc.Last == 0 ? "准备就绪" : Doc.Retracting ? "已收回" : Horizontal ? (Doc.Last > 0 ? "向右" : "向左") : (Doc.Last > 0 ? "向下" : "向上")) + "  ·  Enter 完成，Esc 取消");
            if (!Win.IsWindow(target) || !auto || still < 2 || now < due || now - lastChange < 150 || !Safe())
                return;
            if (waiting && ++idle >= 4)
            {
                if (Doc.Height == rect.Height)
                {
                    auto = false;
                    Pause("未检测到滚动，请确认区域");
                }
                else
                {
                    requested = 4;
                }

                return;
            }

            int delta = (o.Up ? 120 : -120) * step;
            if (!Win.Wheel(delta))
            {
                Pause("滚动失败，请检查目标窗口");
                return;
            }

            wheels += delta;
            waiting = true;
            still = 0;
            due = now + delay + idle * 320;
        }
        catch (Exception ex)
        {
            Pause("已暂停  " + ex.Message);
        }
        finally
        {
            busy = false;
            if (requested >= 0)
            {
                int k = requested;
                requested = -1;
                Command(k);
            }
        }
    }
}
