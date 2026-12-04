using HangulExpander.App.Editor;
using HangulExpander.App.Settings;

namespace HangulExpander.App.Onboarding;

/// <summary>
/// 최초 실행 안내 화면 (약어 파일이 처음 만들어진 PC에서만 자동으로 뜬다).
/// 짧은 사용법, 바로 쳐 보는 체험 칸, Windows 시작 시 자동 실행 등록 옵션을 한 번에 제공한다.
/// </summary>
internal sealed class WelcomeForm : Form
{
    private readonly CheckBox _autoStart = new() { Text = "Windows를 켜면 자동으로 실행 (추천)", AutoSize = true, Checked = true };
    private readonly CheckBox _startMenu = new() { Text = $"Windows 시작 메뉴에 '{AppInfo.Name}' 바로가기 만들기", AutoSize = true, Checked = true };
    private readonly TextBox _tryBox = new()
    {
        Multiline = true,
        BorderStyle = BorderStyle.None,
        Dock = DockStyle.Fill,
        PlaceholderText = "여기를 클릭하고  ;오늘  또는  ;시간  또는  ;인사  또는  ;주소  를 입력해 보세요!",
    };

    public bool OpenEditorAfter { get; private set; }

    public WelcomeForm()
    {
        Text = $"시작하기 — {AppInfo.Title}";
        Font = Theme.Ui(10f);
        BackColor = Theme.Window;
        ForeColor = Theme.Text;
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        Icon = AppIcon.Create(enabled: true, size: 48);
        ClientSize = new Size(S(600), S(560));
        KeyPreview = true;
        KeyDown += (_, k) => { if (k.KeyCode == Keys.Escape) Finish(openEditor: false); };
        HandleCreated += (_, _) => Theme.DarkTitleBar(this);

        Build();
        Shown += (_, _) => _tryBox.Focus();
    }

    private int S(int v) => LogicalToDeviceUnits(v);

    private void Build()
    {
        var root = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(S(28), S(22), S(28), S(12)),
        };
        int w = S(544);

        root.Controls.Add(new Label
        {
            Text = $"{AppInfo.Name}에 오신 것을 환영합니다",
            AutoSize = true,
            MaximumSize = new Size(w, 0),
            ForeColor = Theme.Text,
            Font = Theme.Ui(15f, FontStyle.Bold),
            Margin = new Padding(0, 0, 0, S(6)),
        });

        root.Controls.Add(new Label
        {
            Text = "짧은 약어를 치면 자주 쓰는 문장·날짜·기호로 바로 바꿔 주는 앱입니다.\n" +
                   "처음 시작하실 수 있도록 '예시' 폴더에 기본 약어 4개를 넣어 두었습니다.",
            AutoSize = true,
            MaximumSize = new Size(w, 0),
            ForeColor = Theme.SubText,
            Font = Theme.Ui(9.5f),
            Margin = new Padding(0, 0, 0, S(14)),
        });

        // 1. 기본 사용법 3줄
        root.Controls.Add(Section("3가지 핵심 사용법", w));
        root.Controls.Add(Note(
            "1. 작업 표시줄 오른쪽 아래 트레이(악어 아이콘)에서 조용히 실행됩니다.\n" +
            "2. 메모장·브라우저·카톡 등 어디서나 약어를 치면 한글 모드에서도 바로 바뀝니다.\n" +
            "3. 트레이 아이콘을 더블클릭하면 약어를 추가·편집할 수 있고, 우클릭에서 설정을 바꿉니다.", w));

        // 2. 바로 체험하기
        root.Controls.Add(Section("지금 바로 시험해 보세요", w));
        root.Controls.Add(Note("예시 약어:  ;오늘 (오늘 날짜)   ·   ;인사   ·   ;시간 (현재 시각)   ·   ;주소", w));
        _tryBox.BackColor = Theme.Field;
        _tryBox.ForeColor = Theme.Text;
        _tryBox.Font = Theme.Ui(10.5f);
        var tryPanel = new RoundPanel
        {
            Fill = Theme.Field,
            BackColor = Theme.Window,
            Radius = S(6),
            Size = new Size(w, S(78)),
            Padding = new Padding(S(12), S(10), S(12), S(10)),
            Margin = new Padding(0, 0, 0, S(10)),
        };
        tryPanel.Controls.Add(_tryBox);
        root.Controls.Add(tryPanel);

        // 3. 시작 옵션
        root.Controls.Add(Section("시작 설정", w));
        _autoStart.ForeColor = Theme.Text;
        _autoStart.Margin = new Padding(0, S(4), 0, S(4));
        root.Controls.Add(_autoStart);

        _startMenu.ForeColor = Theme.Text;
        _startMenu.Margin = new Padding(0, S(2), 0, S(6));
        root.Controls.Add(_startMenu);

        root.Controls.Add(Note("나중에 트레이 아이콘 우클릭 → '설정…'에서 언제든 바꿀 수 있습니다.", w));

        // 하단 버튼
        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            FlowDirection = FlowDirection.RightToLeft,
            Height = S(62),
            Padding = new Padding(S(20), S(12), S(20), 0),
            BackColor = Theme.SectionBar,
        };

        var openEditorBtn = new IconButton(Theme.IconEdit, "약어 편집 화면 열기") { Primary = true };
        openEditorBtn.Size = openEditorBtn.GetPreferredSize(Size.Empty);
        openEditorBtn.Click += (_, _) => Finish(openEditor: true);

        var trayOnlyBtn = new IconButton(Theme.IconSave, "트레이에서 바로 쓰기");
        trayOnlyBtn.Size = trayOnlyBtn.GetPreferredSize(Size.Empty);
        trayOnlyBtn.Margin = new Padding(0, 0, S(8), 0);
        trayOnlyBtn.Click += (_, _) => Finish(openEditor: false);

        bottom.Controls.Add(openEditorBtn);
        bottom.Controls.Add(trayOnlyBtn);

        Controls.Add(root);
        Controls.Add(bottom);
    }

    private void Finish(bool openEditor)
    {
        try
        {
            AutoStart.Set(_autoStart.Checked);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"자동 실행을 등록하지 못했습니다.\n{ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        try
        {
            StartMenuShortcut.Set(_startMenu.Checked);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"시작 메뉴 바로가기를 만들지 못했습니다.\n{ex.Message}", AppInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        OpenEditorAfter = openEditor;
        DialogResult = DialogResult.OK;
        Close();
    }

    private Label Section(string text, int width) => new()
    {
        Text = text,
        AutoSize = false,
        Size = new Size(width, S(28)),
        TextAlign = ContentAlignment.BottomLeft,
        ForeColor = Theme.Accent,
        Font = Theme.Ui(10.5f, FontStyle.Bold),
        Margin = new Padding(0, S(6), 0, S(4)),
    };

    private Label Note(string text, int width) => new()
    {
        Text = text,
        AutoSize = true,
        MaximumSize = new Size(width, 0),
        ForeColor = Theme.SubText,
        Font = Theme.Ui(9.5f),
        Margin = new Padding(0, 0, 0, S(6)),
    };
}
