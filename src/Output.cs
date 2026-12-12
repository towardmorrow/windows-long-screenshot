using System;
using System.Windows.Forms;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.IO;
using System.Threading.Tasks;

class Output
{
    public Stitch Doc;
    public bool Horizontal;
    public Rectangle Crop;
    Options o;
    public Output(Stitch d, bool h, Options opt)
    {
        Doc = d;
        Horizontal = h;
        o = opt;
        Crop = new Rectangle(0, 0, h ? d.Height : d.Width, h ? d.Width : d.Height);
    }

    public Bitmap Piece(int offset, int n)
    {
        Rectangle r = Crop;
        r.Y += offset;
        r.Height = n;
        Frame f = Horizontal ? Doc.Render(r.Left, r.Width).Transpose() : Doc.Render(r.Y, n);
        if (!Horizontal && r.Width == f.W)
            return f.Image();
        Frame p = new Frame(r.Width, n);
        for (int i = 0; i < n; i++)
            Array.Copy(f.P, (i + (Horizontal ? r.Top : 0)) * f.W + (Horizontal ? 0 : r.X), p.P, i * r.Width, r.Width);
        return p.Image();
    }

    public async Task Copy()
    {
        if ((long)Crop.Width * Crop.Height > 45000000)
            throw new Exception("剪贴板图片过大，请分段保存");
        using (var b = await Task.Run(() => Piece(0, Crop.Height)))
        using (var stream = new MemoryStream())
        {
            await Task.Run(() => b.Save(stream, ImageFormat.Png));
            stream.Position = 0;
            DataObject data = new DataObject();
            data.SetImage(b);
            data.SetData("PNG", false, stream);
            Clipboard.SetDataObject(data, true, 6, 90);
        }
    }

    public async Task<bool> Save(bool ask, bool split)
    {
        string name = o.Prefix + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss_fff") + (o.Jpeg ? ".jpg" : ".png");
        if (ask)
            using (var dlg = new SaveFileDialog
            {
                FileName = name,
                InitialDirectory = o.Folder,
                Filter = "PNG|*.png|JPEG|*.jpg",
                FilterIndex = o.Jpeg ? 2 : 1
            }

            )
            {
                if (dlg.ShowDialog() != DialogResult.OK)
                    return false;
                name = dlg.FileName;
            }
        else
        {
            name = Path.Combine(o.Folder, name);
        }

        await Task.Run(() =>
        {
            string dir = Path.GetDirectoryName(name);
            Directory.CreateDirectory(dir);
            int page = split ? o.Page : Crop.Height;
            if ((long)Crop.Width * Math.Min(page, Crop.Height) > 60000000 || Crop.Width > 65000 || page > 65000)
                throw new Exception("图片过大，请裁剪或分段导出");
            for (int y = 0; y < Crop.Height; y += page)
            {
                string dest = page >= Crop.Height ? name : Path.Combine(dir, Path.GetFileNameWithoutExtension(name) + "_" + (y / page + 1).ToString("D3") + Path.GetExtension(name));
                using (var b = Piece(y, Math.Min(page, Crop.Height - y)))
                using (var stream = new FileStream(dest, ask && page >= Crop.Height ? FileMode.Create : FileMode.CreateNew))
                {
                    if (dest.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                        b.Save(stream, ImageFormat.Png);
                    else
                        using (var p = new EncoderParameters(1))
                        {
                            p.Param[0] = new EncoderParameter(Encoder.Quality, (long)o.Quality);
                            b.Save(stream, ImageCodecInfo.GetImageEncoders().First(x => x.MimeType == "image/jpeg"), p);
                        }
                }
            }
        });
        return true;
    }
}

class Review : PanelForm
{
    Output image;
    Panel view;
    double scale;
    bool working, cut, down;
    Point a, scroll;
    Rectangle box, original;
    public Review(Output img, Options o) : base(o)
    {
        image = img;
        original = img.Crop;
        Text = "ScrollShot    /    预览";
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(850, 620);
        MinimumSize = new Size(600, 400);
        KeyPreview = true;
        var bar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 49,
            Padding = new Padding(5)
        };
        view = new Canvas
        {
            Dock = DockStyle.Fill,
            AutoScroll = true,
            BackColor = Color.FromArgb(43, 47, 51)
        };
        Controls.Add(view);
        Controls.Add(bar);
        Btn(bar, "适宽", Fit);
        Btn(bar, "1:1", () => Zoom(1));
        Btn(bar, "−", () => Zoom(scale / 1.25));
        Btn(bar, "+", () => Zoom(scale * 1.25));
        Btn(bar, "裁剪", () =>
        {
            cut = true;
            view.Cursor = Cursors.Cross;
        });
        Btn(bar, "还原", () =>
        {
            img.Crop = original;
            Fit();
        });
        Btn(bar, "分段", () => Run(2));
        Btn(bar, "另存为", () => Run(1));
        Btn(bar, "复制", () => Run(0), true);
        view.Paint += PaintArea;
        view.MouseDown += (s, e) =>
        {
            a = e.Location;
            scroll = view.AutoScrollPosition;
            down = true;
            box = Rectangle.Empty;
        };
        view.MouseMove += (s, e) =>
        {
            if (!down)
                return;
            if (cut)
            {
                box = Rectangle.FromLTRB(Math.Min(a.X, e.X), Math.Min(a.Y, e.Y), Math.Max(a.X, e.X), Math.Max(a.Y, e.Y));
                view.Invalidate();
            }
            else
                view.AutoScrollPosition = new Point(a.X - e.X - scroll.X, a.Y - e.Y - scroll.Y);
        };
        view.MouseUp += (s, e) =>
        {
            down = false;
            if (!cut)
                return;
            cut = false;
            view.Cursor = Cursors.Default;
            var r = new Rectangle(img.Crop.X + (int)((box.Left - scroll.X) / scale), img.Crop.Y + (int)((box.Top - scroll.Y) / scale), (int)(box.Width / scale), (int)(box.Height / scale));
            r.Intersect(img.Crop);
            if (r.Width > 1 && r.Height > 1)
                img.Crop = r;
            Fit();
        };
        view.MouseWheel += (s, e) =>
        {
            if (ModifierKeys == Keys.Control)
            {
                ((HandledMouseEventArgs)e).Handled = true;
                Zoom(scale * (e.Delta > 0 ? 1.25 : .8));
            }
        };
        KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Escape)
                Close();
            if (e.Control && e.KeyCode == Keys.S)
                Run(1);
            if (e.Control && e.KeyCode == Keys.C)
                Run(0);
        };
        using (var g = Graphics.FromHwnd(IntPtr.Zero))
        {
            float z = g.DpiX / 96f;
            Scale(new SizeF(z, z));
        }

        Win.Round(this);
        Shown += (s, e) => Fit();
        FormClosing += (s, e) => e.Cancel = working;
    }

    class Canvas : Panel
    {
        public Canvas()
        {
            DoubleBuffered = true;
        }
    }

    void Fit()
    {
        Zoom((view.ClientSize.Width - 22.0) / image.Crop.Width);
    }

    void Zoom(double z)
    {
        scale = Math.Max(.08, Math.Min(5, z));
        view.AutoScrollMinSize = new Size((int)(image.Crop.Width * scale), (int)(image.Crop.Height * scale));
        view.Invalidate();
        Text = "ScrollShot    /    " + image.Crop.Width + " × " + image.Crop.Height + " px     " + (int)(scale * 100) + "%";
    }

    void PaintArea(object s, PaintEventArgs e)
    {
        Point p = view.AutoScrollPosition;
        int y = Math.Max(0, (int)(-p.Y / scale)), end = Math.Min(image.Crop.Height, y + (int)(view.Height / scale) + 2);
        for (; y < end; y += 512)
        {
            using (var b = image.Piece(y, Math.Min(512, end - y)))
                e.Graphics.DrawImage(b, p.X, p.Y + (int)(y * scale), (int)(b.Width * scale), (int)((y + b.Height) * scale) - (int)(y * scale));
        }

        if (down && cut)
            e.Graphics.DrawRectangle(Pens.Turquoise, box);
    }

    async void Run(int k)
    {
        if (working)
            return;
        working = true;
        Enabled = false;
        try
        {
            if (k == 0)
                await image.Copy();
            else if (!await image.Save(true, k == 2))
                return;
            Text = k == 0 ? "已复制" : "已保存";
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message);
        }
        finally
        {
            Enabled = true;
            working = false;
        }
    }
}
