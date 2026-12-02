namespace HangulSpike;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // dotnet run -- --selftest : 한글 조합 계산이 맞는지 확인
        if (args.Contains("--selftest")) return SelfTest.Run();

        ApplicationConfiguration.Initialize();
        Application.Run(new MainForm());
        return 0;
    }
}

internal static class SelfTest
{
    // (영문 키, 한글 모드 화면, 조합 중 지우기 횟수, 확정 후 지우기 횟수)
    private static readonly (string Keys, string Screen, int WhileComposing, int AfterCommit)[] Cases =
    {
        (";gksrmf", ";한글", 5, 3),     // 한 + 글(ㄱㅡㄹ 3키 조합 중)
        (";dnjsvo", ";원패", 4, 3),     // 원(ㅝ) + 패(ㅍㅐ 2키)
        (";dlstk", ";인사", 4, 3),      // ㄴㅅ는 겹받침이 아님 → 인 + 사
        ("rkdk", "가아", 3, 2),         // 강 + ㅏ → 받침 ㅇ이 다음 글자로
        ("ekfrk", "달가", 3, 2),        // 닭 + ㅏ → 겹받침이 나뉨
        ("rhk", "과", 3, 1),            // ㅗ+ㅏ = ㅘ
        (";;cpfl", ";;체리", 5, 4),     // 첼 + ㅣ → 받침 ㄹ이 다음 글자로
        (";date", ";ㅇㅁㅅㄷ", 5, 5),    // 한글 모드로 치면 자음만 남지만 지울 개수는 정확해야 함
        ("Rk", "까", 2, 1),             // Shift+R = ㄲ
    };

    public static int Run()
    {
        int fail = 0;
        foreach (var c in Cases)
        {
            var m = HangulComposer.Compose(c.Keys);
            bool ok = m.Text == c.Screen && m.BackspacesWhileComposing == c.WhileComposing && m.BackspacesAfterCommit == c.AfterCommit;
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {c.Keys,-10} → '{m.Text}' 조합중 {m.BackspacesWhileComposing} / 확정후 {m.BackspacesAfterCommit}" +
                              (ok ? "" : $"   (기대: '{c.Screen}' {c.WhileComposing} / {c.AfterCommit})"));
        }
        // 한글로 적은 약어 → 키 순서
        foreach (var (written, keys) in new[] { (";ㅇㅁㅅㄷ", ";date"), (";한글", ";gksrmf"), (";원패", ";dnjsvo"), (";투패", ";xnvo"),(";닭", ";ekfr"), ("까", "Rk") })
        {
            string got = HangulComposer.ToKeys(written);
            bool ok = got == keys;
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {written,-10} → {got}" + (ok ? "" : $"   (기대: {keys})"));
        }
        // 날짜 형식 (2026-11-14 토요일 기준)
        var day = new DateTime(2026, 11, 14);
        var ko = System.Globalization.CultureInfo.GetCultureInfo("ko-KR");
        foreach (var (fmt, want) in new[] { ("yyyy. M. d.", "2026. 11. 14."), ("yyyy. M. d.(ddd)", "2026. 11. 14.(토)"),
                                             ("yyMMdd", "261114"), ("yyMMdd(ddd)", "261114(토)") })
        {
            string got = day.ToString(fmt, ko);
            bool ok = got == want;
            if (!ok) fail++;
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {fmt,-18} → {got}" + (ok ? "" : $"   (기대: {want})"));
        }
        Console.WriteLine(fail == 0 ? "모두 통과" : $"{fail}개 실패");
        return fail == 0 ? 0 : 1;
    }
}
