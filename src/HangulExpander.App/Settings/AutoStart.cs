using Microsoft.Win32;

namespace HangulExpander.App.Settings;

/// <summary>Windows 시작 시 자동 실행 (현재 사용자 시작프로그램 레지스트리).</summary>
internal static class AutoStart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "HangulExpander";

    private static string ExePath => Environment.ProcessPath ?? Application.ExecutablePath;
    private static string Command => $"\"{ExePath}\"";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string v && v.Length > 0;
    }

    /// <summary>등록된 경로가 지금 실행 파일과 다른지 (실행 파일을 옮긴 경우).</summary>
    public static bool PointsElsewhere()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string v && !string.Equals(v, Command, StringComparison.OrdinalIgnoreCase);
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled) key.SetValue(ValueName, Command);
        else key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    /// <summary>Breevy가 아직 시작프로그램에 등록돼 있는지 (둘 다 켜지면 약어가 두 번 바뀐다).</summary>
    public static bool BreevyRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue("Breevy") is string;
    }
}
