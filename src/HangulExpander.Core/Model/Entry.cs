using System.Text.Json.Serialization;
using HangulExpander.Core.Hangul;

namespace HangulExpander.Core.Model;

/// <summary>약어 하나.</summary>
public sealed class Entry
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");

    /// <summary>폴더 이름 (예: "dates"). 빈 문자열이면 최상위.</summary>
    public string Folder { get; set; } = "";

    /// <summary>사용자가 적은 약어 그대로 (영문이든 한글이든). 예: ";ㄴㅇㅇㅁㅅㄷ"</summary>
    public string Trigger { get; set; } = "";

    /// <summary>바뀔 내용. Breevy 매크로 문법을 그대로 쓴다 (예: "%y%m%d(%a) ").</summary>
    public string Replacement { get; set; } = "";

    public string Description { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public DateTime Created { get; set; } = DateTime.Now;
    public DateTime Modified { get; set; } = DateTime.Now;

    /// <summary>인식용 키 순서 (한글 약어는 두벌식 키로 바꿈). 저장하지 않고 매번 계산한다.</summary>
    [JsonIgnore]
    public string Keys => HangulKeys.ToKeys(Trigger);

    /// <summary>화면 읽기 프로그램·목록 표시용.</summary>
    public override string ToString() => Trigger;
}

/// <summary>약어 파일 전체. 두 PC가 클라우드 폴더로 공유한다.</summary>
public sealed class AbbreviationFile
{
    public int Version { get; set; } = 1;

    /// <summary>폴더 목록 (약어가 하나도 없는 빈 폴더도 남기기 위해).</summary>
    public List<string> Folders { get; set; } = new();

    public List<Entry> Entries { get; set; } = new();

    /// <summary>빈 폴더와 약어에 쓰인 폴더를 합친 전체 폴더 (이름순, 최상위 "" 제외).</summary>
    public IReadOnlyList<string> AllFolders() =>
        Folders.Concat(Entries.Select(e => e.Folder))
               .Where(f => f.Length > 0)
               .Distinct(StringComparer.Ordinal)
               .OrderBy(f => f, StringComparer.OrdinalIgnoreCase) // 숫자 → 영문 → 한글 (Breevy와 같은 순서)
               .ToList();
}
