using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;

namespace HangulExpander.App.Editor;

/// <summary>편집 화면의 어두운 테마: 색, 글꼴, 아이콘 글자.</summary>
internal static class Theme
{
    // ── 색 ──────────────────────────────────────────────
    public static readonly Color Window = Color.FromArgb(30, 31, 36);       // 오른쪽 본문
    public static readonly Color Sidebar = Color.FromArgb(37, 38, 43);      // 왼쪽 폴더
    public static readonly Color ListBack = Color.FromArgb(34, 35, 40);     // 가운데 목록
    public static readonly Color TopBar = Color.FromArgb(28, 29, 33);       // 검색창 줄
    public static readonly Color Line = Color.FromArgb(52, 53, 59);         // 구분선
    public static readonly Color Field = Color.FromArgb(44, 45, 51);        // 입력 칸 바탕
    public static readonly Color SectionBar = Color.FromArgb(40, 41, 47);   // "미리보기" 띠
    public static readonly Color Hover = Color.FromArgb(46, 47, 53);
    public static readonly Color Selected = Color.FromArgb(76, 150, 190);   // 고른 항목 (청록)
    public static readonly Color Text = Color.FromArgb(230, 231, 235);
    public static readonly Color SubText = Color.FromArgb(150, 152, 160);
    public static readonly Color Faint = Color.FromArgb(105, 107, 115);
    public static readonly Color Accent = Color.FromArgb(79, 195, 247);     // 섹션 제목
    public static readonly Color Danger = Color.FromArgb(239, 108, 108);
    public static readonly Color Warning = Color.FromArgb(251, 191, 36);
    public static readonly Color Card = Color.FromArgb(36, 37, 43);         // 미리보기 카드 바탕
    public static readonly Color CardBorder = Color.FromArgb(56, 58, 66);   // 카드 테두리
    public static readonly Color BadgeBack = Color.FromArgb(46, 48, 56);    // 키·상태 배지 바탕
    public static readonly Color WarningBack = Color.FromArgb(58, 49, 28);  // 경고 띠 바탕

    // 칩 색 (어두운 틴트 바탕 + 밝은 파스텔 글씨 + 은은한 테두리)
    public static readonly Color ChipDateBg = Color.FromArgb(58, 48, 92);
    public static readonly Color ChipDateFg = Color.FromArgb(196, 181, 253);
    public static readonly Color ChipDateBorder = Color.FromArgb(92, 76, 148);

    public static readonly Color ChipKeyBg = Color.FromArgb(34, 62, 46);
    public static readonly Color ChipKeyFg = Color.FromArgb(134, 239, 172);
    public static readonly Color ChipKeyBorder = Color.FromArgb(56, 102, 72);

    public static readonly Color ChipShiftBg = Color.FromArgb(34, 54, 86);
    public static readonly Color ChipShiftFg = Color.FromArgb(147, 197, 253);
    public static readonly Color ChipShiftBorder = Color.FromArgb(56, 92, 146);

    public static readonly Color ChipTabBg = Color.FromArgb(52, 54, 62);
    public static readonly Color ChipTabFg = Color.FromArgb(203, 206, 214);
    public static readonly Color ChipTabBorder = Color.FromArgb(76, 79, 90);

    public static readonly Color ChipUnknownBg = Color.FromArgb(74, 50, 30);
    public static readonly Color ChipUnknownFg = Color.FromArgb(253, 186, 116);
    public static readonly Color ChipUnknownBorder = Color.FromArgb(126, 82, 44);

    /// <summary>폴더마다 다른 색 (폴더 이름으로 정해져 늘 같은 색).</summary>
    private static readonly Color[] FolderPalette =
    {
        Color.FromArgb(79, 195, 247), Color.FromArgb(129, 199, 132), Color.FromArgb(255, 183, 77),
        Color.FromArgb(240, 98, 146), Color.FromArgb(149, 117, 205), Color.FromArgb(77, 208, 225),
        Color.FromArgb(255, 138, 101), Color.FromArgb(174, 213, 129),
    };

    public static Color FolderColor(string folder)
    {
        if (folder.Length == 0) return Accent;
        int h = 0;
        foreach (char c in folder) h = unchecked(h * 31 + c);
        return FolderPalette[(h & 0x7fffffff) % FolderPalette.Length];
    }

    // ── 글꼴 ────────────────────────────────────────────
    private static readonly HashSet<string> Installed =
        new InstalledFontCollection().Families.Select(f => f.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);

    private static string Pick(params string[] names) => names.FirstOrDefault(Installed.Contains) ?? names[^1];

    public static readonly string UiFamily = Pick("Pretendard", "맑은 고딕", "Segoe UI");
    public static readonly string MonoFamily = Pick("D2Coding", "Cascadia Mono", "Consolas");
    public static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    public static Font Ui(float size, FontStyle style = FontStyle.Regular) => new(UiFamily, size, style);
    public static Font Mono(float size) => new(MonoFamily, size);
    public static Font Icons(float size) => new(IconFamily, size);

    // ── 아이콘 글자 (Segoe Fluent Icons) ───────────────────
    public const string IconSearch = "";
    public const string IconFolder = "";
    public const string IconAll = "";       // 모음
    public const string IconAdd = "";
    public const string IconEdit = "";
    public const string IconDelete = "";
    public const string IconKeyboard = "";
    public const string IconComment = "";
    public const string IconSave = "";
    public const string IconCancel = "";
    public const string IconNewFolder = "";
    public const string IconRename = "";
    public const string IconCalendar = "";
    public const string IconCursor = "";
    public const string IconText = "";
    public const string IconNotepad = "";
    public const string IconChevronRight = "";
    public const string IconChevronDown = "";
    public const string IconPower = "";
    public const string IconWarning = "";
    public const string IconSettings = "";
    public const string IconCopy = "";
    public const string IconCheck = "";
    public const string IconClear = "";

    // ── 그리기 도우미 ───────────────────────────────────
    public static GraphicsPath RoundRect(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    // ── Windows 어두운 모드 (제목 줄·스크롤 막대) ────────────
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int value, int size);

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr hwnd, string? appName, string? idList);

    public static void DarkTitleBar(Form form)
    {
        int on = 1;
        DwmSetWindowAttribute(form.Handle, 20, ref on, sizeof(int)); // DWMWA_USE_IMMERSIVE_DARK_MODE
    }

    /// <summary>스크롤 막대 등을 어둡게 (Windows 10 1809 이상).</summary>
    public static void DarkScrollbars(Control c)
    {
        if (c.IsHandleCreated) SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
        else c.HandleCreated += (_, _) => SetWindowTheme(c.Handle, "DarkMode_Explorer", null);
    }
}
