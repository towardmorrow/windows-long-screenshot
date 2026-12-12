using System;
using System.Windows.Forms;
using System.Drawing;
using System.IO;
using Microsoft.Win32;
using System.Linq;

class Prefs : PanelForm
{
    FlowLayoutPanel page;
    TabControl tabs;
    Options o;
    void Page(string name)
    {
        var t = new TabPage(name)
        {
            BackColor = Surface,
            ForeColor = Ink
        };
        page = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            Padding = new Padding(18),
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false
        };
        t.Controls.Add(page);
        tabs.TabPages.Add(t);
    }

    CheckBox Check(string name, bool b, Action<bool> fn)
    {
        var c = new CheckBox
        {
            Text = name,
            Checked = b,
            AutoSize = true,
            Margin = new Padding(8)
        };
        page.Controls.Add(c);
        c.CheckedChanged += (s, e) => fn(c.Checked);
        return c;
    }

    void Row(string title, Control c)
    {
        Panel p = new Panel
        {
            Width = 475,
            Height = 34
        };
        p.Controls.Add(new Label { Text = title, Location = new Point(4, 5), AutoSize = true });
        c.Location = new Point(220, 1);
        c.Width = 245;
        p.Controls.Add(c);
        page.Controls.Add(p);
    }

    void Num(string name, int v, int min, int max, Action<int> fn)
    {
        var c = new NumericUpDown
        {
            Minimum = min,
            Maximum = max,
            Value = v
        };
        Row(name, c);
        c.ValueChanged += (s, e) => fn((int)c.Value);
    }

    TextBox Field(string name, string v, Action<string> fn)
    {
        var b = new TextBox
        {
            Text = v
        };
        Row(name, b);
        b.TextChanged += (s, e) => fn(b.Text.Trim());
        return b;
    }

    const string Run = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public Prefs(Options opt) : base(opt)
    {
        o = opt;
        Text = "ScrollShot    /    设置";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(550, 550);
        tabs = new TabControl
        {
            Dock = DockStyle.Fill,
            ItemSize = new Size(99, 36),
            SizeMode = TabSizeMode.Fixed
        };
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 55,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(6)
        };
        Controls.Add(tabs);
        Controls.Add(bar);
        Page("常规");
        page.Controls.Add(new Label { Text = "ScrollShot", Font = new Font("Segoe UI", 18, FontStyle.Bold), AutoSize = true });
        page.Controls.Add(new Label { Text = "智能长截屏    /    0.9.4", AutoSize = true, Margin = new Padding(8, 0, 8, 22) });
        var theme = new ComboBox
        {
            DropDownStyle = ComboBoxStyle.DropDownList
        };
        theme.Items.AddRange(new[] { "跟随系统", "浅色", "深色" });
        theme.SelectedIndex = o.Theme;
        theme.SelectedIndexChanged += (s, e) => o.Theme = theme.SelectedIndex;
        Row("外观", theme);
        Check("显示系统通知", o.Notify, x => o.Notify = x);
        bool was = Registry.GetValue(@"HKEY_CURRENT_USER\" + Run, "ScrollShot", null) != null;
        var startup = Check("登录 Windows 时启动到托盘", was, x =>
        {
        });
        page.Controls.Add(new Label { AutoSize = true, Text = "快速开始", Font = new Font("Microsoft YaHei UI", 12, FontStyle.Bold), Margin = new Padding(6, 30, 6, 12) });
        page.Controls.Add(new Label { AutoSize = true, Text = o.Keys[1] + "   框选正文区域后按回车\n\n滚动页面，观察侧边预览。再次按回车完成。\n\n选区只包含正文时，拼接更稳定。", Margin = new Padding(8) });
        Page("快捷键");
        string[] labels =
        {
            "智能截图",
            "手动长截",
            "自动长截",
            "普通截图",
            "完成",
            "取消",
            "暂停 / 继续",
            "撤销",
            "保存",
            "复制"
        };
        TextBox[] fields = new TextBox[10];
        for (int j = 0; j < 10; j++)
        {
            int i = j;
            fields[i] = Field(labels[i], o.Keys[i], x => o.Keys[i] = x);
        }

        Btn(page, "恢复默认", () =>
        {
            var d = new Options();
            for (int i = 0; i < 10; i++)
                fields[i].Text = d.Keys[i];
        });
        Page("长截屏");
        Check("显示实时预览", o.Preview, x => o.Preview = x);
        Check("自动向上滚动", o.Up, x => o.Up = x);
        Check("完成自动截图时尝试反向滚回（近似）", o.Restore, x => o.Restore = x);
        Num("滚动间隔 (ms)", o.Speed, 200, 3000, x => o.Speed = x);
        Num("自动时限 (秒)", o.Seconds, 5, 1800, x => o.Seconds = x);
        Num("最长边 (px)", o.Limit, 1000, 200000, x => o.Limit = x);
        Check("自动估算固定栏", o.Fixed, x => o.Fixed = x);
        Check("保留一次顶部", o.KeepTop, x => o.KeepTop = x);
        Check("保留一次底部", o.KeepBottom, x => o.KeepBottom = x);
        Num("手动裁掉顶部 (px)", o.Top, 0, 5000, x => o.Top = x);
        Num("底部", o.Bottom, 0, 5000, x => o.Bottom = x);
        Num("左侧", o.Left, 0, 5000, x => o.Left = x);
        Num("右侧", o.Right, 0, 5000, x => o.Right = x);
        Page("输出");
        Check("完成后打开预览，手动选择复制或保存", o.Review, x => o.Review = x);
        Check("完成时额外保存到本地", o.AutoSave, x => o.AutoSave = x);
        var dir = Field("目录", o.Folder, x => o.Folder = x);
        Btn(page, "浏览…", () =>
        {
            using (var f = new FolderBrowserDialog())
                if (f.ShowDialog() == DialogResult.OK)
                    dir.Text = f.SelectedPath;
        });
        Field("文件名前缀", o.Prefix, x => o.Prefix = x);
        Check("默认 JPEG（关闭为 PNG）", o.Jpeg, x => o.Jpeg = x);
        Num("JPEG 质量", o.Quality, 1, 100, x => o.Quality = x);
        Check("保存时自动分段", o.Split, x => o.Split = x);
        Num("每段高度", o.Page, 500, 30000, x => o.Page = x);
        Page("关于");
        page.Controls.Add(new Label { Text = "ScrollShot   /   0.9.4   Windows x64\n\n在本机拼接。默认不保存历史，不上传图像。\n\n使用 Windows 内置 .NET Framework 和 GDI。", AutoSize = true });
        Btn(bar, "保存设置", () =>
        {
            try
            {
                if (!Path.IsPathRooted(o.Folder) || o.Prefix.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    throw new Exception("目录或文件名前缀无效");
                using (var keys = new Hotkeys())
                    foreach (bool active in new[]
                    {
                        false,
                        true
                    }

                    )
                    {
                        keys.Bind(o, active);
                        if (keys.Conflicts != "")
                            throw new Exception("快捷键冲突或无效 " + keys.Conflicts);
                    }

                if (startup.Checked != was)
                    using (var key = Registry.CurrentUser.CreateSubKey(Run))
                    {
                        if (startup.Checked)
                            key.SetValue("ScrollShot", "\"" + Application.ExecutablePath + "\"");
                        else
                            key.DeleteValue("ScrollShot", false);
                    }

                o.Save();
                DialogResult = DialogResult.OK;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }, true);
        Btn(bar, "取消", Close);
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
        {
            float z = g.DpiX / 96f;
            Scale(new SizeF(z, z));
            tabs.ItemSize = new Size((int)(100 * z), (int)(34 * z));
        }

        Win.Round(this);
    }
}
