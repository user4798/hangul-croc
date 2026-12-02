using HangulExpander.Core.Model;

namespace HangulExpander.Core.Checks;

/// <summary>누르는 키 순서가 완전히 같은 약어들.</summary>
public sealed record DuplicateGroup(string Keys, IReadOnlyList<Entry> Entries)
{
    /// <summary>내용까지 같으면 문제없음 (";date"와 ";ㅇㅁㅅㄷ" 처럼 같은 약어를 두 가지로 적은 것).</summary>
    public bool SameReplacement => Entries.Select(e => e.Replacement).Distinct().Count() == 1;
}

/// <summary>
/// 짧은 약어가 긴 약어의 앞부분과 같아서, 긴 약어를 끝까지 치기 전에 짧은 약어가 먼저 바뀌는 경우.
/// 예: ";sd" 와 ";sdate"
/// </summary>
public sealed record PrefixConflict(Entry Shorter, Entry Longer);

public sealed record ConflictReport(IReadOnlyList<DuplicateGroup> Duplicates, IReadOnlyList<PrefixConflict> PrefixConflicts)
{
    public bool HasProblems => PrefixConflicts.Count > 0 || Duplicates.Any(d => !d.SameReplacement);
}

/// <summary>켜져 있는 약어끼리 충돌을 찾는다 (등록·가져오기 때 경고용).</summary>
public static class ConflictChecker
{
    public static ConflictReport Check(IEnumerable<Entry> entries)
    {
        var active = entries.Where(e => e.Enabled && e.Trigger.Length > 0).ToList();

        var duplicates = active.GroupBy(e => e.Keys, StringComparer.Ordinal)
                               .Where(g => g.Count() > 1)
                               .Select(g => new DuplicateGroup(g.Key, g.ToList()))
                               .ToList();

        // 키 순서로 정렬하면 앞부분이 같은 약어끼리 붙어 있게 된다
        var byKeys = active.GroupBy(e => e.Keys, StringComparer.Ordinal)
                           .Select(g => g.First())
                           .OrderBy(e => e.Keys, StringComparer.Ordinal)
                           .ToList();
        var prefixes = new List<PrefixConflict>();
        for (int i = 0; i < byKeys.Count; i++)
        {
            for (int j = i + 1; j < byKeys.Count && byKeys[j].Keys.StartsWith(byKeys[i].Keys, StringComparison.Ordinal); j++)
                prefixes.Add(new PrefixConflict(byKeys[i], byKeys[j]));
        }

        return new ConflictReport(duplicates, prefixes);
    }

    /// <summary>새 약어(또는 고친 약어) 하나가 기존 약어들과 부딪히는지 (편집 창에서 저장할 때).</summary>
    public static IReadOnlyList<string> WarningsFor(Entry candidate, IEnumerable<Entry> others)
    {
        var warnings = new List<string>();
        string keys = candidate.Keys;
        foreach (var o in others.Where(o => o.Enabled && o.Id != candidate.Id && o.Trigger.Length > 0))
        {
            string ok = o.Keys;
            if (ok == keys)
                warnings.Add(o.Replacement == candidate.Replacement
                    ? $"'{o.Trigger}'와 누르는 키가 같습니다 (내용도 같음)."
                    : $"'{o.Trigger}'와 누르는 키가 같은데 내용이 다릅니다. 둘 중 하나만 동작합니다.");
            else if (ok.StartsWith(keys, StringComparison.Ordinal))
                warnings.Add($"이 약어를 치면 '{o.Trigger}'를 끝까지 칠 수 없습니다 (앞부분이 같음).");
            else if (keys.StartsWith(ok, StringComparison.Ordinal))
                warnings.Add($"'{o.Trigger}'가 먼저 바뀌어서 이 약어를 끝까지 칠 수 없습니다.");
        }
        return warnings;
    }
}
