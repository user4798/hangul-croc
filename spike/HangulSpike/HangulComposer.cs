namespace HangulSpike;

/// <summary>
/// 한글 모드에서 영문 키를 눌렀을 때 화면에 어떻게 조합되는지 계산한다 (두벌식, Windows 한글 입력기 기준).
/// 목적: 약어를 지울 때 백스페이스를 몇 번 보내야 하는지 정확히 알기 위해.
/// </summary>
public static class HangulComposer
{
    private const string Cho = "ㄱㄲㄴㄷㄸㄹㅁㅂㅃㅅㅆㅇㅈㅉㅊㅋㅌㅍㅎ";
    private const string Jung = "ㅏㅐㅑㅒㅓㅔㅕㅖㅗㅘㅙㅚㅛㅜㅝㅞㅟㅠㅡㅢㅣ";
    private static readonly string Jong = "\0ㄱㄲㄳㄴㄵㄶㄷㄹㄺㄻㄼㄽㄾㄿㅀㅁㅂㅄㅅㅆㅇㅈㅊㅋㅌㅍㅎ";

    private static readonly Dictionary<char, char> KeyToJamo = BuildKeyMap();

    private static readonly Dictionary<(char, char), char> VowelPairs = new()
    {
        [('ㅗ', 'ㅏ')] = 'ㅘ', [('ㅗ', 'ㅐ')] = 'ㅙ', [('ㅗ', 'ㅣ')] = 'ㅚ',
        [('ㅜ', 'ㅓ')] = 'ㅝ', [('ㅜ', 'ㅔ')] = 'ㅞ', [('ㅜ', 'ㅣ')] = 'ㅟ',
        [('ㅡ', 'ㅣ')] = 'ㅢ',
    };

    private static readonly Dictionary<(char, char), char> FinalPairs = new()
    {
        [('ㄱ', 'ㅅ')] = 'ㄳ', [('ㄴ', 'ㅈ')] = 'ㄵ', [('ㄴ', 'ㅎ')] = 'ㄶ',
        [('ㄹ', 'ㄱ')] = 'ㄺ', [('ㄹ', 'ㅁ')] = 'ㄻ', [('ㄹ', 'ㅂ')] = 'ㄼ',
        [('ㄹ', 'ㅅ')] = 'ㄽ', [('ㄹ', 'ㅌ')] = 'ㄾ', [('ㄹ', 'ㅍ')] = 'ㄿ',
        [('ㄹ', 'ㅎ')] = 'ㅀ', [('ㅂ', 'ㅅ')] = 'ㅄ',
    };

    private static readonly Dictionary<char, (char First, char Second)> FinalSplit =
        FinalPairs.ToDictionary(kv => kv.Value, kv => kv.Key);

    private static Dictionary<char, char> BuildKeyMap()
    {
        const string keys = "qwertyuiopasdfghjklzxcvbnmQWERTOP";
        const string jamo = "ㅂㅈㄷㄱㅅㅛㅕㅑㅐㅔㅁㄴㅇㄹㅎㅗㅓㅏㅣㅋㅌㅊㅍㅠㅜㅡㅃㅉㄸㄲㅆㅒㅖ";
        var map = new Dictionary<char, char>();
        for (int i = 0; i < keys.Length; i++) map[keys[i]] = jamo[i];
        return map;
    }

    private static bool TryJamo(char key, out char jamo)
    {
        if (KeyToJamo.TryGetValue(key, out jamo)) return true;
        // Shift+A 등 쌍자음이 없는 대문자는 소문자와 같은 자모
        return char.IsUpper(key) && KeyToJamo.TryGetValue(char.ToLowerInvariant(key), out jamo);
    }

    private static bool IsVowel(char j) => Jung.Contains(j);
    private static bool CanBeFinal(char j) => Jong.IndexOf(j) > 0;

    private sealed class Syllable
    {
        public char? Cho;
        public char? Jung;
        public char? Jong;
        public int Keys;

        public string Render()
        {
            if (Cho is { } c && Jung is { } v)
            {
                int jongIdx = Jong is { } f ? HangulComposer.Jong.IndexOf(f) : 0;
                return ((char)(0xAC00 + (HangulComposer.Cho.IndexOf(c) * 21 + HangulComposer.Jung.IndexOf(v)) * 28 + jongIdx)).ToString();
            }
            return (Cho ?? Jung)?.ToString() ?? "";
        }
    }

    /// <summary>
    /// 한글로 적은 약어를 두벌식 키 순서로 바꾼다. 예: ";한글" → ";gksrmf", ";ㅇㅁㅅㄷ" → ";date".
    /// 한글이 아닌 글자는 그대로 둔다.
    /// </summary>
    public static string ToKeys(string text)
    {
        var jamoToKey = new Dictionary<char, char>();
        foreach (var (key, jamo) in KeyToJamo)
            if (!jamoToKey.ContainsKey(jamo) || char.IsLower(key)) jamoToKey[jamo] = key;

        var sb = new System.Text.StringBuilder();
        void AddJamo(char j)
        {
            if (jamoToKey.TryGetValue(j, out char k)) { sb.Append(k); return; }
            var pair = VowelPairs.FirstOrDefault(kv => kv.Value == j).Key;
            if (pair == default) pair = FinalPairs.FirstOrDefault(kv => kv.Value == j).Key;
            if (pair != default) { AddJamo(pair.Item1); AddJamo(pair.Item2); }
            else sb.Append(j);
        }

        foreach (char ch in text)
        {
            if (ch is >= '가' and <= '힣')
            {
                int code = ch - 0xAC00;
                AddJamo(Cho[code / (21 * 28)]);
                AddJamo(Jung[code % (21 * 28) / 28]);
                if (code % 28 != 0) AddJamo(Jong[code % 28]);
            }
            else AddJamo(ch);
        }
        return sb.ToString();
    }

    /// <summary>키 순서를 한글 모드로 쳤을 때의 화면 상태.</summary>
    public static ScreenModel Compose(string keys)
    {
        var committed = new List<string>();
        Syllable? cur = null;

        void Commit()
        {
            if (cur != null) committed.Add(cur.Render());
            cur = null;
        }

        foreach (char k in keys)
        {
            if (!TryJamo(k, out char j))
            {
                Commit();
                committed.Add(k.ToString());
                continue;
            }

            if (!IsVowel(j))
            {
                if (cur == null) cur = new Syllable { Cho = j, Keys = 1 };
                else if (cur.Jung == null) { Commit(); cur = new Syllable { Cho = j, Keys = 1 }; }
                else if (cur.Jong == null)
                {
                    if (cur.Cho != null && CanBeFinal(j)) { cur.Jong = j; cur.Keys++; }
                    else { Commit(); cur = new Syllable { Cho = j, Keys = 1 }; }
                }
                else if (FinalPairs.TryGetValue((cur.Jong.Value, j), out char cj)) { cur.Jong = cj; cur.Keys++; }
                else { Commit(); cur = new Syllable { Cho = j, Keys = 1 }; }
            }
            else
            {
                if (cur == null) cur = new Syllable { Jung = j, Keys = 1 };
                else if (cur.Jung == null) { cur.Jung = j; cur.Keys++; }
                else if (cur.Jong == null)
                {
                    if (VowelPairs.TryGetValue((cur.Jung.Value, j), out char cv)) { cur.Jung = cv; cur.Keys++; }
                    else { Commit(); cur = new Syllable { Jung = j, Keys = 1 }; }
                }
                else
                {
                    // 받침이 다음 글자의 첫소리로 넘어감 (예: 강+ㅏ → 가아, 닭+ㅏ → 달가)
                    char moved;
                    if (FinalSplit.TryGetValue(cur.Jong.Value, out var parts)) { cur.Jong = parts.First; moved = parts.Second; }
                    else { moved = cur.Jong.Value; cur.Jong = null; }
                    cur.Keys--;
                    Commit();
                    cur = new Syllable { Cho = moved, Jung = j, Keys = 2 };
                }
            }
        }

        string text = string.Concat(committed) + (cur?.Render() ?? "");
        return new ScreenModel(text, committed.Count, cur?.Keys ?? 0);
    }
}

/// <summary>화면 상태: 확정된 글자 수와, 조합 중인 마지막 글자를 만든 키 수.</summary>
public sealed record ScreenModel(string Text, int CommittedCount, int ComposingKeys)
{
    public bool HasComposing => ComposingKeys > 0;

    /// <summary>조합 중인 상태 그대로 지울 때: 조합 중인 글자는 키 하나씩 지워진다.</summary>
    public int BackspacesWhileComposing => CommittedCount + ComposingKeys;

    /// <summary>조합을 확정한 뒤 지울 때: 모든 글자가 한 번에 하나씩 지워진다.</summary>
    public int BackspacesAfterCommit => CommittedCount + (HasComposing ? 1 : 0);
}
