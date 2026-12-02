using System.Reflection;

namespace HangulExpander.App;

/// <summary>화면에 보이는 앱 이름과 버전. 버전 숫자는 HangulExpander.App.csproj 의 &lt;Version&gt; 한 곳에서 온다.</summary>
internal static class AppInfo
{
    public const string Name = "한글 악어";

    private static readonly Assembly Me = typeof(AppInfo).Assembly;

    /// <summary>전체 버전. 예: "0.5.0"</summary>
    public static string Version { get; } = FormatVersion(Me.GetName().Version, full: true);

    /// <summary>짧은 버전. 예: "v0.5" (뒷자리가 0이 아니면 "v0.5.1")</summary>
    public static string ShortVersion { get; } = "v" + FormatVersion(Me.GetName().Version, full: false);

    /// <summary>빌드한 날짜. 예: "2026-11-23"</summary>
    public static string BuildDate { get; } =
        Me.GetCustomAttributes<AssemblyMetadataAttribute>().FirstOrDefault(a => a.Key == "BuildDate")?.Value ?? "";

    /// <summary>제목 줄·트레이에 쓰는 이름. 예: "한글 악어 v0.5"</summary>
    public static string Title => $"{Name} {ShortVersion}";

    private static string FormatVersion(Version? v, bool full)
    {
        if (v == null) return "0.0";
        if (full) return $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}";
        return v.Build > 0 ? $"{v.Major}.{v.Minor}.{v.Build}" : $"{v.Major}.{v.Minor}";
    }
}
