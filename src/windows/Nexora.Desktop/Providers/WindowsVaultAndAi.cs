using System.IO;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using Nexora.Core;

namespace Nexora.Desktop.Providers;

/// <summary>
/// Encrypts secrets using Windows DPAPI (CryptProtectData, current-user scope) without storing plaintext keys in JSON.
/// </summary>
public sealed class WindowsDpapiVault(string vaultDirectory) : ISecretVault
{
    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptProtectData(
        ref DATA_BLOB pDataIn, string? szDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DATA_BLOB pDataOut);

    [DllImport("crypt32.dll", SetLastError = true, CharSet = CharSet.Auto)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CryptUnprotectData(
        ref DATA_BLOB pDataIn, IntPtr ppszDataDescr, IntPtr pOptionalEntropy,
        IntPtr pvReserved, IntPtr pPromptStruct, int dwFlags, ref DATA_BLOB pDataOut);

    [DllImport("kernel32.dll")]
    private static extern IntPtr LocalFree(IntPtr hMem);

    [StructLayout(LayoutKind.Sequential)]
    private struct DATA_BLOB
    {
        public int cbData;
        public IntPtr pbData;
    }

    public void SaveSecret(string key, string secret)
    {
        Directory.CreateDirectory(vaultDirectory);
        var plain = Encoding.UTF8.GetBytes(secret);
        var encrypted = ProtectBytes(plain);
        Array.Clear(plain);
        AtomicFileStore.WriteBytesAtomically(PathFor(key), encrypted);
    }

    public string? ReadSecret(string key)
    {
        var path = PathFor(key);
        if (!File.Exists(path)) return null;
        try
        {
            var encrypted = File.ReadAllBytes(path);
            var plain = UnprotectBytes(encrypted);
            var result = Encoding.UTF8.GetString(plain);
            Array.Clear(plain);
            return result;
        }
        catch { return null; }
    }

    public void DeleteSecret(string key)
    {
        var path = PathFor(key);
        if (File.Exists(path)) File.Delete(path);
    }

    public bool HasSecret(string key) => File.Exists(PathFor(key));

    private string PathFor(string key)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(key)))[..16];
        return Path.Combine(vaultDirectory, $"{hash}.dpapi");
    }

    private static byte[] ProtectBytes(byte[] data)
    {
        var inBlob = new DATA_BLOB { cbData = data.Length, pbData = Marshal.AllocHGlobal(data.Length) };
        var outBlob = new DATA_BLOB();
        try
        {
            Marshal.Copy(data, 0, inBlob.pbData, data.Length);
            if (!CryptProtectData(ref inBlob, "NexoraVault", IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0x01, ref outBlob))
                throw new InvalidOperationException("DPAPI CryptProtectData failed.");
            var outBytes = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, outBytes, 0, outBlob.cbData);
            return outBytes;
        }
        finally
        {
            Marshal.FreeHGlobal(inBlob.pbData);
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }

    private static byte[] UnprotectBytes(byte[] encrypted)
    {
        var inBlob = new DATA_BLOB { cbData = encrypted.Length, pbData = Marshal.AllocHGlobal(encrypted.Length) };
        var outBlob = new DATA_BLOB();
        try
        {
            Marshal.Copy(encrypted, 0, inBlob.pbData, encrypted.Length);
            if (!CryptUnprotectData(ref inBlob, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0x01, ref outBlob))
                throw new InvalidOperationException("DPAPI CryptUnprotectData failed.");
            var outBytes = new byte[outBlob.cbData];
            Marshal.Copy(outBlob.pbData, outBytes, 0, outBlob.cbData);
            return outBytes;
        }
        finally
        {
            Marshal.FreeHGlobal(inBlob.pbData);
            if (outBlob.pbData != IntPtr.Zero) LocalFree(outBlob.pbData);
        }
    }
}
