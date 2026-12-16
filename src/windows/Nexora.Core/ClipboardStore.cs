using System.Security.Cryptography;
using System.Text;

namespace Nexora.Core;

public enum ClipboardItemKind { text, code, link, image }

public sealed record ClipboardHistoryEntry(
    string Id,
    ClipboardItemKind Kind,
    string ContentHash,
    string? TextContent,
    byte[]? ImageBytes,
    string PreviewLabel,
    bool Pinned,
    DateTimeOffset CapturedAtUtc);

public sealed record ClipboardSnippet(
    string Id,
    string Title,
    IReadOnlyList<string> Tags,
    string Text,
    DateTimeOffset CreatedAtUtc);

public sealed class ClipboardStore
{
    public const int MaxHistoryEntries = 40;
    public const int MaxTotalTextChars = 200_000;
    public const int MaxTotalImageBytes = 8 * 1024 * 1024;
    public const int MaxSnippets = 100;
    public const int MaxSnippetChars = 1_000_000;

    private readonly List<ClipboardHistoryEntry> _history = [];
    private readonly List<ClipboardSnippet> _snippets = [];
    private string? _lastOwnWriteHash;

    public IReadOnlyList<ClipboardHistoryEntry> History => _history;
    public IReadOnlyList<ClipboardSnippet> Snippets => _snippets;

    public void MarkOwnWrite(string text) => _lastOwnWriteHash = ComputeSha256(Encoding.UTF8.GetBytes(text));

    public bool TryCaptureText(string rawText, bool isConcealedOrExcluded = false, DateTimeOffset? nowUtc = null)
    {
        if (isConcealedOrExcluded || string.IsNullOrEmpty(rawText)) return false;

        var hash = ComputeSha256(Encoding.UTF8.GetBytes(rawText));
        if (hash == _lastOwnWriteHash)
        {
            _lastOwnWriteHash = null;
            return false;
        }

        var kind = ClassifyText(rawText);
        var existingIdx = _history.FindIndex(h => h.Kind == kind && h.ContentHash == hash);
        if (existingIdx >= 0)
        {
            var existing = _history[existingIdx] with { CapturedAtUtc = nowUtc ?? DateTimeOffset.UtcNow };
            _history.RemoveAt(existingIdx);
            _history.Insert(0, existing);
            return true;
        }

        var preview = rawText.Replace("\r\n", " ").Replace('\n', ' ').Trim();
        if (preview.Length > 120) preview = preview[..120] + "…";

        var entry = new ClipboardHistoryEntry(
            Guid.NewGuid().ToString("N")[..10],
            kind,
            hash,
            rawText,
            null,
            preview,
            Pinned: false,
            nowUtc ?? DateTimeOffset.UtcNow);

        _history.Insert(0, entry);
        EnforceUnpinnedCaps();
        return true;
    }

    public bool TryCaptureImage(byte[] pngOrBmpBytes, bool isConcealedOrExcluded = false, DateTimeOffset? nowUtc = null)
    {
        if (isConcealedOrExcluded || pngOrBmpBytes.Length == 0 || pngOrBmpBytes.Length > MaxTotalImageBytes)
            return false;

        var hash = ComputeSha256(pngOrBmpBytes);
        var existingIdx = _history.FindIndex(h => h.Kind == ClipboardItemKind.image && h.ContentHash == hash);
        if (existingIdx >= 0)
        {
            var existing = _history[existingIdx] with { CapturedAtUtc = nowUtc ?? DateTimeOffset.UtcNow };
            _history.RemoveAt(existingIdx);
            _history.Insert(0, existing);
            return true;
        }

        var entry = new ClipboardHistoryEntry(
            Guid.NewGuid().ToString("N")[..10],
            ClipboardItemKind.image,
            hash,
            null,
            pngOrBmpBytes,
            $"Image ({pngOrBmpBytes.Length / 1024} KB)",
            Pinned: false,
            nowUtc ?? DateTimeOffset.UtcNow);

        _history.Insert(0, entry);
        EnforceUnpinnedCaps();
        return true;
    }

    public void TogglePin(string id)
    {
        var idx = _history.FindIndex(h => h.Id == id);
        if (idx >= 0) _history[idx] = _history[idx] with { Pinned = !_history[idx].Pinned };
    }

    public void DeleteEntry(string id) => _history.RemoveAll(h => h.Id == id);

    public void ClearUnpinned() => _history.RemoveAll(h => !h.Pinned);

    public void ClearAll() => _history.Clear();

    public bool TryAddSnippet(string title, string text, IEnumerable<string>? tags = null)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrEmpty(text)) return false;
        if (_snippets.Count >= MaxSnippets) return false;
        var currentChars = _snippets.Sum(s => s.Text.Length);
        if (currentChars + text.Length > MaxSnippetChars) return false;

        _snippets.Insert(0, new ClipboardSnippet(
            Guid.NewGuid().ToString("N")[..10],
            title.Trim(),
            tags?.Where(t => !string.IsNullOrWhiteSpace(t)).Select(t => t.Trim()).ToList() ?? [],
            text,
            DateTimeOffset.UtcNow));
        return true;
    }

    public void DeleteSnippet(string id) => _snippets.RemoveAll(s => s.Id == id);

    private void EnforceUnpinnedCaps()
    {
        // Never discard pinned entries silently
        while (_history.Count(h => !h.Pinned) > MaxHistoryEntries ||
               _history.Where(h => !h.Pinned && h.TextContent is not null).Sum(h => h.TextContent!.Length) > MaxTotalTextChars ||
               _history.Where(h => !h.Pinned && h.ImageBytes is not null).Sum(h => h.ImageBytes!.Length) > MaxTotalImageBytes)
        {
            var lastUnpinned = _history.FindLastIndex(h => !h.Pinned);
            if (lastUnpinned < 0) break;
            _history.RemoveAt(lastUnpinned);
        }
    }

    public static ClipboardItemKind ClassifyText(string text)
    {
        var trimmed = text.Trim();
        if (Uri.TryCreate(trimmed, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            return ClipboardItemKind.link;
        }
        if (trimmed.Contains('\n') &&
            (trimmed.Contains('{') || trimmed.Contains("=>") || trimmed.Contains("func ") ||
             trimmed.Contains("def ") || trimmed.Contains("class ") || trimmed.Contains("import ")))
        {
            return ClipboardItemKind.code;
        }
        return ClipboardItemKind.text;
    }

    public static string ComputeSha256(byte[] data) =>
        Convert.ToHexString(SHA256.HashData(data));
}
