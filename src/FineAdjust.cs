using System;
using System.Drawing;
using System.Windows.Forms;

// 显示最后已对齐的原始像素，不向底层窗口传递点击，也不将裁切线写入图像。
class FineAdjust : Form
{
    readonly Stitch doc;
    readonly Action changed;
    readonly Bitmap frame;
    bool dragging;
    int offset;

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x08000080;
            return cp;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = (IntPtr)3; return; }
        base.WndProc(ref m);
    }

    public FineAdjust(Rectangle bounds, Stitch doc, Action changed)
    {
        this.doc = doc;
        this.changed = changed;
        frame = doc.ViewBody().Image();
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        DoubleBuffered = true;
        Bounds = bounds;
        Cursor = Cursors.SizeNS;
        Font = new Font("Microsoft YaHei UI", 9);
    }

    int Line { get { return doc.Pos < 0 ? doc.Trim : doc.ViewRows - doc.Trim; } }

    void MoveLine(int y)
    {
        int previous = doc.Trim;
        int line = y + offset;
        doc.SetTrim(doc.Pos < 0 ? line : doc.ViewRows - line);
        if (previous == doc.Trim) return;
        Invalidate();
        changed();
    }

    public void ResetTrim()
    {
        dragging = Capture = false;
        doc.SetTrim(0);
        Invalidate();
        changed();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Right) { ResetTrim(); return; }
        if (e.Button != MouseButtons.Left) return;
        offset = Math.Abs(Line - e.Y) <= 6 ? Line - e.Y : 0;
        dragging = Capture = true;
        MoveLine(e.Y);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (dragging && Capture) MoveLine(e.Y);
    }
    protected override void OnMouseUp(MouseEventArgs e)
    {
        if (!dragging || e.Button != MouseButtons.Left) return;
        MoveLine(e.Y);
        dragging = Capture = false;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.DrawImageUnscaled(frame, 0, 0);
        int y = Line;
        using (var shade = new SolidBrush(Color.FromArgb(150, 12, 19, 26)))
            g.FillRectangle(shade, 0, doc.Pos < 0 ? 0 : y, Width, doc.Trim);
        using (var pen = new Pen(Color.Turquoise, 2))
            g.DrawLine(pen, 0, Math.Min(y, Height - 1), Width, Math.Min(y, Height - 1));
        string label = doc.Trim == 0 ? " 左键拖动终点  ·  Enter 完成 " : " 收起 " + doc.Trim + " px  ·  右键重置 ";
        int h = TextRenderer.MeasureText(label, Font).Height;
        int ly = y + h + 10 < Height ? y + 5 : Math.Max(0,y-h-5);
        TextRenderer.DrawText(g,label,Font,new Point(8,ly),Color.White,Color.FromArgb(0,101,103));
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) frame.Dispose();
        base.Dispose(disposing);
    }
}
