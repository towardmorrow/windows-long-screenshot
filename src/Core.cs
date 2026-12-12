using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

public class Frame
{
    public int W, H;
    public int[] P;
    public Frame(int w, int h)
    {
        W = w;
        H = h;
        P = new int[checked(w * h)];
    }

    public static Frame Read(Bitmap b)
    {
        Frame f = new Frame(b.Width, b.Height);
        var d = b.LockBits(new Rectangle(0, 0, f.W, f.H), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb);
        try
        {
            Marshal.Copy(d.Scan0, f.P, 0, f.P.Length);
        }
        finally
        {
            b.UnlockBits(d);
        }

        return f;
    }

    public Bitmap Image()
    {
        Bitmap b = new Bitmap(W, H, PixelFormat.Format32bppRgb);
        var d = b.LockBits(new Rectangle(0, 0, W, H), ImageLockMode.WriteOnly, b.PixelFormat);
        try
        {
            Marshal.Copy(P, 0, d.Scan0, P.Length);
        }
        finally
        {
            b.UnlockBits(d);
        }

        return b;
    }

    public Frame Slice(int y, int h)
    {
        Frame f = new Frame(W, h);
        Array.Copy(P, y * W, f.P, 0, h * W);
        return f;
    }

    public Frame Transpose()
    {
        Frame f = new Frame(H, W);
        for (int y = 0; y < H; y++)
            for (int x = 0; x < W; x++)
                f.P[x * H + y] = P[y * W + x];
        return f;
    }
}

public class Matcher
{
    public const int Miss = int.MinValue;
    public double Score;
    // 各列组对齐，空白行不用于投票；保留第二候选以拒绝重复列表。
    static int[] Rows(Frame a)
    {
        int[] r = new int[a.H * 4];
        for (int y = 0; y < a.H; y++)
            for (int k = 0; k < 4; k++)
            {
                int hash = 17, first = -1;
                bool rich = false;
                for (int i = 0; i < 24; i++)
                {
                    int x = (k * 24 + i + 2) * a.W / 100;
                    int c = a.P[y * a.W + x] & 0xf8f8f8;
                    if (first < 0)
                        first = c;
                    else if (c != first)
                        rich = true;
                    hash = unchecked(hash * 31 + c);
                }

                if (rich)
                    r[y * 4 + k] = hash | 1;
            }

        return r;
    }

    static int Diff(Frame a, int y, Frame b, int z)
    {
        int n = 0;
        for (int i = 1; i <= 80; i++)
        {
            int x = i * a.W / 81;
            if (((a.P[y * a.W + x] ^ b.P[z * b.W + x]) & 0xf8f8f8) != 0)
                n++;
        }

        return n;
    }

    // 只容忍局限在窄列里的静止浮层。必须能在原屏幕坐标找到相同像素。
    static int AlignedDiff(Frame a, int y, Frame b, int z)
    {
        int first = 81, last = 0, n = 0, fixedPixels = 0;
        for (int i = 1; i <= 80; i++)
        {
            int x = i * a.W / 81;
            int ai = y * a.W + x, bi = z * b.W + x;
            if (((a.P[ai] ^ b.P[bi]) & 0xf8f8f8) == 0) continue;
            first = Math.Min(first, i);
            last = i;
            n++;
            if (a.P[ai] == b.P[ai] || a.P[bi] == b.P[bi]) fixedPixels++;
        }
        return n >= 2 && last - first <= 6 && fixedPixels == n ? 1 : n;
    }

    public int Find(Frame a, Frame b, out int top, out int bottom)
    {
        top = bottom = 0;
        Score = 0;
        if (a.H != b.H || a.W != b.W)
            return Miss;
        int h = a.H, changes = 0;
        var changed = new bool[h];
        for (int y = 0; y < h; y++)
        {
            changed[y] = Diff(a, y, b, y) != 0;
            if (changed[y])
                changes++;
        }

        if (changes == 0)
        {
            Score = 1;
            return 0;
        }

        int[] A = Rows(a), B = Rows(b);
        int best = 0, next = 0, shift = 0;
        int limit = h - Math.Max(24, h / 5);
        // 按列分组倒排，避免遍历每种位移下的所有像素行。
        var votes = new int[2 * h + 1];
        for (int k = 0; k < 4; k++)
        {
            var rows = new Dictionary<int, List<int>>();
            for (int y = 0; y < h; y++)
            {
                int hash = A[4 * y + k];
                if (hash == 0)
                    continue;
                List<int> positions;
                if (!rows.TryGetValue(hash, out positions))
                    rows[hash] = positions = new List<int>();
                positions.Add(y);
            }

            for (int y = 0; y < h; y++)
            {
                int hash = B[4 * y + k];
                if (hash == 0 || hash == A[4 * y + k])
                    continue;
                List<int> positions;
                if (!rows.TryGetValue(hash, out positions))
                    continue;
                foreach (int z in positions)
                    votes[h + z - y]++;
            }
        }

        for (int d = -limit; d <= limit; d++)
        {
            if (d == 0)
                continue;
            int hits = votes[h + d];
            if (hits < 9)
                continue;
            int seen = 0, wrong = 0;
            for (int j = Math.Max(0, -d); j < Math.Min(h, h - d); j += 3)
            {
                if (!changed[j])
                    continue;
                seen++;
                if (AlignedDiff(a, j + d, b, j) > 1)
                    wrong++;
            }

            if (seen < 2 || wrong * 10 > seen * 3)
                continue;
            if (wrong == 0)
                hits = 100000 + hits;
            if (hits > best)
            {
                next = best;
                best = hits;
                shift = d;
            }
            else if (hits > next)
                next = hits;
        }

        if (best < 9 || next >= best * .93)
            return Miss;
        int start = Math.Max(0, -shift), endRow = Math.Min(h, h - shift);
        // 静止边栏仅在第一次有效移动时估算，比较位移前后的同一行。
        for (int i = start; i < endRow; i++)
        {
            if (Diff(a, i + shift, b, i) == 0 && Diff(a, i, b, i) > 0)
                break;
            if (Diff(a, i + shift, b, i) > 0)
                top = i - start + 1;
        }

        for (int i = endRow - 1; i >= start; i--)
        {
            if (Diff(a, i + shift, b, i) == 0 && Diff(a, i, b, i) > 0)
                break;
            if (Diff(a, i + shift, b, i) > 0)
                bottom = endRow - i;
        }

        if (top + bottom > h / 3)
            return Miss;
        int good = 0, bad = 0;
        for (int i = start + top; i < endRow - bottom; i++)
        {
            int err = AlignedDiff(a, i + shift, b, i);
            if (err <= 1)
            {
                if (Diff(a, i, b, i) > 0)
                    good++;
            }
            else
                bad++;
        }

        Score = (double)good / Math.Max(1, good + bad);
        return good >= 5 && Score >= .78 ? shift : Miss;
    }
}

public class Stitch
{
    public readonly Matcher Match = new Matcher();
    public int Pos, Lo, Hi, Top, Bottom, Last;
    public bool Fixed, KeepTop = true, KeepBottom = true;
    // Lo、Hi 是缓存范围。只导出起始视口到当前视口之间的内容。
    // 微调只缩短输出，不修改原始条带和已匹配的视口位置。
    public int Trim { get; private set; }
    public int ViewRows { get { return first.H - Top - Bottom; } }
    public void SetTrim(int rows)
    {
        Trim = Math.Max(0, Math.Min(ViewRows - 1, rows));
    }

    public Frame ViewBody()
    {
        var view = new Frame(Width, ViewRows);
        Read(Pos, view, 0, ViewRows);
        return view;
    }

    int StartRow { get { return Math.Min(0, Pos) + (Pos < 0 ? Trim : 0); } }
    int BodyRows { get { return ViewRows + Math.Abs(Pos) - Trim; } }
    public bool Retracting { get { return Math.Abs(Pos) < Math.Abs(Pos - Last); } }
    public int Height
    {
        get
        {
            return BodyRows + (KeepTop ? Top : 0) + (KeepBottom ? Bottom : 0);
        }
    }

    public int Width
    {
        get
        {
            return prev.W;
        }
    }

    Frame prev, first;
    bool initialized;
    class Part
    {
        public int Start;
        public Frame F;
    }

    LinkedList<Part> parts = new LinkedList<Part>();
    public Stitch(Frame f)
    {
        first = prev = f;
        Hi = f.H;
        parts.AddLast(new Part { F = f });
    }

    public bool Undo()
    {
        if (history.Count == 0)
            return false;
        Trim = 0;
        var p = history.Pop();
        if (p.Item1 < 0)
            parts.RemoveFirst();
        else if (p.Item1 > 0)
            parts.RemoveLast();
        Lo = p.Item2;
        Hi = p.Item3;
        Last = p.Item4 - Pos;
        Pos = p.Item4;
        prev = new Frame(Width, first.H);
        Read(Pos, prev, Top, first.H - Top - Bottom);
        Array.Copy(first.P, prev.P, Top * Width);
        Array.Copy(first.P, (first.H - Bottom) * Width, prev.P, (first.H - Bottom) * Width, Bottom * Width);
        return true;
    }

    Stack<Tuple<int, int, int, int>> history = new Stack<Tuple<int, int, int, int>>();
    public int Add(Frame f, int max = 100000)
    {
        int t, b;
        int d = Match.Find(prev, f, out t, out b);
        if (d == Matcher.Miss || d == 0)
            return d;
        if (!Fixed)
            t = b = 0;
        if (initialized)
        {
            t = Top;
            b = Bottom;
        }

        int h = f.H - t - b, n = Pos + d;
        if (Math.Abs(d) >= h || Math.Max(initialized ? Hi : h, n + h) - Math.Min(Lo, n) + t + b > max)
            return Matcher.Miss;
        if (!initialized)
        {
            initialized = true;
            Top = t;
            Bottom = b;
            Hi = h;
            if (t + b > 0)
                parts.First.Value.F = first.Slice(t, h);
        }

        // 只保存超出已有区间的原始像素。
        history.Push(Tuple.Create(n < Lo ? -1 : n + h > Hi ? 1 : 0, Lo, Hi, Pos));
        if (n < Lo)
        {
            parts.AddFirst(new Part { Start = n, F = f.Slice(t, Lo - n) });
            Lo = n;
        }

        if (n + h > Hi)
        {
            parts.AddLast(new Part { Start = Hi, F = f.Slice(t + Hi - n, n + h - Hi) });
            Hi = n + h;
        }

        Trim = 0;
        prev = f;
        Pos = n;
        Last = d;
        return d;
    }

    void Read(int start, Frame dst, int y, int len)
    {
        foreach (var p in parts)
        {
            int l = Math.Max(start, p.Start), r = Math.Min(start + len, p.Start + p.F.H);
            if (r > l)
                Array.Copy(p.F.P, (l - p.Start) * Width, dst.P, (y + l - start) * Width, (r - l) * Width);
        }
    }

    public Frame Render(int start, int count)
    {
        Frame dst = new Frame(Width, count);
        int t = KeepTop ? Top : 0;
        Read(StartRow + start - t, dst, 0, count);
        if (start < t)
            Array.Copy(first.P, start * Width, dst.P, 0, Math.Min(count, t - start) * Width);
        int off = Math.Max(0, t + BodyRows - start);
        if (off < count)
            Array.Copy(first.P, (first.H - Bottom + start + off - t - BodyRows) * Width, dst.P, off * Width, (count - off) * Width);
        return dst;
    }

    public Bitmap Thumb()
    {
        int step = Math.Max(1, Math.Max((Width + 169) / 170, (Height + 719) / 720));
        Frame f = new Frame((Width + step - 1) / step, (Height + step - 1) / step);
        int top = KeepTop ? Top : 0;
        var part = parts.First;
        for (int y = 0; y < f.H; y++)
        {
            int row = y * step - top;
            Frame source = first;
            int index;
            if (row < 0)
                index = row + top;
            else if (row >= BodyRows)
                index = first.H - Bottom + row - BodyRows;
            else
            {
                int absolute = StartRow + row;
                while (part.Next != null && part.Next.Value.Start <= absolute)
                    part = part.Next;
                source = part.Value.F;
                index = absolute - part.Value.Start;
            }
            for (int x = 0; x < f.W; x++)
                f.P[y * f.W + x] = source.P[index * Width + x * step];
        }
        return f.Image();
    }
}

// 匹配结果决定是否拼接，通知状态只负责消除短时闪烁。
public class AlignmentNotice
{
    public enum State { Quiet, Checking, Warning }
    public State Level { get; private set; }
    long start = -1, unchanged, last = -1;
    int successes, misses, signature;

    public void Reset()
    {
        start = last = -1;
        successes = misses = 0;
        Level = State.Quiet;
    }

    public static int Sample(Frame f)
    {
        int hash = 17;
        for (int i = 1; i <= 24; i++)
            for (int j = 1; j <= 16; j++)
                hash = unchecked(hash * 31 + (f.P[(i * f.H / 25) * f.W + j * f.W / 17] & 0xe0e0e0));
        return hash;
    }

    public State Observe(long now, bool failed, int sample)
    {
        if (!failed)
        {
            if (Level == State.Quiet || ++successes >= 2) Reset();
            return Level;
        }
        if (last >= 0 && now - last > 750 && Level != State.Warning) Reset();
        if (start < 0) start = now;
        if (last < 0 || sample != signature || successes != 0) unchanged = now;
        signature = sample;
        last = now;
        successes = 0;
        misses++;
        long duration = now - start;
        if (misses >= 3 && duration >= 1000 && (now - unchanged >= 250 || duration >= 2500))
            Level = State.Warning;
        else if (Level == State.Quiet && misses >= 2 && duration >= 300)
            Level = State.Checking;
        return Level;
    }
}
