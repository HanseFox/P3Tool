using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;

namespace Diagnostic;

public class MemoryReader : IDisposable
{
    private const uint PROCESS_VM_READ = 0x0010;
    private const uint PROCESS_QUERY_INFORMATION = 0x0400;

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(
        IntPtr hProcess,
        IntPtr lpBaseAddress,
        [Out] byte[] lpBuffer,
        int dwSize,
        out IntPtr lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr VirtualQueryEx(
        IntPtr hProcess,
        IntPtr lpAddress,
        out MemoryBasicInformation lpBuffer,
        UIntPtr dwLength);

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryBasicInformation
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public ushort PartitionId;
        public UIntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
    }

    private IntPtr _hProcess = IntPtr.Zero;
    private Process? _process;

    public bool IsAttached
    {
        get
        {
            if (_hProcess == IntPtr.Zero || _process is null)
                return false;
            try
            {
                return !_process.HasExited;
            }
            catch (Exception ex) when (ex is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
            {
                return false;
            }
        }
    }
    public string? ProcessName => _process?.ProcessName;
    public int? ProcessId => _process?.Id;
    public string? ProcessFilePath { get; private set; }

    /// <summary>Ein Spiel läuft, aber Windows verweigert das Lesen, meist weil nur das Spiel Administratorrechte hat.</summary>
    public bool IsAccessDenied { get; private set; }

    public IntPtr ModuleBaseAddress { get; private set; } = (IntPtr)0x00400000;

    public bool TryAttach()
    {
        const int accessDenied = 5;
        Detach();
        IsAccessDenied = false;

        string[] candidates = { "newPatrizier", "Patrician3", L.T("Patrician 3"), "Patrizier2", L.T("Patrizier 2"), L.T("Patrizier II"), "Patrizier3", L.T("Patrizier 3"), L.T("Patrizier III")  };

        Process? target = null;
        foreach (var name in candidates)
        {
            Process[] list = Process.GetProcessesByName(name);
            if (list.Length > 0)
            {
                target = list[0];
                for (int i = 1; i < list.Length; i++)
                    list[i].Dispose();
                break;
            }
        }

        if (target == null)
        {
            Process[] all = Process.GetProcesses();
            foreach (Process p in all)
            {
                if (target == null && p.ProcessName.Contains("patri", StringComparison.OrdinalIgnoreCase))
                    target = p;
                else
                    p.Dispose();
            }
        }

        if (target == null) return false;

        _process = target;
        _hProcess = OpenProcess(PROCESS_VM_READ | PROCESS_QUERY_INFORMATION, false, (uint)target.Id);

        if (_hProcess == IntPtr.Zero)
        {
            IsAccessDenied = Marshal.GetLastWin32Error() == accessDenied;
            Detach();
            return false;
        }

        try
        {
            if (_process.MainModule != null)
            {
                ModuleBaseAddress = _process.MainModule.BaseAddress;
                ProcessFilePath = _process.MainModule.FileName;
            }
        }
        catch
        {
            ModuleBaseAddress = (IntPtr)0x00400000;
            ProcessFilePath = null;
        }

        return true;
    }

    public void Detach()
    {
        if (_hProcess != IntPtr.Zero) { CloseHandle(_hProcess); _hProcess = IntPtr.Zero; }
        _process?.Dispose();
        _process = null;
        ProcessFilePath = null;
        ModuleBaseAddress = (IntPtr)0x00400000;
    }

    public bool ReadMemory(IntPtr address, byte[] buffer)
    {
        if (!IsAttached) return false;
        return ReadProcessMemory(_hProcess, address, buffer, buffer.Length, out var read)
               && read == (IntPtr)buffer.Length;
    }

    public List<ProcessMemoryRegion> ReadPrivateWritableRegions(long maxTotalBytes)
    {
        if (!IsAttached)
            throw new InvalidOperationException(L.T("Es ist kein Spielprozess angehängt."));
        if (!Environment.Is64BitProcess)
            throw new PlatformNotSupportedException(L.T("Die Speicherkartenerfassung benötigt einen 64-Bit-Diagnoseprozess."));
        if (maxTotalBytes <= 0)
            throw new ArgumentOutOfRangeException(nameof(maxTotalBytes));

        const uint memCommit = 0x1000;
        const uint memPrivate = 0x20000;
        const uint pageGuard = 0x100;
        const long minimumAddress = 0x10000;
        const long maximumAddress = 0x1_0000_0000;

        var ranges = new List<(long BaseAddress, int Length)>();
        long totalBytes = 0;
        long address = minimumAddress;
        UIntPtr informationLength = (UIntPtr)Marshal.SizeOf<MemoryBasicInformation>();

        while (address < maximumAddress)
        {
            IntPtr queryResult = VirtualQueryEx(_hProcess, (IntPtr)address, out MemoryBasicInformation info, informationLength);
            if (queryResult == IntPtr.Zero)
            {
                int error = Marshal.GetLastWin32Error();
                if (error == 87 && address >= 0x80000000)
                    break;

                throw new System.ComponentModel.Win32Exception(error, L.F($"VirtualQueryEx schlug bei 0x{address:X8} fehl."));
            }

            long regionBase = info.BaseAddress.ToInt64();
            ulong unsignedRegionSize = info.RegionSize.ToUInt64();
            if (unsignedRegionSize == 0 || unsignedRegionSize > long.MaxValue)
                throw new InvalidDataException(L.F($"Ungültige Speicherregion bei 0x{regionBase:X8}."));

            long regionSize = (long)unsignedRegionSize;
            long regionEnd = checked(regionBase + regionSize);
            if (regionEnd <= address)
                throw new InvalidDataException(L.F($"Ungültige Speicherbereichsgrenze bei 0x{address:X8}."));

            uint pageProtection = info.Protect & 0xFF;
            bool writable = pageProtection is 0x04 or 0x08;
            if (info.State == memCommit
                && info.Type == memPrivate
                && (info.Protect & pageGuard) == 0
                && writable)
            {
                if (regionSize > int.MaxValue)
                    throw new InvalidDataException(L.F($"Speicherregion bei 0x{regionBase:X8} ist zu groß."));

                totalBytes = checked(totalBytes + regionSize);
                if (totalBytes > maxTotalBytes)
                {
                    throw new InvalidOperationException(
                        L.F($"Beschreibbare private Speicherbereiche umfassen mehr als das Limit von {maxTotalBytes / 1048576} MiB."));
                }

                ranges.Add((regionBase, (int)regionSize));
            }

            address = regionEnd;
        }

        var regions = new List<ProcessMemoryRegion>(ranges.Count);
        foreach ((long baseAddress, int length) in ranges)
        {
            byte[] data = new byte[length];
            bool readSucceeded = ReadProcessMemory(
                _hProcess,
                (IntPtr)baseAddress,
                data,
                length,
                out IntPtr bytesRead);
            if (!readSucceeded || bytesRead != (IntPtr)length)
            {
                int error = Marshal.GetLastWin32Error();
                throw new IOException(
                    L.F($"Speicherbereich 0x{baseAddress:X8} konnte nicht vollständig gelesen werden ") +
                    L.F($"({bytesRead.ToInt64()} von {length} Bytes; Win32-Fehler {error})."));
            }

            regions.Add(new ProcessMemoryRegion(baseAddress, data));
        }

        return regions;
    }

    public byte ReadByte(IntPtr address)
    {
        byte[] buf = new byte[1];
        return ReadMemory(address, buf) ? buf[0] : (byte)0;
    }

    public ushort ReadUInt16(IntPtr address)
    {
        byte[] buf = new byte[2];
        return ReadMemory(address, buf) ? BitConverter.ToUInt16(buf, 0) : (ushort)0;
    }

    public uint ReadUInt32(IntPtr address)
    {
        byte[] buf = new byte[4];
        return ReadMemory(address, buf) ? BitConverter.ToUInt32(buf, 0) : 0u;
    }

    public int ReadInt32(IntPtr address)
    {
        byte[] buf = new byte[4];
        return ReadMemory(address, buf) ? BitConverter.ToInt32(buf, 0) : 0;
    }

    public int[] ReadInt32Array(IntPtr address, int count)
    {
        int[] result = new int[count];
        byte[] buf = new byte[count * 4];
        if (ReadMemory(address, buf))
            Buffer.BlockCopy(buf, 0, result, 0, buf.Length);
        return result;
    }

    public byte[] ReadBytes(IntPtr address, int count)
    {
        byte[] buf = new byte[count];
        ReadMemory(address, buf);
        return buf;
    }

    public void Dispose() { Detach(); GC.SuppressFinalize(this); }
}

public sealed record ProcessMemoryRegion(long BaseAddress, byte[] Data);
