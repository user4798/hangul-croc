using HangulExpander.Core.Engine;
using HangulExpander.Core.Model;
using HangulExpander.Core.Settings;

namespace HangulExpander.Core.Tests;

public class TriggerMatcherTests
{
    private static Entry E(string trigger, bool enabled = true) => new() { Trigger = trigger, Replacement = trigger, Enabled = enabled };

    private static Entry? Type(TriggerMatcher m, string keys)
    {
        Entry? last = null;
        foreach (char k in keys) last = m.Feed(k) ?? last;
        return last;
    }

    [Fact]
    public void Fires_when_trigger_is_completed()
    {
        var m = new TriggerMatcher(new[] { E(";sddate") });
        Assert.Null(m.Feed(';'));
        Assert.Equal(";sddate", Type(m, "sddate")?.Trigger);
    }

    [Fact]
    public void Hangul_trigger_fires_on_its_keys()
    {
        var m = new TriggerMatcher(new[] { E(";원패") });
        Assert.Equal(";원패", Type(m, "가나다 ;dnjsvo")?.Trigger); // 한글 모드에서 ;원패 = ;dnjsvo 키
    }

    [Fact]
    public void Longest_trigger_wins_when_both_end_together()
    {
        var m = new TriggerMatcher(new[] { E("date"), E(";date") });
        Assert.Equal(";date", Type(m, ";date")?.Trigger);
    }

    [Fact]
    public void Reset_forgets_previous_keys()
    {
        var m = new TriggerMatcher(new[] { E(";date") });
        Type(m, ";da");
        m.Reset();
        Assert.Null(Type(m, "te"));
    }

    [Fact]
    public void Disabled_entries_never_fire()
        => Assert.Null(Type(new TriggerMatcher(new[] { E(";date", enabled: false) }), ";date"));

    [Fact]
    public void Case_sensitive()
        => Assert.Null(Type(new TriggerMatcher(new[] { E("TNOW") }), "tnow"));

    [Fact]
    public void Fires_again_after_a_match()
    {
        var m = new TriggerMatcher(new[] { E(";rpip") });
        Assert.NotNull(Type(m, ";rpip"));
        Assert.NotNull(Type(m, ";rpip"));
    }
}

public class DeletePlannerTests
{
    [Theory]
    [InlineData(";xnvo", false, 5)]  // 영문 모드: 키 수
    [InlineData(";xnvo", true, 4)]   // 한글 모드 ;투패: ; 투 + 패(2키 조합 중)
    [InlineData(";gksrmf", true, 5)]
    [InlineData(";date", true, 5)]   // ;ㅇㅁㅅㄷ
    public void Backspaces(string keys, bool korean, int expected)
        => Assert.Equal(expected, DeletePlanner.Backspaces(keys, korean));

    [Fact]
    public void Visible_text_in_korean_mode()
        => Assert.Equal(";투패", DeletePlanner.VisibleText(";xnvo", true));
}

public class AppSettingsTests
{
    [Fact]
    public void Defaults_and_round_trip()
    {
        string path = Path.Combine(Path.GetTempPath(), $"he-settings-{Guid.NewGuid():N}.json");
        try
        {
            var s = AppSettings.LoadOrCreate(path); // 없으면 만든다
            Assert.True(File.Exists(path));
            Assert.True(s.UsesSlowPath("hwp.exe")); // 대소문자 무시
            Assert.False(s.UsesSlowPath("chrome.exe"));

            s.SlowPathApps.Add("Foo.exe");
            s.Save(path);
            Assert.True(AppSettings.LoadOrCreate(path).UsesSlowPath("Foo.exe"));
        }
        finally { File.Delete(path); }
    }
}
