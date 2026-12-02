using System.Drawing.Drawing2D;

namespace HangulExpander.App.Editor;

/// <summary>오른쪽 클릭 메뉴 등을 어두운 테마로 그린다 (Windows 기본 메뉴는 밝게 나와서).</summary>
internal static class DarkMenu
{
    public static ContextMenuStrip Create()
    {
        var menu = new ContextMenuStrip
        {
            Renderer = new DarkRenderer { RoundedEdges = false },
            BackColor = Theme.Field,
            ForeColor = Theme.Text,
            Font = Theme.Ui(10f),
            ShowImageMargin = false,
            Padding = new Padding(2, 4, 2, 4),
        };
        return menu;
    }

    /// <summary>메뉴 항목 (오른쪽에 흐린 단축키 표시).</summary>
    public static ToolStripMenuItem Item(string text, string shortcut, EventHandler onClick)
    {
        return new ToolStripMenuItem(text, null, onClick)
        {
            ShortcutKeyDisplayString = shortcut,
            ForeColor = Theme.Text,
            Padding = new Padding(4, 3, 4, 3),
        };
    }

    /// <summary>하위 메뉴를 여는 항목. 체크 표시가 필요하면 showCheckMargin을 켠다.</summary>
    public static ToolStripMenuItem SubMenu(string text, bool showCheckMargin = false)
    {
        var item = Item(text, "", (_, _) => { });
        item.DropDown.BackColor = Theme.Field;
        if (item.DropDown is ToolStripDropDownMenu dd)
        {
            dd.ShowImageMargin = false;
            dd.ShowCheckMargin = showCheckMargin;
        }
        return item;
    }

    private sealed class DarkRenderer() : ToolStripProfessionalRenderer(new Colors())
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Theme.Text : Theme.Faint;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
        {
            e.ArrowColor = e.Item?.Enabled == true ? Theme.SubText : Theme.Faint;
            base.OnRenderArrow(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            var g = e.Graphics;
            var prev = g.SmoothingMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = e.ImageRectangle;
            using var pen = new Pen(Theme.Accent, 2f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
            g.DrawLines(pen, new[]
            {
                new PointF(r.Left + r.Width * 0.2f, r.Top + r.Height * 0.52f),
                new PointF(r.Left + r.Width * 0.42f, r.Top + r.Height * 0.74f),
                new PointF(r.Left + r.Width * 0.82f, r.Top + r.Height * 0.28f),
            });
            g.SmoothingMode = prev;
        }
    }

    private sealed class Colors : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => Theme.Field;
        public override Color MenuBorder => Theme.Line;
        public override Color MenuItemBorder => Theme.Selected;
        public override Color MenuItemSelected => Color.FromArgb(70, Theme.Selected.R, Theme.Selected.G, Theme.Selected.B);
        public override Color MenuItemSelectedGradientBegin => MenuItemSelected;
        public override Color MenuItemSelectedGradientEnd => MenuItemSelected;
        public override Color MenuItemPressedGradientBegin => Theme.Hover;
        public override Color MenuItemPressedGradientEnd => Theme.Hover;
        public override Color SeparatorDark => Theme.Line;
        public override Color SeparatorLight => Theme.Line;
        public override Color ImageMarginGradientBegin => Theme.Field;
        public override Color ImageMarginGradientMiddle => Theme.Field;
        public override Color ImageMarginGradientEnd => Theme.Field;
        public override Color CheckBackground => Theme.Hover;
        public override Color CheckSelectedBackground => Theme.Hover;
    }
}
