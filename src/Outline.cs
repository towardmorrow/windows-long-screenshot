using System.Drawing;
using System.Windows.Forms;

// 空心窗口完全位于物理选区以外，不拦截选区内的鼠标事件。
class Outline : Form
{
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
            var c = base.CreateParams;
            c.ExStyle |= 0x080000A0;
            return c;
        }
    }

    public Outline(Rectangle r)
    {
        StartPosition = FormStartPosition.Manual;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        BackColor = Color.FromArgb(0, 183, 162);
        r.Inflate(2, 2);
        Bounds = r;
        Region border = new Region(ClientRectangle);
        border.Exclude(new Rectangle(2, 2, Width - 4, Height - 4));
        Region = border;
    }
}
