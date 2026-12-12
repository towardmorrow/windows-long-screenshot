using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Diagnostics;

class Check
{
    static int ok, fail;
    static string path = "tests/results/";
    static void Assert(bool b, string name)
    {
        Console.WriteLine((b ? "PASS " : "FAIL ") + name);
        if (b)
            ok++;
        else
            fail++;
    }

    static Frame Make(int w, int h)
    {
        using (var b = new Bitmap(w, h))
        using (var g = Graphics.FromImage(b))
        using (var font = new Font("Microsoft YaHei", 13))
        {
            g.Clear(Color.White);
            var rng = new Random(42);
            for (int y = 0; y < h; y += 52)
            {
                bool dark = y % 260 == 0;
                g.FillRectangle(dark ? Brushes.MidnightBlue : Brushes.AliceBlue, 0, y, w, 50);
                g.DrawString(y.ToString("D6") + "   测试对话  ScrollShot   ∑ x² + 3   if (i > 3) return;   " + rng.Next(), font, dark ? Brushes.White : Brushes.Black, 12, y + 9);
                g.FillEllipse(Brushes.Teal, w - 140, y + 3, rng.Next(20, 130), rng.Next(15, 46));
            }

            return Frame.Read(b);
        }
    }

    static void Save(Frame f, string name)
    {
        using (var b = f.Image())
            b.Save(path + name + ".png", ImageFormat.Png);
    }

    static void Run(int w, int h)
    {
        var a = Make(w, h);
        int p = 0;
        var s = new Stitch(a.Slice(0, 800));
        var r = new Random(23);
        int frames = 0;
        var sw = Stopwatch.StartNew();
        while (p < h - 800)
        {
            int d = Math.Min(h - 800 - p, r.Next(60, 565));
            var f = a.Slice(p + d, 800);
            int got = s.Add(f);
            if (got != d)
            {
                Console.WriteLine("wrong {0} expected {1} got {2}", p, d, got);
                break;
            }

            p += d;
            frames++;
        }

        int errors = 0;
        for (int y = 0; y < s.Height; y += 500)
        {
            var piece = s.Render(y, Math.Min(500, s.Height - y));
            for (int i = 0; i < piece.P.Length; i++)
                if (piece.P[i] != a.P[y * w + i])
                    errors++;
        }

        Assert(s.Height == h && errors == 0, w + "x" + h + " frames=" + frames + " ms=" + sw.ElapsedMilliseconds + " errors=" + errors);
        if (w == 800)
        {
            Save(a, "source");
            Save(a.Slice(0, 800), "frame1");
            Save(a.Slice(301, 800), "frame2");
            var result = s.Render(0, s.Height);
            Save(result, "output");
            for (int i = 0; i < result.P.Length; i++)
                result.P[i] ^= a.P[i];
            Save(result, "diff");
        }
    }

    static int Main()
    {
        Run(800, 5000);
        Run(1200, 10000);
        Run(1440, 30000);
        Run(1920, 50000);
        Run(320, 100000);
        var a = Make(800, 5000);
        var s = new Stitch(a.Slice(500, 800));
        foreach (int n in new[]
        {
            500,
            501,
            498,
            250,
            0,
            327,
            800,
            1100,
            605,
            1000
        }

        )
        {
            int d = n - s.Pos - 500;
            Assert(s.Add(a.Slice(n, 800)) == d, "delta " + d);
        }

        Assert(s.Hi - s.Lo == 1900, "cached range");
        Assert(s.Height == 1300 && System.Linq.Enumerable.SequenceEqual(s.Render(0, s.Height).P, a.Slice(500, 1300).P), "trim bottom");
        Assert(s.Add(a.Slice(3000, 800)) == Matcher.Miss, "gap");
        Assert(s.Add(a.Slice(1200, 800)) == 200, "recover");
        Assert(s.Undo() && s.Height == 1300 && s.Hi - s.Lo == 1900, "undo");
        Assert(s.Add(new Frame(100, 100)) == Matcher.Miss, "resize");
        Assert(s.Add(new Frame(800, 800)) == Matcher.Miss, "blank");
        Assert(s.Add(a.Slice(1770, 800)) == Matcher.Miss, "tiny overlap");
        Frame x = a.Slice(0, 800), y = a.Slice(260, 800);
        for (int j = 0; j < 800; j++)
            if (j < 50 || j >= 720)
                for (int i = 0; i < 800; i++)
                    x.P[j * 800 + i] = y.P[j * 800 + i] = 0x676767;
        s = new Stitch(x);
        s.Fixed = true;
        Assert(s.Add(y) == 260 && s.Top == 50 && s.Bottom == 80, "bars " + s.Top + " " + s.Bottom);
        y = a.Slice(100, 800);
        for (int i = 0; i < 3200; i++)
            y.P[400 * 800 + i] = 17;
        Assert(new Stitch(a.Slice(0, 800)).Add(y) == 100, "blink");
        x = new Frame(800, 800);
        for (int i = 0; i < x.P.Length; i++)
            x.P[i] = a.P[i % (800 * 50)];
        Assert(new Stitch(x.Slice(0, 700)).Add(x.Slice(15, 700)) == Matcher.Miss, "periodic");
        var horiz = a.Slice(0, 800).Transpose();
        var hh = new Stitch(horiz.Slice(0, 490));
        Assert(hh.Add(horiz.Slice(210, 490)) == 210 && hh.Add(horiz.Slice(310, 490)) == 100 && System.Linq.Enumerable.SequenceEqual(hh.Render(0, 800).Transpose().P, a.Slice(0, 800).P), "horizontal");
        s = new Stitch(a.Slice(1100, 800));
        foreach (int offset in new[] { 350, 720, 440, 120, 360, 0, -210, -490, -115, 0, 200 })
        {
            var delta = s.Add(a.Slice(1100 + offset, 800));
            int height = 800 + Math.Abs(offset);
            var expected = a.Slice(1100 + Math.Min(offset, 0), height);
            Assert(delta != Matcher.Miss && s.Height == height && System.Linq.Enumerable.SequenceEqual(s.Render(0, height).P, expected.P), "endpoint " + offset);
            using (var preview = s.Thumb())
                Assert(preview.Height == (height + 4) / 5, "preview " + offset);
        }
        Assert(s.Add(a.Slice(1190,800)) == -110 && s.Undo() && s.Height == 1000, "undo trim");
        foreach(int pos in new[]{0, 300, -300})
        {
            s = new Stitch(a.Slice(1100,800));
            s.Add(a.Slice(1100+pos,800));
            foreach(int trim in new[]{1,39,40,13,799,0})
            {
                s.SetTrim(trim);
                var expected=a.Slice(1100+Math.Min(0,pos)+(pos<0?trim:0),800+Math.Abs(pos)-trim);
                Assert(s.Height==expected.H && System.Linq.Enumerable.SequenceEqual(s.Render(0,s.Height).P,expected.P), "fine "+pos+" trim "+trim);
            }
        }
        s.SetTrim(2000);
        Assert(s.Trim==799,"fine clamp");
        s.SetTrim(-1);
        Assert(s.Trim==0,"fine reset");
        var notice = new AlignmentNotice();
        Assert(notice.Observe(0,true,1)==AlignmentNotice.State.Quiet,"silent first failure");
        Assert(notice.Observe(299,true,2)==AlignmentNotice.State.Quiet,"silent short motion");
        Assert(notice.Observe(310,false,0)==AlignmentNotice.State.Quiet,"transient recovery");
        for(int i=0;i<100;i++) notice.Observe(400+i*40,i%2==0,i);
        Assert(notice.Level==AlignmentNotice.State.Quiet,"alternating during fast scroll");
        notice.Observe(4600,true,1);
        Assert(notice.Observe(4900,true,2)==AlignmentNotice.State.Checking,"checking");
        notice.Observe(5300,true,3);
        Assert(notice.Observe(5600,true,4)==AlignmentNotice.State.Checking,"still moving");
        Assert(notice.Observe(5850,true,4)==AlignmentNotice.State.Warning,"stable gap");
        Assert(notice.Observe(5890,false,0)==AlignmentNotice.State.Warning,"one good frame");
        Assert(notice.Observe(5930,false,0)==AlignmentNotice.State.Quiet,"two good frames");
        for(int i=0;i<=25;i++)notice.Observe(6000+i*100,true,i);
        Assert(notice.Level==AlignmentNotice.State.Warning,"persistent motion warning");
        notice.Reset();
        notice.Observe(9000,true,1);
        Assert(notice.Observe(11000,true,1)==AlignmentNotice.State.Quiet,"pause gap reset");
        Console.WriteLine("passed=" + ok + " failed=" + fail + " peakMB=" + Process.GetCurrentProcess().PeakWorkingSet64 / 1048576);
        return fail;
    }
}
