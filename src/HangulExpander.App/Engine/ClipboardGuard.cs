using System.Collections.Specialized;

namespace HangulExpander.App.Engine;

/// <summary>
/// 클립보드를 잠깐 빌려 쓰고 원래대로 되돌린다.
/// 텍스트(일반·서식·HTML), 그림, 파일 목록을 보존한다.
/// 빌려 쓰는 동안 넣는 내용은 Windows 클립보드 기록(Win+V)에 남지 않도록 표시한다.
/// </summary>
internal sealed class ClipboardGuard
{
    private readonly DataObject? _saved;

    private ClipboardGuard(DataObject? saved) => _saved = saved;

    public static ClipboardGuard Capture()
    {
        try
        {
            var d = new DataObject();
            bool any = false;
            if (Clipboard.ContainsText(TextDataFormat.UnicodeText)) { d.SetText(Clipboard.GetText(TextDataFormat.UnicodeText), TextDataFormat.UnicodeText); any = true; }
            if (Clipboard.ContainsText(TextDataFormat.Rtf)) { d.SetText(Clipboard.GetText(TextDataFormat.Rtf), TextDataFormat.Rtf); any = true; }
            if (Clipboard.ContainsText(TextDataFormat.Html)) { d.SetText(Clipboard.GetText(TextDataFormat.Html), TextDataFormat.Html); any = true; }
            if (Clipboard.ContainsImage() && Clipboard.GetImage() is { } img) { d.SetImage(img); any = true; }
            if (Clipboard.ContainsFileDropList()) { d.SetFileDropList(Clipboard.GetFileDropList()); any = true; }
            return new ClipboardGuard(any ? d : null);
        }
        catch (System.Runtime.InteropServices.ExternalException)
        {
            return new ClipboardGuard(null); // 다른 앱이 클립보드를 쓰는 중
        }
    }

    /// <summary>글자를 클립보드에 넣는다 (클립보드 기록에 남지 않게 표시).</summary>
    public static void SetTemporaryText(string text)
    {
        var d = new DataObject();
        d.SetText(text, TextDataFormat.UnicodeText);
        var no = new MemoryStream(BitConverter.GetBytes(0));
        d.SetData("ExcludeClipboardContentFromMonitorProcessing", no);
        d.SetData("CanIncludeInClipboardHistory", new MemoryStream(BitConverter.GetBytes(0)));
        d.SetData("CanUploadToCloudClipboard", new MemoryStream(BitConverter.GetBytes(0)));
        Clipboard.SetDataObject(d, copy: true, retryTimes: 5, retryDelay: 40);
    }

    public static string ReadText()
    {
        try { return Clipboard.ContainsText() ? Clipboard.GetText() : ""; }
        catch (System.Runtime.InteropServices.ExternalException) { return ""; }
    }

    public static void Clear()
    {
        try { Clipboard.Clear(); } catch (System.Runtime.InteropServices.ExternalException) { }
    }

    public void Restore()
    {
        try
        {
            if (_saved != null) Clipboard.SetDataObject(_saved, copy: true, retryTimes: 5, retryDelay: 40);
            else Clipboard.Clear();
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* 복원 실패는 무시 */ }
    }
}
