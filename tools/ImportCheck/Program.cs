// Breevy 약어 파일을 가져와 보고서와 새 약어 파일(JSON)을 만든다.
// 사용법: dotnet run --project tools/ImportCheck -- [Breevy .bvy 경로] [출력 폴더]
// 기본값: %APPDATA%\Breevy\abbreviations.bvy → private\
// 결과에는 개인 약어가 들어 있으므로 git 기록에서 제외되는 private\ 에만 저장한다.

using System.Text;
using HangulExpander.Core.Checks;
using HangulExpander.Core.Import;
using HangulExpander.Core.Macros;
using HangulExpander.Core.Model;
using HangulExpander.Core.Storage;

Console.OutputEncoding = Encoding.UTF8;

// --include ";a,;b" : 비밀번호 의심이지만 확인 후 가져올 약어
var include = new HashSet<string>(StringComparer.Ordinal);
var positional = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (args[i] == "--include" && i + 1 < args.Length)
        foreach (var t in args[++i].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)) include.Add(t);
    else positional.Add(args[i]);
}

string bvy = positional.Count > 0 ? positional[0]
    : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Breevy", "abbreviations.bvy");
string outDir = positional.Count > 1 ? positional[1] : "private";
Directory.CreateDirectory(outDir);

var result = BreevyImporter.Import(bvy, new BreevyImportOptions { IncludeTriggers = include });
var conflicts = ConflictChecker.Check(result.Entries);
DateTime now = DateTime.Now;

var r = new StringBuilder();
void W(string line = "") => r.AppendLine(line);
static string Esc(string s) => s.Replace("|", "\\|").Replace("\r\n", "⏎").Replace("\n", "⏎").Replace("\t", "⇥");

W("# Breevy 가져오기 보고서");
W();
W($"- 원본: `{bvy}`");
W($"- 만든 시각: {now:yyyy-MM-dd HH:mm}");
W();
W("## 요약");
W();
W($"| 항목 | 개수 |");
W($"|---|---|");
W($"| **가져온 텍스트 약어** | **{result.Entries.Count}** |");
foreach (var (folder, count) in result.ExcludedFolderCounts) W($"| 제외 폴더 `{folder}` (내용 읽지 않음) | {count} |");
foreach (var g in result.Skipped.GroupBy(s => s.Reason)) W($"| 건너뜀: {ReasonText(g.Key)} | {g.Count()} |");
W($"| 지원하지 않는 매크로가 있는 약어 | {result.UnsupportedMacros.Count} |");
W($"| 앞부분 충돌 | {conflicts.PrefixConflicts.Count}쌍 |");
W($"| 키가 같고 내용이 다른 약어 | {conflicts.Duplicates.Count(d => !d.SameReplacement)}묶음 |");
W($"| 키도 내용도 같은 약어 (정리 가능) | {conflicts.Duplicates.Count(d => d.SameReplacement)}묶음 |");

W();
W("## 폴더별");
W();
W("| 폴더 | 개수 |");
W("|---|---|");
foreach (var g in result.Entries.GroupBy(e => e.Folder).OrderByDescending(g => g.Count()))
    W($"| {(g.Key.Length == 0 ? "(최상위)" : g.Key)} | {g.Count()} |");

W();
W("## 건너뛴 약어");
W();
W("비밀번호로 보이는 약어는 내용을 적지 않고 의심한 이유만 적습니다.");
W("비밀번호가 아닌 약어는 `--include \";약어1,;약어2\"` 로 다시 실행하면 가져옵니다.");
if (include.Count > 0) W($"이번 실행에서 확인 후 포함한 약어: {string.Join(", ", include.Select(t => $"`{Esc(t)}`"))}");
W();
foreach (var s in result.Skipped.Where(s => s.Trigger.Length > 0))
    W($"- [{ReasonText(s.Reason)}] `{Esc(s.Trigger)}` ({(s.Folder.Length == 0 ? "최상위" : s.Folder)})" +
      (s.Detail.Length > 0 ? $" — {s.Detail}" : ""));
int blanks = result.Skipped.Count(s => s.Trigger.Length == 0);
if (blanks > 0) W($"- [비어 있음] 약어가 비어 있는 항목 {blanks}개");

W();
W("## 앞부분 충돌 (즉시 확장에서 긴 약어를 끝까지 칠 수 없음)");
W();
foreach (var p in conflicts.PrefixConflicts) W($"- `{Esc(p.Shorter.Trigger)}` ⊂ `{Esc(p.Longer.Trigger)}`");

W();
W("## 키가 같은 약어");
W();
foreach (var d in conflicts.Duplicates)
    W($"- {(d.SameReplacement ? "내용 같음" : "**내용 다름**")}: {string.Join(", ", d.Entries.Select(e => $"`{Esc(e.Trigger)}`"))}");

W();
W("## 지원하지 않는 매크로");
W();
foreach (var u in result.UnsupportedMacros) W($"- `{Esc(u.Trigger)}`: {string.Join(", ", u.Macros.Select(m => $"`{Esc(m)}`"))}");

W();
W($"## 전체 미리보기 ({now:yyyy-MM-dd HH:mm} 기준으로 바꾼 결과)");
W();
W("| 폴더 | 약어 | 누르는 키 | 바뀐 결과 (⏎ 줄바꿈, ⇥ 탭, ▮ 커서, [키] 단축키) |");
W("|---|---|---|---|");
foreach (var e in result.Entries.OrderBy(e => e.Folder).ThenBy(e => e.Trigger))
{
    var x = MacroEngine.Expand(e.Replacement, now);
    string preview = string.Concat(x.Segments.Select(s => s switch
    {
        TextSegment t => t.Text,
        KeySegment k => $"[{k.Keys}]",
        _ => "",
    }));
    if (x.CursorBack > 0)
    {
        var si = new System.Globalization.StringInfo(preview);
        // 단축키 표시는 커서 계산에 들어가지 않으므로 글자만 있을 때만 커서를 표시
        if (!x.Segments.OfType<KeySegment>().Any() && x.CursorBack <= si.LengthInTextElements)
            preview = si.SubstringByTextElements(0, si.LengthInTextElements - x.CursorBack) + "▮" +
                      si.SubstringByTextElements(si.LengthInTextElements - x.CursorBack);
    }
    string shown = preview.Length > 60 ? preview[..60] + "…" : preview;
    W($"| {Esc(e.Folder)} | `{Esc(e.Trigger)}` | `{Esc(e.Keys)}` | {Esc(shown)} |");
}

string reportPath = Path.Combine(outDir, "import-report.md");
string jsonPath = Path.Combine(outDir, "abbreviations.json");
File.WriteAllText(reportPath, r.ToString(), new UTF8Encoding(false));
var file = new AbbreviationFile();
file.Entries.AddRange(result.Entries);
AbbreviationStore.Save(jsonPath, file);

Console.WriteLine($"가져온 약어 {result.Entries.Count}개, 건너뜀 {result.Skipped.Count}개, " +
                  $"제외 폴더 {string.Join(", ", result.ExcludedFolderCounts.Select(kv => $"{kv.Key} {kv.Value}"))}");
Console.WriteLine($"앞부분 충돌 {conflicts.PrefixConflicts.Count}쌍, 지원하지 않는 매크로 {result.UnsupportedMacros.Count}개 약어");
Console.WriteLine($"보고서: {reportPath}");
Console.WriteLine($"약어 파일: {jsonPath}");

static string ReasonText(SkipReason reason) => reason switch
{
    SkipReason.Launcher => "실행기 (MVP 이후)",
    SkipReason.SuspectedSecret => "비밀번호로 보임",
    SkipReason.Empty => "비어 있음",
    _ => reason.ToString(),
};
