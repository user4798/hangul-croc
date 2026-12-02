using System.Runtime.InteropServices;
using HangulExpander.App.Interop;
using HangulExpander.Core.Engine;
using HangulExpander.Core.Model;
using static HangulExpander.App.Interop.Native;

namespace HangulExpander.App.Engine;

/// <summary>
/// 키보드와 마우스를 감시해 약어가 완성되면 알려 준다.
/// 누른 키는 <see cref="TriggerMatcher"/>가 최근 몇 글자만 메모리에 두고, 저장하거나 기록하지 않는다.
/// </summary>
internal sealed class KeyboardWatcher : IDisposable
{
    private readonly HookProc _keyProc;   // 가비지 수집되지 않게 붙잡아 둠
    private readonly HookProc _mouseProc;
    private readonly IntPtr _keyHook;
    private readonly IntPtr _mouseHook;
    private TriggerMatcher _matcher;
    private IntPtr _lastWindow;

    /// <summary>약어가 완성됐을 때. 감시 스레드에서 불리므로 오래 걸리는 일은 하지 말 것.</summary>
    public event Action<Entry>? TriggerTyped;

    public bool Enabled { get; set; } = true;

    /// <summary>약어를 바꾸는 중에는 사용자의 키를 약어로 보지 않는다.</summary>
    public bool Busy { get; set; }

    public KeyboardWatcher(TriggerMatcher matcher)
    {
        _matcher = matcher;
        _keyProc = OnKey;
        _mouseProc = OnMouse;
        IntPtr module = GetModuleHandle(null);
        _keyHook = SetWindowsHookEx(WH_KEYBOARD_LL, _keyProc, module, 0);
        if (_keyHook == IntPtr.Zero)
            throw new InvalidOperationException($"키보드 감시를 시작하지 못했습니다 (오류 {Marshal.GetLastWin32Error()}).");
        _mouseHook = SetWindowsHookEx(WH_MOUSE_LL, _mouseProc, module, 0);
    }

    /// <summary>약어 목록이 바뀌었을 때 (파일을 다시 읽음).</summary>
    public void SetMatcher(TriggerMatcher matcher) => _matcher = matcher;

    private IntPtr OnMouse(int nCode, IntPtr wParam, IntPtr lParam)
    {
        // 클릭하면 커서가 옮겨질 수 있으므로 처음부터
        if (nCode >= 0 && (wParam == WM_LBUTTONDOWN || wParam == WM_RBUTTONDOWN || wParam == WM_MBUTTONDOWN))
            _matcher.Reset();
        return CallNextHookEx(_mouseHook, nCode, wParam, lParam);
    }

    private IntPtr OnKey(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WM_KEYDOWN || wParam == WM_SYSKEYDOWN))
        {
            var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
            if ((k.flags & LLKHF_INJECTED) == 0) HandleKey(k.vkCode); // 이 앱이 보낸 키는 무시
        }
        return CallNextHookEx(_keyHook, nCode, wParam, lParam);
    }

    private void HandleKey(uint vk)
    {
        if (!Enabled || Busy) { _matcher.Reset(); return; }

        IntPtr fg = GetForegroundWindow();
        if (fg != _lastWindow) { _matcher.Reset(); _lastWindow = fg; }

        // Shift·Ctrl·Alt·Win·한/영·한자·CapsLock 단독 입력은 무시
        if (vk is 0x10 or 0xA0 or 0xA1 or 0x11 or 0xA2 or 0xA3 or 0x12 or 0xA4 or 0xA5
            or 0x5B or 0x5C or 0x15 or 0x19 or 0x14) return;

        if (IsDown(VK_CONTROL) || IsDown(0x12) || IsDown(0x5B) || IsDown(0x5C)) { _matcher.Reset(); return; } // 단축키

        char? ch = KeyMap.ToChar(vk, IsDown(VK_SHIFT));
        if (ch is null) { _matcher.Reset(); return; } // 백스페이스, 스페이스, 엔터, 방향키 등

        if (_matcher.Feed(ch.Value) is { } hit) TriggerTyped?.Invoke(hit);
    }

    public void Dispose()
    {
        if (_keyHook != IntPtr.Zero) UnhookWindowsHookEx(_keyHook);
        if (_mouseHook != IntPtr.Zero) UnhookWindowsHookEx(_mouseHook);
    }
}

/// <summary>가상 키 코드 → 영문(US) 자판에서의 글자.</summary>
internal static class KeyMap
{
    public static char? ToChar(uint vk, bool shift)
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
}
