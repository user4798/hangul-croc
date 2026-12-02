using System.Text.RegularExpressions;
using System.Xml.Linq;
using HangulExpander.Core.Hangul;
using HangulExpander.Core.Macros;
using HangulExpander.Core.Model;

namespace HangulExpander.Core.Import;

public sealed class BreevyImportOptions
{
    /// <summary>통째로 건너뛸 폴더 (내용을 읽지도, 보고서에 적지도 않는다).</summary>
    public HashSet<string> ExcludedFolders { get; init; } = new(StringComparer.OrdinalIgnoreCase)
    {
        "pws", "Typo AutoCorrections",
    };

    /// <summary>비밀번호처럼 보이는 약어는 가져오지 않는다 (보고서에는 약어 이름만, 내용은 적지 않는다).</summary>
    public bool SkipSuspectedSecrets { get; init; } = true;

    /// <summary>비밀번호 의심이어도 사용자가 확인하고 가져오기로 한 약어.</summary>
    public HashSet<string> IncludeTriggers { get; init; } = new(StringComparer.Ordinal);
}

public enum SkipReason
{
    ExcludedFolder,   // 제외 폴더 (pws, 영문 오타 교정 세트)
    Launcher,         // 프로그램·웹사이트 실행기 (MVP 이후)
    SuspectedSecret,  // 비밀번호로 보임
    Empty,            // 약어나 내용이 비어 있음
}

/// <summary>건너뛴 항목. 비밀번호 의심 항목은 내용을 담지 않고, 의심한 이유(<see cref="Detail"/>)만 담는다.</summary>
public sealed record SkippedItem(string Folder, string Trigger, SkipReason Reason, string Detail = "");

public sealed record UnsupportedMacroItem(string Folder, string Trigger, IReadOnlyList<string> Macros);

public sealed class BreevyImportResult
{
    public List<Entry> Entries { get; } = new();
    public List<SkippedItem> Skipped { get; } = new();
    public Dictionary<string, int> ExcludedFolderCounts { get; } = new();
    public List<UnsupportedMacroItem> UnsupportedMacros { get; } = new();
}

/// <summary>Breevy 4 약어 파일(.bvy, XML)에서 직접 만든 텍스트 약어를 가져온다.</summary>
public static class BreevyImporter
{
    private static readonly Regex SecretWords = new("비번|비밀|암호|패스워드|password|passwd|pwd", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex EmailOrUrl = new(
        @"^([^@\s]+@[^@\s]+\.[^@\s]+|[a-z][a-z0-9+.-]*://\S+|www\.\S+)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);
    private static readonly Regex LaunchOnly = new(@"^\s*%\(Launch\b[^)]*\)\s*$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static BreevyImportResult Import(string bvyPath, BreevyImportOptions? options = null) =>
        ImportXml(File.ReadAllText(bvyPath, System.Text.Encoding.UTF8), options);

    public static BreevyImportResult ImportXml(string xml, BreevyImportOptions? options = null)
    {
        options ??= new BreevyImportOptions();
        var result = new BreevyImportResult();
        XElement root = XDocument.Parse(xml).Root ?? throw new InvalidDataException("Breevy 파일이 비어 있습니다.");
        Walk(root, "", options, result);
        return result;
    }

    private static void Walk(XElement parent, string folder, BreevyImportOptions options, BreevyImportResult result)
    {
        foreach (XElement el in parent.Elements())
        {
            switch (el.Name.LocalName)
            {
                case "f":
                    string name = (string?)el.Attribute("n") ?? "";
                    if (options.ExcludedFolders.Contains(name))
                    {
                        result.ExcludedFolderCounts[name] = el.Descendants().Count(d => d.Name.LocalName is "a" or "p" or "w");
                        continue;
                    }
                    Walk(el, name, options, result);
                    break;

                case "p":
                case "w":
                    result.Skipped.Add(new SkippedItem(folder, (string?)el.Attribute("a") ?? "", SkipReason.Launcher));
                    break;

                case "a":
                    AddText(el, folder, options, result);
                    break;
            }
        }
    }

    private static void AddText(XElement el, string folder, BreevyImportOptions options, BreevyImportResult result)
    {
        string trigger = (string?)el.Attribute("a") ?? "";
        string replacement = (string?)el.Attribute("e") ?? "";
        string description = (string?)el.Attribute("d") ?? "";

        if (trigger.Length == 0 || replacement.Length == 0)
        {
            result.Skipped.Add(new SkippedItem(folder, trigger, SkipReason.Empty));
            return;
        }
        if (LaunchOnly.IsMatch(replacement))
        {
            result.Skipped.Add(new SkippedItem(folder, trigger, SkipReason.Launcher));
            return;
        }
        if (options.SkipSuspectedSecrets && !options.IncludeTriggers.Contains(trigger) &&
            SecretReason(trigger, replacement, description) is { } why)
        {
            result.Skipped.Add(new SkippedItem(folder, trigger, SkipReason.SuspectedSecret, why));
            return;
        }

        var entry = new Entry
        {
            Folder = folder,
            Trigger = trigger,
            Replacement = replacement,
            // Breevy는 설명이 비면 내용을 복사하거나 "New Abbreviation"을 넣어 둔다
            Description = description == replacement || description == "New Abbreviation" ? "" : description,
            Created = ParseDate((string?)el.Attribute("x")) ?? DateTime.Now,
            Modified = ParseDate((string?)el.Attribute("y")) ?? DateTime.Now,
        };
        result.Entries.Add(entry);

        var unsupported = MacroEngine.FindUnsupported(replacement);
        if (unsupported.Count > 0) result.UnsupportedMacros.Add(new UnsupportedMacroItem(folder, trigger, unsupported));
    }

    /// <summary>
    /// 비밀번호로 보이는지 대략 판단한다.
    /// - 공백 없는 6~64자이고, 숫자를 포함하며, 영문 대·소문자·숫자·기호 중 3종류 이상 섞임
    /// - 또는 약어·설명·내용(두벌식으로 읽은 것 포함)에 "비번·비밀·암호·password" 등이 들어 있음
    /// </summary>
    public static bool LooksLikeSecret(string trigger, string replacement, string description)
        => SecretReason(trigger, replacement, description) != null;

    /// <summary>비밀번호로 의심한 이유 (내용은 담지 않음). 의심하지 않으면 null.</summary>
    public static string? SecretReason(string trigger, string replacement, string description)
    {
        string r = replacement.Trim();
        bool emailOrUrl = EmailOrUrl.IsMatch(r); // 이메일 주소·웹 주소는 개인정보지만 비밀번호는 아님
        if (!emailOrUrl && !r.Contains('%') && !r.Any(char.IsWhiteSpace) && r.Length is >= 6 and <= 64 && r.Any(char.IsDigit))
        {
            int kinds = (r.Any(char.IsLower) ? 1 : 0) + (r.Any(char.IsUpper) ? 1 : 0) +
                        (r.Any(char.IsDigit) ? 1 : 0) + (r.Any(ch => !char.IsLetterOrDigit(ch)) ? 1 : 0);
            if (kinds >= 3) return $"공백 없는 {r.Length}자에 영문·숫자·기호가 섞임";
        }

        if (SecretWords.IsMatch(trigger)) return "약어에 '비번·암호' 등이 들어 있음";
        if (SecretWords.IsMatch(description)) return "설명에 '비번·암호' 등이 들어 있음";
        if (r.Length <= 64 && SecretWords.IsMatch(r)) return "내용에 '비번·암호' 등이 들어 있음";
        string decoded = HangulKeys.Compose(r).Text; // "wndrksqlqjs" → "중간비번"
        if (r.Length <= 64 && SecretWords.IsMatch(decoded)) return "내용을 한글 자판으로 읽으면 '비번·암호' 등이 됨";
        return null;
    }

    /// <summary>Breevy 날짜: 월(1바이트) 일(1바이트) 연(2바이트) 시 분 초 를 16진수로 붙여 쓴 14자리.</summary>
    public static DateTime? ParseDate(string? hex)
    {
        if (hex is not { Length: 14 }) return null;
        try
        {
            byte[] b = Convert.FromHexString(hex);
            return new DateTime((b[2] << 8) | b[3], b[0], b[1], b[4], b[5], b[6]);
        }
        catch (Exception e) when (e is FormatException or ArgumentOutOfRangeException)
        {
            return null;
        }
    }
}
