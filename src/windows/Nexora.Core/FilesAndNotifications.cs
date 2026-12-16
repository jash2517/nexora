using System.Buffers;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Nexora.Core;

public sealed record FileTrayItem(string Id, string SourcePath, string FileName, long SizeBytes, bool Exists);

public sealed class FileTrayStore
{
    private readonly List<FileTrayItem> _items = [];
    public const int MaxItems = 50;

    public IReadOnlyList<FileTrayItem> Items => _items;

    public FileTrayItem? AddReference(string path)
    {
        if (string.IsNullOrWhiteSpace(path)) return null;
        var full = Path.GetFullPath(path);
        if (_items.Any(i => string.Equals(i.SourcePath, full, StringComparison.OrdinalIgnoreCase)))
        {
            return _items.First(i => string.Equals(i.SourcePath, full, StringComparison.OrdinalIgnoreCase));
        }

        var exists = File.Exists(full);
        var size = exists ? new FileInfo(full).Length : 0;
        var item = new FileTrayItem(Guid.NewGuid().ToString("N")[..12], full, Path.GetFileName(full), size, exists);
        _items.Insert(0, item);
        if (_items.Count > MaxItems) _items.RemoveRange(MaxItems, _items.Count - MaxItems);
        return item;
    }

    public void RemoveReference(string id) => _items.RemoveAll(i => i.Id == id);
    public void RefreshStatus()
    {
        for (var i = 0; i < _items.Count; i++)
        {
            var cur = _items[i];
            var exists = File.Exists(cur.SourcePath);
            var size = exists ? new FileInfo(cur.SourcePath).Length : cur.SizeBytes;
            _items[i] = cur with { Exists = exists, SizeBytes = size };
        }
    }
}

public static class UploadPathSanitizer
{
    private static readonly HashSet<string> WindowsReserved = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
    };

    public static string? SanitizeFilename(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName)) return null;
        if (rawName.Contains("..") || rawName.Contains('/') || rawName.Contains('\\')) return null;

        var clean = new string(rawName.Where(c => !char.IsControl(c) && Path.GetInvalidFileNameChars().All(ic => ic != c)).ToArray()).Trim();
        if (string.IsNullOrWhiteSpace(clean) || clean is "." or "..") return null;

        var stem = Path.GetFileNameWithoutExtension(clean);
        if (WindowsReserved.Contains(stem)) clean = "_" + clean;
        if (clean.Length > 140) clean = clean[..140];
        return clean;
    }

    public static string ResolveUniqueTargetPath(string destinationDir, string safeFileName)
    {
        var fullDir = Path.GetFullPath(destinationDir);
        var candidate = Path.GetFullPath(Path.Combine(fullDir, safeFileName));
        if (!candidate.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase))
        {
            throw new UnauthorizedAccessException("Path escape blocked.");
        }

        var stem = Path.GetFileNameWithoutExtension(safeFileName);
        var ext = Path.GetExtension(safeFileName);
        var counter = 1;
        while (File.Exists(candidate))
        {
            candidate = Path.Combine(fullDir, $"{stem} ({counter++}){ext}");
        }
        return candidate;
    }
}

/// <summary>
/// Minimal self-contained QR Code (Byte mode, ECC-L, Versions 1-6 up to 134 bytes) for LAN URLs without external dependencies.
/// </summary>
public static class QrMatrixGenerator
{
    public static bool[,] Encode(string text)
    {
        var payload = Encoding.UTF8.GetBytes(text);
        // Select smallest version (1..6) for Byte mode ECC-L
        int[] dataCodewords = [0, 19, 34, 55, 80, 108, 136];
        int[] eccCodewords = [0, 7, 10, 15, 20, 26, 18];
        var ver = 1;
        while (ver <= 6 && payload.Length + 2 > dataCodewords[ver]) ver++;
        if (ver > 6) throw new ArgumentException("URL too long for compact QR");

        var size = 17 + 4 * ver;
        var matrix = new bool[size, size];
        var reserved = new bool[size, size];

        DrawFinder(matrix, reserved, 0, 0);
        DrawFinder(matrix, reserved, size - 7, 0);
        DrawFinder(matrix, reserved, 0, size - 7);
        for (var i = 8; i < size - 8; i++)
        {
            matrix[6, i] = i % 2 == 0; reserved[6, i] = true;
            matrix[i, 6] = i % 2 == 0; reserved[i, 6] = true;
        }
        if (ver >= 2)
        {
            var p = size - 7;
            for (var dy = -2; dy <= 2; dy++)
            for (var dx = -2; dx <= 2; dx++)
            {
                var on = Math.Max(Math.Abs(dx), Math.Abs(dy)) != 1;
                matrix[p + dy, p + dx] = on;
                reserved[p + dy, p + dx] = true;
            }
        }
        // Format info reservation + dark module
        for (var i = 0; i < 9; i++)
        {
            if (i < size) reserved[8, i] = true;
            if (i < size) reserved[i, 8] = true;
        }
        for (var i = 0; i < 8; i++)
        {
            reserved[8, size - 1 - i] = true;
            reserved[size - 1 - i, 8] = true;
        }
        matrix[4 * ver + 9, 8] = true;
        reserved[4 * ver + 9, 8] = true;

        // Build bitstream: 0100 (Byte), 8-bit length, data, terminator, padding
        var bits = new List<int> { 0, 1, 0, 0 };
        for (var b = 7; b >= 0; b--) bits.Add((payload.Length >> b) & 1);
        foreach (var byt in payload)
            for (var b = 7; b >= 0; b--) bits.Add((byt >> b) & 1);
        var totalDataBits = dataCodewords[ver] * 8;
        for (var i = 0; i < 4 && bits.Count < totalDataBits; i++) bits.Add(0);
        while (bits.Count % 8 != 0) bits.Add(0);
        byte[] pad = [0xEC, 0x11];
        var padIdx = 0;
        while (bits.Count < totalDataBits)
        {
            var pb = pad[padIdx++ % 2];
            for (var b = 7; b >= 0; b--) bits.Add((pb >> b) & 1);
        }

        var bytes = new byte[dataCodewords[ver]];
        for (var i = 0; i < bytes.Length; i++)
        {
            byte v = 0;
            for (var b = 0; b < 8; b++) v = (byte)((v << 1) | bits[i * 8 + b]);
            bytes[i] = v;
        }

        var eccLen = ver == 6 ? 18 : eccCodewords[ver];
        byte[] allBytes;
        if (ver == 6)
        {
            // Version 6-L uses 2 blocks of (68 data, 18 ecc) interleaved
            var b1 = bytes[..68];
            var b2 = bytes[68..136];
            var e1 = ComputeReedSolomon(b1, 18);
            var e2 = ComputeReedSolomon(b2, 18);
            var tmp = new List<byte>();
            for (var i = 0; i < 68; i++) { tmp.Add(b1[i]); tmp.Add(b2[i]); }
            for (var i = 0; i < 18; i++) { tmp.Add(e1[i]); tmp.Add(e2[i]); }
            allBytes = [.. tmp];
        }
        else
        {
            var ecc = ComputeReedSolomon(bytes, eccLen);
            allBytes = [.. bytes, .. ecc];
        }

        var finalBits = new List<int>(allBytes.Length * 8 + 7);
        foreach (var byt in allBytes)
            for (var b = 7; b >= 0; b--) finalBits.Add((byt >> b) & 1);
        for (var i = 0; i < 7; i++) finalBits.Add(0);

        // Place data bits zig-zag with mask 0 ((r + c) % 2 == 0)
        var bitPtr = 0;
        var up = true;
        for (var col = size - 1; col > 0; col -= 2)
        {
            if (col == 6) col--;
            for (var step = 0; step < size; step++)
            {
                var r = up ? size - 1 - step : step;
                for (var dx = 0; dx < 2; dx++)
                {
                    var c = col - dx;
                    if (reserved[r, c]) continue;
                    var bit = bitPtr < finalBits.Count ? finalBits[bitPtr++] : 0;
                    var masked = ((r + c) % 2 == 0) ? (bit ^ 1) : bit;
                    matrix[r, c] = masked == 1;
                }
            }
            up = !up;
        }

        // Write ECC-L (01) + Mask 0 (000) BCH format bits: 111011111000100
        int[] fmt = [1, 1, 1, 0, 1, 1, 1, 1, 1, 0, 0, 0, 1, 0, 0];
        int[] r1 = [8, 8, 8, 8, 8, 8, 8, 8, 7, 5, 4, 3, 2, 1, 0];
        int[] c1 = [0, 1, 2, 3, 4, 5, 7, 8, 8, 8, 8, 8, 8, 8, 8];
        for (var i = 0; i < 15; i++)
        {
            matrix[r1[i], c1[i]] = fmt[i] == 1;
            if (i < 7) matrix[size - 1 - i, 8] = fmt[i] == 1;
            else matrix[8, size - 15 + i] = fmt[i] == 1;
        }

        return matrix;
    }

    private static void DrawFinder(bool[,] m, bool[,] res, int r0, int c0)
    {
        for (var dr = -1; dr <= 7; dr++)
        for (var dc = -1; dc <= 7; dc++)
        {
            var r = r0 + dr; var c = c0 + dc;
            if (r < 0 || c < 0 || r >= m.GetLength(0) || c >= m.GetLength(1)) continue;
            res[r, c] = true;
            if (dr < 0 || dc < 0 || dr > 6 || dc > 6) { m[r, c] = false; continue; }
            m[r, c] = dr is 0 or 6 || dc is 0 or 6 || (dr is >= 2 and <= 4 && dc is >= 2 and <= 4);
        }
    }

    private static byte[] ComputeReedSolomon(byte[] data, int eccCount)
    {
        var gfExp = new byte[512];
        var gfLog = new byte[256];
        var x = 1;
        for (var i = 0; i < 255; i++)
        {
            gfExp[i] = (byte)x;
            gfLog[x] = (byte)i;
            x <<= 1;
            if ((x & 0x100) != 0) x ^= 0x11D;
        }
        for (var i = 255; i < 512; i++) gfExp[i] = gfExp[i - 255];

        byte Mul(byte a, byte b) => (a == 0 || b == 0) ? (byte)0 : gfExp[gfLog[a] + gfLog[b]];

        var gen = new byte[] { 1 };
        for (var i = 0; i < eccCount; i++)
        {
            var next = new byte[gen.Length + 1];
            var root = gfExp[i];
            for (var j = 0; j < gen.Length; j++)
            {
                next[j] ^= gen[j];
                next[j + 1] ^= Mul(gen[j], root);
            }
            gen = next;
        }

        var rem = new byte[data.Length + eccCount];
        Array.Copy(data, rem, data.Length);
        for (var i = 0; i < data.Length; i++)
        {
            var factor = rem[i];
            if (factor == 0) continue;
            for (var j = 0; j < gen.Length; j++)
            {
                rem[i + j] ^= Mul(gen[j], factor);
            }
        }
        return rem[data.Length..];
    }
}

public sealed record LanShareSessionInfo(
    string Token,
    string ShareUrl,
    DateTimeOffset ExpiresAtUtc,
    bool IsRunning);

public sealed class LanShareServer : IDisposable
{
    private readonly FileTrayStore _tray;
    private readonly string _uploadDirectory;
    private TcpListener? _listener;
    private CancellationTokenSource? _cts;
    private string _token = string.Empty;
    private DateTimeOffset _expiresAtUtc;
    private const long MaxUploadBytes = 50L * 1024 * 1024;

    public event Action<string>? FileUploaded;
    public LanShareSessionInfo? CurrentSession { get; private set; }

    public LanShareServer(FileTrayStore tray, string uploadDirectory)
    {
        _tray = tray;
        _uploadDirectory = uploadDirectory;
    }

    public LanShareSessionInfo Start(int ttlMinutes = 15, bool loopbackOnlyForTest = false)
    {
        Stop();
        var tokenBytes = RandomNumberGenerator.GetBytes(24);
        _token = Convert.ToBase64String(tokenBytes).Replace('+', '-').Replace('/', '_').TrimEnd('=');
        _expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(Math.Clamp(ttlMinutes, 1, 60));

        var bindIp = loopbackOnlyForTest ? IPAddress.Loopback : IPAddress.Any;
        var hostIp = loopbackOnlyForTest ? "127.0.0.1" : ResolveLanIPv4();
        _listener = new TcpListener(bindIp, 0);
        _listener.Start();
        var port = ((IPEndPoint)_listener.LocalEndpoint).Port;

        _cts = new CancellationTokenSource();
        var url = $"http://{hostIp}:{port}/s/{_token}";
        CurrentSession = new LanShareSessionInfo(_token, url, _expiresAtUtc, true);
        _ = Task.Run(() => AcceptLoopAsync(_listener, _cts.Token));
        return CurrentSession;
    }

    public void Stop()
    {
        var cts = Interlocked.Exchange(ref _cts, null);
        cts?.Cancel();
        cts?.Dispose();
        try { _listener?.Stop(); } catch { }
        _listener = null;
        _token = string.Empty;
        CurrentSession = null;
    }

    private async Task AcceptLoopAsync(TcpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                var client = await listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
                _ = Task.Run(() => HandleClientAsync(client, ct), ct);
            }
            catch { break; }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken ct)
    {
        using (client)
        {
            client.ReceiveTimeout = 15000;
            client.SendTimeout = 15000;
            await using var stream = client.GetStream();

            var headerBytes = new List<byte>();
            var buf = new byte[1];
            while (headerBytes.Count < 16384)
            {
                var n = await stream.ReadAsync(buf, ct).ConfigureAwait(false);
                if (n == 0) return;
                headerBytes.Add(buf[0]);
                var c = headerBytes.Count;
                if (c >= 4 && headerBytes[c - 4] == '\r' && headerBytes[c - 3] == '\n' &&
                    headerBytes[c - 2] == '\r' && headerBytes[c - 1] == '\n')
                    break;
            }

            var headerText = Encoding.ASCII.GetString([.. headerBytes]);
            var lines = headerText.Split("\r\n", StringSplitOptions.RemoveEmptyEntries);
            if (lines.Length == 0) return;

            var parts = lines[0].Split(' ');
            if (parts.Length < 2) return;
            var method = parts[0];
            var path = parts[1].Split('?')[0];

            if (DateTimeOffset.UtcNow > _expiresAtUtc)
            {
                await WriteResponseAsync(stream, 403, "text/plain", "Session expired"u8.ToArray(), ct).ConfigureAwait(false);
                return;
            }

            var prefix = $"/s/{_token}";
            if (!path.StartsWith(prefix, StringComparison.Ordinal))
            {
                await WriteResponseAsync(stream, 403, "text/plain", "Forbidden"u8.ToArray(), ct).ConfigureAwait(false);
                return;
            }

            var sub = path[prefix.Length..];
            if (method == "GET" && (sub == "" || sub == "/"))
            {
                var html = BuildMobileUiHtml(prefix);
                await WriteResponseAsync(stream, 200, "text/html; charset=utf-8", Encoding.UTF8.GetBytes(html), ct).ConfigureAwait(false);
                return;
            }

            if (method == "GET" && sub == "/files")
            {
                var list = _tray.Items.Where(i => i.Exists).Select(i => new { id = i.Id, name = i.FileName, size = i.SizeBytes });
                var json = JsonSerializer.Serialize(list);
                await WriteResponseAsync(stream, 200, "application/json", Encoding.UTF8.GetBytes(json), ct).ConfigureAwait(false);
                return;
            }

            if (method == "GET" && sub.StartsWith("/files/", StringComparison.Ordinal))
            {
                var id = sub["/files/".Length..];
                var item = _tray.Items.FirstOrDefault(i => i.Id == id && i.Exists);
                if (item is null)
                {
                    await WriteResponseAsync(stream, 404, "text/plain", "Not found"u8.ToArray(), ct).ConfigureAwait(false);
                    return;
                }
                var bytes = await File.ReadAllBytesAsync(item.SourcePath, ct).ConfigureAwait(false);
                var safeName = UploadPathSanitizer.SanitizeFilename(item.FileName) ?? "download.bin";
                var hdr = $"HTTP/1.1 200 OK\r\nContent-Type: application/octet-stream\r\nContent-Disposition: attachment; filename=\"{safeName}\"\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Length: {bytes.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(hdr), ct).ConfigureAwait(false);
                await stream.WriteAsync(bytes, ct).ConfigureAwait(false);
                return;
            }

            if (method == "POST" && sub == "/upload")
            {
                long contentLen = 0;
                string? rawName = null;
                foreach (var l in lines.Skip(1))
                {
                    if (l.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                        long.TryParse(l["Content-Length:".Length..].Trim(), out contentLen);
                    else if (l.StartsWith("X-Filename:", StringComparison.OrdinalIgnoreCase))
                        rawName = Uri.UnescapeDataString(l["X-Filename:".Length..].Trim());
                }

                if (contentLen <= 0 || contentLen > MaxUploadBytes)
                {
                    await WriteResponseAsync(stream, 413, "text/plain", "Invalid or oversized upload"u8.ToArray(), ct).ConfigureAwait(false);
                    return;
                }

                var safeName = UploadPathSanitizer.SanitizeFilename(rawName);
                if (safeName is null)
                {
                    await WriteResponseAsync(stream, 400, "text/plain", "Invalid filename"u8.ToArray(), ct).ConfigureAwait(false);
                    return;
                }

                Directory.CreateDirectory(_uploadDirectory);
                var finalPath = UploadPathSanitizer.ResolveUniqueTargetPath(_uploadDirectory, safeName);
                var tmpPath = finalPath + ".part";
                try
                {
                    await using (var fs = new FileStream(tmpPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    {
                        var copyBuf = ArrayPool<byte>.Shared.Rent(16384);
                        try
                        {
                            long remaining = contentLen;
                            while (remaining > 0)
                            {
                                var read = await stream.ReadAsync(copyBuf.AsMemory(0, (int)Math.Min(copyBuf.Length, remaining)), ct).ConfigureAwait(false);
                                if (read == 0) throw new EndOfStreamException();
                                await fs.WriteAsync(copyBuf.AsMemory(0, read), ct).ConfigureAwait(false);
                                remaining -= read;
                            }
                        }
                        finally
                        {
                            ArrayPool<byte>.Shared.Return(copyBuf);
                        }
                    }
                    File.Move(tmpPath, finalPath);
                    FileUploaded?.Invoke(finalPath);
                    await WriteResponseAsync(stream, 200, "application/json", Encoding.UTF8.GetBytes("{\"ok\":true}"), ct).ConfigureAwait(false);
                }
                catch
                {
                    try { if (File.Exists(tmpPath)) File.Delete(tmpPath); } catch { }
                    await WriteResponseAsync(stream, 500, "text/plain", "Upload failed"u8.ToArray(), ct).ConfigureAwait(false);
                }
                return;
            }

            await WriteResponseAsync(stream, 404, "text/plain", "Not found"u8.ToArray(), ct).ConfigureAwait(false);
        }
    }

    private static async Task WriteResponseAsync(NetworkStream stream, int code, string contentType, byte[] body, CancellationToken ct)
    {
        var reason = code switch { 200 => "OK", 400 => "Bad Request", 403 => "Forbidden", 404 => "Not Found", 413 => "Payload Too Large", _ => "Error" };
        var header = $"HTTP/1.1 {code} {reason}\r\nContent-Type: {contentType}\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n";
        await stream.WriteAsync(Encoding.ASCII.GetBytes(header), ct).ConfigureAwait(false);
        await stream.WriteAsync(body, ct).ConfigureAwait(false);
    }

    private static string ResolveLanIPv4()
    {
        foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
        {
            if (ni.OperationalStatus != OperationalStatus.Up || ni.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
            foreach (var addr in ni.GetIPProperties().UnicastAddresses)
            {
                if (addr.Address.AddressFamily == AddressFamily.InterNetwork && !IPAddress.IsLoopback(addr.Address))
                    return addr.Address.ToString();
            }
        }
        return "127.0.0.1";
    }

    private static string BuildMobileUiHtml(string prefix) => $$"""
<!doctype html><html><head><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
<title>Nexora Share</title><style>body{font-family:system-ui;background:#09090b;color:#f5f5f7;padding:20px;max-width:480px;margin:auto}
.card{background:#141418;padding:16px;border-radius:14px;margin-bottom:14px}a,button{background:#8ab4ff;color:#09090b;border:0;padding:10px 14px;border-radius:10px;font-weight:600;text-decoration:none;display:inline-block;margin-top:8px}</style></head>
<body><h2>Nexora Phone Share</h2><p style="color:#e6bc7b;font-size:13px">Trusted local network session (unencrypted HTTP). Expires automatically.</p>
<div class="card"><h3>Send to Computer</h3><input type="file" id="f"><br><button onclick="up()">Upload File</button><div id="st"></div></div>
<div class="card"><h3>Files from Computer</h3><div id="fl">Loading…</div></div>
<script>
async function load(){const r=await fetch('{{prefix}}/files');const d=await r.json();document.getElementById('fl').innerHTML=d.length?d.map(x=>`<div>${x.name} <a href="{{prefix}}/files/${x.id}">Download</a></div>`).join(''):'No files shared yet.';}
async function up(){const f=document.getElementById('f').files[0];if(!f)return;const r=await fetch('{{prefix}}/upload',{method:'POST',headers:{'X-Filename':encodeURIComponent(f.name)},body:f});document.getElementById('st').textContent=r.ok?'Sent ✓':'Failed ('+r.status+')';}
load();</script></body></html>
""";

    public void Dispose() => Stop();
}
