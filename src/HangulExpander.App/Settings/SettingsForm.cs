using System.Diagnostics;
using System.Runtime.InteropServices;
using HangulExpander.App.Editor;
using HangulExpander.Core.Settings;

namespace HangulExpander.App.Settings;

/// <summary>
/// 설정 화면: 약어 파일 위치(클라우드 폴더로 옮기기), Windows 시작 시 자동 실행·시작 메뉴 바로가기, 느린 길을 쓸 앱, 키 대기 시간.
/// 저장을 누르면 <see cref="Result"/>에 새 설정이 담긴다 (파일 저장과 적용은 트레이 앱이 한다).
/// </summary>
internal sealed class SettingsForm : Form
{
    private readonly AppSettings _original;
    private string _path;
    private readonly Label _pathLabel = new() { AutoSize = false, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
    private readonly CheckBox _autoStart = new() { Text = "Windows를 켜면 자동으로 실행", AutoSize = true };
    private readonly Label _autoStartNote = new() { AutoSize = true };
    private readonly CheckBox _startMenu = new() { Text = $"Windows 시작 메뉴에 '{AppInfo.Name}' 바로가기 만들기", AutoSize = true };
    private readonly Label _startMenuNote = new() { AutoSize = true };
    private readonly TextBox _slowApps = new() { Multiline = true, BorderStyle = BorderStyle.None, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
    private readonly NumericUpDown _keyDelay = new() { Minimum = 0, Maximum = 500, Width = 80, BorderStyle = BorderStyle.None };

    public AppSettings? Result { get; private set; }

    public SettingsForm(AppSettings settings)
    {
        _original = settings;
        _path = settings.AbbreviationsPath;
        Text = $"설정 — {AppInfo.Title}";
        Font = Theme.Ui(10f);
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Icon = AppIcon.Create(enabled: true, size: 48); // 작업 표시줄용으로 크게 그림
        ClientSize = new Size(S(680), S(690));
        KeyPreview = true;
        KeyDown += (_, k) => { if (k.KeyCode == Keys.Escape) Close(); };
        HandleCreated += (_, _) => Theme.DarkTitleBar(this);

        Build();
        _pathLabel.Text = _path;
        _autoStart.Checked = AutoStart.IsEnabled();
        _startMenu.Checked = StartMenuShortcut.IsEnabled();
        _slowApps.Text = string.Join(Environment.NewLine, settings.SlowPathApps);
        _keyDelay.Value = Math.Clamp(settings.KeyDelayMs, 0, 500);
        UpdateAutoStartNote();
        UpdateStartMenuNote();
        _autoStart.CheckedChanged += (_, _) => UpdateAutoStartNote();
        _startMenu.CheckedChanged += (_, _) => UpdateStartMenuNote();
    }

    private int S(int v) => LogicalToDeviceUnits(v);

    private void Build()
    {
        var root = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true,
            Padding = new Padding(S(28), S(20), S(28), S(10)),
        };
        int w = S(620);

        // 약어 파일
        root.Controls.Add(Section("약어 파일", w));
        root.Controls.Add(Note("두 PC가 같은 약어를 쓰려면 Google Drive 같은 클라우드 폴더에 두세요.\n" +
                               "다른 PC에서는 설정에서 같은 파일을 고르면 됩니다.", w));
        root.Controls.Add(Warning("⚠  약어 파일과 자동 백업은 암호화되지 않은 평문으로 저장됩니다. 클라우드 폴더에 두면 그 서비스에도 그대로 올라갑니다.\n" +
                                  "    비밀번호·카드번호·주민등록번호·계좌번호 같은 민감한 정보는 약어로 만들지 말고 비밀번호 관리자에 두세요.", w));
        _pathLabel.Font = Theme.Mono(9.5f);
        _pathLabel.ForeColor = Theme.Text;
        var pathBox = new RoundPanel { Fill = Theme.Field, BackColor = Theme.Window, Radius = S(6), Size = new Size(w, S(38)), Padding = new Padding(S(10), 0, S(10), 0) };
        pathBox.Controls.Add(_pathLabel);
        root.Controls.Add(pathBox);

        var pathButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, S(8), 0, S(4)) };
        pathButtons.Controls.Add(Button(Theme.IconFolder, "다른 위치로 옮기기 / 고르기…", MoveOrPick));
        foreach (var (name, dir) in CloudFolders())
            pathButtons.Controls.Add(Button(Theme.IconFolder, name, () => MoveOrPick(dir)));
        pathButtons.Controls.Add(Button(Theme.IconNotepad, "폴더 열기", () =>
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{_path}\"") { UseShellExecute = true })));
        root.Controls.Add(pathButtons);

        // 시작
        root.Controls.Add(Section("시작", w));
        _autoStart.ForeColor = Theme.Text;
        _autoStart.Margin = new Padding(0, S(4), 0, 0);
        root.Controls.Add(_autoStart);
        _autoStartNote.ForeColor = Theme.SubText;
        _autoStartNote.Font = Theme.Ui(9f);
        _autoStartNote.MaximumSize = new Size(w, 0);
        _autoStartNote.Margin = new Padding(S(20), S(4), 0, S(6));
        root.Controls.Add(_autoStartNote);

        _startMenu.ForeColor = Theme.Text;
        _startMenu.Margin = new Padding(0, S(4), 0, 0);
        root.Controls.Add(_startMenu);
        _startMenuNote.ForeColor = Theme.SubText;
        _startMenuNote.Font = Theme.Ui(9f);
        _startMenuNote.MaximumSize = new Size(w, 0);
        _startMenuNote.Margin = new Padding(S(20), S(4), 0, S(4));
        root.Controls.Add(_startMenuNote);

        // 느린 길
        root.Controls.Add(Section("느린 길을 쓸 앱", w));
        root.Controls.Add(Note("한/영 상태를 알 수 없어 약어가 잘못 바뀌는 앱의 실행 파일 이름을 한 줄에 하나씩 적습니다 (예: Hwp.exe).\n" +
                               "이 앱들에서는 화면을 확인한 뒤 붙여넣기로 바꿉니다 (조금 느림).", w));
        _slowApps.BackColor = Theme.Field;
        _slowApps.ForeColor = Theme.Text;
        _slowApps.Font = Theme.Mono(10f);
        var appsBox = new RoundPanel { Fill = Theme.Field, BackColor = Theme.Window, Radius = S(6), Size = new Size(w, S(90)), Padding = new Padding(S(10), S(8), S(6), S(6)) };
        appsBox.Controls.Add(_slowApps);
        root.Controls.Add(appsBox);

        // 고급
        root.Controls.Add(Section("고급", w));
        var delayRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
        _keyDelay.BackColor = Theme.Field;
        _keyDelay.ForeColor = Theme.Text;
        delayRow.Controls.Add(new Label { Text = "약어를 다 친 뒤 바꾸기 전 대기", AutoSize = true, ForeColor = Theme.Text, Margin = new Padding(0, S(4), S(10), 0) });
        delayRow.Controls.Add(_keyDelay);
        delayRow.Controls.Add(new Label { Text = "밀리초 (기본 40)", AutoSize = true, ForeColor = Theme.SubText, Margin = new Padding(S(6), S(4), 0, 0) });
        root.Controls.Add(delayRow);

        // 아래 버튼
        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom, FlowDirection = FlowDirection.RightToLeft, Height = S(60), Padding = new Padding(S(20), S(12), S(20), 0),
            BackColor = Theme.SectionBar,
        };
        var save = new IconButton(Theme.IconSave, "저장") { Primary = true };
        save.Size = save.GetPreferredSize(Size.Empty);
        save.Click += (_, _) => SaveAndClose();
        var cancel = new IconButton(Theme.IconCancel, "취소");
        cancel.Size = cancel.GetPreferredSize(Size.Empty);
        cancel.Margin = new Padding(0, 0, S(8), 0);
        cancel.Click += (_, _) => Close();
        bottom.Controls.Add(save);
        bottom.Controls.Add(cancel);
        // 왼쪽 아래: 버전과 빌드 날짜 (두 PC가 같은 버전인지 확인용)
        var version = new Label
        {
            Text = $"{AppInfo.Name}  버전 {AppInfo.Version}" + (AppInfo.BuildDate.Length > 0 ? $"  ·  {AppInfo.BuildDate} 빌드" : ""),
            AutoSize = true, ForeColor = Theme.SubText, Font = Theme.Ui(9f), Margin = new Padding(0, S(10), S(40), 0),
        };
        bottom.Controls.Add(version);

        Controls.Add(root);
        Controls.Add(bottom);
    }

    /// <summary>Google Drive 폴더가 있으면 바로가기 버튼으로. (OneDrive는 사용자 결정으로 제외, 2026-11-14)</summary>
    private static IEnumerable<(string Name, string Dir)> CloudFolders()
    {
        foreach (var d in DriveInfo.GetDrives())
        {
            string label = "";
            try { if (d.IsReady) label = d.VolumeLabel; } catch (IOException) { }
            if (label.Contains("Google Drive", StringComparison.OrdinalIgnoreCase))
            {
                string my = Path.Combine(d.RootDirectory.FullName, "내 드라이브");
                string myEn = Path.Combine(d.RootDirectory.FullName, "My Drive");
                yield return ("Google Drive", Directory.Exists(my) ? my : Directory.Exists(myEn) ? myEn : d.RootDirectory.FullName);
            }
        }
    }

    private void MoveOrPick() => MoveOrPick(null);

    /// <summary>
    /// 약어 파일을 둘 폴더를 고른다. 그 폴더에 이미 약어 파일이 있으면 (다른 PC에서 만든 것) 그것을 쓸지,
    /// 지금 약어로 덮어쓸지 묻는다. 없으면 지금 약어 파일을 복사한다. 원래 파일은 지우지 않는다.
    /// </summary>
    private void MoveOrPick(string? startDir)
    {
        string? folder;
        using (var dlg = new FolderBrowserDialog
               {
                   Description = "약어 파일을 둘 폴더를 고르세요. (그 안에 hangul-expander 폴더를 만들어 둡니다)",
                   UseDescriptionForTitle = true,
                   InitialDirectory = startDir ?? Path.GetDirectoryName(_path) ?? "",
                   ShowNewFolderButton = true,
               })
        {
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            folder = dlg.SelectedPath;
        }

        // 고른 폴더가 이미 hangul-expander 폴더가 아니면 그 안에 만든다 (클라우드 폴더를 어지럽히지 않게)
        if (!string.Equals(Path.GetFileName(folder), "hangul-expander", StringComparison.OrdinalIgnoreCase))
            folder = Path.Combine(folder, "hangul-expander");
        string target = Path.Combine(folder, "abbreviations.json");
        if (string.Equals(Path.GetFullPath(target), Path.GetFullPath(_path), StringComparison.OrdinalIgnoreCase)) return;

        try
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(target))
            {
                var answer = MessageBox.Show(this,
                    $"이 폴더에 이미 약어 파일이 있습니다 (다른 PC에서 만든 것일 수 있습니다).\n{target}\n\n" +
                    "[예] 그 파일을 그대로 쓰기\n[아니요] 지금 약어로 덮어쓰기 (그 파일은 backups에 보관)\n[취소] 그만두기",
                    "약어 파일 위치", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
                if (answer == DialogResult.Cancel) return;
                if (answer == DialogResult.No)
                {
                    string backups = Path.Combine(folder, "backups");
                    Directory.CreateDirectory(backups);
                    File.Copy(target, Path.Combine(backups, $"abbreviations-{DateTime.Now:yyyyMMdd-HHmmss}-replaced.json"), overwrite: true);
                    File.Copy(_path, target, overwrite: true);
                }
            }
            else if (File.Exists(_path))
            {
                File.Copy(_path, target);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, $"그 폴더를 쓸 수 없습니다.\n{ex.Message}", "약어 파일 위치", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _path = target;
        _pathLabel.Text = target;
    }

    private void UpdateAutoStartNote()
    {
        var notes = new List<string>();
        if (_autoStart.Checked && AutoStart.BreevyRegistered())
            notes.Add("⚠ Breevy도 자동 실행으로 등록돼 있습니다. 둘 다 켜지면 약어가 두 번 바뀌니 Breevy 쪽을 꺼 주세요.");
        if (_autoStart.Checked)
            notes.Add($"실행 파일: {Environment.ProcessPath ?? Application.ExecutablePath}");
        if (_autoStart.Checked && AutoStart.IsEnabled() && AutoStart.PointsElsewhere())
            notes.Add("등록된 경로가 지금 실행 파일과 달라서, 저장하면 지금 위치로 고칩니다.");
        _autoStartNote.Text = string.Join("\n", notes);
    }

    private void UpdateStartMenuNote()
    {
        var notes = new List<string>();
        if (_startMenu.Checked)
            notes.Add($"Windows 시작 메뉴 검색에서 '{AppInfo.Name}'로 바로 실행할 수 있습니다.");
        if (_startMenu.Checked && StartMenuShortcut.IsEnabled() && StartMenuShortcut.PointsElsewhere())
            notes.Add("등록된 바로가기 경로가 지금 실행 파일과 달라서, 저장하면 지금 위치로 고칩니다.");
        _startMenuNote.Text = string.Join("\n", notes);
    }

    private void SaveAndClose()
    {
        var apps = _slowApps.Text.Split(new[] { '\r', '\n', ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                                 .Distinct(StringComparer.OrdinalIgnoreCase)
                                 .ToList();
        try
        {
            if (_autoStart.Checked != AutoStart.IsEnabled() || (_autoStart.Checked && AutoStart.PointsElsewhere()))
                AutoStart.Set(_autoStart.Checked);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or System.Security.SecurityException or IOException)
        {
            MessageBox.Show(this, $"자동 실행을 바꾸지 못했습니다.\n{ex.Message}", "설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        try
        {
            if (_startMenu.Checked != StartMenuShortcut.IsEnabled() || (_startMenu.Checked && StartMenuShortcut.PointsElsewhere()))
                StartMenuShortcut.Set(_startMenu.Checked);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or COMException)
        {
            MessageBox.Show(this, $"시작 메뉴 바로가기를 바꾸지 못했습니다.\n{ex.Message}", "설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        Result = new AppSettings
        {
            AbbreviationsPath = _path,
            SlowPathApps = apps,
            KeyDelayMs = (int)_keyDelay.Value,
        };
        DialogResult = DialogResult.OK;
        Close();
    }

    // ── 도우미 ────────────────────────────────────────────
    private Label Section(string text, int width) => new()
    {
        Text = text, AutoSize = false, Size = new Size(width, S(34)), TextAlign = ContentAlignment.BottomLeft,
        ForeColor = Theme.Accent, Font = Theme.Ui(11f, FontStyle.Bold), Margin = new Padding(0, S(14), 0, S(4)),
    };

    private Label Note(string text, int width) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = Theme.SubText, Font = Theme.Ui(9.5f),
        Margin = new Padding(0, 0, 0, S(8)),
    };

    private Label Warning(string text, int width) => new()
    {
        Text = text, AutoSize = true, MaximumSize = new Size(width, 0), ForeColor = Theme.Warning, Font = Theme.Ui(9.5f, FontStyle.Bold),
        Margin = new Padding(0, 0, 0, S(10)),
    };

    private IconButton Button(string icon, string text, Action onClick)
    {
        var b = new IconButton(icon, text, 10f) { Margin = new Padding(0, 0, S(8), 0) };
        b.Size = b.GetPreferredSize(Size.Empty);
        b.Click += (_, _) => onClick();
        return b;
    }
}
