using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Nexora.Core;

namespace Nexora.Desktop.Providers;

public sealed class WindowsStatsProvider : ISystemStatsProvider
{
    private ulong _prevIdle, _prevKernel, _prevUser;
    private long _prevRxBytes, _prevTxBytes;
    private DateTimeOffset _prevNetAt;
    private bool _hasCpuSample;

    public Task<SystemStatsSnapshot> SampleAsync(CancellationToken ct = default)
    {
        var now = DateTimeOffset.UtcNow;
        var cpu = ReadCpuPercent();
        var (usedGb, totalGb) = ReadMemoryGb();
        var (batteryPct, isCharging, batteryPresent) = ReadBattery();
        var (downKbps, upKbps) = ReadNetworkKbps(now);

        // Temperature via public user-mode Win32 APIs without WMI admin/driver probes is omitted (honest null).
        return Task.FromResult(new SystemStatsSnapshot(
            CapabilityStatus.available,
            cpu, usedGb, totalGb,
            batteryPct, isCharging, batteryPresent,
            downKbps, upKbps,
            TemperatureCelsius: null,
            ObservedAt: now));
    }

    private double? ReadCpuPercent()
    {
        if (!GetSystemTimes(out var idleFt, out var kernelFt, out var userFt)) return null;
        var idle = ToUInt64(idleFt);
        var kernel = ToUInt64(kernelFt);
        var user = ToUInt64(userFt);

        if (!_hasCpuSample)
        {
            _prevIdle = idle; _prevKernel = kernel; _prevUser = user;
            _hasCpuSample = true;
            return 0.0;
        }

        var dIdle = idle - _prevIdle;
        var dKernel = kernel - _prevKernel;
        var dUser = user - _prevUser;
        _prevIdle = idle; _prevKernel = kernel; _prevUser = user;

        var total = dKernel + dUser;
        if (total == 0) return 0.0;
        var busy = total > dIdle ? total - dIdle : 0;
        return Math.Round(Math.Clamp(busy * 100.0 / total, 0.0, 100.0), 1);
    }

    private static (double? UsedGb, double? TotalGb) ReadMemoryGb()
    {
        var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
        if (!GlobalMemoryStatusEx(ref mem)) return (null, null);
        const double gb = 1024.0 * 1024.0 * 1024.0;
        var total = Math.Round(mem.ullTotalPhys / gb, 1);
        var used = Math.Round((mem.ullTotalPhys - mem.ullAvailPhys) / gb, 1);
        return (used, total);
    }

    private static (int? Percent, bool? Charging, bool Present) ReadBattery()
    {
        if (!GetSystemPowerStatus(out var sps)) return (null, null, false);
        if ((sps.BatteryFlag & 128) != 0 || sps.BatteryLifePercent == 255)
        {
            return (null, null, false);
        }
        return (Math.Clamp((int)sps.BatteryLifePercent, 0, 100), sps.ACLineStatus == 1, true);
    }

    private (double? DownKbps, double? UpKbps) ReadNetworkKbps(DateTimeOffset now)
    {
        try
        {
            long rx = 0, tx = 0;
            foreach (var nic in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (nic.OperationalStatus != OperationalStatus.Up || nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                var stats = nic.GetIPStatistics();
                rx += stats.BytesReceived;
                tx += stats.BytesSent;
            }
            if (_prevNetAt == default)
            {
                _prevRxBytes = rx; _prevTxBytes = tx; _prevNetAt = now;
                return (0, 0);
            }
            var dt = (now - _prevNetAt).TotalSeconds;
            if (dt <= 0.1) return (0, 0);
            var down = Math.Max(0, (rx - _prevRxBytes) / 1024.0 / dt);
            var up = Math.Max(0, (tx - _prevTxBytes) / 1024.0 / dt);
            _prevRxBytes = rx; _prevTxBytes = tx; _prevNetAt = now;
            return (Math.Round(down, 1), Math.Round(up, 1));
        }
        catch { return (null, null); }
    }

    private static ulong ToUInt64(FILETIME ft) => ((ulong)ft.dwHighDateTime << 32) | ft.dwLowDateTime;

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemTimes(out FILETIME idle, out FILETIME kernel, out FILETIME user);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS lpSystemPowerStatus);

    [StructLayout(LayoutKind.Sequential)]
    private struct FILETIME { public uint dwLowDateTime; public uint dwHighDateTime; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MEMORYSTATUSEX
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SYSTEM_POWER_STATUS
    {
        public byte ACLineStatus;
        public byte BatteryFlag;
        public byte BatteryLifePercent;
        public byte SystemStatusFlag;
        public uint BatteryLifeTime;
        public uint BatteryFullLifeTime;
    }

    public void Dispose() { }
}

public sealed class DemoStatsProvider : ISystemStatsProvider
{
    public Task<SystemStatsSnapshot> SampleAsync(CancellationToken ct = default) =>
        Task.FromResult(new SystemStatsSnapshot(
            CapabilityStatus.available,
            DemoSnapshotData.Sample.CpuPercent,
            DemoSnapshotData.Sample.MemoryUsedGb,
            DemoSnapshotData.Sample.MemoryTotalGb,
            88,
            true,
            true,
            142.5,
            38.2,
            null,
            DateTimeOffset.UtcNow));

    public void Dispose() { }
}
