using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Globalization;
using HangulExpander.Core.Checks;
using HangulExpander.Core.Macros;
using HangulExpander.Core.Model;
using HangulExpander.Core.Storage;

namespace HangulExpander.App.Editor;

/// <summary>
/// 약어 편집 화면 (정석 3열: 폴더·스마트필터 / 검색·약어 목록 / 상세 카드·편집).
/// 저장하면 바로 약어 파일에 쓰고 (이전 파일은 backups에 보관), 트레이 앱이 자동으로 다시 읽는다.
/// </summary>
internal sealed class EditorForm : Form
{
    private const string AllNode = "\0all";
    private const string ConflictNode = "\0conflict";
    private static readonly StringComparer KoreanOrder = StringComparer.Create(CultureInfo.GetCultureInfo("ko-KR"), ignoreCase: true);

    private readonly string _path;
    private readonly Action? _onOpenSettings;
    private AbbreviationFile _file = new();

    // 글꼴 (그릴 때마다 만들지 않도록)
    private readonly Font _fTreeText = Theme.Ui(10f);
    private readonly Font _fTreeIcon = Theme.Icons(12f);
    private readonly Font _fSmall = Theme.Ui(9f);
    private readonly Font _fBadge = Theme.Ui(8.5f, FontStyle.Bold);
    private readonly Font _fItemTitle = Theme.Ui(11f, FontStyle.Bold);
    private readonly Font _fItemSub = Theme.Ui(9.5f);

    // 1열: 폴더 & 스마트 필터
    private readonly TreeView _folders = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, HideSelection = false, FullRowSelect = true,
        ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, DrawMode = TreeViewDrawMode.OwnerDrawAll,
        AllowDrop = true,
    };
    private readonly Dictionary<string, int> _counts = new();
    private readonly Dictionary<string, string> _conflictNotes = new(StringComparer.Ordinal);
    private int _conflictEntryCount;
    private TreeNode? _dropHoverNode;

    // 2열: 검색 + 약어 목록
    private readonly TextBox _search = new() { BorderStyle = BorderStyle.None, PlaceholderText = "약어 검색  (Ctrl+F)" };
    private readonly IconButton _btnClearSearch = new(Theme.IconClear, "", 9f) { Subtle = true, Visible = false };
    private readonly Panel _conflictBanner = new() { Dock = DockStyle.Top, Visible = false };
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false };
    private readonly Label _count = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly Dictionary<Entry, string> _subtitles = new();
    private Point _dragStart;
    private Entry? _dragCandidate;

    // 3열: 상세 보기
    private readonly Panel _detail = new() { Dock = DockStyle.Fill };
    private readonly Label _emptyState = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "왼쪽에서 약어를 고르거나\n'+' 버튼으로 새 약어를 만드세요." };
    private readonly Panel _headerHost = new() { Dock = DockStyle.Top };
    private readonly Label _title = new() { AutoSize = true };
    private readonly RoundPanel _keysBadge = new() { Visible = false };
    private readonly Label _keysBadgeText = new() { AutoSize = true };
    private readonly Panel _folderDot = new();
    private Color _folderDotColor = Theme.Accent;
    private readonly Label _metaLine = new() { AutoSize = true };
    private readonly Panel _conflictWrap = new() { Dock = DockStyle.Top, Visible = false };
    private readonly RoundPanel _conflictDetailBar = new() { Dock = DockStyle.Fill };
    private readonly Label _conflictDetailText = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToggleSwitch _toggleEnabled = new();
    private readonly IconButton _btnEdit = new(Theme.IconEdit, "", 14f) { Subtle = true };
    private readonly IconButton _btnDelete = new(Theme.IconDelete, "", 14f) { Subtle = true };

    private readonly Panel _previewOuter = new() { Dock = DockStyle.Fill };
    private readonly RoundPanel _previewCard = new() { Dock = DockStyle.Fill };
    private readonly IconButton _btnCopy = new(Theme.IconCopy, "복사", 10f) { Subtle = true };
    private readonly ChipPreview _preview = new() { Dock = DockStyle.Top };
    private readonly Panel _previewHost = new() { Dock = DockStyle.Fill, AutoScroll = true };

    // 독립 토스트 알림 (3열 하단)
    private readonly RoundPanel _toastHost = new() { Visible = false };
    private readonly Label _toastLabel = new() { AutoSize = true };
    private readonly System.Windows.Forms.Timer _toastTimer = new() { Interval = 2600 };
    private readonly System.Windows.Forms.Timer _copyTimer = new() { Interval = 1500 };

    // 편집 칸
    private readonly Panel _editPanel = new() { Dock = DockStyle.Bottom, Visible = false };
    private readonly TextBox _trigger = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, PlaceholderText = "예: ;원패 또는 ;date (한/영 자동 인식)" };
    private readonly TextBox _description = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, PlaceholderText = "설명 추가 (선택)" };
    private const string NoFolder = "(폴더 없음)";
    private readonly ComboBox _folder = new()
    {
        Dock = DockStyle.Fill, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat,
        DrawMode = DrawMode.OwnerDrawFixed,
    };
    private readonly CheckBox _enabled = new() { Text = "켜기", AutoSize = true, Checked = true };
    private readonly TextBox _replacement = new()
    {
        BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, Multiline = true, AcceptsReturn = true, AcceptsTab = true,
        ScrollBars = ScrollBars.Vertical, WordWrap = true,
    };
    private readonly Label _keysHint = new() { AutoSize = true };
    private readonly Label _secretNotice = new()
    {
        Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Visible = false,
        Text = "⚠  비밀번호·카드번호 등 민감한 정보는 넣지 마세요 (평문 저장)",
    };
    private readonly Label _warnings = new() { Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly IconButton _btnSave = new(Theme.IconSave, "저장  Ctrl+S") { Primary = true };
    private readonly IconButton _btnCancel = new(Theme.IconCancel, "취소  Esc");

    private Entry? _current;
    private bool _editing;
    private bool _isNew;
    private bool _dirty;
    private bool _loadingFields;
    private bool _selfSaving;
    private FileSystemWatcher? _watcher;

    public EditorForm(string path, Action? onOpenSettings = null)
    {
        _path = path;
        _onOpenSettings = onOpenSettings;
        Text = AppInfo.Title;
        Font = Theme.Ui(10f);
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon.Create(enabled: true, size: 48);
        Size = new Size(LogicalToDeviceUnits(1200), LogicalToDeviceUnits(780));
        MinimumSize = new Size(LogicalToDeviceUnits(920), LogicalToDeviceUnits(580));

        BuildLayout();
        WireEvents();
        BuildListMenu();
        BuildFolderMenu();
        LoadFile(keepSelection: false);
        WatchFile();
        ShowEntry(null);
        HandleCreated += (_, _) => Theme.DarkTitleBar(this);
    }

    private int S(int logical) => LogicalToDeviceUnits(logical);

    // ── 화면 구성 ──────────────────────────────────────────
    private void BuildLayout()
    {
        var tips = new ToolTip();

        // ── 1열: 폴더 & 스마트 필터 ──────────────────────────
        var side = new Panel { Dock = DockStyle.Left, Width = S(216), BackColor = Theme.Sidebar };
        var sideHeader = new Panel { Dock = DockStyle.Top, Height = S(52), Padding = new Padding(S(16), S(14), S(12), S(6)), BackColor = Theme.Sidebar };
        var appTitle = new Label
        {
            Text = AppInfo.Name, Dock = DockStyle.Left, AutoSize = true,
            Font = Theme.Ui(11.5f, FontStyle.Bold), ForeColor = Theme.Text, TextAlign = ContentAlignment.MiddleLeft,
        };
        var appVer = new Label
        {
            Text = $"v{AppInfo.Version}", Dock = DockStyle.Right, AutoSize = true,
            Font = _fSmall, ForeColor = Theme.Faint, TextAlign = ContentAlignment.MiddleRight, Padding = new Padding(0, S(3), 0, 0),
        };
        sideHeader.Controls.Add(appTitle);
        sideHeader.Controls.Add(appVer);

        _folders.BackColor = Theme.Sidebar;
        _folders.ForeColor = Theme.Text;
        _folders.ItemHeight = S(36);
        _folders.Indent = 0;
        Theme.DarkScrollbars(_folders);

        var sideBar = new Panel { Dock = DockStyle.Bottom, Height = S(46), Padding = new Padding(S(8), S(6), S(8), S(6)), BackColor = Theme.Sidebar };
        var btnNewFolder = new IconButton(Theme.IconNewFolder, "새 폴더", 12f) { Subtle = true, ForeColor = Theme.SubText, Dock = DockStyle.Left };
        btnNewFolder.Width = btnNewFolder.GetPreferredSize(Size.Empty).Width;
        btnNewFolder.Click += (_, _) => NewFolder();
        tips.SetToolTip(btnNewFolder, "새 폴더 만들기");
        sideBar.Controls.Add(btnNewFolder);

        if (_onOpenSettings != null)
        {
            var btnSettings = new IconButton(Theme.IconSettings, "", 13f) { Subtle = true, ForeColor = Theme.SubText, Dock = DockStyle.Right, Width = S(36) };
            btnSettings.Click += (_, _) => _onOpenSettings();
            tips.SetToolTip(btnSettings, "설정");
            sideBar.Controls.Add(btnSettings);
        }

        side.Controls.Add(_folders);
        side.Controls.Add(sideHeader);
        side.Controls.Add(Line(DockStyle.Bottom));
        side.Controls.Add(sideBar);

        // ── 2열: 검색 + 약어 목록 ────────────────────────────
        var listPanel = new Panel { Dock = DockStyle.Left, Width = S(340), BackColor = Theme.ListBack };

        // 2열 상단: 검색창 + 새 약어(+) 버튼
        var listTop = new Panel { Dock = DockStyle.Top, Height = S(58), Padding = new Padding(S(12), S(11), S(12), S(11)), BackColor = Theme.ListBack };
        var btnNew = new IconButton(Theme.IconAdd, "", 13f) { Primary = true, Dock = DockStyle.Right, Width = S(36) };
        btnNew.Click += (_, _) => NewEntry();
        tips.SetToolTip(btnNew, "새 약어 만들기 (Ctrl+N)");

        var searchWrap = new RoundPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.ListBack, Fill = Theme.Field, Border = Theme.Line, Radius = S(7),
            Padding = new Padding(S(9), S(6), S(4), S(6)),
        };
        var searchIcon = new Label
        {
            Text = Theme.IconSearch, Font = Theme.Icons(10.5f), ForeColor = Theme.SubText,
            Dock = DockStyle.Left, Width = S(22), TextAlign = ContentAlignment.MiddleLeft,
        };
        _search.BackColor = Theme.Field;
        _search.ForeColor = Theme.Text;
        _search.Font = Theme.Ui(10.5f);
        _search.Dock = DockStyle.Fill;
        _btnClearSearch.Dock = DockStyle.Right;
        _btnClearSearch.Width = S(24);
        _btnClearSearch.ForeColor = Theme.SubText;
        _btnClearSearch.Click += (_, _) => { _search.Clear(); _search.Focus(); };
        tips.SetToolTip(_btnClearSearch, "검색어 지우기 (Esc)");

        searchWrap.Controls.Add(_search);
        searchWrap.Controls.Add(_btnClearSearch);
        searchWrap.Controls.Add(searchIcon);

        var gap = new Panel { Dock = DockStyle.Right, Width = S(8), BackColor = Theme.ListBack };
        listTop.Controls.Add(searchWrap);
        listTop.Controls.Add(gap);
        listTop.Controls.Add(btnNew);

        // 충돌 필터 활성 배너 (충돌 있음 선택 시에만 표시)
        _conflictBanner.Height = S(34);
        _conflictBanner.BackColor = Theme.WarningBack;
        _conflictBanner.Padding = new Padding(S(14), 0, S(12), 0);
        var bannerText = new Label
        {
            Text = "⚠  충돌하는 약어만 보는 중", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Warning, Font = Theme.Ui(9f, FontStyle.Bold),
        };
        var bannerClear = new Label
        {
            Text = "모두 보기", Dock = DockStyle.Right, AutoSize = true, TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Theme.Text, Font = Theme.Ui(9f, FontStyle.Underline), Cursor = Cursors.Hand,
        };
        bannerClear.Click += (_, _) => SelectAllNode();
        _conflictBanner.Controls.Add(bannerText);
        _conflictBanner.Controls.Add(bannerClear);

        _list.BackColor = Theme.ListBack;
        _list.ForeColor = Theme.Text;
        _list.ItemHeight = S(56);
        Theme.DarkScrollbars(_list);

        var listBar = new Panel { Dock = DockStyle.Bottom, Height = S(34), Padding = new Padding(S(14), 0, S(12), 0), BackColor = Theme.ListBack };
        _count.ForeColor = Theme.Faint;
        _count.Font = _fSmall;
        listBar.Controls.Add(_count);

        listPanel.Controls.Add(_list);
        listPanel.Controls.Add(_conflictBanner);
        listPanel.Controls.Add(Line(DockStyle.Top));
        listPanel.Controls.Add(listTop);
        listPanel.Controls.Add(Line(DockStyle.Bottom));
        listPanel.Controls.Add(listBar);

        // ── 3열: 상세·미리보기·편집 ──────────────────────────
        BuildDetail(tips);

        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(_detail);
        body.Controls.Add(Line(DockStyle.Left));
        body.Controls.Add(listPanel);
        body.Controls.Add(Line(DockStyle.Left));
        body.Controls.Add(side);

        Controls.Add(body);
    }

    private void BuildDetail(ToolTip tips)
    {
        _detail.BackColor = Theme.Window;

        // ── 머리: 약어 제목 + (한글일 때만 키 배지) + [토글 스위치][편집][삭제]
        _headerHost.Height = S(96);
        _headerHost.Padding = new Padding(S(28), S(20), S(24), S(10));

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Right, AutoSize = true, FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false, Padding = new Padding(S(12), S(2), 0, 0),
        };
        _toggleEnabled.Margin = new Padding(0, S(3), S(10), 0);
        tips.SetToolTip(_toggleEnabled, "이 약어 켜기 / 끄기");
        actions.Controls.Add(_toggleEnabled);

        foreach (var (b, tip) in new[] { (_btnEdit, "편집 (F2)"), (_btnDelete, "삭제 (Delete)") })
        {
            b.ForeColor = Theme.SubText;
            b.Size = new Size(S(36), S(36));
            b.Margin = new Padding(S(2), 0, 0, 0);
            tips.SetToolTip(b, tip);
            actions.Controls.Add(b);
        }

        // 1줄: 제목 + 누르는 키 배지(한글 약어일 때만)
        var titleRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = S(40), WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
        _title.Font = Theme.Ui(20f, FontStyle.Bold);
        _title.ForeColor = Theme.Text;
        _title.Margin = new Padding(0, 0, S(10), 0);

        _keysBadge.BackColor = Theme.Window;
        _keysBadge.Fill = Theme.BadgeBack;
        _keysBadge.Border = Theme.Line;
        _keysBadge.Radius = S(6);
        _keysBadge.Padding = new Padding(S(8), S(3), S(8), S(3));
        _keysBadge.Margin = new Padding(0, S(7), 0, 0);
        _keysBadge.AutoSize = true;
        _keysBadge.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _keysBadgeText.Font = Theme.Mono(9.5f);
        _keysBadgeText.ForeColor = Theme.SubText;
        _keysBadge.Controls.Add(_keysBadgeText);
        titleRow.Controls.Add(_title);
        titleRow.Controls.Add(_keysBadge);

        // 2줄: 폴더 색 점 + 폴더 이름 (+ 설명이 있을 때만 · 설명)
        var metaRow = new FlowLayoutPanel { Dock = DockStyle.Top, Height = S(26), WrapContents = false, Padding = new Padding(S(2), S(4), 0, 0) };
        _folderDot.Size = new Size(S(9), S(9));
        _folderDot.Margin = new Padding(0, S(6), S(7), 0);
        _folderDot.Paint += (_, pe) =>
        {
            pe.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using var b = new SolidBrush(_folderDotColor);
            pe.Graphics.FillEllipse(b, 0, 0, _folderDot.Width - 1, _folderDot.Height - 1);
        };
        _metaLine.ForeColor = Theme.SubText;
        _metaLine.Font = Theme.Ui(10f);
        _metaLine.Margin = new Padding(0, S(1), 0, 0);
        metaRow.Controls.Add(_folderDot);
        metaRow.Controls.Add(_metaLine);

        var headText = new Panel { Dock = DockStyle.Fill };
        headText.Controls.Add(metaRow);
        headText.Controls.Add(titleRow);
        _headerHost.Controls.Add(headText);
        _headerHost.Controls.Add(actions);

        // 충돌 경고 띠 (선택한 약어가 충돌할 때만 표시)
        _conflictWrap.Height = S(44);
        _conflictWrap.Padding = new Padding(S(28), 0, S(28), S(10));
        _conflictDetailBar.BackColor = Theme.Window;
        _conflictDetailBar.Fill = Theme.WarningBack;
        _conflictDetailBar.Border = Color.FromArgb(110, 88, 36);
        _conflictDetailBar.Radius = S(7);
        _conflictDetailBar.Padding = new Padding(S(12), 0, S(12), 0);
        _conflictDetailText.ForeColor = Theme.Warning;
        _conflictDetailText.Font = Theme.Ui(9.5f);
        _conflictDetailBar.Controls.Add(_conflictDetailText);
        _conflictWrap.Controls.Add(_conflictDetailBar);

        // ── 미리보기 카드 ─────────────────────────────────────
        _previewOuter.BackColor = Theme.Window;
        _previewOuter.Padding = new Padding(S(28), S(4), S(28), S(24));

        _previewCard.BackColor = Theme.Window;
        _previewCard.Fill = Theme.Card;
        _previewCard.Border = Theme.CardBorder;
        _previewCard.Radius = S(10);
        _previewCard.Padding = new Padding(S(18), S(12), S(16), S(14));

        var cardBar = new Panel { Dock = DockStyle.Top, Height = S(32), BackColor = Theme.Card };
        var cardCaption = new Label
        {
            Text = "실제 입력 결과", Dock = DockStyle.Left, AutoSize = true, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Theme.Faint, Font = _fSmall, Padding = new Padding(0, S(4), 0, 0),
        };
        _btnCopy.Dock = DockStyle.Right;
        _btnCopy.ForeColor = Theme.SubText;
        _btnCopy.Width = _btnCopy.GetPreferredSize(Size.Empty).Width;
        tips.SetToolTip(_btnCopy, "바뀐 결과 텍스트를 클립보드에 복사");
        cardBar.Controls.Add(cardCaption);
        cardBar.Controls.Add(_btnCopy);

        _previewHost.BackColor = Theme.Card;
        _previewHost.Padding = new Padding(0, S(8), 0, S(4));
        _preview.BackColor = Theme.Card;
        _preview.Padding = new Padding(S(2), S(2), S(2), S(2));
        _previewHost.Controls.Add(_preview);
        Theme.DarkScrollbars(_previewHost);

        _previewCard.Controls.Add(_previewHost);
        _previewCard.Controls.Add(cardBar);
        _previewOuter.Controls.Add(_previewCard);

        BuildEditPanel();

        // 독립 토스트 배너 (3열 하단 중앙에 잠깐 떴다 사라짐)
        _toastHost.BackColor = Theme.Window;
        _toastHost.Fill = Color.FromArgb(46, 52, 64);
        _toastHost.Border = Theme.Selected;
        _toastHost.Radius = S(8);
        _toastHost.Padding = new Padding(S(14), S(8), S(14), S(8));
        _toastHost.AutoSize = true;
        _toastHost.AutoSizeMode = AutoSizeMode.GrowAndShrink;
        _toastLabel.ForeColor = Theme.Text;
        _toastLabel.Font = Theme.Ui(9.5f);
        _toastHost.Controls.Add(_toastLabel);

        _emptyState.ForeColor = Theme.Faint;
        _emptyState.Font = Theme.Ui(11.5f);

        _detail.Controls.Add(_toastHost);
        _detail.Controls.Add(_previewOuter);  // Fill
        _detail.Controls.Add(_editPanel);     // Bottom
        _detail.Controls.Add(_conflictWrap);  // Top (경고 있을 때만)
        _detail.Controls.Add(_headerHost);    // Top
        _detail.Controls.Add(_emptyState);
        _toastHost.BringToFront();
        _detail.Resize += (_, _) => PositionToast();
    }

    private void BuildEditPanel()
    {
        _editPanel.Height = S(340);
        _editPanel.BackColor = Theme.Window;
        _editPanel.Padding = new Padding(S(28), S(10), S(24), S(14));

        foreach (var tb in new Control[] { _trigger, _description, _replacement, _folder })
        {
            tb.BackColor = Theme.Field;
            tb.ForeColor = Theme.Text;
        }
        _folder.ItemHeight = S(26);
        _folder.DrawItem += (_, e) =>
        {
            if (e.Index < 0) return;
            bool sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
            using (var bg = new SolidBrush(sel ? Theme.Selected : Theme.Field)) e.Graphics.FillRectangle(bg, e.Bounds);
            string text = _folder.Items[e.Index]?.ToString() ?? "";
            Color fg = text == NoFolder ? Theme.SubText : sel ? Color.White : Theme.Text;
            TextRenderer.DrawText(e.Graphics, text, _folder.Font, new Rectangle(e.Bounds.X + S(6), e.Bounds.Y, e.Bounds.Width - S(6), e.Bounds.Height),
                fg, TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        };
        Theme.DarkScrollbars(_folder);
        _trigger.Font = Theme.Mono(11.5f);
        _description.Font = Theme.Ui(10.5f);
        _replacement.Font = Theme.Mono(11f);
        Theme.DarkScrollbars(_replacement);
        _folder.Font = Theme.Ui(10.5f);
        _enabled.ForeColor = Theme.Text;
        _keysHint.ForeColor = Theme.SubText;
        _keysHint.Font = _fSmall;
        _warnings.ForeColor = Theme.Warning;
        _warnings.Font = Theme.Ui(9.5f);

        var macroButton = new IconButton(Theme.IconAdd, "매크로 넣기") { ForeColor = Theme.Text };
        macroButton.Size = macroButton.GetPreferredSize(Size.Empty);
        var macroMenu = DarkMenu.Create();
        foreach (var (label, code) in MacroChoices)
            macroMenu.Items.Add(DarkMenu.Item(label, "", (_, _) => InsertMacro(code)));
        macroButton.Click += (_, _) => macroMenu.Show(macroButton, new Point(0, macroButton.Height));

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 5, BackColor = Theme.Window };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(52)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(52)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 54));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(44)));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(44)));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(42)));
        grid.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        grid.RowStyles.Add(new RowStyle(SizeType.Absolute, S(48)));

        grid.Controls.Add(EditLabel("약어"), 0, 0);
        grid.Controls.Add(FieldBox(_trigger), 1, 0);
        grid.Controls.Add(EditLabel("폴더"), 2, 0);
        var folderBox = FieldBox(_folder);
        folderBox.Padding = new Padding(S(4), S(5), S(4), S(4));
        grid.Controls.Add(folderBox, 3, 0);

        grid.Controls.Add(EditLabel("설명"), 0, 1);
        var desc = FieldBox(_description);
        grid.Controls.Add(desc, 1, 1);
        grid.SetColumnSpan(desc, 3);

        var tools = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, S(4), 0, 0) };
        _enabled.Margin = new Padding(0, S(8), S(16), 0);
        _keysHint.Margin = new Padding(S(14), S(9), 0, 0);
        tools.Controls.Add(_enabled);
        tools.Controls.Add(macroButton);
        tools.Controls.Add(_keysHint);
        grid.Controls.Add(EditLabel("내용"), 0, 2);
        grid.Controls.Add(tools, 1, 2);
        grid.SetColumnSpan(tools, 3);

        var content = FieldBox(_replacement);
        grid.Controls.Add(content, 0, 3);
        grid.SetColumnSpan(content, 4);

        var buttons = new FlowLayoutPanel { Dock = DockStyle.Right, AutoSize = true, WrapContents = false, Padding = new Padding(0, S(8), 0, 0) };
        _btnCancel.Size = _btnCancel.GetPreferredSize(Size.Empty);
        _btnSave.Size = _btnSave.GetPreferredSize(Size.Empty);
        _btnCancel.Margin = new Padding(0, 0, S(8), 0);
        buttons.Controls.Add(_btnCancel);
        buttons.Controls.Add(_btnSave);
        var bottom = new Panel { Dock = DockStyle.Fill };
        bottom.Controls.Add(_warnings);
        bottom.Controls.Add(buttons);
        grid.Controls.Add(bottom, 0, 4);
        grid.SetColumnSpan(bottom, 4);

        _editPanel.Controls.Add(grid);
        _editPanel.Controls.Add(Line(DockStyle.Top));
        _secretNotice.ForeColor = Theme.Warning;
        _secretNotice.Font = Theme.Ui(9f);
        _secretNotice.Height = S(26);
        _editPanel.Controls.Add(_secretNotice);
    }

    private static readonly (string Label, string Code)[] MacroChoices =
    {
        ("오늘 날짜 yymmdd   261114", "%y%m%d"),
        ("오늘 날짜 yyyy-mm-dd   2026-11-14", "%Y-%m-%d"),
        ("요일 한 글자   토", "%a"),
        ("지금 시각 hh:mm   15:30", "%H:%M"),
        ("내일 날짜로 (이 내용의 모든 날짜)", "%(AddDays 1)"),
        ("어제 날짜로 (이 내용의 모든 날짜)", "%(SubtractDays 1)"),
        ("바꾼 뒤 커서 위치", "%(cursor)"),
        ("굵게 켜기/끄기 (Ctrl+B)", "%(B)"),
    };

    private void WireEvents()
    {
        // 1열: 폴더 트리 & 드래그 앤 드롭
        _folders.DrawNode += DrawFolderNode;
        _folders.LabelEdit = true;
        _folders.BeforeLabelEdit += (_, e) => { if (!IsUserFolderNode(e.Node)) e.CancelEdit = true; };
        _folders.AfterLabelEdit += OnFolderRenamed;
        _folders.NodeMouseDoubleClick += (_, e) => { if (IsUserFolderNode(e.Node)) e.Node?.BeginEdit(); };
        _folders.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.F2) { RenameFolder(); k.Handled = k.SuppressKeyPress = true; }
            else if (k.KeyCode == Keys.Delete) { DeleteFolder(); k.Handled = k.SuppressKeyPress = true; }
        };
        _folders.BeforeSelect += (_, e) => { if (!ConfirmLeave()) e.Cancel = true; };
        _folders.AfterSelect += (_, _) => RebuildList();

        _folders.DragOver += (_, e) =>
        {
            if (e.Data?.GetData(typeof(Entry)) is not Entry dragged) { e.Effect = DragDropEffects.None; return; }
            var node = _folders.GetNodeAt(_folders.PointToClient(new Point(e.X, e.Y)));
            bool ok = IsUserFolderNode(node) && node!.Tag as string != dragged.Folder;
            e.Effect = ok ? DragDropEffects.Move : DragDropEffects.None;
            var nextHover = ok ? node : null;
            if (nextHover != _dropHoverNode) { _dropHoverNode = nextHover; _folders.Invalidate(); }
        };
        _folders.DragLeave += (_, _) => { if (_dropHoverNode != null) { _dropHoverNode = null; _folders.Invalidate(); } };
        _folders.DragDrop += (_, e) =>
        {
            var target = _dropHoverNode;
            _dropHoverNode = null;
            _folders.Invalidate();
            if (e.Data?.GetData(typeof(Entry)) is Entry dragged && IsUserFolderNode(target))
                MoveEntryToFolder(dragged, (string)target!.Tag!);
        };

        // 2열: 검색 + 약어 목록
        _search.TextChanged += (_, _) =>
        {
            _btnClearSearch.Visible = _search.Text.Length > 0;
            RebuildList();
        };
        _search.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.Escape && _search.Text.Length > 0)
            {
                _search.Clear();
                k.Handled = k.SuppressKeyPress = true;
            }
        };

        _list.DrawItem += DrawListItem;
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (_list.SelectedItem is Entry e && e != _current)
            {
                if (!ConfirmLeave()) { SelectInList(_current); return; }
                ShowEntry(e);
            }
        };
        _list.DoubleClick += (_, _) => { if (_current != null && !_editing) BeginEdit(isNew: false); };
        _list.Resize += (_, _) => _list.Invalidate();

        // 목록 → 폴더 드래그 시작
        _list.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Left) { _dragCandidate = null; return; }
            int idx = _list.IndexFromPoint(e.Location);
            _dragCandidate = idx >= 0 ? _list.Items[idx] as Entry : null;
            _dragStart = e.Location;
        };
        _list.MouseMove += (_, e) =>
        {
            if (e.Button != MouseButtons.Left || _dragCandidate == null || _editing) return;
            if (Math.Abs(e.X - _dragStart.X) < 6 && Math.Abs(e.Y - _dragStart.Y) < 6) return;
            var entry = _dragCandidate;
            _dragCandidate = null;
            _list.DoDragDrop(entry, DragDropEffects.Move);
        };
        _list.MouseUp += (_, _) => _dragCandidate = null;

        // 3열: 동작
        _toggleEnabled.CheckedChanged += (_, _) => SetCurrentEnabled(_toggleEnabled.Checked);
        _btnEdit.Click += (_, _) => { if (_current != null && !_editing) BeginEdit(isNew: false); };
        _btnDelete.Click += (_, _) => DeleteEntry();
        _btnCopy.Click += (_, _) => CopyPreviewResult();
        _btnSave.Click += (_, _) => SaveCurrent();
        _btnCancel.Click += (_, _) => CancelEdit();

        foreach (Control c in new Control[] { _trigger, _description, _replacement })
            c.TextChanged += (_, _) => OnFieldChanged();
        _folder.SelectedIndexChanged += (_, _) => OnFieldChanged();
        _enabled.CheckedChanged += (_, _) => OnFieldChanged();

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); _toastHost.Visible = false; };
        _copyTimer.Tick += (_, _) =>
        {
            _copyTimer.Stop();
            _btnCopy.Icon = Theme.IconCopy;
            _btnCopy.Text = "복사";
            _btnCopy.ForeColor = Theme.SubText;
            _btnCopy.Width = _btnCopy.GetPreferredSize(Size.Empty).Width;
            _btnCopy.Invalidate();
        };

        KeyDown += (_, k) =>
        {
            if (k.Control && k.KeyCode == Keys.S) { SaveCurrent(); k.SuppressKeyPress = true; }
            else if (k.Control && k.KeyCode == Keys.N) { NewEntry(); k.SuppressKeyPress = true; }
            else if (k.Control && k.KeyCode == Keys.F) { _search.Focus(); _search.SelectAll(); k.SuppressKeyPress = true; }
            else if (k.KeyCode == Keys.F2 && ActiveControl != _folders && _current != null && !_editing) { BeginEdit(isNew: false); k.SuppressKeyPress = true; }
            else if (k.KeyCode == Keys.Escape && _editing) { CancelEdit(); k.SuppressKeyPress = true; }
            else if (k.KeyCode == Keys.Delete && ActiveControl == _list) { DeleteEntry(); k.SuppressKeyPress = true; }
        };
        FormClosing += (_, e) => { if (!ConfirmLeave()) e.Cancel = true; };
        FormClosed += (_, _) => _watcher?.Dispose();
    }

    // ── 파일 ──────────────────────────────────────────────
    private void LoadFile(bool keepSelection)
    {
        string? selectedTag = _folders.SelectedNode?.Tag as string;
        string? selectedId = _current?.Id;
        try
        {
            _file = AbbreviationStore.Load(_path);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, $"약어 파일을 읽지 못했습니다.\n{ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RebuildFolders(keepSelection ? selectedTag : AllNode);
        RebuildList();
        if (keepSelection && selectedId != null && _file.Entries.FirstOrDefault(e => e.Id == selectedId) is { } again)
        {
            ShowEntry(again);
            SelectInList(again);
        }
    }

    private void Persist()
    {
        _selfSaving = true;
        try
        {
            AbbreviationStore.SaveWithBackup(_path, _file);
        }
        finally
        {
            var t = new System.Windows.Forms.Timer { Interval = 800 };
            t.Tick += (_, _) => { t.Stop(); t.Dispose(); _selfSaving = false; };
            t.Start();
        }
    }

    private void WatchFile()
    {
        string? dir = Path.GetDirectoryName(_path);
        if (dir == null || !Directory.Exists(dir)) return;
        _watcher = new FileSystemWatcher(dir, Path.GetFileName(_path))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        FileSystemEventHandler changed = (_, _) => BeginInvoke(new Action(OnFileChangedOutside));
        _watcher.Changed += changed;
        _watcher.Created += changed;
        _watcher.Renamed += (_, _) => BeginInvoke(new Action(OnFileChangedOutside));
    }

    private void OnFileChangedOutside()
    {
        if (_selfSaving) return;
        if (_dirty)
        {
            Toast("⚠ 약어 파일이 밖에서 바뀌었습니다. 지금 저장하면 덮어씁니다.");
            return;
        }
        LoadFile(keepSelection: true);
        Toast("밖에서 바뀐 내용을 다시 읽었습니다.");
    }

    // ── 충돌 정보 계산 ──────────────────────────────────────
    private void RefreshConflicts()
    {
        _conflictNotes.Clear();
        var c = ConflictChecker.Check(_file.Entries);
        foreach (var p in c.PrefixConflicts)
        {
            _conflictNotes.TryAdd(p.Shorter.Keys, $"'{p.Longer.Trigger}'와 앞부분 겹침");
            _conflictNotes.TryAdd(p.Longer.Keys, $"'{p.Shorter.Trigger}'가 먼저 바뀜");
        }
        foreach (var d in c.Duplicates.Where(x => !x.SameReplacement))
        {
            string others = string.Join(", ", d.Entries.Select(e => $"'{e.Trigger}'").Distinct());
            _conflictNotes[d.Keys] = $"{others} 키 중복";
        }
        _conflictEntryCount = _file.Entries.Count(e => e.Enabled && _conflictNotes.ContainsKey(e.Keys));
    }

    // ── 1열: 폴더 & 스마트 필터 ─────────────────────────────
    private static bool IsUserFolderNode(TreeNode? node) =>
        node?.Tag is string s && s != AllNode && s != ConflictNode;

    private string? SelectedFolder() =>
        _folders.SelectedNode?.Tag is string tag && tag != AllNode && tag != ConflictNode ? tag : null;

    private bool IsConflictView() => _folders.SelectedNode?.Tag as string == ConflictNode;

    private void SelectAllNode()
    {
        if (_folders.Nodes.Count > 0) _folders.SelectedNode = _folders.Nodes[0];
    }

    private void RebuildFolders(string? selectTag)
    {
        RefreshConflicts();
        _counts.Clear();
        foreach (var g in _file.Entries.GroupBy(e => e.Folder)) _counts[g.Key] = g.Count();

        _folders.BeginUpdate();
        _folders.Nodes.Clear();

        var all = new TreeNode("모든 약어") { Tag = AllNode };
        _folders.Nodes.Add(all);
        TreeNode toSelect = all;

        if (_conflictEntryCount > 0)
        {
            var conflict = new TreeNode("충돌 있음") { Tag = ConflictNode };
            _folders.Nodes.Add(conflict);
            if (selectTag == ConflictNode) toSelect = conflict;
        }

        foreach (var f in _file.AllFolders())
        {
            var node = new TreeNode(f) { Tag = f };
            _folders.Nodes.Add(node);
            if (f == selectTag) toSelect = node;
        }
        _folders.EndUpdate();
        _folders.SelectedNode = toSelect;
    }

    private void DrawFolderNode(object? sender, DrawTreeNodeEventArgs e)
    {
        if (e.Node == null) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var row = new Rectangle(0, e.Bounds.Top, _folders.ClientSize.Width, e.Bounds.Height);
        using (var bg = new SolidBrush(Theme.Sidebar)) g.FillRectangle(bg, row);

        string tag = e.Node.Tag as string ?? "";
        bool isAll = tag == AllNode;
        bool isConflict = tag == ConflictNode;
        bool isFirstUserFolder = IsUserFolderNode(e.Node) && e.Node.PrevNode != null && !IsUserFolderNode(e.Node.PrevNode);

        // 스마트 필터와 사용자 폴더 사이에 은은한 구분선
        if (isFirstUserFolder)
        {
            using var linePen = new Pen(Theme.Line, 1f);
            g.DrawLine(linePen, S(14), row.Top, row.Right - S(14), row.Top);
        }

        bool selected = (e.State & TreeNodeStates.Selected) != 0;
        bool dropHover = e.Node == _dropHoverNode;
        if (selected || dropHover)
        {
            var r = new RectangleF(S(8), row.Top + S(2), row.Width - S(16), row.Height - S(4));
            using var path = Theme.RoundRect(r, S(6));
            Color fill = dropHover ? Color.FromArgb(110, Theme.Selected)
                       : isConflict ? Theme.WarningBack
                       : Color.FromArgb(65, Theme.Selected);
            using var brush = new SolidBrush(fill);
            g.FillPath(brush, path);
            if (dropHover)
            {
                using var pen = new Pen(Theme.Accent, 1.5f);
                g.DrawPath(pen, path);
            }
        }

        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        int x = S(16);

        string icon = isAll ? Theme.IconAll : isConflict ? Theme.IconWarning : Theme.IconFolder;
        Color iconColor = isConflict ? Theme.Warning : isAll ? Theme.Accent : Theme.FolderColor(tag);
        TextRenderer.DrawText(g, icon, _fTreeIcon, new Rectangle(x, row.Top, S(22), row.Height), iconColor, f);
        x += S(26);

        int count = isAll ? _file.Entries.Count : isConflict ? _conflictEntryCount : _counts.GetValueOrDefault(tag);
        string countText = count.ToString(CultureInfo.InvariantCulture);
        int countW = TextRenderer.MeasureText(g, countText, _fSmall, Size.Empty, f).Width;
        Color countColor = isConflict ? Theme.Warning : Theme.Faint;
        TextRenderer.DrawText(g, countText, _fSmall, new Rectangle(row.Right - countW - S(16), row.Top, countW + S(4), row.Height), countColor, f);

        Color textColor = isConflict ? Theme.Warning : selected ? Color.White : Theme.Text;
        TextRenderer.DrawText(g, e.Node.Text, _fTreeText, new Rectangle(x, row.Top, row.Right - x - countW - S(24), row.Height),
            textColor, f | TextFormatFlags.EndEllipsis);
    }

    // ── 폴더 오른쪽 클릭 메뉴 ───────────────────────────────
    private ContextMenuStrip? _folderMenu;

    private void BuildFolderMenu()
    {
        _folderMenu = DarkMenu.Create();
        _folderMenu.Items.AddRange(new ToolStripItem[]
        {
            DarkMenu.Item("이름 바꾸기", "F2", (_, _) => RenameFolder()),
            DarkMenu.Item("폴더 삭제", "Delete", (_, _) => DeleteFolder()),
        });
        _folders.NodeMouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || !IsUserFolderNode(e.Node)) return;
            _folders.SelectedNode = e.Node;
            if (_folders.SelectedNode == e.Node) _folderMenu.Show(_folders, e.Location);
        };
    }

    /// <summary>새 폴더: 팝업 없이 트리에 바로 만들고 이름을 고칠 수 있게 연다.</summary>
    private void NewFolder()
    {
        if (!ConfirmLeave()) return;
        var existing = _file.AllFolders();
        string name = "새 폴더";
        for (int n = 2; existing.Contains(name); n++) name = $"새 폴더 {n}";
        _file.Folders.Add(name);
        Persist();
        RebuildFolders(name);
        RenameFolder();
    }

    private void RenameFolder()
    {
        var node = _folders.SelectedNode;
        if (!IsUserFolderNode(node)) return;
        _folders.Focus();
        node!.BeginEdit();
    }

    private void OnFolderRenamed(object? sender, NodeLabelEditEventArgs e)
    {
        if (!IsUserFolderNode(e.Node) || e.Node!.Tag is not string old) { e.CancelEdit = true; return; }
        string? name = e.Label?.Trim();
        if (string.IsNullOrEmpty(name) || name == old) { e.CancelEdit = true; return; }
        if (_file.AllFolders().Contains(name))
        {
            e.CancelEdit = true;
            Toast($"'{name}' 폴더가 이미 있습니다.");
            return;
        }

        foreach (var entry in _file.Entries.Where(x => x.Folder == old)) entry.Folder = name;
        _file.Folders.RemoveAll(f => f == old);
        _file.Folders.Add(name);
        Persist();
        e.Node.Tag = name;
        BeginInvoke(new Action(() =>
        {
            RebuildFolders(name);
            if (_current != null && !_editing) ShowEntry(_current);
            Toast($"폴더 이름을 '{name}'(으)로 바꿨습니다.");
        }));
    }

    private void DeleteFolder()
    {
        string? folder = SelectedFolder();
        if (folder == null) return;
        if (!ConfirmLeave()) return;
        int count = _file.Entries.Count(e => e.Folder == folder);
        if (count > 0)
        {
            var answer = MessageBox.Show(this,
                $"'{folder}' 폴더에 약어가 {count}개 있습니다.\n\n" +
                "[예] 약어까지 모두 삭제\n[아니요] 약어는 남기고 폴더만 삭제 (폴더 없음으로 이동)\n[취소] 그만두기",
                "폴더 삭제", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Warning);
            if (answer == DialogResult.Cancel) return;
            if (answer == DialogResult.Yes) _file.Entries.RemoveAll(e => e.Folder == folder);
            else foreach (var e in _file.Entries.Where(e => e.Folder == folder)) e.Folder = "";
        }
        else if (MessageBox.Show(this, $"'{folder}' 폴더를 삭제할까요?", "폴더 삭제", MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        _file.Folders.RemoveAll(f => f == folder);
        Persist();
        RebuildFolders(AllNode);
        ShowEntry(null);
    }

    // ── 2열: 목록 ──────────────────────────────────────────
    private void RebuildList()
    {
        bool conflictView = IsConflictView();
        string? folder = SelectedFolder();
        string q = _search.Text.Trim();
        _conflictBanner.Visible = conflictView;

        IEnumerable<Entry> items = _file.Entries;
        if (conflictView)
            items = items.Where(e => e.Enabled && _conflictNotes.ContainsKey(e.Keys));
        else if (folder != null)
            items = items.Where(e => e.Folder == folder);

        if (q.Length > 0)
            items = items.Where(e => Has(e.Trigger, q) || Has(e.Description, q) || Has(e.Replacement, q) || Has(e.Keys, q) || Has(e.Folder, q));
        var sorted = items.OrderBy(e => e.Trigger, KoreanOrder).ToList();

        var now = DateTime.Now;
        _subtitles.Clear();
        foreach (var e in sorted)
        {
            if (conflictView && _conflictNotes.TryGetValue(e.Keys, out string? note))
            {
                _subtitles[e] = "⚠  " + note;
                continue;
            }
            string sub = e.Description.Length > 0 && e.Description != "New Abbreviation" ? e.Description
                : MacroEngine.Expand(e.Replacement, now).PlainText.Replace("\r", "").Replace('\n', ' ').Replace('\t', ' ').Trim();
            if (folder == null && e.Folder.Length > 0) sub = $"{e.Folder}  ·  {sub}";
            _subtitles[e] = sub;
        }

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach (var e in sorted) _list.Items.Add(e);
        _list.EndUpdate();
        UpdateCount();
        if (_current != null && !_isNew) SelectInList(_current);
    }

    private static bool Has(string text, string q) => text.Contains(q, StringComparison.CurrentCultureIgnoreCase);

    private void SelectInList(Entry? e)
    {
        int i = e == null ? -1 : _list.Items.IndexOf(e);
        if (_list.SelectedIndex != i) _list.SelectedIndex = i;
    }

    private void DrawListItem(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var entry = (Entry)_list.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var row = e.Bounds;

        using (var bg = new SolidBrush(selected ? Theme.Selected : Theme.ListBack)) g.FillRectangle(bg, row);

        // 왼쪽 작은 폴더 색 점 (8px)
        int dotD = S(8);
        Color dotColor = !entry.Enabled ? Theme.Faint
                       : selected ? Color.White
                       : Theme.FolderColor(entry.Folder);
        using (var brush = new SolidBrush(dotColor))
            g.FillEllipse(brush, row.Left + S(14), row.Top + S(15), dotD, dotD);

        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;

        // 오른쪽 상태 배지 ("꺼짐" 또는 충돌 "⚠")
        int rightEdge = row.Right - S(12);
        bool hasConflict = entry.Enabled && _conflictNotes.ContainsKey(entry.Keys);
        if (!entry.Enabled)
        {
            string tag = "꺼짐";
            int tw = TextRenderer.MeasureText(g, tag, _fBadge, Size.Empty, f).Width + S(10);
            int th = S(18);
            var br = new RectangleF(rightEdge - tw, row.Top + S(10), tw, th);
            using (var path = Theme.RoundRect(br, S(4)))
            using (var b = new SolidBrush(selected ? Color.FromArgb(60, 255, 255, 255) : Theme.BadgeBack))
                g.FillPath(b, path);
            TextRenderer.DrawText(g, tag, _fBadge, Rectangle.Round(br), selected ? Color.White : Theme.SubText,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            rightEdge -= tw + S(6);
        }
        else if (hasConflict)
        {
            int ww = S(18);
            TextRenderer.DrawText(g, "⚠", _fSmall, new Rectangle(rightEdge - ww, row.Top + S(10), ww, S(20)),
                selected ? Color.White : Theme.Warning, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            rightEdge -= ww + S(2);
        }

        // 제목·부제
        int x = row.Left + S(30);
        int w = Math.Max(S(40), rightEdge - x);
        TextRenderer.DrawText(g, entry.Trigger, _fItemTitle, new Rectangle(x, row.Top + S(9), w, S(22)),
            selected ? Color.White : entry.Enabled ? Theme.Text : Theme.Faint, f);

        string sub = _subtitles.GetValueOrDefault(entry, "");
        Color subColor = selected ? Color.FromArgb(228, 242, 250)
                       : IsConflictView() && hasConflict ? Theme.Warning
                       : Theme.SubText;
        TextRenderer.DrawText(g, sub, _fItemSub, new Rectangle(x, row.Top + S(32), row.Right - x - S(12), S(20)), subColor, f);
    }

    private void UpdateCount()
    {
        int shown = _list.Items.Count;
        int total = _file.Entries.Count;
        _count.Text = shown == total ? $"약어 {total}개" : $"{shown} / {total}개";
    }

    private void Toast(string message)
    {
        _toastLabel.Text = message;
        _toastHost.Visible = true;
        _toastHost.BringToFront();
        PositionToast();
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    private void PositionToast()
    {
        if (!_toastHost.Visible) return;
        int x = Math.Max(S(20), (_detail.ClientSize.Width - _toastHost.Width) / 2);
        int y = _detail.ClientSize.Height - _toastHost.Height - S(18);
        _toastHost.Location = new Point(x, y);
    }

    // ── 3열: 보기 ──────────────────────────────────────────
    private void ShowEntry(Entry? e)
    {
        _current = e;
        _isNew = false;
        SetEditing(false);
        _emptyState.Visible = e == null;
        _headerHost.Visible = _previewOuter.Visible = e != null;
        if (e == null) { _conflictWrap.Visible = false; return; }
        RenderView(e.Trigger, e.Folder, e.Description, e.Enabled, e.Replacement, e.Id);
    }

    private void RenderView(string trigger, string folder, string description, bool enabled, string replacement, string entryId = "")
    {
        _title.Text = trigger.Length > 0 ? trigger : "새 약어";
        string keys = new Entry { Trigger = trigger }.Keys;
        bool showKeys = trigger.Length > 0 && !string.Equals(keys, trigger, StringComparison.Ordinal);
        _keysBadge.Visible = showKeys;
        if (showKeys) _keysBadgeText.Text = $"⌨ {keys}";

        _folderDotColor = folder.Length > 0 ? Theme.FolderColor(folder) : Theme.Faint;
        _folderDot.Invalidate();
        string folderText = folder.Length > 0 ? folder : "폴더 없음";
        _metaLine.Text = description.Length > 0 ? $"{folderText}   ·   {description}" : folderText;

        _toggleEnabled.SetCheckedSilent(enabled);

        // 충돌 경고 (켜져 있고 충돌이 있을 때만 표시)
        if (enabled && trigger.Length > 0 && !_editing)
        {
            var probe = new Entry { Id = entryId, Trigger = trigger, Replacement = replacement, Enabled = enabled };
            var warnings = ConflictChecker.WarningsFor(probe, _file.Entries);
            _conflictWrap.Visible = warnings.Count > 0;
            if (warnings.Count > 0) _conflictDetailText.Text = "⚠  " + string.Join("   ", warnings);
        }
        else
        {
            _conflictWrap.Visible = false;
        }

        _preview.SetContent(replacement);
    }

    private void CopyPreviewResult()
    {
        string source = _editing ? NormalizedReplacement() : _current?.Replacement ?? "";
        if (source.Length == 0) return;
        string expanded = MacroEngine.Expand(source, DateTime.Now).PlainText;
        if (expanded.Length == 0) return;
        try
        {
            Clipboard.SetText(expanded);
            _btnCopy.Icon = Theme.IconCheck;
            _btnCopy.Text = "복사됨";
            _btnCopy.ForeColor = Theme.Accent;
            _btnCopy.Width = _btnCopy.GetPreferredSize(Size.Empty).Width;
            _btnCopy.Invalidate();
            _copyTimer.Stop();
            _copyTimer.Start();
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            Toast("클립보드에 복사하지 못했습니다.");
        }
    }

    // ── 3열: 편집 ──────────────────────────────────────────
    private void SetEditing(bool on)
    {
        _editing = on;
        _editPanel.Visible = on;
        _btnEdit.Enabled = !on;
        if (!on) SetDirty(false);
    }

    private void BeginEdit(bool isNew)
    {
        if (_current == null) return;
        _isNew = isNew;
        _loadingFields = true;
        _folder.Items.Clear();
        _folder.Items.Add(NoFolder);
        _folder.Items.AddRange(_file.AllFolders().Cast<object>().ToArray());
        int folderIndex = _current.Folder.Length == 0 ? 0 : _folder.Items.IndexOf(_current.Folder);
        _folder.SelectedIndex = folderIndex < 0 ? 0 : folderIndex;
        _trigger.Text = _current.Trigger;
        _description.Text = _current.Description;
        _enabled.Checked = _current.Enabled;
        _replacement.Text = _current.Replacement.Replace("\r\n", "\n").Replace("\n", "\r\n");
        _loadingFields = false;

        _emptyState.Visible = false;
        _headerHost.Visible = _previewOuter.Visible = true;
        _secretNotice.Visible = isNew;
        _editPanel.Height = isNew ? S(368) : S(340);
        SetEditing(true);
        SetDirty(isNew);
        RefreshFromFields();
        var focusBox = isNew ? _trigger : _replacement;
        focusBox.Focus();
        focusBox.Select(focusBox.TextLength, 0);
    }

    private void NewEntry()
    {
        if (!ConfirmLeave()) return;
        _list.ClearSelected();
        _current = new Entry { Folder = SelectedFolder() ?? "" };
        BeginEdit(isNew: true);
    }

    private void CancelEdit()
    {
        if (_dirty && MessageBox.Show(this, "고친 내용을 버릴까요?", AppInfo.Name, MessageBoxButtons.YesNo) != DialogResult.Yes) return;
        SetDirty(false);
        ShowEntry(_isNew ? null : _current);
    }

    private void OnFieldChanged()
    {
        if (_loadingFields) return;
        SetDirty(true);
        RefreshFromFields();
    }

    private void SetDirty(bool dirty)
    {
        _dirty = dirty;
        _btnSave.Enabled = dirty;
        Text = dirty ? AppInfo.Title + " *" : AppInfo.Title;
    }

    private void RefreshFromFields()
    {
        string trigger = _trigger.Text.Trim();
        string replacement = NormalizedReplacement();
        RenderView(trigger, FolderValue(), _description.Text.Trim(), _enabled.Checked, replacement, _current?.Id ?? "");

        var probe = new Entry { Id = _current?.Id ?? "", Trigger = trigger, Replacement = replacement, Enabled = _enabled.Checked };
        _keysHint.Text = trigger.Length > 0 && probe.Keys != trigger ? $"누르는 키: {probe.Keys}" : "";
        var warnings = trigger.Length == 0 ? new List<string>() : ConflictChecker.WarningsFor(probe, _file.Entries).ToList();
        _warnings.Text = warnings.Count == 0 ? "" : "⚠  " + string.Join("   ", warnings);
    }

    private string FolderValue() => _folder.SelectedItem is string s && s != NoFolder ? s : "";

    private string NormalizedReplacement() => _replacement.Text.Replace("\r\n", "\n");

    private void InsertMacro(string code)
    {
        int at = _replacement.SelectionStart;
        _replacement.SelectedText = code;
        _replacement.SelectionStart = at + code.Length;
        _replacement.Focus();
    }

    private void SaveCurrent()
    {
        if (_current == null || !_editing || !_dirty) return;
        string trigger = _trigger.Text.Trim();
        string replacement = NormalizedReplacement();
        if (trigger.Length == 0) { Info("약어를 입력하세요."); _trigger.Focus(); return; }
        if (replacement.Length == 0) { Info("바뀔 내용을 입력하세요."); _replacement.Focus(); return; }

        if (Core.Import.BreevyImporter.SecretReason(trigger, replacement, _description.Text.Trim()) is { } why &&
            MessageBox.Show(this,
                $"이 약어는 비밀번호나 민감한 정보처럼 보입니다.\n({why})\n\n" +
                "약어 파일과 백업은 암호화되지 않은 채 클라우드에 저장되어, 한 번 저장하면 예전 버전에도 남을 수 있습니다.\n" +
                "비밀번호는 비밀번호 관리자에 두는 것을 권합니다.\n\n그래도 저장할까요?",
                "민감한 정보 경고", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;

        var probe = new Entry { Id = _current.Id, Trigger = trigger, Replacement = replacement, Enabled = _enabled.Checked };
        var warnings = ConflictChecker.WarningsFor(probe, _file.Entries);
        if (warnings.Count > 0 &&
            MessageBox.Show(this, string.Join("\n", warnings) + "\n\n그래도 저장할까요?", "약어 충돌",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        var e = _current;
        e.Trigger = trigger;
        e.Description = _description.Text.Trim();
        e.Folder = FolderValue();
        e.Enabled = _enabled.Checked;
        e.Replacement = replacement;
        e.Modified = DateTime.Now;
        if (_isNew)
        {
            e.Created = DateTime.Now;
            _file.Entries.Add(e);
        }
        if (e.Folder.Length > 0 && !_file.Folders.Contains(e.Folder)) _file.Folders.Add(e.Folder);

        Persist();
        SetDirty(false);
        string? keepTag = _folders.SelectedNode?.Tag as string;
        string? nextTag = keepTag is not (AllNode or ConflictNode) && keepTag != e.Folder ? e.Folder : keepTag;
        RebuildFolders(nextTag);
        ShowEntry(e);
        SelectInList(e);
        Toast($"'{e.Trigger}' 저장했습니다.");
    }

    private void SetCurrentEnabled(bool on)
    {
        if (_current == null || _isNew) return;
        if (_editing) { _enabled.Checked = on; return; }
        if (_current.Enabled == on) return;
        _current.Enabled = on;
        _current.Modified = DateTime.Now;
        Persist();
        string? keepTag = _folders.SelectedNode?.Tag as string;
        RebuildFolders(keepTag);
        ShowEntry(_current);
        SelectInList(_current);
        Toast(_current.Enabled ? $"'{_current.Trigger}' 켰습니다." : $"'{_current.Trigger}' 껐습니다.");
    }

    private void ToggleEnabled()
    {
        if (_current == null || _isNew) return;
        SetCurrentEnabled(!_current.Enabled);
    }

    // ── 목록 오른쪽 클릭 메뉴 ─────────────────────────────────
    private ContextMenuStrip? _listMenu;
    private ToolStripMenuItem? _menuEdit;
    private ToolStripMenuItem? _menuToggle;
    private ToolStripMenuItem? _menuMove;

    private void BuildListMenu()
    {
        _listMenu = DarkMenu.Create();
        _menuEdit = DarkMenu.Item("편집", "F2", (_, _) => { if (_current != null && !_editing) BeginEdit(isNew: false); });
        _menuToggle = DarkMenu.Item("끄기", "", (_, _) => RunFromMenu(ToggleEnabled));
        _menuMove = DarkMenu.SubMenu("폴더로 이동", showCheckMargin: true);
        _listMenu.Items.AddRange(new ToolStripItem[]
        {
            _menuEdit,
            _menuToggle,
            _menuMove,
            DarkMenu.Item("복제", "", (_, _) => RunFromMenu(DuplicateEntry)),
            new ToolStripSeparator(),
            DarkMenu.Item("삭제", "Delete", (_, _) => RunFromMenu(DeleteEntry)),
        });
        _listMenu.Opening += (_, e) =>
        {
            if (_current == null || _isNew) { e.Cancel = true; return; }
            _menuEdit!.Enabled = !_editing;
            _menuToggle!.Text = _current.Enabled ? "끄기" : "켜기";
            _menuMove!.DropDownItems.Clear();
            foreach (var folder in new[] { "" }.Concat(_file.AllFolders()))
            {
                string target = folder;
                var item = DarkMenu.Item(folder.Length == 0 ? NoFolder : folder, "", (_, _) => RunFromMenu(() => MoveToFolder(target)));
                if (folder == _current.Folder) { item.Checked = true; item.Enabled = false; }
                _menuMove.DropDownItems.Add(item);
            }
        };

        _list.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            int index = _list.IndexFromPoint(e.Location);
            if (index < 0) return;
            if (_list.SelectedIndex != index) _list.SelectedIndex = index;
            if (_list.SelectedIndex == index && _current == _list.Items[index]) _listMenu.Show(_list, e.Location);
        };
        _list.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.Apps || (k.Shift && k.KeyCode == Keys.F10))
            {
                if (_list.SelectedIndex < 0) return;
                var r = _list.GetItemRectangle(_list.SelectedIndex);
                _listMenu.Show(_list, new Point(r.Left + S(40), r.Top + r.Height / 2));
                k.Handled = k.SuppressKeyPress = true;
            }
        };
    }

    private void RunFromMenu(Action action)
    {
        if (_editing)
        {
            if (!ConfirmLeave()) return;
            if (_current != null && !_isNew) ShowEntry(_current);
        }
        action();
    }

    private void MoveToFolder(string folder)
    {
        if (_current == null || _isNew) return;
        MoveEntryToFolder(_current, folder);
    }

    private void MoveEntryToFolder(Entry e, string folder)
    {
        if (e.Folder == folder) return;
        e.Folder = folder;
        e.Modified = DateTime.Now;
        if (folder.Length > 0 && !_file.Folders.Contains(folder)) _file.Folders.Add(folder);
        Persist();
        string? keepTag = _folders.SelectedNode?.Tag as string;
        RebuildFolders(keepTag);
        if (_current == e) { ShowEntry(e); SelectInList(e); }
        Toast($"'{e.Trigger}' → {(folder.Length == 0 ? "폴더 없음" : $"'{folder}' 폴더")}");
    }

    private void DuplicateEntry()
    {
        if (_current == null || _isNew) return;
        var source = _current;
        _list.ClearSelected();
        _current = new Entry
        {
            Trigger = source.Trigger,
            Replacement = source.Replacement,
            Description = source.Description.Length > 0 ? source.Description + " (복사본)" : "",
            Folder = source.Folder,
            Enabled = source.Enabled,
        };
        BeginEdit(isNew: true);
        _trigger.Focus();
        _trigger.SelectAll();
        Toast("복사본입니다. 약어 이름을 새로 정하고 저장하세요.");
    }

    private void DeleteEntry()
    {
        if (_current == null || _isNew) return;
        if (MessageBox.Show(this, $"'{_current.Trigger}' 약어를 삭제할까요?\n(이전 파일은 backups 폴더에 남습니다)", "약어 삭제",
                            MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes) return;
        string trigger = _current.Trigger;
        _file.Entries.Remove(_current);
        Persist();
        SetDirty(false);
        string? keepTag = _folders.SelectedNode?.Tag as string;
        ShowEntry(null);
        RebuildFolders(keepTag);
        Toast($"'{trigger}' 삭제했습니다.");
    }

    private bool ConfirmLeave()
    {
        if (!_dirty) return true;
        var answer = MessageBox.Show(this, "저장하지 않은 변경이 있습니다. 저장할까요?", AppInfo.Name,
                                     MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (answer == DialogResult.Cancel) return false;
        if (answer == DialogResult.Yes) { SaveCurrent(); return !_dirty; }
        SetDirty(false);
        if (_isNew) ShowEntry(null);
        return true;
    }

    // ── 작은 도우미 ────────────────────────────────────────
    private Panel Line(DockStyle dock) => new()
    {
        Dock = dock, BackColor = Theme.Line,
        Width = dock is DockStyle.Left or DockStyle.Right ? 1 : 0,
        Height = dock is DockStyle.Top or DockStyle.Bottom ? 1 : 0,
    };

    private Label EditLabel(string text) => new()
    {
        Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.SubText, Font = Theme.Ui(10f),
    };

    private Panel FieldBox(Control inner)
    {
        var box = new RoundPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Window, Fill = Theme.Field, Border = Theme.Line, Radius = S(6),
            Padding = new Padding(S(10), S(8), S(8), S(6)),
            Margin = new Padding(0, S(4), S(10), S(4)),
        };
        box.Controls.Add(inner);
        return box;
    }

    private void Info(string message) => MessageBox.Show(this, message, AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            foreach (var f in new[] { _fTreeText, _fTreeIcon, _fSmall, _fBadge, _fItemTitle, _fItemSub }) f.Dispose();
            _toastTimer.Dispose();
            _copyTimer.Dispose();
            _listMenu?.Dispose();
            _folderMenu?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>둥근 모서리 바탕(선택 테두리 포함)을 그리는 패널.</summary>
internal sealed class RoundPanel : Panel
{
    public Color Fill { get; set; } = Theme.Field;
    public Color Border { get; set; } = Color.Transparent;
    public int Radius { get; set; } = 6;

    public RoundPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Radius);
        using (var brush = new SolidBrush(Fill)) e.Graphics.FillPath(brush, path);
        if (Border.A > 0)
        {
            using var pen = new Pen(Border, 1f);
            e.Graphics.DrawPath(pen, path);
        }
    }
}
