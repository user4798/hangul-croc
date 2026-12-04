using HangulExpander.Core.Macros;

namespace HangulExpander.Core.Tests;

public class MacroEngineTests
{
    private static readonly DateTime Sat = new(2026, 11, 14, 15, 30, 5); // 토요일

    private static string Text(string replacement, DateTime? now = null)
        => MacroEngine.Expand(replacement, now ?? Sat).PlainText;

    [Theory]
    [InlineData("%y%m%d%a ", "261114토 ")]
    [InlineData("%y%m%d ", "261114 ")]
    [InlineData("%Y-%m-%d (%a) ", "2026-11-14 (토) ")]
    [InlineData("%Y-%m-%d (%a) %(Hour24):%(Minute)", "2026-11-14 (토) 15:30")]
    [InlineData("%H:%M", "15:30")]
    [InlineData("%(Hour24):%(Minute) ", "15:30 ")]
    [InlineData("🍊오늘할일 - %(YearShort).%(Month).%(Day)(%(WeekdayNameShort))🍊", "🍊오늘할일 - 26.11.14(토)🍊")]
    public void Date_and_time_codes(string replacement, string expected) => Assert.Equal(expected, Text(replacement));

    [Theory]
    [InlineData("%y%m%(AddDays 1)%d ", "261115 ")]
    [InlineData("%y%m%(AddDays 1)%d (%a) ", "261115 (일) ")]
    [InlineData("%Y-%m-%(SubtractDays 1)%d", "2026-11-13")]
    [InlineData("%y%m%(AddDays 7)%d", "261121")]
    public void Day_shift_applies_to_the_whole_text(string replacement, string expected)
        => Assert.Equal(expected, Text(replacement));

    [Fact]
    public void Day_shift_crosses_month_end_for_every_date_code()
    {
        // 위치와 상관없이 모든 날짜에 적용 → 월이 바뀌어도 올바름
        Assert.Equal("261201", Text("%y%m%(AddDays 1)%d", new DateTime(2026, 11, 30)));
    }

    [Fact]
    public void Cursor_is_counted_back_from_the_end()
    {
        var e = MacroEngine.Expand("### 제목\n%(cursor)\n= = =", Sat);
        Assert.Equal("### 제목\n\n= = =", e.PlainText);
        Assert.Equal(6, e.CursorBack); // "\n= = =" = 줄바꿈 1 + 5글자
    }

    [Fact]
    public void Emoji_counts_as_one_caret_step()
        => Assert.Equal(2, MacroEngine.Expand("%(cursor)❤️🍒", Sat).CursorBack);

    [Fact]
    public void Bold_macro_becomes_ctrl_b_key()
    {
        var e = MacroEngine.Expand("%(B)이번주할일%(B)", Sat);
        Assert.Collection(e.Segments,
            s => Assert.Equal(new KeySegment("Ctrl+B"), s),
            s => Assert.Equal(new TextSegment("이번주할일"), s),
            s => Assert.Equal(new KeySegment("Ctrl+B"), s));
    }

    [Theory]
    [InlineData("100%", "100%")]
    [InlineData("50%% 할인", "50% 할인")]
    [InlineData("%(Foo) 그대로", "%(Foo) 그대로")]
    [InlineData("%Q 그대로", "%Q 그대로")]
    public void Unknown_or_plain_percent_stays_as_text(string replacement, string expected)
        => Assert.Equal(expected, Text(replacement));

    [Fact]
    public void Unsupported_macros_are_reported()
    {
        var found = MacroEngine.FindUnsupported("%(Launch \"C:\\a.exe\") %Q %y %(cursor) %(AddDays 1) %(clipboard)");
        Assert.Equal(3, found.Count);
        Assert.StartsWith("%(Launch", found[0]);
        Assert.Equal("%Q", found[1]);
        Assert.Equal("%(clipboard)", found[2]);
    }

    [Fact]
    public void Display_tokens_merge_a_date_into_one_chip()
    {
        var t = MacroEngine.TokenizeForDisplay("이번주할일 %y%m%d(%a) 끝", Sat);
        Assert.Collection(t,
            x => Assert.Equal(new TextToken("이번주할일 "), x),
            x => Assert.Equal(new DateToken("%y%m%d(%a)", "261114(토)"), x),
            x => Assert.Equal(new TextToken(" 끝"), x));
    }

    [Fact]
    public void Display_tokens_keep_keys_cursor_and_shift()
    {
        var t = MacroEngine.TokenizeForDisplay("%(B)할일%(B) %(AddDays 1)%Y-%m-%d%(cursor)", Sat);
        Assert.Contains(new KeyToken("%(B)", "Ctrl+B"), t);
        Assert.Contains(new DayShiftToken("%(AddDays 1)", 1), t);
        Assert.Contains(new DateToken("%Y-%m-%d", "2026-11-15"), t);
        Assert.IsType<CursorToken>(t[^1]);
    }

    [Fact]
    public void Newlines_are_normalized()
        => Assert.Equal("a\nb", Text("a\r\nb"));

    [Fact]
    public void Korean_date_and_ampm_time_macros()
    {
        var fri = new DateTime(2026, 12, 4, 9, 53, 0);
        Assert.Equal("2026년 12월 4일(금)", MacroEngine.Expand("%Y년 %(MonthNoZero)월 %(DayNoZero)일(%a)", fri).PlainText);
        Assert.Equal("오전 9시 53분", MacroEngine.Expand("%(AmPm) %(Hour12)시 %M분", fri).PlainText);
    }
}
