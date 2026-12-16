using System.Runtime.InteropServices;
using Nexora.Core;

namespace Nexora.Desktop.Providers;

public sealed class WindowsAudioProvider : IAudioProvider
{
    private const int ClsctxAll = 23;
    private const int ERender = 0;
    private const int EConsole = 1;
    private const int DeviceStateActive = 1;

    private IMMDeviceEnumerator? _enumerator;
    private IMMDevice? _defaultDevice;
    private IAudioEndpointVolume? _endpointVolume;
    private EndpointVolumeCallback? _callback;
    private bool _disposed;

    public event Action<AudioSnapshot>? SnapshotChanged;

    public Task<AudioSnapshot> ReadAsync(CancellationToken ct = default) =>
        Task.FromResult(ReadCurrentSnapshot());

    public Task SetVolumePercentAsync(int percent, CancellationToken ct = default)
    {
        EnsureBound();
        if (_endpointVolume is not null)
        {
            var scalar = Math.Clamp(percent, 0, 100) / 100.0f;
            var ctx = Guid.Empty;
            _endpointVolume.SetMasterVolumeLevelScalar(scalar, ref ctx);
            SnapshotChanged?.Invoke(ReadCurrentSnapshot());
        }
        return Task.CompletedTask;
    }

    public Task SetMutedAsync(bool muted, CancellationToken ct = default)
    {
        EnsureBound();
        if (_endpointVolume is not null)
        {
            var ctx = Guid.Empty;
            _endpointVolume.SetMute(muted, ref ctx);
            SnapshotChanged?.Invoke(ReadCurrentSnapshot());
        }
        return Task.CompletedTask;
    }

    public Task SelectOutputDeviceAsync(string deviceId, CancellationToken ct = default)
    {
        // Standard Windows Core Audio public APIs do not expose default-endpoint reassignment without undocumented IPolicyConfig;
        // refresh current snapshot honestly.
        SnapshotChanged?.Invoke(ReadCurrentSnapshot());
        return Task.CompletedTask;
    }

    private AudioSnapshot ReadCurrentSnapshot()
    {
        try
        {
            EnsureBound();
            if (_endpointVolume is null)
            {
                return AudioSnapshot.Unavailable("noOutputDevice");
            }

            _endpointVolume.GetMasterVolumeLevelScalar(out var scalar);
            _endpointVolume.GetMute(out var muted);
            var devices = EnumerateRenderDevices();
            var defaultId = GetDeviceId(_defaultDevice);
            var activeName = devices.FirstOrDefault(d => d.Id == defaultId)?.Name ?? "Default Output";

            return new AudioSnapshot(
                CapabilityStatus.available,
                Math.Clamp((int)Math.Round(scalar * 100.0f), 0, 100),
                muted,
                false,
                defaultId,
                activeName,
                devices);
        }
        catch (Exception ex)
        {
            return AudioSnapshot.Unavailable(ex.GetType().Name);
        }
    }

    private void EnsureBound()
    {
        if (_disposed || _endpointVolume is not null) return;
        var type = Type.GetTypeFromCLSID(new Guid("BCDE0395-E52F-467C-8E3D-C4579291692E"))!;
        _enumerator = (IMMDeviceEnumerator)Activator.CreateInstance(type)!;
        if (_enumerator.GetDefaultAudioEndpoint(ERender, EConsole, out _defaultDevice) != 0 || _defaultDevice is null)
            return;

        var volIid = typeof(IAudioEndpointVolume).GUID;
        if (_defaultDevice.Activate(ref volIid, ClsctxAll, IntPtr.Zero, out var obj) == 0 && obj is IAudioEndpointVolume vol)
        {
            _endpointVolume = vol;
            _callback = new EndpointVolumeCallback(() =>
            {
                if (!_disposed) SnapshotChanged?.Invoke(ReadCurrentSnapshot());
            });
            _endpointVolume.RegisterControlChangeNotify(_callback);
        }
    }

    private List<AudioDeviceInfo> EnumerateRenderDevices()
    {
        var list = new List<AudioDeviceInfo>();
        if (_enumerator is null) return list;
        if (_enumerator.EnumAudioEndpoints(ERender, DeviceStateActive, out var col) != 0 || col is null) return list;
        col.GetCount(out var count);
        var defaultId = GetDeviceId(_defaultDevice);
        for (uint i = 0; i < count; i++)
        {
            if (col.Item(i, out var dev) == 0 && dev is not null)
            {
                var id = GetDeviceId(dev) ?? $"dev-{i}";
                var name = GetFriendlyName(dev) ?? $"Audio Device {i + 1}";
                list.Add(new AudioDeviceInfo(id, name, id == defaultId, false));
                Marshal.ReleaseComObject(dev);
            }
        }
        Marshal.ReleaseComObject(col);
        return list;
    }

    private static string? GetDeviceId(IMMDevice? device)
    {
        if (device is null) return null;
        return device.GetId(out var id) == 0 ? id : null;
    }

    private static string? GetFriendlyName(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0 || store is null) return null;
        try
        {
            var key = new PROPERTYKEY(new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), 14);
            if (store.GetValue(ref key, out var pv) == 0)
            {
                return Marshal.PtrToStringUni(pv.ptrVal);
            }
            return null;
        }
        finally
        {
            Marshal.ReleaseComObject(store);
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        if (_endpointVolume is not null && _callback is not null)
        {
            try { _endpointVolume.UnregisterControlChangeNotify(_callback); } catch { }
        }
        if (_endpointVolume is not null) { Marshal.ReleaseComObject(_endpointVolume); _endpointVolume = null; }
        if (_defaultDevice is not null) { Marshal.ReleaseComObject(_defaultDevice); _defaultDevice = null; }
        if (_enumerator is not null) { Marshal.ReleaseComObject(_enumerator); _enumerator = null; }
    }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IMMDeviceCollection? devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice? endpoint);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceCollection
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int Item(uint index, out IMMDevice? device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object? iface);
        [PreserveSig] int OpenPropertyStore(int stgmAccess, out IPropertyStore? properties);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
        [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT pv);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolume
    {
        [PreserveSig] int RegisterControlChangeNotify(IAudioEndpointVolumeCallback notify);
        [PreserveSig] int UnregisterControlChangeNotify(IAudioEndpointVolumeCallback notify);
        [PreserveSig] int GetChannelCount(out uint count);
        [PreserveSig] int SetMasterVolumeLevel(float levelDb, ref Guid ctx);
        [PreserveSig] int SetMasterVolumeLevelScalar(float level, ref Guid ctx);
        [PreserveSig] int GetMasterVolumeLevel(out float levelDb);
        [PreserveSig] int GetMasterVolumeLevelScalar(out float level);
        [PreserveSig] int SetChannelVolumeLevel(uint ch, float levelDb, ref Guid ctx);
        [PreserveSig] int SetChannelVolumeLevelScalar(uint ch, float level, ref Guid ctx);
        [PreserveSig] int GetChannelVolumeLevel(uint ch, out float levelDb);
        [PreserveSig] int GetChannelVolumeLevelScalar(uint ch, out float level);
        [PreserveSig] int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid ctx);
        [PreserveSig] int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("657804FA-D6AD-4496-8A60-352752AF4F89"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioEndpointVolumeCallback
    {
        [PreserveSig] int OnNotify(IntPtr notifyData);
    }

    private sealed class EndpointVolumeCallback(Action onChanged) : IAudioEndpointVolumeCallback
    {
        public int OnNotify(IntPtr notifyData)
        {
            onChanged();
            return 0;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPERTYKEY(Guid fmtid, uint pid)
    {
        public Guid fmtid = fmtid;
        public uint pid = pid;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PROPVARIANT
    {
        public ushort vt;
        public ushort r1, r2, r3;
        public IntPtr ptrVal;
        public IntPtr ptrVal2;
    }
}

public sealed class DemoAudioProvider : IAudioProvider
{
    private AudioSnapshot _snap = new(
        CapabilityStatus.available,
        DemoSnapshotData.Sample.VolumePercent,
        false,
        false,
        "demo-spkr",
        "Studio Headphones (Demo)",
        [
            new AudioDeviceInfo("demo-spkr", "Studio Headphones (Demo)", true, false),
            new AudioDeviceInfo("demo-hdmi", "Monitor HDMI (Fixed Volume)", false, true)
        ]);

    public event Action<AudioSnapshot>? SnapshotChanged;

    public Task<AudioSnapshot> ReadAsync(CancellationToken ct = default) => Task.FromResult(_snap);

    public Task SetVolumePercentAsync(int percent, CancellationToken ct = default)
    {
        _snap = _snap with { VolumePercent = Math.Clamp(percent, 0, 100) };
        SnapshotChanged?.Invoke(_snap);
        return Task.CompletedTask;
    }

    public Task SetMutedAsync(bool muted, CancellationToken ct = default)
    {
        _snap = _snap with { IsMuted = muted };
        SnapshotChanged?.Invoke(_snap);
        return Task.CompletedTask;
    }

    public Task SelectOutputDeviceAsync(string deviceId, CancellationToken ct = default)
    {
        var dev = _snap.Devices.FirstOrDefault(d => d.Id == deviceId);
        if (dev is not null)
        {
            _snap = _snap with { ActiveDeviceId = dev.Id, ActiveDeviceName = dev.Name, IsFixedVolume = dev.IsFixedVolume };
            SnapshotChanged?.Invoke(_snap);
        }
        return Task.CompletedTask;
    }

    public void Dispose() { }
}
