using HangulExpander.App.Interop;
using HangulExpander.Core.Engine;
using HangulExpander.Core.Macros;
using HangulExpander.Core.Model;
using HangulExpander.Core.Settings;
using static HangulExpander.App.Interop.Native;

namespace HangulExpander.App.Engine;

/// <summary>
/// 약어를 지우고 바뀔 내용을 넣는다 (3단계 시험판에서 검증한 두 가지 길).
/// - 빠른 길: 한/영 상태로 지울 횟수를 계산해 백스페이스 → 유니코드 키 입력
/// - 느린 길: 화면을 복사해 읽어 약어를 찾고 선택 → 클립보드 붙여넣기 (한/영을 알 수 없는 앱, 예: 한글 HWP)
/// UI 스레드에서 실행해야 한다 (클립보드 사용).
/// </summary>
internal static class Expander
{
    private const int StepDelayMs = 15;

    public static async Task<string> ExpandAsync(Entry entry, AppSettings settings)
    {
        await Task.Delay(settings.KeyDelayMs); // 약어의 마지막 키가 앱에 도착할 때까지
        Expansion expansion = MacroEngine.Expand(entry.Replacement, DateTime.Now);
        string app = ForegroundApp.ProcessFileName();

        return settings.UsesSlowPath(app)
            ? await SlowPathAsync(entry, expansion, app)
            : await FastPathAsync(entry, expansion, app);
    }

    // ── 빠른 길 ───────────────────────────────────────────
    private static async Task<string> FastPathAsync(Entry entry, Expansion expansion, string app)
    {
        bool korean = ForegroundApp.IsKoreanMode(ForegroundApp.FocusWindow());
        int backspaces = DeletePlanner.Backspaces(entry.Keys, korean);
        Tap(VK_BACK, backspaces);
        await Task.Delay(StepDelayMs);

        foreach (var segment in expansion.Segments)
        {
            if (segment is TextSegment t) TypeText(t.Text);
            else if (segment is KeySegment k) PressCombo(k.Keys);
        }
        if (expansion.CursorBack > 0) Tap(VK_LEFT, expansion.CursorBack);

        return $"{entry.Trigger} → 빠른 길 ({app}, {(korean ? "한글" : "영문")} 모드, 지우기 {backspaces})";
    }

    private static void TypeText(string text)
    {
        var inputs = new List<INPUT>(text.Length * 2);
        foreach (char ch in text)
        {
            if (ch == '\n') { inputs.Add(Key(VK_RETURN, false)); inputs.Add(Key(VK_RETURN, true)); }
            else if (ch == '\t') { inputs.Add(Key(VK_TAB, false)); inputs.Add(Key(VK_TAB, true)); }
            else if (ch != '\r') { inputs.Add(Unicode(ch, false)); inputs.Add(Unicode(ch, true)); }
        }
        Send(inputs);
    }

    // ── 느린 길 ───────────────────────────────────────────
    private static async Task<string> SlowPathAsync(Entry entry, Expansion expansion, string app)
    {
        var clipboard = ClipboardGuard.Capture();
        try
        {
            var found = await SelectTriggerByReadingScreenAsync(entry.Keys);
            if (found is null)
                return $"{entry.Trigger} → 느린 길 ({app}): 화면에서 약어를 찾지 못해 아무것도 바꾸지 않음";

            Tap(VK_BACK); // 선택한 약어 지우기
            await Task.Delay(StepDelayMs);

            foreach (var segment in expansion.Segments)
            {
                if (segment is TextSegment t)
                {
                    ClipboardGuard.SetTemporaryText(t.Text.Replace("\n", "\r\n"));
                    await Task.Delay(StepDelayMs);
                    PressCombo("Ctrl+V");
                    await Task.Delay(150); // 앱이 붙여넣기를 마칠 시간
                }
                else if (segment is KeySegment k)
                {
                    PressCombo(k.Keys);
                    await Task.Delay(StepDelayMs);
                }
            }
            if (expansion.CursorBack > 0) Tap(VK_LEFT, expansion.CursorBack);

            return $"{entry.Trigger} → 느린 길 ({app}, {found})";
        }
        finally
        {
            await Task.Delay(100);
            clipboard.Restore();
        }
    }

    /// <summary>
    /// 키 수만큼 넉넉히 선택 → 복사해서 읽기 → 끝이 영문 그대로인지 한글 조합 결과인지 비교 → 약어만 남게 선택을 줄임.
    /// 찾으면 설명을, 못 찾으면 선택을 풀고 null을 돌려준다. 읽은 문서 내용은 어디에도 남기지 않는다.
    /// </summary>
    private static async Task<string?> SelectTriggerByReadingScreenAsync(string keys)
    {
        int n = keys.Length;
        var select = new List<INPUT> { Key(VK_SHIFT, false) };
        for (int i = 0; i < n; i++) { select.Add(Key(VK_LEFT, false)); select.Add(Key(VK_LEFT, true)); }
        select.Add(Key(VK_SHIFT, true));
        Send(select);
        await Task.Delay(StepDelayMs * 2);

        ClipboardGuard.Clear();
        PressCombo("Ctrl+C");
        string copied = "";
        for (int waited = 0; waited < 500 && copied.Length == 0; waited += 25)
        {
            await Task.Delay(25);
            copied = ClipboardGuard.ReadText();
        }

        // 줄 앞쪽에서 넉넉히 선택하면 윗줄까지 넘어간다. 줄바꿈(\r\n)은 커서 한 칸이다.
        string selected = copied.Replace("\r\n", "\n").Replace('\r', '\n');
        string english = DeletePlanner.VisibleText(keys, koreanMode: false);
        string korean = DeletePlanner.VisibleText(keys, koreanMode: true);

        int length;
        string mode;
        if (selected.EndsWith(english, StringComparison.Ordinal)) { length = english.Length; mode = "영문"; }
        else if (selected.EndsWith(korean, StringComparison.Ordinal)) { length = korean.Length; mode = "한글"; }
        else
        {
            Tap(VK_RIGHT); // 선택 풀고 원래 위치로
            return null;
        }

        int shrink = selected.Length - length;
        if (shrink > 0)
        {
            var s = new List<INPUT> { Key(VK_SHIFT, false) };
            for (int i = 0; i < shrink; i++) { s.Add(Key(VK_RIGHT, false)); s.Add(Key(VK_RIGHT, true)); }
            s.Add(Key(VK_SHIFT, true));
            Send(s);
            await Task.Delay(StepDelayMs);
        }
        return $"{mode} 모드로 확인";
    }

    // ── 단축키 ────────────────────────────────────────────
    /// <summary>"Ctrl+B", "Ctrl+Shift+V" 같은 단축키를 누른다.</summary>
    private static void PressCombo(string combo)
    {
        var parts = combo.Split('+', StringSplitOptions.TrimEntries);
        var mods = new List<ushort>();
        ushort key = 0;
        foreach (var p in parts)
        {
            switch (p.ToUpperInvariant())
            {
                case "CTRL": mods.Add(VK_CONTROL); break;
                case "SHIFT": mods.Add(VK_SHIFT); break;
                case "ALT": mods.Add(0x12); break;
                default: key = p.Length == 1 ? char.ToUpperInvariant(p[0]) : (ushort)0; break;
            }
        }
        if (key == 0) return;
        var inputs = new List<INPUT>();
        foreach (var m in mods) inputs.Add(Key(m, false));
        inputs.Add(Key(key, false));
        inputs.Add(Key(key, true));
        for (int i = mods.Count - 1; i >= 0; i--) inputs.Add(Key(mods[i], true));
        Send(inputs);
    }
}
