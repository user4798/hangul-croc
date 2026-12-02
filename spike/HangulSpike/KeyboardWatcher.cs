using System.Runtime.InteropServices;
using System.Text;
using static HangulSpike.Native;

namespace HangulSpike;

/// <summary>
/// 키보드를 감시해 최근에 누른 키(영문 자판 기준)를 최대 32개까지 메모리에만 기억하고,
/// 약어로 끝나면 알려 준다. 입력 내용을 저장하거나 기록하지 않는다.
/// </summary>
internal sealed class KeyboardWatcher : IDisposable
{
    private const int MaxBuffer = 32;
    private readonly LowLevelKeyboardProc _proc; // 가비지 수집되지 않게 붙잡아 둠
    private readonly IntPtr _hook;
    private readonly StringBuilder _buffer = new();
    private readonly IReadOnlyCollection<string> _triggers;
    private IntPtr _lastWindow;

    /// <summary>약어가 완성됐을 때 (약어, 그 약어를 친 창).</summary>
    public event Action<string, IntPtr>? TriggerTyped;

    public bool Enabled { get; set; } = true;
    public bool Busy { get; set; }

    public KeyboardWatcher(IReadOnlyCollection<string> triggers)
    {
        _triggers = triggers;
        _proc = HookProc;
        _hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero)
            throw new InvalidOperationException($"키보드 감시를 시작하지 못했습니다 (오류 {Marshal.GetLastWin32Error()}).");
    }

    public void Reset() => _buffer.Clear();

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
        {
            var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if ((k.flags & LLKHF_INJECTED) == 0) OnKeyDown(k.vkCode);
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void OnKeyDown(uint vk)
    {
        if (!Enabled || Busy) { _buffer.Clear(); return; }

        // 다른 창으로 옮기면 처음부터
        IntPtr fg = GetForegroundWindow();
        if (fg != _lastWindow) { _buffer.Clear(); _lastWindow = fg; }

        // Shift·Ctrl·Alt·Win·한/영·한자·CapsLock 단독 입력은 무시
        if (vk is 0x10 or 0xA0 or 0xA1 or 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5
            or 0x5B or 0x5C or 0x15 or 0x19 or 0x14) return;

        if (IsDown(0x11) || IsDown(0x12)) { _buffer.Clear(); return; } // Ctrl/Alt 조합

        char? ch = MapKey(vk, IsDown(0x10));
        if (ch is null) { _buffer.Clear(); return; } // 백스페이스, 스페이스, 엔터, 방향키 등

        _buffer.Append(ch.Value);
        if (_buffer.Length > MaxBuffer) _buffer.Remove(0, _buffer.Length - MaxBuffer);

        string text = _buffer.ToString();
        string? hit = _triggers.Where(t => text.EndsWith(t, StringComparison.Ordinal))
                               .OrderByDescending(t => t.Length).FirstOrDefault();
        if (hit != null)
        {
            _buffer.Clear();
            TriggerTyped?.Invoke(hit, fg);
        }
    }

    /// <summary>가상 키 코드 → 영문 자판에서의 글자.</summary>
    private static char? MapKey(uint vk, bool shift)
    {
        if (vk is >= 0x41 and <= 0x5A) return shift ? (char)vk : char.ToLowerInvariant((char)vk);
        if (vk is >= 0x30 and <= 0x39) return shift ? ")!@#$%^&*("[(int)vk - 0x30] : (char)vk;
        return vk switch
        {
            0xBA => shift ? ':' : ';',
            0xBB => shift ? '+' : '=',
            0xBC => shift ? '<' : ',',
            0xBD => shift ? '_' : '-',
            0xBE => shift ? '>' : '.',
            0xBF => shift ? '?' : '/',
            0xC0 => shift ? '~' : '`',
            0xDB => shift ? '{' : '[',
            0xDC => shift ? '|' : '\\',
            0xDD => shift ? '}' : ']',
            0xDE => shift ? '"' : '\'',
            _ => null,
        };
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
    }
}
