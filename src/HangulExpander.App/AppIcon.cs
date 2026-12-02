using System.Drawing.Drawing2D;
using System.Drawing.Imaging;

namespace HangulExpander.App;

/// <summary>
/// "한글 악어" 아이콘을 코드로 그린다: 입을 크게 벌린 악어가 기울어진 T를 와작 씹는 모습.
/// 사이언 테두리 + 밝은 머리 + 짙은 남색 T, 오른쪽에 와작 효과선. 꺼짐은 회색.
/// 바탕 사각형 없이 그리되, 밝은 머리와 T의 밝은 테두리 덕분에 어두운·밝은 작업 표시줄 모두에서 보인다.
/// 좌표는 32×32 기준이고, 크기에 맞춰 늘리거나 줄여 그린다 (작은 크기에서도 선명하게).
/// </summary>
internal static class AppIcon
{
    /// <param name="size">0이면 트레이·제목 줄에 맞는 작은 아이콘 크기 (화면 배율 반영)</param>
    public static Icon Create(bool enabled, int size = 0)
    {
        if (size <= 0) size = SystemInformation.SmallIconSize.Width;
        using var bmp = Render(enabled, size);
        return Icon.FromHandle(bmp.GetHicon());
    }

    public static Bitmap Render(bool enabled, int size)
    {
        var bmp = new Bitmap(size, size);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.ScaleTransform(size / 32f, size / 32f);
        Draw(g, enabled);
        return bmp;
    }

    private static void Draw(Graphics g, bool on)
    {
        Color line = on ? Color.FromArgb(34, 211, 238) : Color.FromArgb(140, 142, 150);  // 사이언 테두리
        Color fill = on ? Color.FromArgb(236, 252, 255) : Color.FromArgb(225, 226, 230); // 밝은 머리
        Color ink = on ? Color.FromArgb(17, 24, 39) : Color.FromArgb(90, 92, 100);       // 눈·T

        // ── 머리: 둥근 뒤통수 + 곧은 위턱(끝에 둥근 코) + 평평한 아래턱, 입은 V자로 열림
        var mouthCorner = new PointF(11.2f, 19.2f);
        var upperTip = new PointF(21.9f, 10.9f);   // 위턱 안쪽 끝
        var lowerTip = new PointF(21.4f, 23.6f);   // 아래턱 안쪽 끝
        using var head = new GraphicsPath();
        head.AddLine(21.6f, 28f, 6f, 28f);
        head.AddArc(3f, 22f, 6f, 6f, 90, 90);          // 왼쪽 아래 모서리
        head.AddLine(3f, 25f, 3f, 15f);
        head.AddArc(3f, 12f, 6f, 6f, 180, 90);         // 왼쪽 위 모서리
        head.AddLine(6f, 12f, 12f, 12f);               // 정수리
        head.AddLine(12f, 12f, 20.6f, 7.1f);           // 위턱 윗선
        head.AddArc(20f, 6.3f, 4.6f, 4.6f, 225, 235);  // 둥근 코끝
        head.AddLine(upperTip, mouthCorner);           // 위턱 안쪽 (이빨이 붙는 곳)
        head.AddLine(mouthCorner, lowerTip);           // 아래턱 안쪽
        head.AddArc(19.3f, 23.4f, 4.6f, 4.6f, 265, 185); // 아래턱 끝
        head.CloseFigure();

        using (var b = new SolidBrush(fill)) g.FillPath(b, head);
        using (var pen = new Pen(line, 2.6f) { LineJoin = LineJoin.Round }) g.DrawPath(pen, head);

        // ── 이빨: 입 안쪽 모서리를 따라 안으로 향한 작은 삼각형
        using (var teeth = new SolidBrush(line))
        {
            foreach (float t in new[] { 0.3f, 0.55f, 0.8f }) g.FillPolygon(teeth, Tooth(mouthCorner, upperTip, t, inwardSign: +1));
            foreach (float t in new[] { 0.4f, 0.72f }) g.FillPolygon(teeth, Tooth(mouthCorner, lowerTip, t, inwardSign: -1));
        }

        // ── 눈
        using (var b = new SolidBrush(ink)) g.FillEllipse(b, 6.2f, 14.6f, 3f, 3f);

        // ── 기울어진 굵은 T: 가로획은 입 안, 세로획은 아래턱을 뚫고 내려옴
        var state = g.Save();
        using (var shear = new Matrix(1, 0, -0.18f, 1, 0.18f * 21.5f, 0)) g.MultiplyTransform(shear);
        using (var t = new GraphicsPath())
        {
            // 입 안쪽(오른쪽)에 두어 왼쪽의 V자 입이 보이게
            t.AddRectangle(new RectangleF(16.6f, 15.6f, 8.6f, 3.2f));
            t.AddRectangle(new RectangleF(19.4f, 15.6f, 3.1f, 12.4f));
            t.FillMode = FillMode.Winding;
            using var halo = new Pen(fill, 1.3f) { LineJoin = LineJoin.Round };   // 얇은 밝은 테두리: 어두운 바탕에서도 T가 보이게
            g.DrawPath(halo, t);
            using var b = new SolidBrush(ink);
            g.FillPath(b, t);
        }
        g.Restore(state);

        // ── 와작 효과선
        using var crunch = new Pen(line, 2.3f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        g.DrawLine(crunch, 26.2f, 11.6f, 28f, 8.8f);
        g.DrawLine(crunch, 27.3f, 16.4f, 30.2f, 15.8f);
        g.DrawLine(crunch, 26.9f, 21.2f, 29f, 23.8f);
    }

    /// <summary>a→b 선의 t 위치에서 입 안쪽으로 뾰족한 이빨 하나.</summary>
    private static PointF[] Tooth(PointF a, PointF b, float t, int inwardSign)
    {
        float dx = b.X - a.X, dy = b.Y - a.Y;
        float len = MathF.Sqrt(dx * dx + dy * dy);
        float ux = dx / len, uy = dy / len;
        // 입 안쪽을 향한 수직 방향 (위턱은 아래쪽, 아래턱은 위쪽)
        float nx = -uy * inwardSign, ny = ux * inwardSign;
        if (inwardSign > 0) { nx = -nx; ny = -ny; }
        float mx = a.X + dx * t, my = a.Y + dy * t;
        return new[]
        {
            new PointF(mx - ux * 1.1f, my - uy * 1.1f),
            new PointF(mx + ux * 1.1f, my + uy * 1.1f),
            new PointF(mx + nx * 2.6f, my + ny * 2.6f),
        };
    }

    /// <summary>개발용: 여러 크기·바탕에서 어떻게 보이는지 한 장으로 저장 (HangulExpander.exe --icon-preview 경로).</summary>
    public static void SavePreview(string path)
    {
        using var sheet = new Bitmap(560, 210);
        using var g = Graphics.FromImage(sheet);
        g.InterpolationMode = InterpolationMode.NearestNeighbor;
        using (var dark = new SolidBrush(Color.FromArgb(32, 32, 36))) g.FillRectangle(dark, 0, 0, 280, 210);
        using (var light = new SolidBrush(Color.FromArgb(243, 243, 243))) g.FillRectangle(light, 280, 0, 280, 210);
        foreach (int half in new[] { 0, 1 })
        {
            int x = half * 280 + 12;
            using (var big = Render(true, 128)) g.DrawImage(big, x, 10);
            int y = 10;
            foreach (int s in new[] { 32, 24, 20, 16 })
            {
                using var on = Render(true, s);
                using var off = Render(false, s);
                g.DrawImage(on, x + 150, y);
                g.DrawImage(off, x + 150 + 40, y);
                y += s + 12;
            }
        }
        using var font = new Font("맑은 고딕", 9f);
        g.DrawString("어두운 작업 표시줄  (오른쪽: 32·24·20·16px, 켜짐/꺼짐)", font, Brushes.Silver, 12, 186);
        g.DrawString("밝은 작업 표시줄", font, Brushes.DimGray, 292, 186);
        sheet.Save(path);
    }

    /// <summary>개발용: 실행 파일·바로가기에 심을 다중 크기 .ico 파일 저장 (HangulExpander.exe --save-ico 경로).</summary>
    public static void SaveIco(string path)
    {
        int[] sizes = { 16, 24, 32, 48, 64, 128, 256 };
        var frames = new byte[sizes.Length][];
        for (int i = 0; i < sizes.Length; i++)
        {
            using var bmp = Render(enabled: true, sizes[i]);
            using var ms = new MemoryStream();
            bmp.Save(ms, ImageFormat.Png);
            frames[i] = ms.ToArray();
        }

        using var fs = File.Create(path);
        using var w = new BinaryWriter(fs);
        w.Write((ushort)0);              // Reserved
        w.Write((ushort)1);              // Type: Icon
        w.Write((ushort)sizes.Length);   // Image count

        uint offset = (uint)(6 + 16 * sizes.Length);
        for (int i = 0; i < sizes.Length; i++)
        {
            byte dim = sizes[i] >= 256 ? (byte)0 : (byte)sizes[i];
            w.Write(dim);                // Width (0 = 256)
            w.Write(dim);                // Height (0 = 256)
            w.Write((byte)0);            // ColorCount
            w.Write((byte)0);            // Reserved
            w.Write((ushort)1);          // Planes
            w.Write((ushort)32);         // BitCount
            w.Write((uint)frames[i].Length);
            w.Write(offset);
            offset += (uint)frames[i].Length;
        }
        foreach (var png in frames) w.Write(png);
    }
}
