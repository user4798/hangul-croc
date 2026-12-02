using HangulExpander.Core.Hangul;

namespace HangulExpander.Core.Engine;

/// <summary>
/// 빠른 길에서 약어를 지울 백스페이스 수를 정한다 (3단계에서 검증한 "조합 계산" 방식).
/// - 영문 모드: 누른 키 수
/// - 한글 모드: 확정된 글자는 1번씩, 조합 중인 마지막 글자는 그 글자를 만든 키 수만큼
///   (Windows 한글 입력기는 조합 중인 글자를 자모 하나씩 지운다)
/// </summary>
public static class DeletePlanner
{
    public static int Backspaces(string keys, bool koreanMode)
        => koreanMode ? HangulKeys.Compose(keys).BackspacesWhileComposing : keys.Length;

    /// <summary>화면에 보이는 약어 (느린 길에서 화면 확인 후 찾을 글자).</summary>
    public static string VisibleText(string keys, bool koreanMode)
        => koreanMode ? HangulKeys.Compose(keys).Text : keys;
}
