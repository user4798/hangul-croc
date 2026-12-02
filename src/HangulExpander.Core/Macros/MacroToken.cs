namespace HangulExpander.Core.Macros;

/// <summary>바뀔 내용을 이루는 조각. <see cref="Raw"/>는 원래 적힌 그대로의 글자.</summary>
public abstract record MacroToken(string Raw);

/// <summary>그냥 글자.</summary>
public sealed record TextToken(string Text) : MacroToken(Text);

/// <summary>날짜·시간 매크로. Value는 지금 시각(날짜 계산 포함)으로 바꾼 값. 예: Raw "%y%m%d", Value "261114"</summary>
public sealed record DateToken(string Raw, string Value) : MacroToken(Raw);

/// <summary>%(cursor): 다 넣은 뒤 커서가 갈 자리.</summary>
public sealed record CursorToken(string Raw) : MacroToken(Raw);

/// <summary>단축키 매크로. 예: %(B) → "Ctrl+B"</summary>
public sealed record KeyToken(string Raw, string Keys) : MacroToken(Raw);

/// <summary>날짜 계산: %(AddDays 1) → +1, %(SubtractDays 1) → -1</summary>
public sealed record DayShiftToken(string Raw, int Days) : MacroToken(Raw);

/// <summary>지원하지 않는 매크로 (글자 그대로 들어감).</summary>
public sealed record UnknownToken(string Raw) : MacroToken(Raw);
