using HangulExpander.Core.Checks;
using HangulExpander.Core.Import;
using HangulExpander.Core.Model;
using HangulExpander.Core.Storage;

namespace HangulExpander.Core.Tests;

public class StorageTests
{
    [Fact]
    public void Save_and_load_keeps_korean_readable()
    {
        string path = Path.Combine(Path.GetTempPath(), $"he-test-{Guid.NewGuid():N}.json");
        try
        {
            var file = new AbbreviationFile();
            file.Entries.Add(new Entry { Folder = "dates", Trigger = ";ㄴㅇㅇㅁㅅㄷ", Replacement = "%y%m%d(%a) 🍒" });
            AbbreviationStore.Save(path, file);

            string json = File.ReadAllText(path);
            Assert.Contains(";ㄴㅇㅇㅁㅅㄷ", json); // \uXXXX 로 바뀌지 않음
            Assert.Contains("🍒", json);
            Assert.DoesNotContain("\"keys\"", json); // 계산값은 저장하지 않음

            var loaded = AbbreviationStore.Load(path);
            Assert.Single(loaded.Entries);
            Assert.Equal(";sddate", loaded.Entries[0].Keys);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void Save_with_backup_keeps_only_recent_copies()
    {
        string dir = Path.Combine(Path.GetTempPath(), $"he-backup-{Guid.NewGuid():N}");
        string path = Path.Combine(dir, "abbreviations.json");
        try
        {
            var file = new AbbreviationFile();
            for (int i = 0; i < 5; i++)
            {
                file.Entries.Add(new Entry { Trigger = $";t{i}", Replacement = "x" });
                AbbreviationStore.SaveWithBackup(path, file, keep: 3);
                Thread.Sleep(5); // 백업 파일 이름(시각)이 겹치지 않게
            }
            var backups = Directory.GetFiles(Path.Combine(dir, "backups"));
            Assert.Equal(3, backups.Length);                         // 최근 3개만
            Assert.Equal(5, AbbreviationStore.Load(path).Entries.Count); // 본 파일은 최신
        }
        finally { Directory.Delete(dir, recursive: true); }
    }

    [Fact]
    public void Empty_folders_are_kept()
    {
        var file = new AbbreviationFile { Folders = { "빈폴더" } };
        file.Entries.Add(new Entry { Folder = "dates", Trigger = ";d", Replacement = "x" });
        file.Entries.Add(new Entry { Folder = "", Trigger = ";e", Replacement = "x" });
        Assert.Equal(new[] { "dates", "빈폴더" }, file.AllFolders());
    }

    [Fact]
    public void Missing_file_loads_as_empty()
        => Assert.Empty(AbbreviationStore.Load(Path.Combine(Path.GetTempPath(), "없는파일.json")).Entries);
}

public class BreevyImporterTests
{
    // 실제 .bvy 구조를 줄인 예시 (내용은 가짜)
    private const string Sample = """
        <Breevy n="All Abbreviations / Folders" t="0" d="0" w="0" m="1">
          <f n="dates" t="0" d="0" w="0">
            <a a=";sddate" d="오늘" e="%y%m%d(%a) " c="2" t="3" x="011107e0161b2d" y="0b0e07ea0f1e00"/>
            <a a=";sd" d="%Y-%m-%(AddDays 1)%d" e="%Y-%m-%(AddDays 1)%d" c="1" t="3"/>
          </f>
          <f n="1Personal" t="0" d="0" w="0">
            <a a=";qlqjs" d="(;비번)" e="xptmxmqlqjs" c="2" t="3"/>
            <a a=";apah" d="" e="&#9;- (메모) _ _ _" c="2" t="3"/>
            <a a=";;lin" d="" e="%(Launch &quot;C:\x.exe&quot;)" c="1" t="3"/>
          </f>
          <f n="pws" t="0" d="0" w="0">
            <a a=";secret" d="" e="REAL-SECRET-VALUE" c="1" t="3"/>
          </f>
          <f n="Typo AutoCorrections" t="0" d="0" w="0">
            <a a="teh" d="the" e="the" c="2" t="5"/>
          </f>
          <f n="Launcher" t="0" d="0" w="0">
            <w a=";;gocal" d="go calendar" u="http://calendar.google.com" c="1" t="3"/>
          </f>
          <a a=";pw2" d="" e="Abc123!xyz" c="1" t="3"/>
        </Breevy>
        """;

    private readonly BreevyImportResult _r = BreevyImporter.ImportXml(Sample);

    [Fact]
    public void Imports_only_own_text_entries()
        => Assert.Equal(new[] { ";sddate", ";sd", ";apah" }, _r.Entries.Select(e => e.Trigger));

    [Fact]
    public void Keeps_folder_dates_and_tab()
    {
        var e = _r.Entries.Single(x => x.Trigger == ";sddate");
        Assert.Equal("dates", e.Folder);
        Assert.Equal(new DateTime(2016, 1, 17, 22, 27, 45), e.Created);
        Assert.Equal("\t- (메모) _ _ _", _r.Entries.Single(x => x.Trigger == ";apah").Replacement);
    }

    [Fact]
    public void Description_copied_from_replacement_is_dropped()
        => Assert.Equal("", _r.Entries.Single(x => x.Trigger == ";sd").Description);

    [Fact]
    public void Excluded_folders_are_only_counted()
    {
        Assert.Equal(1, _r.ExcludedFolderCounts["pws"]);
        Assert.Equal(1, _r.ExcludedFolderCounts["Typo AutoCorrections"]);
        Assert.DoesNotContain(_r.Skipped, s => s.Trigger == ";secret");
    }

    [Fact]
    public void Secrets_and_launchers_are_skipped_without_content()
    {
        Assert.Contains(_r.Skipped, s => s.Trigger == ";qlqjs" && s.Reason == SkipReason.SuspectedSecret); // 테스트비번
        Assert.Contains(_r.Skipped, s => s.Trigger == ";pw2" && s.Reason == SkipReason.SuspectedSecret);
        Assert.Contains(_r.Skipped, s => s.Trigger == ";;lin" && s.Reason == SkipReason.Launcher);
        Assert.Contains(_r.Skipped, s => s.Trigger == ";;gocal" && s.Reason == SkipReason.Launcher);
    }

    [Theory]
    [InlineData("261114", false)]
    [InlineData(" ── ", false)]
    [InlineData("@gmail.com", false)]
    [InlineData("https://www.youtube.com/embed/", false)]
    [InlineData("hong.gil2026@example.com", false)]   // 이메일은 비밀번호로 보지 않음
    [InlineData("www.example2.co.kr/a?b=1", false)]
    [InlineData("1234$$PW1", true)]
    [InlineData("Sample7#Value", true)]
    public void Secret_detection(string replacement, bool secret)
        => Assert.Equal(secret, BreevyImporter.LooksLikeSecret(";x", replacement, ""));
}

public class ConflictCheckerTests
{
    private static Entry E(string trigger, string replacement = "x") => new() { Trigger = trigger, Replacement = replacement };

    [Fact]
    public void Finds_prefix_conflicts()
    {
        var r = ConflictChecker.Check(new[] { E(";sd"), E(";sdate"), E(";sddate"), E(";ttt"), E(";ttta"), E(";apah") });
        var pairs = r.PrefixConflicts.Select(p => (p.Shorter.Trigger, p.Longer.Trigger)).ToList();
        Assert.Contains((";sd", ";sdate"), pairs);
        Assert.Contains((";sd", ";sddate"), pairs);
        Assert.Contains((";ttt", ";ttta"), pairs);
        Assert.Equal(3, pairs.Count);
        Assert.True(r.HasProblems);
    }

    [Fact]
    public void Same_keys_with_same_content_is_not_a_problem()
    {
        var r = ConflictChecker.Check(new[] { E(";date", "%Y"), E(";ㅇㅁㅅㄷ", "%Y") });
        Assert.Single(r.Duplicates);
        Assert.True(r.Duplicates[0].SameReplacement);
        Assert.False(r.HasProblems);
    }

    [Fact]
    public void Disabled_entries_are_ignored()
    {
        var off = E(";sd");
        off.Enabled = false;
        Assert.Empty(ConflictChecker.Check(new[] { off, E(";sdate") }).PrefixConflicts);
    }

    [Fact]
    public void Warnings_for_a_new_entry()
    {
        var existing = new[] { E(";sdate"), E(";원패", "a") };
        Assert.Single(ConflictChecker.WarningsFor(E(";sd"), existing));
        Assert.Contains("내용이 다릅니다", ConflictChecker.WarningsFor(E(";dnjsvo", "b"), existing)[0]);
    }
}

public class StarterAbbreviationsTests
{
    [Fact]
    public void EnsureExists_creates_sample_entries_only_when_missing()
    {
        string dir = Path.Combine(Path.GetTempPath(), "hangul-expander-starter-" + Guid.NewGuid().ToString("N"));
        string path = Path.Combine(dir, "abbreviations.json");
        try
        {
            Assert.True(StarterAbbreviations.EnsureExists(path));
            Assert.True(File.Exists(path));

            var loaded = AbbreviationStore.Load(path);
            Assert.Equal(4, loaded.Entries.Count);
            Assert.Contains(loaded.Entries, e => e.Trigger == ";오늘");
            Assert.Contains(loaded.Entries, e => e.Trigger == ";주소");
            Assert.False(ConflictChecker.Check(loaded.Entries).HasProblems);

            // 이미 파일이 있으면 덮어쓰지 않고 false 반환
            Assert.False(StarterAbbreviations.EnsureExists(path));
        }
        finally
        {
            if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
        }
    }
}
