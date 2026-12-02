using HangulExpander.Core.Model;

namespace HangulExpander.Core.Storage;

/// <summary>
/// 최초 실행 시 약어 파일이 없을 때 기본 예시 약어 4개를 만들어 준다.
/// </summary>
public static class StarterAbbreviations
{
    public const string SampleFolder = "예시";

    public static AbbreviationFile Create(DateTime? now = null)
    {
        DateTime ts = now ?? DateTime.Now;
        return new AbbreviationFile
        {
            Version = 1,
            Folders = new List<string> { SampleFolder },
            Entries = new List<Entry>
            {
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";날짜",
                    Replacement = "%Y-%m-%d(%a) ",
                    Description = "오늘 날짜 (한글·영문 모드 모두 동작)",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";시간",
                    Replacement = "%H:%M",
                    Description = "현재 시각 (24시간제)",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";인사",
                    Replacement = "안녕하세요, 반갑습니다!",
                    Description = "자주 쓰는 인사말",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";메모",
                    Replacement = "- [%y%m%d] %(cursor)",
                    Description = "날짜가 붙은 메모 (커서가 끝으로 이동)",
                    Created = ts,
                    Modified = ts,
                },
            },
        };
    }

    /// <summary>
    /// 약어 파일이 없으면 예시 약어 파일을 새로 만들고 true(최초 실행)를 돌려준다.
    /// 이미 파일이 있으면 건드리지 않고 false를 돌려준다.
    /// </summary>
    public static bool EnsureExists(string path)
    {
        if (File.Exists(path)) return false;
        AbbreviationStore.Save(path, Create());
        return true;
    }
}
