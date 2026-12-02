using System.Diagnostics;
using static HangulExpander.App.Interop.Native;

namespace HangulExpander.App.Interop;

/// <summary>지금 입력 중인 창과 앱, 그 창의 한/영 상태.</summary>
internal static class ForegroundApp
{
    private static uint _cachedPid;
    private static string _cachedName = "";

    /// <summary>키보드 입력을 받고 있는 창 (없으면 맨 앞 창).</summary>
    public static IntPtr FocusWindow()
    {
        IntPtr fg = GetForegroundWindow();
        uint tid = GetWindowThreadProcessId(fg, out _);
        var gti = new GUITHREADINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<GUITHREADINFO>() };
        return GetGUIThreadInfo(tid, ref gti) && gti.hwndFocus != IntPtr.Zero ? gti.hwndFocus : fg;
    }

    /// <summary>맨 앞 창의 실행 파일 이름 (예: "Hwp.exe").</summary>
    public static string ProcessFileName()
    {
        GetWindowThreadProcessId(GetForegroundWindow(), out uint pid);
        if (pid == _cachedPid) return _cachedName;
        try
        {
            using var p = Process.GetProcessById((int)pid);
            _cachedName = p.ProcessName + ".exe";
        }
        catch (ArgumentException)
        {
            _cachedName = "";
        }
        _cachedPid = pid;
        return _cachedName;
    }

    /// <summary>
    /// Windows 한글 입력기가 한글 모드인지. 알 수 없으면 false.
    /// (한글 HWP처럼 자체 입력 엔진을 쓰는 앱에서는 항상 영문으로 보인다 → 그런 앱은 느린 길을 쓴다)
    /// </summary>
    public static bool IsKoreanMode(IntPtr hwnd)
    {
        IntPtr ime = ImmGetDefaultIMEWnd(hwnd);
        if (ime == IntPtr.Zero) return false;
        bool ok = SendMessageTimeout(ime, WM_IME_CONTROL, IMC_GETCONVERSIONMODE, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out IntPtr conv) != IntPtr.Zero;
        bool okOpen = SendMessageTimeout(ime, WM_IME_CONTROL, IMC_GETOPENSTATUS, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out IntPtr open) != IntPtr.Zero;
        return ok && (!okOpen || open != IntPtr.Zero) && ((int)conv & IME_CMODE_NATIVE) != 0;
    }
}
