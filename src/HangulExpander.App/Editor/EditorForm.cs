using System.Diagnostics;
using System.Globalization;
using HangulExpander.Core.Checks;
using HangulExpander.Core.Macros;
using HangulExpander.Core.Model;
using HangulExpander.Core.Storage;

namespace HangulExpander.App.Editor;

/// <summary>
/// 약어 편집 화면 (어두운 3열).
/// 맨 위: 검색 / 1열: 폴더 / 2열: 약어 목록(가나다순) / 3열: 고른 약어의 정보와 칩 미리보기, ✎로 편집.
/// 저장하면 바로 약어 파일에 쓰고 (이전 파일은 backups에 보관), 트레이 앱이 자동으로 다시 읽는다.
/// </summary>
internal sealed class EditorForm : Form
{
    private const string AllNode = "\0all";
    private static readonly StringComparer KoreanOrder = StringComparer.Create(CultureInfo.GetCultureInfo("ko-KR"), ignoreCase: true);

    private readonly string _path;
    private AbbreviationFile _file = new();

    // 글꼴 (그릴 때마다 만들지 않도록)
    private readonly Font _fTreeText = Theme.Ui(10.5f);
    private readonly Font _fTreeIcon = Theme.Icons(13f);
    private readonly Font _fChevron = Theme.Icons(7.5f);
    private readonly Font _fSmall = Theme.Ui(9f);
    private readonly Font _fItemTitle = Theme.Ui(12f, FontStyle.Bold);
    private readonly Font _fItemSub = Theme.Ui(10.5f);
    private readonly Font _fItemIcon = Theme.Icons(12f);

    // 맨 위
    private readonly TextBox _search = new() { BorderStyle = BorderStyle.None, PlaceholderText = "약어 검색   (Ctrl+F)" };

    // 1열
    private readonly TreeView _folders = new()
    {
        Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, HideSelection = false, FullRowSelect = true,
        ShowLines = false, ShowPlusMinus = false, ShowRootLines = false, DrawMode = TreeViewDrawMode.OwnerDrawAll,
    };
    private readonly Dictionary<string, int> _counts = new();

    // 2열
    private readonly ListBox _list = new() { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, IntegralHeight = false };
    private readonly Label _count = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight, AutoEllipsis = true };
    private readonly Dictionary<Entry, string> _subtitles = new();

    // 3열
    private readonly Panel _detail = new() { Dock = DockStyle.Fill };
    private readonly Label _emptyState = new() { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Text = "왼쪽에서 약어를 고르거나\n'새 약어'를 눌러 만드세요." };
    private readonly Label _title = new() { Dock = DockStyle.Top, AutoEllipsis = true };
    private readonly Label _metaFolder = new() { AutoSize = true };
    private readonly Label _metaKeys = new() { AutoSize = true };
    private readonly Label _metaState = new() { AutoSize = true };
    private readonly Label _metaDesc = new() { AutoSize = true };
    private readonly ChipPreview _preview = new() { Dock = DockStyle.Top };
    private readonly Panel _previewHost = new() { Dock = DockStyle.Fill, AutoScroll = true };
    private readonly IconButton _btnEdit = new(Theme.IconEdit, "", 15f) { Subtle = true };
    private readonly IconButton _btnPower = new(Theme.IconPower, "", 15f) { Subtle = true };
    private readonly IconButton _btnDelete = new(Theme.IconDelete, "", 15f) { Subtle = true };
    private readonly Panel _headerHost = new() { Dock = DockStyle.Top };
    private readonly Panel _sectionBar = new() { Dock = DockStyle.Top };

    // 편집 칸
    private readonly Panel _editPanel = new() { Dock = DockStyle.Bottom, Visible = false };
    private readonly TextBox _trigger = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill };
    private readonly TextBox _description = new() { BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, PlaceholderText = "무엇인지 짧게 (선택)" };
    // 폴더: 있는 폴더 중에서 고르는 드롭다운 (어두운 색으로 직접 그림). 새 폴더는 왼쪽 트리에서 만든다.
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
    // 새 약어를 만들 때 보이는 민감 정보 경고 (사용자 결정, 2026-11-23: 보안 약어 대신 경고)
    private readonly Label _secretNotice = new()
    {
        Dock = DockStyle.Top, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true, Visible = false,
        Text = "⚠  비밀번호·카드번호·주민등록번호 같은 민감한 정보는 넣지 마세요. 약어 파일은 암호화되지 않은 채 클라우드에 저장됩니다.",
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
    private readonly System.Windows.Forms.Timer _toastTimer = new() { Interval = 2500 };

    public EditorForm(string path)
    {
        _path = path;
        Text = AppInfo.Title;
        Font = Theme.Ui(10f);
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        KeyPreview = true;
        StartPosition = FormStartPosition.CenterScreen;
        Icon = AppIcon.Create(enabled: true, size: 48); // 작업 표시줄용으로 크게 그림
        Size = new Size(LogicalToDeviceUnits(1240), LogicalToDeviceUnits(820));
        MinimumSize = new Size(LogicalToDeviceUnits(960), LogicalToDeviceUnits(620));

        BuildLayout();
        WireEvents();
        BuildListMenu();
        LoadFile(keepSelection: false);
        WatchFile();
        ShowEntry(null);
        HandleCreated += (_, _) => Theme.DarkTitleBar(this);
    }

    private int S(int logical) => LogicalToDeviceUnits(logical);

    // ── 화면 구성 ──────────────────────────────────────────
    private void BuildLayout()
    {
        // 맨 위 검색 줄
        var top = new Panel { Dock = DockStyle.Top, Height = S(60), BackColor = Theme.TopBar };
        var searchIcon = new Label { Text = Theme.IconSearch, Font = Theme.Icons(15f), ForeColor = Theme.SubText, Dock = DockStyle.Left, Width = S(36), TextAlign = ContentAlignment.TopLeft };
        _search.BackColor = Theme.TopBar;
        _search.ForeColor = Theme.Text;
        _search.Font = Theme.Ui(14f);
        _search.Dock = DockStyle.Fill;
        // 새 약어: 검색창 오른쪽 끝 (목록을 내려도 늘 보이고, "찾아보고 없으면 만든다" 흐름)
        var btnNew = new IconButton(Theme.IconAdd, "새 약어  Ctrl+N") { Primary = true, Dock = DockStyle.Right };
        btnNew.Width = btnNew.GetPreferredSize(Size.Empty).Width;
        btnNew.Click += (_, _) => NewEntry();
        top.Padding = new Padding(S(20), S(12), S(16), S(12));
        var searchHolder = new Panel { Dock = DockStyle.Fill, Padding = new Padding(0, S(4), S(16), 0) };
        searchHolder.Controls.Add(_search);
        top.Controls.Add(searchHolder);
        top.Controls.Add(searchIcon);
        top.Controls.Add(btnNew);
        searchIcon.Padding = new Padding(0, S(4), 0, 0);

        // 1열: 폴더
        var side = new Panel { Dock = DockStyle.Left, Width = S(210), BackColor = Theme.Sidebar, Padding = new Padding(0, S(8), 0, 0) };
        _folders.BackColor = Theme.Sidebar;
        _folders.ForeColor = Theme.Text;
        _folders.ItemHeight = S(38);
        _folders.Indent = S(16);
        Theme.DarkScrollbars(_folders);
        var sideBar = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = S(48), Padding = new Padding(S(8), S(6), 0, 0), BackColor = Theme.Sidebar };
        var tips = new ToolTip();
        foreach (var (icon, tip, action) in new (string, string, Action)[]
        {
            (Theme.IconNewFolder, "새 폴더", NewFolder),
            (Theme.IconDelete, "폴더 삭제 (Delete)", DeleteFolder),
            (Theme.IconNotepad, "메모장으로 열기", OpenInNotepad),
        })
        {
            var b = new IconButton(icon, "", 13f) { Subtle = true, ForeColor = Theme.SubText, Size = new Size(S(36), S(34)) };
            b.Click += (_, _) => action();
            tips.SetToolTip(b, tip);
            sideBar.Controls.Add(b);
        }
        side.Controls.Add(_folders);
        side.Controls.Add(sideBar);

        // 2열: 약어 목록
        var listPanel = new Panel { Dock = DockStyle.Left, Width = S(360), BackColor = Theme.ListBack };
        _list.BackColor = Theme.ListBack;
        _list.ForeColor = Theme.Text;
        _list.ItemHeight = S(70);
        Theme.DarkScrollbars(_list);
        var listBar = new Panel { Dock = DockStyle.Bottom, Height = S(44), Padding = new Padding(S(16), S(6), S(14), S(6)), BackColor = Theme.ListBack };
        _count.ForeColor = Theme.SubText;
        _count.Font = _fSmall;
        _count.TextAlign = ContentAlignment.MiddleLeft;
        listBar.Controls.Add(_count);
        listPanel.Controls.Add(_list);
        listPanel.Controls.Add(Line(DockStyle.Bottom));
        listPanel.Controls.Add(listBar);

        // 3열: 정보·미리보기·편집
        BuildDetail();

        var body = new Panel { Dock = DockStyle.Fill };
        body.Controls.Add(_detail);
        body.Controls.Add(Line(DockStyle.Left));
        body.Controls.Add(listPanel);
        body.Controls.Add(Line(DockStyle.Left));
        body.Controls.Add(side);

        Controls.Add(body);
        Controls.Add(Line(DockStyle.Top));
        Controls.Add(top);
    }

    private void BuildDetail()
    {
        _detail.BackColor = Theme.Window;

        // 머리: 제목, 정보, 오른쪽 아이콘
        _headerHost.Height = S(124);
        _headerHost.Padding = new Padding(S(28), S(20), S(18), S(6));
        var actions = new FlowLayoutPanel { Dock = DockStyle.Right, Width = S(132), FlowDirection = FlowDirection.LeftToRight, WrapContents = false };
        var tips = new ToolTip();
        foreach (var (b, tip) in new[] { (_btnEdit, "편집 (F2)"), (_btnPower, "켜기/끄기"), (_btnDelete, "삭제 (Delete)") })
        {
            b.ForeColor = Theme.SubText;
            b.Size = new Size(S(40), S(38));
            tips.SetToolTip(b, tip);
            actions.Controls.Add(b);
        }
        _title.Font = Theme.Ui(21f);
        _title.ForeColor = Theme.Text;
        _title.Height = S(46);

        var meta1 = MetaRow(Theme.IconFolder, _metaFolder, Theme.IconKeyboard, _metaKeys);
        _metaState.ForeColor = Theme.Warning;
        _metaState.Font = Theme.Ui(9.5f, FontStyle.Bold);
        _metaState.Padding = new Padding(S(10), S(2), 0, 0);
        meta1.Controls.Add(_metaState);
        var meta2 = MetaRow(Theme.IconComment, _metaDesc);

        var headText = new Panel { Dock = DockStyle.Fill };
        headText.Controls.Add(meta2);
        headText.Controls.Add(meta1);
        headText.Controls.Add(_title);
        _headerHost.Controls.Add(headText);
        _headerHost.Controls.Add(actions);

        // "미리보기" 띠
        _sectionBar.Height = S(36);
        _sectionBar.BackColor = Theme.SectionBar;
        _sectionBar.Padding = new Padding(S(28), 0, S(20), 0);
        var sectionTitle = new Label { Text = "미리보기", Dock = DockStyle.Left, AutoSize = false, Width = S(120), TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.Accent, Font = Theme.Ui(10f, FontStyle.Bold) };
        var legend = new Label
        {
            Text = "보라 날짜·시간   초록 단축키·커서   파랑 날짜 계산", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleRight,
            ForeColor = Theme.Faint, Font = _fSmall,
        };
        _sectionBar.Controls.Add(legend);
        _sectionBar.Controls.Add(sectionTitle);

        // 미리보기
        _previewHost.BackColor = Theme.Window;
        _previewHost.Padding = new Padding(S(22), S(14), S(22), S(14));
        _preview.Padding = new Padding(S(6), S(4), S(6), S(4));
        _previewHost.Controls.Add(_preview);
        Theme.DarkScrollbars(_previewHost);

        BuildEditPanel();

        _emptyState.ForeColor = Theme.Faint;
        _emptyState.Font = Theme.Ui(12f);

        _detail.Controls.Add(_previewHost);  // Fill (가장 먼저 추가해야 나머지를 피해 채운다)
        _detail.Controls.Add(_editPanel);    // Bottom
        _detail.Controls.Add(_sectionBar);   // Top (아래쪽)
        _detail.Controls.Add(_headerHost);   // Top (맨 위)
        _detail.Controls.Add(_emptyState);
    }

    private void BuildEditPanel()
    {
        _editPanel.Height = S(340);
        _editPanel.BackColor = Theme.Window;
        _editPanel.Padding = new Padding(S(28), S(10), S(22), S(14));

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
        _trigger.Font = Theme.Mono(12f);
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
        var macroMenu = new ContextMenuStrip { BackColor = Theme.Field, ForeColor = Theme.Text, ShowImageMargin = false, Font = Theme.Ui(10f) };
        foreach (var (label, code) in MacroChoices)
            macroMenu.Items.Add(label, null, (_, _) => InsertMacro(code));
        macroButton.Click += (_, _) => macroMenu.Show(macroButton, new Point(0, macroButton.Height));

        var grid = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 5, BackColor = Theme.Window };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(56)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, S(56)));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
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
        _enabled.Margin = new Padding(0, S(8), S(18), 0);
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
        _secretNotice.Font = Theme.Ui(9.5f, FontStyle.Bold);
        _secretNotice.Height = S(30);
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
        _folders.DrawNode += DrawFolderNode;
        _folders.NodeMouseClick += (_, e) =>
        {
            if (e.Node is { } n && n.Nodes.Count > 0 && e.X < S(12) + n.Level * _folders.Indent + S(18)) n.Toggle();
        };
        _folders.LabelEdit = true;
        _folders.BeforeLabelEdit += (_, e) => { if (e.Node?.Tag as string == AllNode) e.CancelEdit = true; };
        _folders.AfterLabelEdit += OnFolderRenamed;
        _folders.NodeMouseDoubleClick += (_, e) => { if (e.Node?.Tag as string != AllNode) e.Node?.BeginEdit(); };
        _folders.NodeMouseClick += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.Node == null || e.Node.Tag as string == AllNode) return;
            _folders.SelectedNode = e.Node;
            if (_folders.SelectedNode == e.Node) e.Node.BeginEdit();
        };
        _folders.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.F2) { RenameFolder(); k.Handled = k.SuppressKeyPress = true; }
            else if (k.KeyCode == Keys.Delete) { DeleteFolder(); k.Handled = k.SuppressKeyPress = true; }
        };
        _folders.BeforeSelect += (_, e) => { if (!ConfirmLeave()) e.Cancel = true; };
        _folders.AfterSelect += (_, _) => RebuildList();

        _search.TextChanged += (_, _) => RebuildList();

        _list.DrawItem += DrawListItem;
        _list.SelectedIndexChanged += (_, _) =>
        {
            if (_list.SelectedItem is Entry e && e != _current)
            {
                if (!ConfirmLeave()) { SelectInList(_current); return; }
                ShowEntry(e);
            }
        };
        _list.DoubleClick += (_, _) => { if (_current != null) BeginEdit(isNew: false); };
        _list.Resize += (_, _) => _list.Invalidate();

        _btnEdit.Click += (_, _) => { if (_current != null) BeginEdit(isNew: false); };
        _btnPower.Click += (_, _) => ToggleEnabled();
        _btnDelete.Click += (_, _) => DeleteEntry();
        _btnSave.Click += (_, _) => SaveCurrent();
        _btnCancel.Click += (_, _) => CancelEdit();

        foreach (Control c in new Control[] { _trigger, _description, _replacement })
            c.TextChanged += (_, _) => OnFieldChanged();
        _folder.SelectedIndexChanged += (_, _) => OnFieldChanged();
        _enabled.CheckedChanged += (_, _) => OnFieldChanged();

        _toastTimer.Tick += (_, _) => { _toastTimer.Stop(); UpdateCount(); };
        _count.Click += (_, _) => ToggleConflictsOnly();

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
        string? selectedFolder = SelectedFolder();
        string? selectedId = _current?.Id;
        try
        {
            _file = AbbreviationStore.Load(_path);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            MessageBox.Show(this, $"약어 파일을 읽지 못했습니다.\n{ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        RebuildFolders(keepSelection ? selectedFolder : null);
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
            var t = new System.Windows.Forms.Timer { Interval = 800 }; // 파일 감시 알림이 늦게 와도 무시하도록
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

    private void OpenInNotepad()
    {
        if (!ConfirmLeave()) return;
        Process.Start(new ProcessStartInfo("notepad.exe", $"\"{_path}\"") { UseShellExecute = true });
    }

    // ── 1열: 폴더 ──────────────────────────────────────────
    private string? SelectedFolder() => _folders.SelectedNode?.Tag as string is { } tag && tag != AllNode ? tag : null;

    private void RebuildFolders(string? select)
    {
        _counts.Clear();
        foreach (var g in _file.Entries.GroupBy(e => e.Folder)) _counts[g.Key] = g.Count();

        _folders.BeginUpdate();
        _folders.Nodes.Clear();
        var all = new TreeNode("모든 약어") { Tag = AllNode };
        _folders.Nodes.Add(all);
        TreeNode? toSelect = all;
        foreach (var f in _file.AllFolders())
        {
            var node = new TreeNode(f) { Tag = f };
            all.Nodes.Add(node);
            if (f == select) toSelect = node;
        }
        all.Expand();
        _folders.EndUpdate();
        _folders.SelectedNode = toSelect;
    }

    private void DrawFolderNode(object? sender, DrawTreeNodeEventArgs e)
    {
        if (e.Node == null) return;
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var row = new Rectangle(0, e.Bounds.Top, _folders.ClientSize.Width, e.Bounds.Height);
        using (var bg = new SolidBrush(Theme.Sidebar)) g.FillRectangle(bg, row);

        bool selected = (e.State & TreeNodeStates.Selected) != 0;
        if (selected)
        {
            var r = new RectangleF(S(6), row.Top + S(2), row.Width - S(12), row.Height - S(4));
            using var path = Theme.RoundRect(r, S(6));
            using var brush = new SolidBrush(Color.FromArgb(70, Theme.Selected));
            g.FillPath(brush, path);
        }

        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.VerticalCenter;
        int x = S(12) + e.Node.Level * _folders.Indent;
        if (e.Node.Nodes.Count > 0)
            TextRenderer.DrawText(g, e.Node.IsExpanded ? Theme.IconChevronDown : Theme.IconChevronRight, _fChevron,
                new Rectangle(x, row.Top, S(16), row.Height), Theme.SubText, f);
        x += S(18);

        bool isAll = e.Node.Tag as string == AllNode;
        string folder = isAll ? "" : (string)e.Node.Tag!;
        TextRenderer.DrawText(g, isAll ? Theme.IconAll : Theme.IconFolder, _fTreeIcon,
            new Rectangle(x, row.Top, S(24), row.Height), Theme.FolderColor(folder), f);
        x += S(28);

        int count = isAll ? _file.Entries.Count : _counts.GetValueOrDefault(folder);
        string countText = count.ToString(CultureInfo.InvariantCulture);
        int countW = TextRenderer.MeasureText(g, countText, _fSmall, Size.Empty, f).Width;
        TextRenderer.DrawText(g, countText, _fSmall, new Rectangle(row.Right - countW - S(16), row.Top, countW + S(4), row.Height), Theme.Faint, f);

        TextRenderer.DrawText(g, e.Node.Text, _fTreeText, new Rectangle(x, row.Top, row.Right - x - countW - S(24), row.Height),
            selected ? Color.White : Theme.Text, f | TextFormatFlags.EndEllipsis);
    }

    /// <summary>새 폴더: 팝업 없이 트리에 "새 폴더"를 바로 만들고 이름을 고칠 수 있게 연다.</summary>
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

    /// <summary>고른 폴더의 이름을 트리 안에서 바로 고칠 수 있게 연다 (F2·더블클릭·오른쪽 클릭과 같음).</summary>
    private void RenameFolder()
    {
        var node = _folders.SelectedNode;
        if (node == null || node.Tag as string == AllNode) return;
        _folders.Focus();
        node.BeginEdit();
    }

    private void OnFolderRenamed(object? sender, NodeLabelEditEventArgs e)
    {
        if (e.Node?.Tag is not string old || old == AllNode) { e.CancelEdit = true; return; }
        string? name = e.Label?.Trim();
        if (string.IsNullOrEmpty(name) || name == old) { e.CancelEdit = true; return; }  // 비우거나 그대로면 원래 이름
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
        // 편집이 끝난 뒤에 트리·목록을 다시 그린다 (편집 중에 노드를 바꾸면 안 됨)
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
        if (folder == null) { Info("삭제할 폴더를 왼쪽에서 고르세요."); return; }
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
        RebuildFolders(null);
        ShowEntry(null);
    }

    // ── 2열: 목록 ──────────────────────────────────────────
    private void RebuildList()
    {
        string? folder = SelectedFolder();
        string q = _search.Text.Trim();
        IEnumerable<Entry> items = _file.Entries;
        if (_conflictsOnly)
        {
            var c = ConflictChecker.Check(_file.Entries);
            var involved = c.PrefixConflicts.SelectMany(p => new[] { p.Shorter.Keys, p.Longer.Keys })
                            .Concat(c.Duplicates.Where(d => !d.SameReplacement).Select(d => d.Keys))
                            .ToHashSet(StringComparer.Ordinal);
            if (involved.Count == 0) _conflictsOnly = false;
            else items = items.Where(e => e.Enabled && involved.Contains(e.Keys));
        }
        if (folder != null) items = items.Where(e => e.Folder == folder);
        if (q.Length > 0)
            items = items.Where(e => Has(e.Trigger, q) || Has(e.Description, q) || Has(e.Replacement, q) || Has(e.Keys, q) || Has(e.Folder, q));
        var sorted = items.OrderBy(e => e.Trigger, KoreanOrder).ToList();

        var now = DateTime.Now;
        _subtitles.Clear();
        foreach (var e in sorted)
        {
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
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var entry = (Entry)_list.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        var row = e.Bounds;

        using (var bg = new SolidBrush(selected ? Theme.Selected : Theme.ListBack)) g.FillRectangle(bg, row);

        // 왼쪽 작은 아이콘 (폴더 색)
        var icon = new RectangleF(row.Left + S(16), row.Top + (row.Height - S(36)) / 2f, S(30), S(36));
        using (var path = Theme.RoundRect(icon, S(5)))
        using (var brush = new SolidBrush(entry.Enabled ? Theme.FolderColor(entry.Folder) : Theme.Faint))
            g.FillPath(brush, path);
        const TextFormatFlags center = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding;
        TextRenderer.DrawText(g, Theme.IconNotepad, _fItemIcon, Rectangle.Round(icon), Color.White, center);

        // 제목·부제
        int x = row.Left + S(60);
        int w = row.Right - x - S(12);
        const TextFormatFlags f = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
        string title = entry.Trigger + (entry.Enabled ? "" : "   (꺼짐)");
        TextRenderer.DrawText(g, title, _fItemTitle, new Rectangle(x, row.Top + S(10), w, S(26)),
            selected ? Color.White : entry.Enabled ? Theme.Text : Theme.Faint, f);
        TextRenderer.DrawText(g, _subtitles.GetValueOrDefault(entry, ""), _fItemSub, new Rectangle(x, row.Top + S(38), w, S(24)),
            selected ? Color.FromArgb(225, 240, 248) : Theme.SubText, f);
    }

    private bool _conflictsOnly;

    private void UpdateCount()
    {
        var c = ConflictChecker.Check(_file.Entries);
        int problems = c.PrefixConflicts.Count + c.Duplicates.Count(d => !d.SameReplacement);
        if (_conflictsOnly)
        {
            _count.ForeColor = Theme.Warning;
            _count.Text = $"충돌만 보는 중 ({_list.Items.Count}개)  ·  모두 보기";
        }
        else
        {
            _count.ForeColor = problems > 0 ? Theme.Warning : Theme.SubText;
            _count.Text = $"{_list.Items.Count} / {_file.Entries.Count}개" + (problems > 0 ? $"  ·  ⚠ 충돌 {problems}건 보기" : "");
        }
        _count.Cursor = problems > 0 || _conflictsOnly ? Cursors.Hand : Cursors.Default;
    }

    /// <summary>"충돌 N건 보기"를 누르면 충돌하는 약어만 목록에 보여 준다 (이름을 바꿔 정리하기 쉽게).</summary>
    private void ToggleConflictsOnly()
    {
        var c = ConflictChecker.Check(_file.Entries);
        if (!_conflictsOnly && c.PrefixConflicts.Count + c.Duplicates.Count(d => !d.SameReplacement) == 0) return;
        _conflictsOnly = !_conflictsOnly;
        RebuildList();
        if (_conflictsOnly)
            Toast("앞부분이 겹치는 약어끼리 보입니다. 짧은 쪽 이름을 바꾸면 긴 약어도 칠 수 있습니다.");
    }

    private void Toast(string message)
    {
        _count.ForeColor = Theme.Accent;
        _count.Text = message;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    // ── 3열: 보기 ──────────────────────────────────────────
    private void ShowEntry(Entry? e)
    {
        _current = e;
        _isNew = false;
        SetEditing(false);
        _emptyState.Visible = e == null;
        _headerHost.Visible = _sectionBar.Visible = _previewHost.Visible = e != null;
        if (e == null) return;
        RenderView(e.Trigger, e.Folder, e.Description, e.Enabled, e.Replacement);
    }

    private void RenderView(string trigger, string folder, string description, bool enabled, string replacement)
    {
        _title.Text = trigger.Length > 0 ? trigger : "새 약어";
        _metaFolder.Text = folder.Length > 0 ? folder : "폴더 없음";
        string keys = new Entry { Trigger = trigger }.Keys;
        _metaKeys.Text = trigger.Length == 0 ? "—" : keys == trigger ? $"{trigger}   (한/영 상관없음)" : $"누르는 키 {keys}   (한/영 상관없음)";
        _metaState.Text = enabled ? "" : "꺼짐";
        _metaDesc.Text = description.Length > 0 ? description : "설명 없음";
        _metaDesc.ForeColor = description.Length > 0 ? Theme.SubText : Theme.Faint;
        _btnPower.ForeColor = enabled ? Theme.SubText : Theme.Warning;
        _preview.SetContent(replacement);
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
        _headerHost.Visible = _sectionBar.Visible = _previewHost.Visible = true;
        _secretNotice.Visible = isNew;
        _editPanel.Height = isNew ? S(372) : S(340);
        SetEditing(true);
        SetDirty(isNew);
        RefreshFromFields();
        var focusBox = isNew ? _trigger : _replacement;
        focusBox.Focus();
        focusBox.Select(focusBox.TextLength, 0); // 전체 선택 상태로 두면 실수로 쳤을 때 내용이 다 지워진다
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

    /// <summary>편집 칸의 값으로 제목·정보·미리보기·경고를 바로 다시 그린다.</summary>
    private void RefreshFromFields()
    {
        string trigger = _trigger.Text.Trim();
        string replacement = NormalizedReplacement();
        RenderView(trigger, FolderValue(), _description.Text.Trim(), _enabled.Checked, replacement);

        var probe = new Entry { Id = _current?.Id ?? "", Trigger = trigger, Replacement = replacement, Enabled = _enabled.Checked };
        _keysHint.Text = trigger.Length == 0 ? "약어는 한글로 적어도 됩니다 (예: ;원패)" : $"누르는 키: {probe.Keys}";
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

        // 비밀번호처럼 보이면 저장 전에 한 번 더 확인 (기본 선택은 "아니요")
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
        string? keepFolder = SelectedFolder();
        RebuildFolders(keepFolder != null && keepFolder != e.Folder ? e.Folder : keepFolder);
        ShowEntry(e);
        SelectInList(e);
        Toast($"'{e.Trigger}' 저장했습니다.");
    }

    private void ToggleEnabled()
    {
        if (_current == null || _isNew) return;
        if (_editing) { _enabled.Checked = !_enabled.Checked; return; }
        _current.Enabled = !_current.Enabled;
        _current.Modified = DateTime.Now;
        Persist();
        _list.Invalidate();
        RenderView(_current.Trigger, _current.Folder, _current.Description, _current.Enabled, _current.Replacement);
        Toast(_current.Enabled ? $"'{_current.Trigger}' 켰습니다." : $"'{_current.Trigger}' 껐습니다.");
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
            // 폴더 목록은 열 때마다 새로 (지금 폴더는 체크 표시하고 고를 수 없게)
            _menuMove!.DropDownItems.Clear();
            foreach (var folder in new[] { "" }.Concat(_file.AllFolders()))
            {
                string target = folder;
                var item = DarkMenu.Item(folder.Length == 0 ? NoFolder : folder, "", (_, _) => RunFromMenu(() => MoveToFolder(target)));
                if (folder == _current.Folder) { item.Checked = true; item.Enabled = false; }
                _menuMove.DropDownItems.Add(item);
            }
        };

        // 오른쪽 클릭: 그 약어를 먼저 고른 뒤 메뉴 (탐색기와 같은 방식)
        _list.MouseUp += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            int index = _list.IndexFromPoint(e.Location);
            if (index < 0) return;
            if (_list.SelectedIndex != index) _list.SelectedIndex = index; // 편집 중이면 여기서 "저장할까요?"를 묻는다
            if (_list.SelectedIndex == index && _current == _list.Items[index]) _listMenu.Show(_list, e.Location);
        };
        // 키보드: 메뉴 키 또는 Shift+F10
        _list.KeyDown += (_, k) =>
        {
            if (k.KeyCode == Keys.Apps || (k.Shift && k.KeyCode == Keys.F10))
            {
                if (_list.SelectedIndex < 0) return;
                var r = _list.GetItemRectangle(_list.SelectedIndex);
                _listMenu.Show(_list, new Point(r.Left + S(60), r.Top + r.Height / 2));
                k.Handled = k.SuppressKeyPress = true;
            }
        };
    }

    /// <summary>메뉴에서 고른 동작: 편집 중이면 먼저 정리(저장 여부 확인)하고 보기 상태에서 실행.</summary>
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
        if (_current == null || _isNew || _current.Folder == folder) return;
        var e = _current;
        e.Folder = folder;
        e.Modified = DateTime.Now;
        if (folder.Length > 0 && !_file.Folders.Contains(folder)) _file.Folders.Add(folder);
        Persist();
        RebuildFolders(SelectedFolder());
        ShowEntry(e);
        SelectInList(e);
        Toast($"'{e.Trigger}'을(를) {(folder.Length == 0 ? "폴더 없음" : $"'{folder}' 폴더")}으로 옮겼습니다.");
    }

    /// <summary>복제: 같은 내용으로 새 약어 편집을 연다. 약어 이름은 골라져 있어 바로 새 이름을 치면 된다.</summary>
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
        ShowEntry(null);
        RebuildFolders(SelectedFolder());
        Toast($"'{trigger}' 삭제했습니다.");
    }

    /// <summary>저장하지 않은 변경이 있으면 물어본다. 계속해도 되면 true.</summary>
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

    private FlowLayoutPanel MetaRow(params object[] parts)
    {
        var row = new FlowLayoutPanel { Dock = DockStyle.Top, Height = S(28), WrapContents = false, Padding = new Padding(0, S(2), 0, 0) };
        for (int i = 0; i < parts.Length; i += 2)
        {
            var icon = new Label { Text = (string)parts[i], Font = Theme.Icons(11f), ForeColor = Theme.Faint, AutoSize = true, Margin = new Padding(i == 0 ? 0 : S(18), S(4), S(4), 0) };
            var label = (Label)parts[i + 1];
            label.ForeColor = Theme.SubText;
            label.Font = Theme.Ui(10.5f);
            label.Margin = new Padding(0, S(1), 0, 0);
            row.Controls.Add(icon);
            row.Controls.Add(label);
        }
        return row;
    }

    private Label EditLabel(string text) => new()
    {
        Text = text, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = Theme.SubText, Font = Theme.Ui(10f),
    };

    /// <summary>입력 칸을 둥근 어두운 상자에 넣는다.</summary>
    private Panel FieldBox(Control inner)
    {
        var box = new RoundPanel
        {
            Dock = DockStyle.Fill, BackColor = Theme.Window, Fill = Theme.Field, Radius = S(6),
            Padding = new Padding(S(10), S(9), S(8), S(6)),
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
            foreach (var f in new[] { _fTreeText, _fTreeIcon, _fChevron, _fSmall, _fItemTitle, _fItemSub, _fItemIcon }) f.Dispose();
            _toastTimer.Dispose();
            _listMenu?.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>둥근 모서리 바탕을 그리는 패널.</summary>
internal sealed class RoundPanel : Panel
{
    public Color Fill { get; set; } = Theme.Field;
    public int Radius { get; set; } = 6;

    public RoundPanel()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(BackColor);
        e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        using var path = Theme.RoundRect(new RectangleF(0, 0, Width - 1, Height - 1), Radius);
        using var brush = new SolidBrush(Fill);
        e.Graphics.FillPath(brush, path);
    }
}

/// <summary>한 줄 입력 창.</summary>
internal static class Prompt
{
    public static string? Ask(IWin32Window owner, string title, string label, string initial)
    {
        using var form = new Form
        {
            Text = title, Width = 400, Height = 170, FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
            Font = Theme.Ui(10f), BackColor = Theme.Window, ForeColor = Theme.Text,
        };
        form.HandleCreated += (_, _) => Theme.DarkTitleBar(form);
        var text = new TextBox { Left = 14, Top = 40, Width = 356, Text = initial, BackColor = Theme.Field, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle };
        var ok = new Button { Text = "확인", Left = 214, Top = 80, Width = 75, DialogResult = DialogResult.OK, FlatStyle = FlatStyle.Flat, BackColor = Theme.Selected, ForeColor = Color.White };
        var cancel = new Button { Text = "취소", Left = 295, Top = 80, Width = 75, DialogResult = DialogResult.Cancel, FlatStyle = FlatStyle.Flat, BackColor = Theme.Field, ForeColor = Theme.Text };
        ok.FlatAppearance.BorderSize = 0;
        cancel.FlatAppearance.BorderSize = 0;
        form.Controls.AddRange(new Control[] { new Label { Text = label, Left = 14, Top = 14, AutoSize = true }, text, ok, cancel });
        form.AcceptButton = ok;
        form.CancelButton = cancel;
        return form.ShowDialog(owner) == DialogResult.OK ? text.Text : null;
    }
}
