using System.Drawing.Drawing2D;
using System.Text.RegularExpressions;
using HangulExpander.Core.Macros;

namespace HangulExpander.App.Editor;

/// <summary>
/// 바뀔 내용을 보여 준다. 글자는 고정폭 글꼴로, 매크로는 색깔 칩으로.
/// 보라: 날짜·시간(오늘 기준 실제 값) / 초록: 단축키·커서 / 파랑: 날짜 계산 / 주황: 지원하지 않는 매크로
/// 너비에 맞춰 줄을 바꾸고, 필요한 높이만큼 스스로 커진다.
/// </summary>
internal sealed class ChipPreview : Control
{
    private IReadOnlyList<MacroToken> _tokens = Array.Empty<MacroToken>();
    // 미리보기는 내용을 알아보기 쉽게 크게 (사용자 요청: 약 2배)
    private readonly Font _mono = Theme.Mono(20f);
    private readonly Font _chipFont = Theme.Ui(16f, FontStyle.Bold);
    private readonly Font _chipIcon = Theme.Icons(15f);
    private readonly Font _empty = Theme.Ui(10f);

    public ChipPreview()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.ResizeRedraw, true);
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
    }

    public void SetContent(string replacement)
    {
        _tokens = MacroEngine.TokenizeForDisplay(replacement, DateTime.Now);
        UpdateHeight();
        Invalidate();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateHeight();
    }

    private void UpdateHeight()
    {
        if (Width <= 0) return;
        using var g = CreateGraphics();
        int h = LayoutAtoms(g, draw: false) + LogicalToDeviceUnits(16);
        if (Height != h) Height = h;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        if (_tokens.Count == 0)
        {
            TextRenderer.DrawText(e.Graphics, "내용이 없습니다.", _empty, new Point(Padding.Left, Padding.Top), Theme.Faint);
            return;
        }
        LayoutAtoms(e.Graphics, draw: true);
    }

    // ── 배치 ───────────────────────────────────────────────
    private abstract record Atom;
    private sealed record Word(string Text) : Atom;
    private sealed record Chip(string Icon, string Text, Color Color) : Atom;
    private sealed record Break : Atom;

    private static readonly Regex Words = new(@"\t|[ ]+|[^ \t]+", RegexOptions.Compiled);

    private IEnumerable<Atom> Atoms()
    {
        foreach (var t in _tokens)
        {
            switch (t)
            {
                case TextToken text:
                    string[] lines = text.Text.Replace("\r\n", "\n").Split('\n');
                    for (int i = 0; i < lines.Length; i++)
                    {
                        if (i > 0) yield return new Break();
                        foreach (Match m in Words.Matches(lines[i]))
                            yield return m.Value == "\t" ? new Chip("", "탭", Theme.ChipTab) : new Word(m.Value);
                    }
                    break;
                case DateToken d: yield return new Chip(Theme.IconCalendar, d.Value, Theme.ChipDate); break;
                case KeyToken k: yield return new Chip(Theme.IconKeyboard, k.Keys, Theme.ChipKey); break;
                case CursorToken: yield return new Chip(Theme.IconCursor, "커서", Theme.ChipKey); break;
                case DayShiftToken s:
                    yield return new Chip(Theme.IconCalendar, s.Days >= 0 ? $"{s.Days}일 뒤 날짜" : $"{-s.Days}일 전 날짜", Theme.ChipShift);
                    break;
                case UnknownToken u: yield return new Chip(Theme.IconWarning, u.Raw, Theme.ChipUnknown); break;
            }
        }
    }

    /// <summary>배치하고(draw면 그리기까지) 전체 높이를 돌려준다.</summary>
    private int LayoutAtoms(Graphics g, bool draw)
    {
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        int left = Padding.Left, top = Padding.Top, right = Width - Padding.Right;
        int textH = TextRenderer.MeasureText(g, "가A", _mono, Size.Empty, flags).Height;
        int chipH = Math.Max(textH + LogicalToDeviceUnits(8), LogicalToDeviceUnits(26));
        int lineH = chipH + LogicalToDeviceUnits(12);
        int spaceW = TextRenderer.MeasureText(g, "a a", _mono, Size.Empty, flags).Width -
                     TextRenderer.MeasureText(g, "aa", _mono, Size.Empty, flags).Width;
        int x = left, y = top;

        void NewLine() { x = left; y += lineH; }

        foreach (var atom in Atoms())
        {
            switch (atom)
            {
                case Break:
                    NewLine();
                    break;

                case Word w when w.Text.Trim().Length == 0:
                    x += spaceW * w.Text.Length;
                    break;

                case Word w:
                {
                    int ww = TextRenderer.MeasureText(g, w.Text, _mono, Size.Empty, flags).Width;
                    if (x + ww > right && x > left) NewLine();
                    if (draw)
                        TextRenderer.DrawText(g, w.Text, _mono, new Point(x, y + (chipH - textH) / 2), Theme.Text, flags);
                    x += ww;
                    break;
                }

                case Chip c:
                {
                    int pad = LogicalToDeviceUnits(12);
                    int iconW = c.Icon.Length > 0 ? TextRenderer.MeasureText(g, c.Icon, _chipIcon, Size.Empty, flags).Width + LogicalToDeviceUnits(8) : 0;
                    int labelW = TextRenderer.MeasureText(g, c.Text, _chipFont, Size.Empty, flags).Width;
                    int cw = pad + iconW + labelW + pad;
                    if (x + cw > right && x > left) NewLine();
                    if (draw)
                    {
                        var r = new RectangleF(x, y + 1, cw, chipH - 2);
                        using (var path = Theme.RoundRect(r, (chipH - 2) / 2f))
                        using (var brush = new SolidBrush(c.Color))
                            g.FillPath(brush, path);
                        int cx = x + pad;
                        if (iconW > 0)
                        {
                            var iconSize = TextRenderer.MeasureText(g, c.Icon, _chipIcon, Size.Empty, flags);
                            TextRenderer.DrawText(g, c.Icon, _chipIcon, new Point(cx, y + (chipH - iconSize.Height) / 2), Color.White, flags);
                            cx += iconW;
                        }
                        var labelSize = TextRenderer.MeasureText(g, c.Text, _chipFont, Size.Empty, flags);
                        TextRenderer.DrawText(g, c.Text, _chipFont, new Point(cx, y + (chipH - labelSize.Height) / 2), Color.White, flags);
                    }
                    x += cw + LogicalToDeviceUnits(8);
                    break;
                }
            }
        }
        return y + lineH - top + Padding.Top;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) { _mono.Dispose(); _chipFont.Dispose(); _chipIcon.Dispose(); _empty.Dispose(); }
        base.Dispose(disposing);
    }
}

/// <summary>아이콘 글자 + 글자로 된 평평한 버튼 (어두운 테마용).</summary>
internal sealed class IconButton : Control
{
    private bool _hover;
    private readonly Font _iconFont;

    public string Icon { get; set; }
    public bool Primary { get; set; }   // 강조 버튼 (저장 등)
    public bool Subtle { get; set; }    // 바탕 없이 (도구 아이콘)

    public IconButton(string icon, string text, float iconSize = 11f)
    {
        Icon = icon;
        Text = text;
        _iconFont = Theme.Icons(iconSize);
        Font = Theme.Ui(10f);
        ForeColor = Theme.Text;
        Cursor = Cursors.Hand;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint |
                 ControlStyles.SupportsTransparentBackColor, true);
        BackColor = Color.Transparent;
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        const TextFormatFlags f = TextFormatFlags.NoPadding;
        int iconW = Icon.Length > 0 ? TextRenderer.MeasureText(Icon, _iconFont, Size.Empty, f).Width : 0;
        int textW = Text.Length > 0 ? TextRenderer.MeasureText(Text, Font, Size.Empty, f).Width : 0;
        int gap = iconW > 0 && textW > 0 ? LogicalToDeviceUnits(8) : 0;
        int pad = LogicalToDeviceUnits(Text.Length > 0 ? 14 : 8);
        return new Size(pad + iconW + gap + textW + pad, LogicalToDeviceUnits(34));
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        Color bg = Primary ? (_hover ? ControlPaint.Light(Theme.Selected, 0.15f) : Theme.Selected)
                 : Subtle ? (_hover ? Theme.Hover : Color.Transparent)
                 : (_hover ? Theme.Hover : Theme.Field);
        if (!Enabled) bg = Subtle ? Color.Transparent : Theme.Field;
        if (bg.A > 0)
        {
            using var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1, Height - 1), LogicalToDeviceUnits(6));
            using var brush = new SolidBrush(bg);
            g.FillPath(brush, path);
        }

        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix;
        Color fg = !Enabled ? Theme.Faint : Primary ? Color.White : ForeColor;
        var iconSize = Icon.Length > 0 ? TextRenderer.MeasureText(g, Icon, _iconFont, Size.Empty, f) : Size.Empty;
        var textSize = Text.Length > 0 ? TextRenderer.MeasureText(g, Text, Font, Size.Empty, f) : Size.Empty;
        int gap = iconSize.Width > 0 && textSize.Width > 0 ? LogicalToDeviceUnits(8) : 0;
        int x = (Width - iconSize.Width - gap - textSize.Width) / 2;
        if (iconSize.Width > 0) TextRenderer.DrawText(g, Icon, _iconFont, new Point(x, (Height - iconSize.Height) / 2), fg, f);
        if (textSize.Width > 0) TextRenderer.DrawText(g, Text, Font, new Point(x + iconSize.Width + gap, (Height - textSize.Height) / 2), fg, f);
    }

    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _iconFont.Dispose();
        base.Dispose(disposing);
    }
}
