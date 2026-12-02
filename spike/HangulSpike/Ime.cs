using static HangulSpike.Native;

namespace HangulSpike;

/// <summary>지금 입력 중인 창의 한글 입력기 상태를 읽고 바꾼다.</summary>
internal static class Ime
{
    public readonly record struct State(bool Available, int ConversionMode, bool Open)
    {
        public bool IsKorean => Available && Open && (ConversionMode & IME_CMODE_NATIVE) != 0;
    }

    /// <summary>키보드 입력을 받고 있는 창 (없으면 맨 앞 창).</summary>
    public static IntPtr FocusWindow()
    {
        IntPtr fg = GetForegroundWindow();
        uint tid = GetWindowThreadProcessId(fg, out _);
        var gti = new GUITHREADINFO { cbSize = System.Runtime.InteropServices.Marshal.SizeOf<GUITHREADINFO>() };
        return GetGUIThreadInfo(tid, ref gti) && gti.hwndFocus != IntPtr.Zero ? gti.hwndFocus : fg;
    }

    public static State Get(IntPtr hwnd)
    {
        IntPtr ime = ImmGetDefaultIMEWnd(hwnd);
        if (ime == IntPtr.Zero) return new State(false, 0, false);
        bool ok1 = SendMessageTimeout(ime, WM_IME_CONTROL, IMC_GETCONVERSIONMODE, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out IntPtr conv) != IntPtr.Zero;
        bool ok2 = SendMessageTimeout(ime, WM_IME_CONTROL, IMC_GETOPENSTATUS, IntPtr.Zero, SMTO_ABORTIFHUNG, 200, out IntPtr open) != IntPtr.Zero;
        return new State(ok1, (int)conv, !ok2 || open != IntPtr.Zero);
    }

    public static void SetConversion(IntPtr hwnd, int mode)
    {
        IntPtr ime = ImmGetDefaultIMEWnd(hwnd);
        if (ime == IntPtr.Zero) return;
        SendMessageTimeout(ime, WM_IME_CONTROL, IMC_SETCONVERSIONMODE, mode, SMTO_ABORTIFHUNG, 200, out _);
    }
}
