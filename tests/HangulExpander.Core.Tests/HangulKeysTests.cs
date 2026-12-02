using HangulExpander.Core.Hangul;

namespace HangulExpander.Core.Tests;

public class HangulKeysTests
{
    [Theory]
    [InlineData(";원패", ";dnjsvo")]
    [InlineData(";한글", ";gksrmf")]
    [InlineData(";투패", ";xnvo")]
    [InlineData(";ㅇㅁㅅㄷ", ";date")]
    [InlineData(";ㄴㅇㅇㅁㅅㄷ", ";sddate")]
    [InlineData(";닭", ";ekfr")]     // 겹받침 ㄺ = ㄹ+ㄱ
    [InlineData("과", "rhk")]         // 겹모음 ㅘ = ㅗ+ㅏ
    [InlineData("까", "Rk")]          // 쌍자음은 Shift
    [InlineData(";date", ";date")]   // 영문은 그대로
    [InlineData("🍒;", "🍒;")]
    public void ToKeys_converts_hangul_to_dubeolsik_keys(string written, string keys)
        => Assert.Equal(keys, HangulKeys.ToKeys(written));

    [Theory]
    // 키 순서, 한글 모드 화면, 조합 중 지우기 횟수, 화면 글자 수
    [InlineData(";gksrmf", ";한글", 5, 3)]     // 한 + 글(ㄱㅡㄹ 3키 조합 중)
    [InlineData(";dnjsvo", ";원패", 4, 3)]
    [InlineData(";dlstk", ";인사", 4, 3)]      // ㄴㅅ는 겹받침이 아님
    [InlineData("rkdk", "가아", 3, 2)]         // 강 + ㅏ → 받침이 다음 글자로
    [InlineData("ekfrk", "달가", 3, 2)]        // 닭 + ㅏ → 겹받침이 나뉨
    [InlineData("rhk", "과", 3, 1)]
    [InlineData(";;cpfl", ";;체리", 5, 4)]
    [InlineData(";date", ";ㅇㅁㅅㄷ", 5, 5)]   // 자음만 이어지면 각각 따로
    [InlineData("Rk", "까", 2, 1)]
    public void Compose_predicts_screen_in_korean_mode(string keys, string screen, int whileComposing, int visible)
    {
        var m = HangulKeys.Compose(keys);
        Assert.Equal(screen, m.Text);
        Assert.Equal(whileComposing, m.BackspacesWhileComposing);
        Assert.Equal(visible, m.VisibleChars);
    }

    [Theory]
    [InlineData(";원패")]
    [InlineData(";한글")]
    [InlineData(";ㅇㅇㅁㅅㄷ")]
    public void Typing_the_keys_of_a_hangul_trigger_shows_the_trigger(string written)
        => Assert.Equal(written, HangulKeys.Compose(HangulKeys.ToKeys(written)).Text);
}
