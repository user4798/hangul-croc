using System.Globalization;

namespace HangulSpike;

/// <summary>시험판 창: 방법을 고르고, 약어가 발동할 때마다 결과를 기록한다.</summary>
internal sealed class MainForm : Form
{
    private static readonly Dictionary<string, Func<string>> Triggers = new()
    {
        [";gksrmf"] = () => "안녕하세요",
        [";dlstk"] = () => "반갑습니다",
        [";date"] = () => Date("yyyy. M. d."),           // 2026. 11. 14.
        [";ㅇㅁㅅㄷ"] = () => Date("yyyy. M. d."),
        [";ddate"] = () => Date("yyyy. M. d.(ddd)"),     // 2026. 11. 14.(토)
        [";ㅇㅇㅁㅅㄷ"] = () => Date("yyyy. M. d.(ddd)"),
        [";sdate"] = () => Date("yyMMdd"),               // 261114
        [";ㄴㅇㅁㅅㄷ"] = () => Date("yyMMdd"),
        [";sddate"] = () => Date("yyMMdd(ddd)"),         // 261114(토)
        [";ㄴㅇㅇㅁㅅㄷ"] = () => Date("yyMMdd(ddd)"),
        [";원패"] = () => "1234$$PW1",                   // 한글 약어 + 기호가 섞인 영문 출력 (시험용 가짜 값)
        [";투패"] = () => "안녕하세용~",                 // 한글 약어 → 한글 + 기호 출력
        [";;cpfl"] = () => "🍒",
        [";rpip"] = () => " ── ",
    };

    private static readonly CultureInfo Korean = CultureInfo.GetCultureInfo("ko-KR");

    /// <summary>오늘 날짜를 형식대로. 요일(ddd)은 한국어 한 글자 (토).</summary>
    public static string Date(string format) => DateTime.Now.ToString(format, Korean);

    // 약어는 누른 키 기준으로 인식한다: 한글로 적은 약어는 두벌식 키 순서로 바꿔 둔다.
    // (같은 키 순서가 되는 약어는 먼저 적은 것을 쓴다. 예: ;ㅇㅁㅅㄷ = ;date)
    private static readonly Dictionary<string, (string Written, Func<string> Make)> KeyTriggers =
        Triggers.GroupBy(t => HangulComposer.ToKeys(t.Key))
                .ToDictionary(g => g.Key, g => (string.Join(" = ", g.Select(t => t.Key)), g.First().Value));

    private readonly ExpandOptions _options = new();
    private readonly KeyboardWatcher _watcher;
    private readonly ListBox _log = new() { Dock = DockStyle.Fill, HorizontalScrollbar = true };

    public MainForm()
    {
        Text = "한글 확장 시험판";
        Width = 760;
        Height = 520;
        TopMost = true;
        Font = new Font("맑은 고딕", 9.5f);

        var enabled = new CheckBox { Text = "켜기", Checked = true, AutoSize = true };
        var delete = Combo(("키 개수 (Espanso 방식)", DeleteMethod.KeyCount),
                           ("조합 계산", DeleteMethod.ComposedCount),
                           ("조합 확정 후 지우기", DeleteMethod.CommitThenDelete),
                           ("화면 글자 수 (HWP용)", DeleteMethod.ScreenChars),
                           ("공백으로 확정 후 지우기", DeleteMethod.SpaceCommit),
                           ("선택 후 바꾸기 (Shift+←)", DeleteMethod.SelectReplace),
                           ("화면 확인 후 바꾸기", DeleteMethod.ReadBack));
        delete.SelectedIndex = 1; // 조합 계산 (Notepad++에서 검증됨)
        var insert = Combo(("유니코드 키 입력", InsertMethod.UnicodeKeys),
                           ("클립보드 붙여넣기", InsertMethod.ClipboardPaste));
        insert.SelectedIndex = 0;
        var english = new CheckBox { Text = "넣는 동안 영문 전환", AutoSize = true };
        var switchHow = Combo(("한/영 키 누르기", SwitchMethod.HangulKey),
                              ("입력기 메시지", SwitchMethod.ImeMessage));
        switchHow.Width = 130;
        switchHow.SelectedIndex = 0;
        switchHow.SelectedIndexChanged += (_, _) => _options.Switch = ((Item<SwitchMethod>)switchHow.SelectedItem!).Value;
        var delay = new NumericUpDown { Minimum = 0, Maximum = 500, Value = _options.KeyDelayMs, Width = 60 };
        var restore = new NumericUpDown { Minimum = 0, Maximum = 500, Value = _options.RestoreDelayMs, Width = 60 };
        var deleteOnly = new CheckBox { Text = "진단: 지우기만", AutoSize = true };
        var adjust = new NumericUpDown { Minimum = -3, Maximum = 3, Value = 0, Width = 45 };
        deleteOnly.CheckedChanged += (_, _) => _options.DeleteOnly = deleteOnly.Checked;
        adjust.ValueChanged += (_, _) => _options.BackspaceAdjust = (int)adjust.Value;
        var copy = new Button { Text = "로그 복사", AutoSize = true };
        var clear = new Button { Text = "로그 지우기", AutoSize = true };

        delete.SelectedIndexChanged += (_, _) => _options.Delete = ((Item<DeleteMethod>)delete.SelectedItem!).Value;
        insert.SelectedIndexChanged += (_, _) => _options.Insert = ((Item<InsertMethod>)insert.SelectedItem!).Value;
        english.CheckedChanged += (_, _) => _options.EnglishWhileInserting = english.Checked;
        delay.ValueChanged += (_, _) => _options.KeyDelayMs = (int)delay.Value;
        restore.ValueChanged += (_, _) => _options.RestoreDelayMs = (int)restore.Value;
        copy.Click += (_, _) => { if (_log.Items.Count > 0) Clipboard.SetText(string.Join(Environment.NewLine, _log.Items.Cast<string>())); };
        clear.Click += (_, _) => _log.Items.Clear();

        var row1 = Row(enabled, Label("지우기:"), delete, Label("넣기:"), insert, english);
        var row2 = Row(Label("한/영 전환:"), switchHow, Label("키 대기(ms):"), delay, Label("복원 대기(ms):"), restore);
        var row3 = Row(deleteOnly, Label("백스페이스 보정:"), adjust, copy, clear);
        var help = new Label
        {
            AutoSize = false, Dock = DockStyle.Top, Height = 44, ForeColor = Color.DimGray,
            Text = "시험 약어: " + string.Join("   ", KeyTriggers.Values.Select(v => v.Written)) +
                   "\n메모장 등에 '가나다 ' 같은 글자를 먼저 쓰고 그 뒤에 약어를 쳐서, 앞 글자가 남는지 확인하세요.",
        };

        Controls.Add(_log);
        Controls.Add(help);
        Controls.Add(row3);
        Controls.Add(row2);
        Controls.Add(row1);

        _watcher = new KeyboardWatcher(KeyTriggers.Keys);
        enabled.CheckedChanged += (_, _) => _watcher.Enabled = enabled.Checked;
        _watcher.TriggerTyped += (trigger, window) => BeginInvoke(new Action(() => { _ = RunAsync(trigger); }));
        Log("시작. 방법을 고른 뒤 다른 창에서 약어를 쳐 보세요.");
    }

    private async Task RunAsync(string trigger)
    {
        _watcher.Busy = true;
        try
        {
            var (written, make) = KeyTriggers[trigger];
            string result = await Expander.ExpandAsync(trigger, make(), _options);
            Log($"[{written}] {result}");
        }
        catch (Exception ex)
        {
            Log($"{trigger} | 오류: {ex.Message}");
        }
        finally
        {
            _watcher.Busy = false;
        }
    }

    private void Log(string message) => _log.Items.Insert(0, $"{DateTime.Now:HH:mm:ss}  {message}");

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _watcher.Dispose();
        base.OnFormClosed(e);
    }

    private sealed record Item<T>(string Text, T Value) { public override string ToString() => Text; }

    private static ComboBox Combo<T>(params (string Text, T Value)[] items)
    {
        var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 170 };
        foreach (var (t, v) in items) c.Items.Add(new Item<T>(t, v));
        return c;
    }

    private static Label Label(string text) => new() { Text = text, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var p = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 36, Padding = new Padding(4), WrapContents = false };
        p.Controls.AddRange(controls);
        return p;
    }
}
