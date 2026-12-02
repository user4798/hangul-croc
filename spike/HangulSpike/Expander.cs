using static HangulSpike.Native;

namespace HangulSpike;

public enum DeleteMethod { KeyCount, ComposedCount, CommitThenDelete, ScreenChars, SpaceCommit, SelectReplace, ReadBack }
public enum InsertMethod { UnicodeKeys, ClipboardPaste }
public enum SwitchMethod { ImeMessage, HangulKey }

public sealed class ExpandOptions
{
    public SwitchMethod Switch { get; set; } = SwitchMethod.HangulKey; // 한/영을 바꾸는 방법
    public DeleteMethod Delete { get; set; } = DeleteMethod.ComposedCount;
    public InsertMethod Insert { get; set; } = InsertMethod.UnicodeKeys;
    public bool EnglishWhileInserting { get; set; }
    public int KeyDelayMs { get; set; } = 40;   // 마지막 키가 앱에 도착할 때까지 기다리는 시간
    public int StepDelayMs { get; set; } = 15;  // 단계 사이 간격
    public int RestoreDelayMs { get; set; } = 50; // 넣은 뒤 한글 모드로 되돌리기 전 기다리는 시간
    public bool DeleteOnly { get; set; }          // 진단: 지우기만 하고 넣지 않음
    public int BackspaceAdjust { get; set; }      // 진단: 계산한 백스페이스 수에 더할 값
}

/// <summary>약어를 지우고 바뀔 내용을 넣는다. 방법을 바꿔 가며 비교할 수 있다.</summary>
internal static class Expander
{
    public static async Task<string> ExpandAsync(string trigger, string replacement, ExpandOptions o)
    {
        await Task.Delay(o.KeyDelayMs);

        IntPtr focus = Ime.FocusWindow();
        Ime.State before = Ime.Get(focus);
        bool korean = before.IsKorean;
        ScreenModel screen = korean ? HangulComposer.Compose(trigger) : new ScreenModel(trigger, trigger.Length, 0);
        bool switched = false;

        // 1. 지우기
        int backspaces;
        switch (o.Delete)
        {
            case DeleteMethod.KeyCount:
                backspaces = trigger.Length;
                break;
            case DeleteMethod.ComposedCount:
                backspaces = screen.BackspacesWhileComposing;
                break;
            case DeleteMethod.SpaceCommit:
                // 스페이스를 쳐서 어떤 입력기든 조합을 확실히 끝낸 뒤, 스페이스까지 포함해 글자 수만큼 지움
                Send(new List<INPUT> { Key(0x20, false), Key(0x20, true) });
                await Task.Delay(o.StepDelayMs * 2);
                backspaces = screen.BackspacesAfterCommit + 1;
                break;
            case DeleteMethod.SelectReplace:
                backspaces = screen.BackspacesAfterCommit; // 선택할 글자 수
                break;
            case DeleteMethod.ReadBack:
                backspaces = 0; // 아래에서 화면을 읽어 정함
                break;
            case DeleteMethod.ScreenChars:
                // HWP 방식: 조합 중인 글자도 백스페이스 한 번에 통째로 지워짐 → 화면 글자 수만큼
                backspaces = screen.BackspacesAfterCommit;
                break;
            default: // CommitThenDelete
                if (korean)
                {
                    ToEnglish(focus, before, o.Switch);
                    switched = true;
                    await Task.Delay(o.StepDelayMs);
                }
                backspaces = screen.BackspacesAfterCommit;
                break;
        }
        string readInfo = "";
        if (o.Delete == DeleteMethod.ReadBack)
        {
            var rb = await ReadBackSelectAsync(trigger, o.StepDelayMs);
            readInfo = $" | 화면 확인: {rb.Info}";
            if (!rb.Ok)
                return $"{trigger} | 화면 확인 실패 → 아무것도 바꾸지 않음{readInfo}";
            backspaces = rb.Chars;
            screen = rb.Korean ? HangulComposer.Compose(trigger) : new ScreenModel(trigger, trigger.Length, 0);
        }

        backspaces = Math.Max(0, backspaces + o.BackspaceAdjust);
        var bs = new List<INPUT>();
        if (o.Delete == DeleteMethod.ReadBack) { /* 이미 정확히 선택됨 */ }
        else if (o.Delete == DeleteMethod.SelectReplace)
        {
            // 지우지 않고 Shift+← 로 약어를 선택만 한다. 이어서 넣는 글자가 선택 영역을 대신한다.
            // "지우기만" 진단에서는 선택된 채로 남으므로 몇 글자가 선택됐는지 눈으로 볼 수 있다.
            bs.Add(Key(0x10, false));
            for (int i = 0; i < backspaces; i++) { bs.Add(Key(0x25, false)); bs.Add(Key(0x25, true)); }
            bs.Add(Key(0x10, true));
        }
        else
        {
            for (int i = 0; i < backspaces; i++) { bs.Add(Key(0x08, false)); bs.Add(Key(0x08, true)); }
        }
        Send(bs);
        await Task.Delay(o.StepDelayMs);

        // 2. 넣기
        if (o.EnglishWhileInserting && korean && !switched)
        {
            ToEnglish(focus, before, o.Switch);
            switched = true;
            await Task.Delay(o.StepDelayMs);
        }

        if (o.DeleteOnly) { /* 진단: 넣지 않음 */ }
        else if (o.Insert == InsertMethod.UnicodeKeys) TypeUnicode(replacement);
        else await PasteAsync(replacement, o.StepDelayMs);

        // 3. 한/영 상태 되돌리기 (확인하고, 안 되면 다시 시도, 그래도 안 되면 한/영 키를 보냄)
        string restored = "";
        if (switched && o.Switch == SwitchMethod.HangulKey)
        {
            if (o.RestoreDelayMs > 0) await Task.Delay(o.RestoreDelayMs);
            PressHangulKey();
            restored = "한/영 키로 복원 (실제 상태는 직접 확인)";
        }
        else if (switched) restored = await RestoreKoreanAsync(focus, before.ConversionMode, o.RestoreDelayMs) + " (입력기 보고 기준)";
        else if (before.Available) restored = "한/영 전환 안 함";

        string mode = !before.Available ? "모드 알 수 없음" : korean ? "한글 모드" : "영문 모드";
        return $"{trigger} | {mode} | 화면 추정 '{screen.Text}' | 백스페이스 {backspaces} | {o.Delete}/{o.Insert}/{o.Switch}" +
               $"{(o.EnglishWhileInserting ? "+영문전환" : "")}{(o.DeleteOnly ? " | 지우기만" : "")}" +
               $"{(o.BackspaceAdjust != 0 ? $" | 보정 {o.BackspaceAdjust:+0;-0}" : "")}{readInfo} | {restored}";
    }

    private readonly record struct ReadBackResult(bool Ok, int Chars, bool Korean, string Info);

    /// <summary>
    /// 입력기에 묻지 않고 화면을 직접 확인한다.
    /// 1) 키 개수만큼 Shift+← 로 넉넉히 선택 → 2) 복사해서 읽기 →
    /// 3) 끝이 영문 그대로(;xnvo)인지 한글 조합 결과(;투패)인지 비교 → 4) 약어 부분만 남도록 선택을 줄임.
    /// 읽은 내용(약어 앞의 문서 글자)은 기록하지 않고 글자 수만 남긴다.
    /// </summary>
    private static async Task<ReadBackResult> ReadBackSelectAsync(string trigger, int stepDelay)
    {
        int n = trigger.Length;
        string? saved = null;
        try { if (Clipboard.ContainsText()) saved = Clipboard.GetText(); } catch { }

        // 1. 넉넉히 선택
        var sel = new List<INPUT> { Key(0x10, false) };
        for (int i = 0; i < n; i++) { sel.Add(Key(0x25, false)); sel.Add(Key(0x25, true)); }
        sel.Add(Key(0x10, true));
        Send(sel);
        await Task.Delay(stepDelay * 2);

        // 2. 복사해서 읽기
        string got = "";
        try { Clipboard.Clear(); } catch { }
        Send(new List<INPUT> { Key(0x11, false), Key(0x43, false), Key(0x43, true), Key(0x11, true) });
        for (int waited = 0; waited < 500 && got.Length == 0; waited += 25)
        {
            await Task.Delay(25);
            try { if (Clipboard.ContainsText()) got = Clipboard.GetText(); } catch { }
        }
        try { if (saved != null) Clipboard.SetText(saved); else Clipboard.Clear(); } catch { }

        // 3. 비교
        // 약어가 줄 앞쪽에 있으면 넉넉히 선택한 범위가 윗줄까지 넘어간다.
        // 복사된 줄바꿈(\r\n)은 커서 이동 한 칸이므로 한 글자로 맞춰 센다.
        string norm = got.Replace("\r\n", "\n").Replace('\r', '\n');
        string ko = HangulComposer.Compose(trigger).Text;
        int m; bool korean;
        if (norm.EndsWith(trigger, StringComparison.Ordinal)) { m = n; korean = false; }
        else if (norm.EndsWith(ko, StringComparison.Ordinal)) { m = ko.Length; korean = true; }
        else
        {
            Send(new List<INPUT> { Key(0x27, false), Key(0x27, true) }); // → : 선택 해제, 원래 위치로
            return new ReadBackResult(false, 0, false, $"선택 {norm.Length}글자 중 약어를 찾지 못함");
        }

        // 4. 선택을 약어 부분만 남도록 줄임 (Shift+→ 로 왼쪽 끝을 오른쪽으로)
        int shrink = norm.Length - m;
        if (shrink > 0)
        {
            var s = new List<INPUT> { Key(0x10, false) };
            for (int i = 0; i < shrink; i++) { s.Add(Key(0x27, false)); s.Add(Key(0x27, true)); }
            s.Add(Key(0x10, true));
            Send(s);
            await Task.Delay(stepDelay);
        }
        return new ReadBackResult(true, m, korean,
            $"{(korean ? "한글" : "영문")} 조합, 선택 {norm.Length}→{m}글자{(norm.Contains('\n') ? " (윗줄까지 선택됐던 것 보정)" : "")}");
    }

    /// <summary>영문으로 바꾼다. 한/영 키 방식은 사용자가 직접 누른 것과 같아 앱과 입력기 상태가 어긋나지 않는다.</summary>
    private static void ToEnglish(IntPtr focus, Ime.State before, SwitchMethod how)
    {
        if (how == SwitchMethod.HangulKey) PressHangulKey();
        else Ime.SetConversion(focus, before.ConversionMode & ~IME_CMODE_NATIVE);
    }

    private static void PressHangulKey() => Send(new List<INPUT> { Key(0x15, false), Key(0x15, true) });

    /// <summary>
    /// 한글 모드로 되돌린다. 앱이 보낸 입력을 다 처리할 때까지 기다린 뒤 바꾸고, 실제로 바뀌었는지 확인한다.
    /// 입력기 메시지로 안 바뀌는 앱을 위해 마지막 수단으로 한/영 키(VK_HANGUL)를 보낸다.
    /// </summary>
    private static async Task<string> RestoreKoreanAsync(IntPtr focus, int mode, int waitMs)
    {
        if (waitMs > 0) await Task.Delay(waitMs); // 넣은 글자를 앱이 처리할 시간
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            Ime.SetConversion(focus, mode);
            await Task.Delay(30);
            if (Ime.Get(focus).IsKorean) return attempt == 1 ? "복원 ○" : $"복원 ○ ({attempt}번째 시도)";
            await Task.Delay(40 * attempt);
        }

        Send(new List<INPUT> { Key(0x15, false), Key(0x15, true) }); // 한/영 키
        await Task.Delay(60);
        return Ime.Get(focus).IsKorean ? "복원 ○ (한/영 키)" : "복원 ✕";
    }

    private static void TypeUnicode(string text)
    {
        var inputs = new List<INPUT>();
        foreach (char ch in text.Replace("\r\n", "\n"))
        {
            if (ch == '\n') { inputs.Add(Key(0x0D, false)); inputs.Add(Key(0x0D, true)); }
            else if (ch == '\t') { inputs.Add(Key(0x09, false)); inputs.Add(Key(0x09, true)); }
            else { inputs.Add(Unicode(ch, false)); inputs.Add(Unicode(ch, true)); }
        }
        Send(inputs);
    }

    private static async Task PasteAsync(string text, int stepDelay)
    {
        string? saved = null;
        try { if (Clipboard.ContainsText()) saved = Clipboard.GetText(); } catch { /* 다른 앱이 사용 중 */ }

        Clipboard.SetText(text);
        await Task.Delay(stepDelay);
        Send(new List<INPUT> { Key(0x11, false), Key(0x56, false), Key(0x56, true), Key(0x11, true) });
        await Task.Delay(300); // 앱이 붙여넣기를 마칠 시간

        try
        {
            if (saved != null) Clipboard.SetText(saved);
            else Clipboard.Clear();
        }
        catch { /* 복원 실패는 무시 */ }
    }
}
