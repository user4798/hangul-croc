using System.Text;
using System.Text.Json;
using HangulExpander.Core.Storage;

namespace HangulExpander.Core.Settings;

/// <summary>PC마다 따로 두는 설정 (%APPDATA%\hangul-expander\settings.json).</summary>
public sealed class AppSettings
{
    /// <summary>약어 파일 위치. 클라우드 폴더로 바꾸면 두 PC가 같은 약어를 쓴다.</summary>
    public string AbbreviationsPath { get; set; } = Path.Combine(DefaultFolder, "abbreviations.json");

    /// <summary>
    /// 느린 길(화면 확인 후 선택해서 붙여넣기)을 쓸 앱의 실행 파일 이름.
    /// 한/영 상태를 알 수 없는 앱 (3단계에서 한글 HWP 확인).
    /// </summary>
    public List<string> SlowPathApps { get; set; } = new() { "Hwp.exe" };

    /// <summary>약어의 마지막 키가 앱에 도착할 때까지 기다리는 시간 (밀리초).</summary>
    public int KeyDelayMs { get; set; } = 40;

    public bool UsesSlowPath(string processFileName) =>
        SlowPathApps.Any(a => string.Equals(a, processFileName, StringComparison.OrdinalIgnoreCase));

    public static string DefaultFolder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "hangul-expander");

    public static string DefaultPath => Path.Combine(DefaultFolder, "settings.json");

    /// <summary>파일이 없으면 기본값으로 만들어 저장한다.</summary>
    public static AppSettings LoadOrCreate(string? path = null)
    {
        path ??= DefaultPath;
        if (File.Exists(path))
            return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(path, Encoding.UTF8), AbbreviationStore.JsonOptions) ?? new();
        var s = new AppSettings();
        s.Save(path);
        return s;
    }

    public void Save(string? path = null)
    {
        path ??= DefaultPath;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, JsonSerializer.Serialize(this, AbbreviationStore.JsonOptions), new UTF8Encoding(false));
    }
}
