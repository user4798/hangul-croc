using System.Text;
using HangulExpander.Core.Model;

namespace HangulExpander.Core.Engine;

/// <summary>
/// 누른 키를 한 글자씩 받아, 약어가 완성되는 순간 그 약어를 알려 준다.
/// - 키는 영문 자판 기준 글자로 받는다 (한글 모드여도 "g", "k" …).
/// - 여러 약어가 동시에 끝나면 가장 긴 것을 고른다 (";date"와 "date"가 있으면 ";date").
/// - 최근 키만 메모리에 잠깐 기억하고, 어디에도 기록하지 않는다.
/// </summary>
public sealed class TriggerMatcher
{
    private readonly Dictionary<string, Entry> _byKeys = new(StringComparer.Ordinal);
    private readonly StringBuilder _buffer = new();
    private readonly int _maxLength;

    public TriggerMatcher(IEnumerable<Entry> entries)
    {
        foreach (var e in entries.Where(e => e.Enabled && e.Trigger.Length > 0))
            _byKeys.TryAdd(e.Keys, e); // 키가 같은 약어가 여럿이면 먼저 나온 것
        _maxLength = _byKeys.Count == 0 ? 0 : _byKeys.Keys.Max(k => k.Length);
    }

    public int Count => _byKeys.Count;

    /// <summary>키 하나를 넣는다. 약어가 완성되면 그 약어를 돌려주고 기억을 비운다.</summary>
    public Entry? Feed(char key)
    {
        if (_maxLength == 0) return null;
        _buffer.Append(key);
        if (_buffer.Length > _maxLength) _buffer.Remove(0, _buffer.Length - _maxLength);

        string text = _buffer.ToString();
        for (int len = Math.Min(text.Length, _maxLength); len > 0; len--) // 긴 것부터
        {
            if (_byKeys.TryGetValue(text[^len..], out var hit))
            {
                _buffer.Clear();
                return hit;
            }
        }
        return null;
    }

    /// <summary>커서가 옮겨졌거나 다른 창으로 바뀌었을 때 기억을 비운다.</summary>
    public void Reset() => _buffer.Clear();
}
