using System.Diagnostics;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using HangulExpander.App.Engine;
using HangulExpander.App.Onboarding;
using HangulExpander.App.Updates;
using HangulExpander.Core.Checks;
using HangulExpander.Core.Engine;
using HangulExpander.Core.Model;
using HangulExpander.Core.Settings;
using HangulExpander.Core.Storage;

namespace HangulExpander.App;

/// <summary>트레이 아이콘으로만 동작하는 앱. 창 없이 약어를 감시하고 바꾼다.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly Control _ui = new();               // 감시 스레드에서 UI 스레드로 일을 넘기기 위한 도우미
    private readonly KeyboardWatcher _watcher;
    private readonly ToolStripMenuItem _enabledItem;
    private readonly ToolStripMenuItem _statusItem;
    private readonly ToolStripMenuItem _lastItem;
    private readonly ToolStripMenuItem _applyUpdateItem;
    private readonly UpdateService _updates = new();
    private readonly Icon _iconOn = AppIcon.Create(enabled: true);
    private readonly Icon _iconOff = AppIcon.Create(enabled: false);
    private FileSystemWatcher? _fileWatcher;
    private readonly System.Windows.Forms.Timer _reloadTimer = new() { Interval = 500 };
    private readonly System.Windows.Forms.Timer _updateTimer = new() { Interval = 15_000 };
    private bool _busy;

    public TrayApp(bool openEditor = false, bool openSettings = false, bool openWelcome = false)
    {
        _ui.CreateControl();
        _settings = AppSettings.LoadOrCreate();

        _enabledItem = new ToolStripMenuItem("켜짐", null, (_, _) => SetEnabled(!_watcher!.Enabled)) { Checked = true };
        _statusItem = new ToolStripMenuItem("") { Enabled = false };
        _lastItem = new ToolStripMenuItem("최근 동작: 없음") { Enabled = false };
        var menu = new ContextMenuStrip();
        _applyUpdateItem = new ToolStripMenuItem("새 버전 적용 후 재시작", null, (_, _) => _updates.ApplyAndRestart())
        {
            Visible = false,
            Font = new Font(menu.Font, FontStyle.Bold),
        };
        menu.Items.AddRange(new ToolStripItem[]
        {
            _enabledItem,
            new ToolStripSeparator(),
            _statusItem,
            _lastItem,
            new ToolStripSeparator(),
            _applyUpdateItem,
            new ToolStripMenuItem("약어 편집…", null, (_, _) => OpenEditor()) { Font = new Font(menu.Font, FontStyle.Bold) },
            new ToolStripMenuItem("약어 파일 열기 (메모장)", null, (_, _) => OpenInNotepad(_settings.AbbreviationsPath)),
            new ToolStripMenuItem("약어 다시 읽기", null, (_, _) => Reload(showMessage: true)),
            new ToolStripMenuItem("설정…", null, (_, _) => OpenSettings()),
            new ToolStripMenuItem("업데이트 확인…", null, (_, _) => { _ = CheckForUpdatesAsync(manual: true); }),
            new ToolStripMenuItem("설정 폴더 열기", null, (_, _) => OpenFolder(AppSettings.DefaultFolder)),
            new ToolStripSeparator(),
            new ToolStripMenuItem("끝내기", null, (_, _) => ExitThread()),
        });

        _tray = new NotifyIcon { Icon = _iconOn, Text = AppInfo.Title, ContextMenuStrip = menu, Visible = true };
        _tray.DoubleClick += (_, _) => OpenEditor(); // 더블클릭: 편집 화면 (켜고 끄기는 메뉴에서)

        _watcher = new KeyboardWatcher(new TriggerMatcher(Array.Empty<Entry>()));
        _watcher.TriggerTyped += entry => _ui.BeginInvoke(new Action(() => { _ = RunAsync(entry); }));

        _reloadTimer.Tick += (_, _) => { _reloadTimer.Stop(); Reload(showMessage: true); };

        // 최초 실행(약어 파일 없음): 예시 약어 4개를 만들고 환영 화면을 띄운다.
        bool firstRun = StarterAbbreviations.EnsureExists(_settings.AbbreviationsPath);
        Reload(showMessage: !firstRun);
        WatchFile();

        // 자동 업데이트: 15초 뒤 첫 확인, 이후 6시간마다 백그라운드 확인
        _updates.UpdateReady += ver => _ui.BeginInvoke(new Action(() => OnUpdateReady(ver)));
        _updateTimer.Tick += (_, _) =>
        {
            _updateTimer.Interval = 6 * 60 * 60 * 1000;
            _ = CheckForUpdatesAsync(manual: false);
        };
        _updateTimer.Start();

        if (firstRun || openWelcome) OpenWelcome(firstRun);
        else if (openEditor) OpenEditor();
        if (openSettings) OpenSettings();
    }

    private async Task RunAsync(Entry entry)
    {
        if (_busy) return;
        _busy = true;
        _watcher.Busy = true;
        try
        {
            string result = await Expander.ExpandAsync(entry, _settings);
            _lastItem.Text = "최근 동작: " + Shorten(result, 60);
        }
        catch (Exception ex)
        {
            _lastItem.Text = "최근 동작: 오류";
            Notify($"'{entry.Trigger}'를 바꾸다가 문제가 생겼습니다: {ex.Message}", ToolTipIcon.Error);
        }
        finally
        {
            _watcher.Busy = false;
            _busy = false;
        }
    }

    /// <summary>약어 파일을 다시 읽어 감시에 반영한다.</summary>
    private void Reload(bool showMessage)
    {
        string path = _settings.AbbreviationsPath;
        if (!File.Exists(path))
        {
            _watcher.SetMatcher(new TriggerMatcher(Array.Empty<Entry>()));
            _statusItem.Text = "약어 파일 없음";
            if (showMessage) Notify($"약어 파일이 없습니다:\n{path}", ToolTipIcon.Warning);
            return;
        }

        try
        {
            var file = AbbreviationStore.Load(path);
            var matcher = new TriggerMatcher(file.Entries);
            _watcher.SetMatcher(matcher);
            var conflicts = ConflictChecker.Check(file.Entries);
            _statusItem.Text = $"약어 {matcher.Count}개" + (conflicts.PrefixConflicts.Count > 0 ? $" (앞부분 충돌 {conflicts.PrefixConflicts.Count}쌍)" : "");
            if (showMessage) Notify($"약어 {matcher.Count}개를 읽었습니다.", ToolTipIcon.Info);
        }
        catch (Exception ex) when (ex is IOException or System.Text.Json.JsonException)
        {
            // 메모장으로 고치다가 형식이 깨진 경우: 이전 약어를 그대로 쓴다
            _statusItem.Text = "약어 파일 오류 (이전 약어 사용 중)";
            Notify($"약어 파일을 읽지 못했습니다. 이전 약어를 계속 씁니다.\n{ex.Message}", ToolTipIcon.Error);
        }
    }

    /// <summary>약어 파일이 바뀌면 (메모장 저장, 다른 PC에서 동기화) 자동으로 다시 읽는다.</summary>
    private Settings.SettingsForm? _settingsForm;

    /// <summary>설정 화면. 저장하면 설정 파일에 쓰고 바로 적용한다 (약어 파일 위치가 바뀌면 다시 읽고 감시도 옮긴다).</summary>
    private void OpenSettings()
    {
        if (_settingsForm is { IsDisposed: false }) { _settingsForm.Activate(); return; }
        _settingsForm = new Settings.SettingsForm(_settings);
        _settingsForm.FormClosed += (_, _) =>
        {
            var result = _settingsForm?.Result;
            _settingsForm = null;
            if (result == null) return;

            bool pathChanged = !string.Equals(result.AbbreviationsPath, _settings.AbbreviationsPath, StringComparison.OrdinalIgnoreCase);
            if (pathChanged && _editor is { IsDisposed: false })
            {
                _editor.Close(); // 저장 안 한 변경이 있으면 편집 화면이 물어본다
                if (_editor is { IsDisposed: false })
                {
                    Notify("편집 화면을 닫지 않아 약어 파일 위치는 바꾸지 않았습니다.", ToolTipIcon.Warning);
                    result.AbbreviationsPath = _settings.AbbreviationsPath;
                    pathChanged = false;
                }
            }

            _settings = result;
            _settings.Save();
            if (pathChanged)
            {
                WatchFile();
                Reload(showMessage: true);
            }
            else Notify("설정을 저장했습니다.", ToolTipIcon.Info);
        };
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    private void WatchFile()
    {
        _fileWatcher?.Dispose();
        _fileWatcher = null;
        string? dir = Path.GetDirectoryName(_settings.AbbreviationsPath);
        if (dir == null || !Directory.Exists(dir)) return;
        _fileWatcher = new FileSystemWatcher(dir, Path.GetFileName(_settings.AbbreviationsPath))
        {
            NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size,
            EnableRaisingEvents = true,
        };
        FileSystemEventHandler changed = (_, _) => _ui.BeginInvoke(new Action(() => { _reloadTimer.Stop(); _reloadTimer.Start(); }));
        _fileWatcher.Changed += changed;
        _fileWatcher.Created += changed;
        _fileWatcher.Renamed += (_, _) => _ui.BeginInvoke(new Action(() => { _reloadTimer.Stop(); _reloadTimer.Start(); }));
    }

    private Editor.EditorForm? _editor;

    /// <summary>편집 화면은 하나만 연다. 이미 열려 있으면 앞으로 가져온다.</summary>
    private void OpenEditor()
    {
        if (_editor is { IsDisposed: false })
        {
            if (_editor.WindowState == FormWindowState.Minimized) _editor.WindowState = FormWindowState.Normal;
            _editor.Activate();
            return;
        }
        _editor = new Editor.EditorForm(_settings.AbbreviationsPath, OpenSettings);
        _editor.Show();
        _editor.Activate();
    }

    private void SetEnabled(bool on)
    {
        _watcher.Enabled = on;
        _enabledItem.Checked = on;
        _tray.Icon = on ? _iconOn : _iconOff;
        _tray.Text = on ? AppInfo.Title : AppInfo.Title + " (꺼짐)";
    }

    private void Notify(string message, ToolTipIcon icon) => _tray.ShowBalloonTip(3000, AppInfo.Name, message, icon);

    private static void OpenInNotepad(string path)
    {
        if (File.Exists(path)) Process.Start(new ProcessStartInfo("notepad.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    private static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    private static string Shorten(string s, int max) => s.Length <= max ? s : s[..max] + "…";

    private WelcomeForm? _welcomeForm;

    private void OpenWelcome(bool firstRun)
    {
        if (_welcomeForm is { IsDisposed: false }) { _welcomeForm.Activate(); return; }

        // 이미 개인 약어 파일이 있는 PC(--welcome 미리보기)에서도 예시 약어 4개가 체험 칸에서 바로 동작하도록 임시 반영
        if (!firstRun)
        {
            var existing = File.Exists(_settings.AbbreviationsPath)
                ? AbbreviationStore.Load(_settings.AbbreviationsPath).Entries
                : new List<Entry>();
            _watcher.SetMatcher(new TriggerMatcher(existing.Concat(StarterAbbreviations.Create().Entries)));
        }

        _welcomeForm = new WelcomeForm();
        _welcomeForm.FormClosed += (_, _) =>
        {
            bool openEditor = _welcomeForm?.OpenEditorAfter == true;
            _welcomeForm = null;
            if (!firstRun) Reload(showMessage: false);
            if (openEditor) OpenEditor();
            else Notify("트레이에서 실행 중입니다. 더블클릭하면 약어 편집 화면이 열립니다.", ToolTipIcon.Info);
        };
        _welcomeForm.Show();
        _welcomeForm.Activate();
    }

    private void OnUpdateReady(string version)
    {
        _applyUpdateItem.Text = $"새 버전 적용 후 재시작 (v{version})";
        _applyUpdateItem.Visible = true;
        Notify($"새 버전(v{version})을 내려받았습니다.\n트레이 메뉴에서 '새 버전 적용 후 재시작'을 누르면 바로 적용됩니다.", ToolTipIcon.Info);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        var result = await _updates.CheckAndDownloadAsync();
        if (!manual) return;

        switch (result.Status)
        {
            case UpdateCheckStatus.NotInstalled:
                Notify("설치 파일(Setup.exe)로 설치된 버전에서만 자동 업데이트가 동작합니다.", ToolTipIcon.Info);
                break;
            case UpdateCheckStatus.UpToDate:
                Notify($"현재 최신 버전(v{AppInfo.Version})을 사용 중입니다.", ToolTipIcon.Info);
                break;
            case UpdateCheckStatus.Downloaded:
                OnUpdateReady(result.Version ?? "");
                break;
            case UpdateCheckStatus.Failed:
                Notify($"업데이트를 확인하지 못했습니다.\n{result.Error}", ToolTipIcon.Warning);
                break;
        }
    }

    protected override void ExitThreadCore()
    {
        _updateTimer.Stop();
        _updateTimer.Dispose();
        _watcher.Dispose();
        _fileWatcher?.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        base.ExitThreadCore();
    }
}

