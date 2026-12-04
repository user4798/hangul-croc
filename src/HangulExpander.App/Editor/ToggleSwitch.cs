using System.Drawing.Drawing2D;

namespace HangulExpander.App.Editor;

/// <summary>Windows 11 스타일의 알약형 토글 스위치 (켜짐 / 꺼짐 상태를 직관적으로 표시).</summary>
internal sealed class ToggleSwitch : Control
{
    private bool _checked = true;
    private bool _hover;
    private readonly Font _labelFont = Theme.Ui(9.5f);

    public bool Checked
    {
        get => _checked;
        set
        {
            if (_checked == value) return;
            _checked = value;
            Invalidate();
            CheckedChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string OnText { get; set; } = "켜짐";
    public string OffText { get; set; } = "꺼짐";

    public event EventHandler? CheckedChanged;

    public ToggleSwitch()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.UserPaint | ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable, true);
        BackColor = Color.Transparent;
        Cursor = Cursors.Hand;
        Size = new Size(LogicalToDeviceUnits(86), LogicalToDeviceUnits(32));
    }

    /// <summary>코드로 상태만 반영할 때 (CheckedChanged 이벤트를 일으키지 않음).</summary>
    public void SetCheckedSilent(bool value)
    {
        if (_checked == value) return;
        _checked = value;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        Checked = !Checked;
        base.OnClick(e);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Space or Keys.Enter)
        {
            Checked = !Checked;
            e.Handled = e.SuppressKeyPress = true;
        }
        base.OnKeyDown(e);
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int trackW = LogicalToDeviceUnits(38);
        int trackH = LogicalToDeviceUnits(20);
        int trackX = LogicalToDeviceUnits(2);
        int trackY = (Height - trackH) / 2;

        Color trackColor = _checked
            ? (_hover ? ControlPaint.Light(Theme.Selected, 0.12f) : Theme.Selected)
            : (_hover ? Color.FromArgb(84, 87, 98) : Color.FromArgb(66, 68, 78));

        var trackRect = new RectangleF(trackX, trackY, trackW, trackH);
        using (var path = Theme.RoundRect(trackRect, trackH / 2f))
        using (var brush = new SolidBrush(trackColor))
            g.FillPath(brush, path);

        // 스위치 동그라미
        int pad = LogicalToDeviceUnits(3);
        float knobD = trackH - pad * 2;
        float knobX = _checked ? trackX + trackW - pad - knobD : trackX + pad;
        using (var brush = new SolidBrush(_checked ? Color.White : Color.FromArgb(200, 202, 210)))
            g.FillEllipse(brush, knobX, trackY + pad, knobD, knobD);

        // 오른쪽 상태 글자 (켜짐 / 꺼짐)
        string label = _checked ? OnText : OffText;
        Color fg = _checked ? Theme.Text : Theme.SubText;
        var textRect = new Rectangle(trackX + trackW + LogicalToDeviceUnits(8), 0, Width - trackX - trackW - LogicalToDeviceUnits(8), Height);
        TextRenderer.DrawText(g, label, _labelFont, textRect, fg,
            TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _labelFont.Dispose();
        base.Dispose(disposing);
    }
}
