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
                    Trigger = ";오늘",
                    Replacement = "%Y년 %(MonthNoZero)월 %(DayNoZero)일(%a)",
                    Description = "오늘 날짜 (예: 2026년 12월 4일(금))",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";인사",
                    Replacement = "안녕하세요. ",
                    Description = "자주 쓰는 인사말",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";시간",
                    Replacement = "%(AmPm) %(Hour12)시 %M분",
                    Description = "현재 시각 (예: 오전 9시 53분)",
                    Created = ts,
                    Modified = ts,
                },
                new()
                {
                    Folder = SampleFolder,
                    Trigger = ";주소",
                    Replacement = "서울특별시 중구 서소문로 124 시티스퀘어 빌딩 서소문 2청사 2층 000호",
                    Description = "자주 입력하는 주소 예시 (본인 주소로 수정해 보세요)",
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
