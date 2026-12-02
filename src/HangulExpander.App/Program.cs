using Velopack;

namespace HangulExpander.App;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        // Velopack 설치·업데이트·제거 훅은 가장 먼저 실행해야 한다.
        VelopackApp.Build()
            .OnBeforeUninstallFastCallback(_ =>
            {
                try { Settings.AutoStart.Set(false); } catch { }
                try { Settings.StartMenuShortcut.Set(false); } catch { }
            })
            .Run();

        // 개발용: 아이콘 미리보기 이미지 저장 후 끝
        int preview = Array.IndexOf(args, "--icon-preview");
        if (preview >= 0 && preview + 1 < args.Length) { AppIcon.SavePreview(args[preview + 1]); return; }

        // 개발용: 실행 파일·바로가기용 다중 크기 .ico 저장 후 끝
        int saveIco = Array.IndexOf(args, "--save-ico");
        if (saveIco >= 0 && saveIco + 1 < args.Length) { AppIcon.SaveIco(args[saveIco + 1]); return; }

        // 시작 메뉴 바로가기 등록만 하고 끝
        if (args.Contains("--register-start-menu")) { Settings.StartMenuShortcut.Set(true); return; }

        // 두 번 실행되지 않게 (같은 약어가 두 번 바뀌는 것을 막음)
        using var single = new Mutex(initiallyOwned: true, @"Local\HangulExpander.SingleInstance", out bool first);
        if (!first)
        {
            MessageBox.Show("한글 악어가 이미 실행 중입니다. 작업 표시줄 오른쪽 트레이 아이콘을 확인하세요.", AppInfo.Name);
            return;
        }

        ApplicationConfiguration.Initialize();
        // --edit : 시작하면서 편집 화면도 연다 / --settings : 설정 화면 / --welcome : 첫 실행 안내 화면
        Application.Run(new TrayApp(
            openEditor: args.Contains("--edit"),
            openSettings: args.Contains("--settings"),
            openWelcome: args.Contains("--welcome")));
    }
}
