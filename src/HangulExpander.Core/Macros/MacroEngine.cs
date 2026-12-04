using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace HangulExpander.Core.Macros;

/// <summary>바꿀 내용의 한 조각: 글자 또는 단축키.</summary>
public abstract record Segment;

/// <summary>입력할 글자. 줄바꿈은 "\n", 탭은 "\t"로 들어 있다.</summary>
public sealed record TextSegment(string Text) : Segment;

/// <summary>누를 단축키. 예: "Ctrl+B"</summary>
public sealed record KeySegment(string Keys) : Segment;

/// <summary>
/// 매크로를 풀어낸 결과.
/// <see cref="CursorBack"/>: 다 넣은 뒤 커서를 왼쪽으로 몇 칸 옮길지 (%(cursor) 위치).
/// </summary>
public sealed record Expansion(IReadOnlyList<Segment> Segments, int CursorBack)
{
    /// <summary>단축키를 뺀 글자만 이어 붙인 것 (시험·미리보기용).</summary>
    public string PlainText => string.Concat(Segments.OfType<TextSegment>().Select(t => t.Text));
}

/// <summary>
/// Breevy 매크로 문법을 해석한다. MVP는 실제로 쓰고 있는 매크로만 지원한다.
///
/// 날짜·시간: %Y(2026) %y(26) %m(11) %d(14) %a(토) %H(15) %M(30) %S(05)
///            %(Year) %(YearShort) %(Month) %(Day) %(WeekdayName) %(WeekdayNameShort)
///            %(Hour24) %(Minute) %(Second)
/// 날짜 계산: %(AddDays n) %(SubtractDays n) — 같은 내용 안의 모든 날짜에 적용한다
/// 커서:      %(cursor)
/// 단축키:    %(B) %(I) %(U) = Ctrl+B / Ctrl+I / Ctrl+U
/// 기타:      %% = %
/// 지원하지 않는 매크로는 그대로 글자로 넣고 <see cref="FindUnsupported"/>로 알려 준다.
/// </summary>
public static class MacroEngine
{
    private static readonly CultureInfo Korean = CultureInfo.GetCultureInfo("ko-KR");
    // 이름에 숫자가 들어갈 수 있다: %(Hour24)
    private static readonly Regex Paren = new(@"\G%\(([A-Za-z][A-Za-z0-9]*)((?:\s+[^)]*)?)\)", RegexOptions.Compiled);
    private static readonly Regex DayShift = new(@"%\((AddDays|SubtractDays)\s+(-?\d+)\s*\)", RegexOptions.Compiled | RegexOptions.IgnoreCase);

    private static readonly Dictionary<char, string> LetterCodes = new()
    {
        ['Y'] = "yyyy", ['y'] = "yy", ['m'] = "MM", ['d'] = "dd",
        ['a'] = "ddd", ['H'] = "HH", ['M'] = "mm", ['S'] = "ss",
        ['p'] = "tt",
    };

    private static readonly Dictionary<string, string> NamedDateCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Year"] = "yyyy", ["YearShort"] = "yy", ["Month"] = "MM", ["MonthNoZero"] = "%M", ["Day"] = "dd", ["DayNoZero"] = "%d",
        ["WeekdayName"] = "dddd", ["WeekdayNameShort"] = "ddd",
        ["AmPm"] = "tt", ["Hour24"] = "HH", ["Hour12"] = "%h", ["Minute"] = "mm", ["MinuteNoZero"] = "%m", ["Second"] = "ss",
    };

    private static readonly Dictionary<string, string> KeyMacros = new(StringComparer.Ordinal)
    {
        ["B"] = "Ctrl+B", ["I"] = "Ctrl+I", ["U"] = "Ctrl+U",
    };

    public static Expansion Expand(string replacement, DateTime now)
    {
        var segments = new List<Segment>();
        var text = new StringBuilder();
        int? cursorAt = null; // 커서 위치 = 그 앞까지 넣은 글자(텍스트 요소) 수
        int written = 0;

        void FlushText()
        {
            if (text.Length == 0) return;
            string t = text.ToString().Replace("\r\n", "\n");
            segments.Add(new TextSegment(t));
            written += CaretSteps(t);
            text.Clear();
        }

        foreach (var token in Tokenize(replacement, now))
        {
            switch (token)
            {
                case TextToken t: text.Append(t.Text); break;
                case DateToken d: text.Append(d.Value); break;
                case UnknownToken u: text.Append(u.Raw); break; // 지원하지 않음 → 글자 그대로
                case KeyToken k: FlushText(); segments.Add(new KeySegment(k.Keys)); break;
                case CursorToken: FlushText(); cursorAt = written; break;
                case DayShiftToken: break; // 이미 날짜에 반영됨
            }
        }
        FlushText();

        int cursorBack = cursorAt is { } at ? written - at : 0;
        return new Expansion(segments, cursorBack);
    }

    /// <summary>
    /// 바뀔 내용을 글자와 매크로 조각으로 나눈다 (편집 화면의 칩 미리보기, 바꾸기 모두 이것을 쓴다).
    /// 날짜 조각의 Value는 <paramref name="now"/>에 날짜 계산까지 적용한 값.
    /// </summary>
    public static IReadOnlyList<MacroToken> Tokenize(string replacement, DateTime now)
    {
        DateTime date = now.AddDays(TotalDayShift(replacement));
        var tokens = new List<MacroToken>();
        var text = new StringBuilder();

        void FlushText()
        {
            if (text.Length == 0) return;
            tokens.Add(new TextToken(text.ToString()));
            text.Clear();
        }
        void Add(MacroToken t) { FlushText(); tokens.Add(t); }

        for (int i = 0; i < replacement.Length; i++)
        {
            char c = replacement[i];
            if (c != '%' || i + 1 >= replacement.Length) { text.Append(c); continue; }

            char next = replacement[i + 1];
            if (next == '%') { text.Append('%'); i++; continue; }

            if (next == '(')
            {
                Match m = Paren.Match(replacement, i);
                if (!m.Success) { text.Append(c); continue; }
                string name = m.Groups[1].Value;

                if (name.Equals("cursor", StringComparison.OrdinalIgnoreCase)) Add(new CursorToken(m.Value));
                else if (KeyMacros.TryGetValue(name, out string? keys)) Add(new KeyToken(m.Value, keys));
                else if (DayShift.Match(m.Value) is { Success: true } shift)
                {
                    int n = int.Parse(shift.Groups[2].Value, CultureInfo.InvariantCulture);
                    Add(new DayShiftToken(m.Value, shift.Groups[1].Value.Equals("AddDays", StringComparison.OrdinalIgnoreCase) ? n : -n));
                }
                else if (NamedDateCodes.TryGetValue(name, out string? fmt)) Add(new DateToken(m.Value, date.ToString(fmt, Korean)));
                else Add(new UnknownToken(m.Value));
                i += m.Length - 1;
                continue;
            }

            if (LetterCodes.TryGetValue(next, out string? letterFmt))
            {
                Add(new DateToken("%" + next, date.ToString(letterFmt, Korean)));
                i++;
                continue;
            }
            if (char.IsAsciiLetter(next))
            {
                Add(new UnknownToken("%" + next));
                i++;
                continue;
            }

            text.Append(c); // "100%" 처럼 매크로가 아닌 % 는 그대로
        }
        FlushText();
        return tokens;
    }

    /// <summary>
    /// 화면 표시용: 이어진 날짜 조각을 하나로 합친다.
    /// "%y%m%d(%a)" → 날짜 조각 하나 "261114(토)" (사이의 - . / : 공백 괄호도 포함)
    /// </summary>
    public static IReadOnlyList<MacroToken> TokenizeForDisplay(string replacement, DateTime now)
    {
        var raw = Tokenize(replacement, now);
        var result = new List<MacroToken>();
        const string separators = "-./: ()년월일시분";

        for (int i = 0; i < raw.Count; i++)
        {
            if (raw[i] is not DateToken first) { result.Add(raw[i]); continue; }

            var rawText = new StringBuilder(first.Raw);
            var value = new StringBuilder(first.Value);
            int last = i;
            var pendingRaw = new StringBuilder();
            var pendingValue = new StringBuilder();
            for (int j = i + 1; j < raw.Count; j++)
            {
                if (raw[j] is DateToken d)
                {
                    rawText.Append(pendingRaw).Append(d.Raw);
                    value.Append(pendingValue).Append(d.Value);
                    pendingRaw.Clear();
                    pendingValue.Clear();
                    last = j;
                }
                else if (raw[j] is TextToken t && t.Text.All(ch => separators.Contains(ch)) && t.Text.Length <= 3)
                {
                    pendingRaw.Append(t.Text);
                    pendingValue.Append(t.Text);
                }
                else break;
            }
            i = last;

            // 짝이 맞지 않는 여는 괄호가 있으면 뒤따르는 닫는 괄호까지 붙인다: "(%a)" → "(토)"
            string v = value.ToString();
            if (v.Count(ch => ch == '(') > v.Count(ch => ch == ')') && i + 1 < raw.Count &&
                raw[i + 1] is TextToken next && next.Text.StartsWith(')'))
            {
                rawText.Append(')');
                value.Append(')');
                result.Add(new DateToken(rawText.ToString(), value.ToString()));
                if (next.Text.Length > 1) result.Add(new TextToken(next.Text[1..]));
                i++;
                continue;
            }
            result.Add(new DateToken(rawText.ToString(), value.ToString()));
        }
        return result;
    }

    /// <summary>지원하지 않는 매크로 목록 (가져오기 보고서용). 예: "%(Launch ...)", "%A"</summary>
    public static IReadOnlyList<string> FindUnsupported(string replacement)
    {
        var found = new List<string>();
        for (int i = 0; i < replacement.Length - 1; i++)
        {
            if (replacement[i] != '%') continue;
            char next = replacement[i + 1];
            if (next == '%') { i++; continue; }
            if (next == '(')
            {
                Match m = Paren.Match(replacement, i);
                if (!m.Success) continue;
                string name = m.Groups[1].Value;
                bool ok = name.Equals("cursor", StringComparison.OrdinalIgnoreCase) || KeyMacros.ContainsKey(name) ||
                          NamedDateCodes.ContainsKey(name) || DayShift.IsMatch(m.Value);
                if (!ok) found.Add(m.Value.Length > 30 ? m.Value[..30] + "…" : m.Value);
                i += m.Length - 1;
            }
            else if (char.IsLetter(next) && !LetterCodes.ContainsKey(next))
            {
                found.Add("%" + next);
                i++;
            }
        }
        return found;
    }

    private static int TotalDayShift(string replacement)
    {
        int days = 0;
        foreach (Match m in DayShift.Matches(replacement))
        {
            int n = int.Parse(m.Groups[2].Value, CultureInfo.InvariantCulture);
            days += m.Groups[1].Value.Equals("AddDays", StringComparison.OrdinalIgnoreCase) ? n : -n;
        }
        return days;
    }

    /// <summary>커서가 몇 칸 움직이는지: 줄바꿈 1칸, 이모지처럼 여러 코드로 된 글자도 1칸.</summary>
    public static int CaretSteps(string text) => new StringInfo(text.Replace("\r\n", "\n")).LengthInTextElements;
}
