using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using HangulExpander.Core.Model;

namespace HangulExpander.Core.Storage;

/// <summary>약어 파일(JSON)을 읽고 쓴다. 한글·이모지는 사람이 읽을 수 있게 그대로 저장한다.</summary>
public static class AbbreviationStore
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping, // "한" 대신 "한"으로 저장
    };

    /// <summary>파일이 없으면 빈 약어 목록을 돌려준다.</summary>
    public static AbbreviationFile Load(string path)
    {
        if (!File.Exists(path)) return new AbbreviationFile();
        string json = File.ReadAllText(path, Encoding.UTF8);
        return JsonSerializer.Deserialize<AbbreviationFile>(json, JsonOptions) ?? new AbbreviationFile();
    }

    /// <summary>
    /// 임시 파일에 먼저 쓴 뒤 바꿔치기한다. 저장 도중 꺼져도 원래 파일이 깨지지 않는다.
    /// </summary>
    public static void Save(string path, AbbreviationFile file)
    {
        string? dir = Path.GetDirectoryName(Path.GetFullPath(path));
        if (dir != null) Directory.CreateDirectory(dir);

        string temp = path + ".tmp";
        File.WriteAllText(temp, Serialize(file), new UTF8Encoding(false));
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>
    /// 저장하기 전에 지금 파일을 약어 파일 옆 backups 폴더에 복사해 두고, 최근 <paramref name="keep"/>개만 남긴다.
    /// </summary>
    public static void SaveWithBackup(string path, AbbreviationFile file, int keep = 10)
    {
        if (File.Exists(path))
        {
            string dir = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, "backups");
            Directory.CreateDirectory(dir);
            string name = Path.GetFileNameWithoutExtension(path);
            File.Copy(path, Path.Combine(dir, $"{name}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.json"), overwrite: true);

            foreach (var old in new DirectoryInfo(dir).GetFiles($"{name}-*.json")
                                                      .OrderByDescending(f => f.Name, StringComparer.Ordinal)
                                                      .Skip(keep))
                old.Delete();
        }
        Save(path, file);
    }

    // System.Text.Json은 이모지처럼 두 칸짜리 문자를 항상 "🍒"로 바꿔 쓴다.
    // 파일을 직접 열어 봐도 알아볼 수 있도록 실제 문자로 되돌린다 (JSON으로서 둘 다 유효함).
    private static readonly Regex EscapedSurrogatePair =
        new(@"(?<!\\)\\u(D[89AB][0-9A-F]{2})\\u(D[C-F][0-9A-F]{2})", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static string Serialize(AbbreviationFile file)
    {
        string json = JsonSerializer.Serialize(file, JsonOptions);
        return EscapedSurrogatePair.Replace(json, m =>
            new string(new[] { (char)Convert.ToInt32(m.Groups[1].Value, 16), (char)Convert.ToInt32(m.Groups[2].Value, 16) }));
    }
}
