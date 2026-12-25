using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace BluestacksRpmWpm;

public sealed class MemoryEngine : IDisposable
{
    private const uint ProcessQueryInformation = 0x0400;
    private const uint ProcessVmOperation = 0x0008;
    private const uint ProcessVmRead = 0x0010;
    private const uint ProcessVmWrite = 0x0020;
    private const uint Th32csSnapProcess = 0x00000002;
    private const uint MemCommit = 0x1000;
    private const uint PageReadWrite = 0x04;
    private const uint PageExecuteReadWrite = 0x40;

    private const ulong VmCpuCount = 0x3C;
    private const ulong VmReadCounter = 0x10AFF0;
    private const ulong VmDirectRamWindow = 0x104000;
    private const ulong VmRamRangeMode = 0x106019;
    private const ulong VmRangeCache = 0x106050;
    private const ulong VmRangeTreeRoot = 0x106098;
    private const ulong VmMmio2Table = 0x1060B0;
    private const ulong VmChunkCache = 0x106860;
    private const ulong VmChunkTreeRoot = 0x106C60;
    private const ulong VmPageMapCache = 0x106C80;
    private const ulong VmCpuArray = 0x11FE00;
    private const ulong ExpectedPvcpuDelta = 0x120000;

    private const ulong RangeStart = 0x0;
    private const ulong RangeSize = 0x8;
    private const ulong RangeHostBase = 0x30;
    private const ulong RangeLeft = 0x50;
    private const ulong RangeRight = 0x58;
    private const ulong RangePageDescTable = 0x70;
    private const ulong RangePageDescStride = 0x10;
    private const ulong PageDescState = 0x0;
    private const ulong PageDescInfo = 0x8;

    private const ulong ChunkNodeLeft = 0x0;
    private const ulong ChunkNodeRight = 0x8;
    private const ulong ChunkNodeKey = 0x10;
    private const ulong ChunkHostBase = 0x28;
    private const ulong MmioRangeHostBase = 0x70;
    private const ulong PageMapCacheStride = 0x20;
    private const ulong PageMapCachedTag = 0x0;
    private const ulong PageMapHostBase = 0x18;

    private const ulong PageSize = 0x1000;
    private const ulong PageMask = ~0xFFFUL;
    private const ulong PageOffsetMask = 0xFFFUL;
    private const ulong LongModePageFrameMask = 0x000FFFFFFFFFF000UL;
    private const ulong LargePageMask = 0x000FFFFFFFE00000UL;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct ProcessEntry32W
    {
        public uint dwSize;
        public uint cntUsage;
        public uint th32ProcessID;
        public IntPtr th32DefaultHeapID;
        public uint th32ModuleID;
        public uint cntThreads;
        public uint th32ParentProcessID;
        public int pcPriClassBase;
        public uint dwFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szExeFile;
    }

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

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr CreateToolhelp32Snapshot(uint dwFlags, uint th32ProcessID);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32FirstW(IntPtr hSnapshot, ref ProcessEntry32W lppe);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool Process32NextW(IntPtr hSnapshot, ref ProcessEntry32W lppe);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern UIntPtr VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out MemoryBasicInformation lpBuffer, UIntPtr dwLength);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool ReadProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, [Out] byte[] lpBuffer, int dwSize, out IntPtr lpNumberOfBytesRead);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool WriteProcessMemory(IntPtr hProcess, IntPtr lpBaseAddress, byte[] lpBuffer, int nSize, out IntPtr lpNumberOfBytesWritten);

    private IntPtr _handle = IntPtr.Zero;
    private ulong _pvm;
    private readonly byte[] _scratch8 = new byte[8];
    private readonly Dictionary<(ulong Cr3, ulong Page), ulong> _gvaPhysCache = new();
    private readonly Dictionary<ulong, ulong> _physHostCache = new();

    public bool IsInitialized => _handle != IntPtr.Zero && _pvm != 0;

    public void ClearCaches()
    {
        _gvaPhysCache.Clear();
        _physHostCache.Clear();
    }

    public void Shutdown()
    {
        if (_handle != IntPtr.Zero)
        {
            CloseHandle(_handle);
            _handle = IntPtr.Zero;
        }
        _pvm = 0;
        ClearCaches();
    }

    public void Dispose() => Shutdown();

    private static bool IsUserPtr(ulong val) => val >= 0x10000UL && val < 0x00007FFFFFFFFFFFUL;

    private static uint FindProcessId(string exeName)
    {
        IntPtr snap = CreateToolhelp32Snapshot(Th32csSnapProcess, 0);
        if (snap == new IntPtr(-1)) return 0;
        try
        {
            var entry = new ProcessEntry32W { dwSize = (uint)Marshal.SizeOf<ProcessEntry32W>() };
            if (!Process32FirstW(snap, ref entry)) return 0;
            do
            {
                if (string.Equals(entry.szExeFile, exeName, StringComparison.OrdinalIgnoreCase))
                    return entry.th32ProcessID;
            } while (Process32NextW(snap, ref entry));
            return 0;
        }
        finally
        {
            CloseHandle(snap);
        }
    }

    public bool Initialize(string processName = "HD-Player.exe")
    {
        Shutdown();
        uint pid = FindProcessId(processName);
        if (pid == 0) return false;

        _handle = OpenProcess(ProcessQueryInformation | ProcessVmRead | ProcessVmWrite | ProcessVmOperation, false, pid);
        if (_handle == IntPtr.Zero) return false;

        _pvm = LocatePvm();
        if (_pvm == 0)
        {
            Shutdown();
            return false;
        }
        return true;
    }

    public byte[] ReadHost(ulong addr, int size)
    {
        if (_handle == IntPtr.Zero || !IsUserPtr(addr) || size <= 0) return null;
        byte[] buf = new byte[size];
        if (!ReadProcessMemory(_handle, (IntPtr)addr, buf, size, out IntPtr got) || got.ToInt64() != size)
            return null;
        return buf;
    }

    public bool WriteHost(ulong addr, byte[] data)
    {
        if (_handle == IntPtr.Zero || !IsUserPtr(addr) || data == null || data.Length == 0) return false;
        return WriteProcessMemory(_handle, (IntPtr)addr, data, data.Length, out IntPtr written) && written.ToInt64() == data.Length;
    }

    private ulong? ReadHostU64(ulong addr)
    {
        if (_handle == IntPtr.Zero || !IsUserPtr(addr)) return null;
        if (!ReadProcessMemory(_handle, (IntPtr)addr, _scratch8, 8, out IntPtr got) || got.ToInt64() != 8)
            return null;
        return BitConverter.ToUInt64(_scratch8, 0);
    }

    private uint? ReadHostU32(ulong addr)
    {
        if (_handle == IntPtr.Zero || !IsUserPtr(addr)) return null;
        if (!ReadProcessMemory(_handle, (IntPtr)addr, _scratch8, 4, out IntPtr got) || got.ToInt64() != 4)
            return null;
        return BitConverter.ToUInt32(_scratch8, 0);
    }

    private byte? ReadHostU8(ulong addr)
    {
        if (_handle == IntPtr.Zero || !IsUserPtr(addr)) return null;
        if (!ReadProcessMemory(_handle, (IntPtr)addr, _scratch8, 1, out IntPtr got) || got.ToInt64() != 1)
            return null;
        return _scratch8[0];
    }

    private ulong LocatePvm()
    {
        ulong addr = 0;
        UIntPtr mbiSize = (UIntPtr)Marshal.SizeOf<MemoryBasicInformation>();
        while (VirtualQueryEx(_handle, (IntPtr)addr, out MemoryBasicInformation mbi, mbiSize) == mbiSize)
        {
            uint prot = mbi.Protect & 0xFF;
            ulong rSize = mbi.RegionSize.ToUInt64();
            if (mbi.State == MemCommit && (prot == PageReadWrite || prot == PageExecuteReadWrite) && rSize >= 128 * 1024)
            {
                ulong cand = (ulong)mbi.BaseAddress.ToInt64();
                uint? cpuCount = ReadHostU32(cand + VmCpuCount);
                ulong? cpu0 = ReadHostU64(cand + VmCpuArray);
                if (cpuCount is >= 1 and <= 8 && cpu0 == cand + ExpectedPvcpuDelta)
                {
                    foreach (ulong off in new[] { VmReadCounter, 0x10AF60UL, 0x10AF40UL })
                    {
                        ulong? rc = ReadHostU64(cand + off);
                        if (rc is > 0 and <= 1_000_000_000_000UL) return cand;
                    }
                }
            }
            ulong nxt = (ulong)mbi.BaseAddress.ToInt64() + rSize;
            if (nxt <= addr) break;
            addr = nxt;
        }
        return 0;
    }

    private ulong? FindPhysicalRange(ulong guestPhys)
    {
        ulong slot = (guestPhys >> 20) & 0x7;
        ulong? cached = ReadHostU64(_pvm + VmRangeCache + slot * 8);
        if (cached.HasValue && IsUserPtr(cached.Value))
        {
            ulong? s = ReadHostU64(cached.Value + RangeStart);
            ulong? sz = ReadHostU64(cached.Value + RangeSize);
            if (s.HasValue && sz.HasValue && guestPhys >= s.Value && guestPhys < s.Value + sz.Value)
                return cached.Value;
        }

        ulong? node = ReadHostU64(_pvm + VmRangeTreeRoot);
        for (int i = 0; i < 64 && node.HasValue && IsUserPtr(node.Value); i++)
        {
            ulong? s = ReadHostU64(node.Value + RangeStart);
            ulong? sz = ReadHostU64(node.Value + RangeSize);
            if (!s.HasValue || !sz.HasValue) break;
            if (guestPhys < s.Value) node = ReadHostU64(node.Value + RangeLeft);
            else if (guestPhys >= s.Value + sz.Value) node = ReadHostU64(node.Value + RangeRight);
            else return node.Value;
        }
        return null;
    }

    private ulong? FindChunkHost(uint chunkId)
    {
        ulong slot = chunkId & 0x3FUL;
        ulong? node = ReadHostU64(_pvm + VmChunkCache + slot * 8);
        if (node.HasValue && IsUserPtr(node.Value) && ReadHostU32(node.Value + ChunkNodeKey) == chunkId)
            return ReadHostU64(node.Value + ChunkHostBase);

        node = ReadHostU64(_pvm + VmChunkTreeRoot);
        for (int i = 0; i < 64 && node.HasValue && IsUserPtr(node.Value); i++)
        {
            uint? k = ReadHostU32(node.Value + ChunkNodeKey);
            if (!k.HasValue) break;
            if (chunkId < k.Value) node = ReadHostU64(node.Value + ChunkNodeLeft);
            else if (chunkId > k.Value) node = ReadHostU64(node.Value + ChunkNodeRight);
            else return ReadHostU64(node.Value + ChunkHostBase);
        }
        return null;
    }

    private ulong? MapPhysicalToHost(ulong guestPhys)
    {
        ulong page = guestPhys & PageMask;
        if (_physHostCache.TryGetValue(page, out ulong cached))
            return cached | (guestPhys & PageOffsetMask);

        ulong slot = (guestPhys >> 12) & 0xFF;
        ulong entry = _pvm + VmPageMapCache + slot * PageMapCacheStride;
        if (ReadHostU64(entry + PageMapCachedTag) == page)
        {
            ulong? hb = ReadHostU64(entry + PageMapHostBase);
            if (hb.HasValue && IsUserPtr(hb.Value))
            {
                _physHostCache[page] = hb.Value;
                return hb.Value | (guestPhys & PageOffsetMask);
            }
        }

        ulong? rng = FindPhysicalRange(guestPhys);
        if (!rng.HasValue) return null;
        ulong? rstart = ReadHostU64(rng.Value + RangeStart);
        if (!rstart.HasValue) return null;

        ulong pidx = (guestPhys - rstart.Value) >> 12;
        ulong desc = rng.Value + RangePageDescTable + pidx * RangePageDescStride;
        ulong? state = ReadHostU64(desc + PageDescState);
        uint? info = ReadHostU32(desc + PageDescInfo);
        if (!state.HasValue || !info.HasValue) return null;

        uint pclass = (uint)((state.Value >> 51) & 0x7);
        uint kind = (uint)((state.Value >> 48) & 0x3);
        byte rmode = ReadHostU8(_pvm + VmRamRangeMode) ?? 0;

        ulong? hbase = null;
        if (pclass != 2 && pclass != 3 && rmode != 0)
        {
            ulong? rhb = ReadHostU64(rng.Value + RangeHostBase);
            if (rhb.HasValue && IsUserPtr(rhb.Value))
                hbase = rhb.Value + ((guestPhys - rstart.Value) & PageMask);
        }
        else if (kind == 0)
        {
            hbase = _pvm + VmDirectRamWindow;
        }
        else if (pclass == 2 || pclass == 3)
        {
            uint mmioId = info.Value >> 24;
            uint mmioPage = info.Value & 0x00FFFFFF;
            ulong? mr = ReadHostU64(_pvm + VmMmio2Table + mmioId * 8);
            if (mr.HasValue && IsUserPtr(mr.Value))
            {
                ulong? hb = ReadHostU64(mr.Value + MmioRangeHostBase);
                if (hb.HasValue && IsUserPtr(hb.Value)) hbase = hb.Value + ((ulong)mmioPage << 12);
            }
        }
        else
        {
            uint chunkId = info.Value >> 9;
            uint pageInChunk = info.Value & 0x1FF;
            if (chunkId != 0)
            {
                ulong? chb = FindChunkHost(chunkId);
                if (chb.HasValue && IsUserPtr(chb.Value)) hbase = chb.Value + ((ulong)pageInChunk << 12);
            }
        }

        if (!hbase.HasValue) return null;
        _physHostCache[page] = hbase.Value;
        return hbase.Value | (guestPhys & PageOffsetMask);
    }

    public byte[] ReadGuestPhysical(ulong guestPhys, int size)
    {
        byte[] result = new byte[size];
        int copied = 0;
        while (copied < size)
        {
            ulong cur = guestPhys + (ulong)copied;
            int chunk = Math.Min(size - copied, (int)(PageSize - (cur & PageOffsetMask)));
            ulong? haddr = MapPhysicalToHost(cur);
            if (!haddr.HasValue) return null;
            byte[] part = ReadHost(haddr.Value, chunk);
            if (part == null) return null;
            Buffer.BlockCopy(part, 0, result, copied, chunk);
            copied += chunk;
        }
        return result;
    }

    public bool WriteGuestPhysical(ulong guestPhys, byte[] data)
    {
        int copied = 0;
        while (copied < data.Length)
        {
            ulong cur = guestPhys + (ulong)copied;
            int chunk = Math.Min(data.Length - copied, (int)(PageSize - (cur & PageOffsetMask)));
            ulong? haddr = MapPhysicalToHost(cur);
            if (!haddr.HasValue) return false;
            byte[] slice = new byte[chunk];
            Buffer.BlockCopy(data, copied, slice, 0, chunk);
            if (!WriteHost(haddr.Value, slice)) return false;
            copied += chunk;
        }
        return true;
    }

    public byte[] ReadGuestKernel(ulong kernelVa, int size)
    {
        ulong? pa = KernelStructs.KernelVaToPa(kernelVa);
        return pa.HasValue ? ReadGuestPhysical(pa.Value, size) : null;
    }

    public ulong? ReadGuestKernelU64(ulong kernelVa)
    {
        byte[] b = ReadGuestKernel(kernelVa, 8);
        return b == null ? null : BitConverter.ToUInt64(b, 0);
    }

    private ulong? ReadPhysU64(ulong pa)
    {
        byte[] b = ReadGuestPhysical(pa, 8);
        return b == null ? null : BitConverter.ToUInt64(b, 0);
    }

    public ulong? TranslateGuestVa(ulong guestCr3, ulong guestVa)
    {
        ulong canon = guestVa >> 47;
        if (canon != 0 && canon != 0x1FFFF) return null;
        var key = (guestCr3, guestVa & PageMask);
        if (_gvaPhysCache.TryGetValue(key, out ulong cached))
            return cached | (guestVa & PageOffsetMask);

        ulong? pml4e = ReadPhysU64((guestCr3 & LongModePageFrameMask) + ((guestVa >> 39) & 0x1FF) * 8);
        if (!pml4e.HasValue || (pml4e.Value & 1) == 0) return null;
        ulong? pdpte = ReadPhysU64((pml4e.Value & LongModePageFrameMask) + ((guestVa >> 30) & 0x1FF) * 8);
        if (!pdpte.HasValue || (pdpte.Value & 1) == 0) return null;
        if ((pdpte.Value & (1UL << 7)) != 0)
        {
            ulong r1 = (pdpte.Value & LargePageMask) | (guestVa & 0x3FFFFFFFUL);
            _gvaPhysCache[key] = r1 & PageMask;
            return r1;
        }
        ulong? pde = ReadPhysU64((pdpte.Value & LongModePageFrameMask) + ((guestVa >> 21) & 0x1FF) * 8);
        if (!pde.HasValue || (pde.Value & 1) == 0) return null;
        if ((pde.Value & (1UL << 7)) != 0)
        {
            ulong r2 = (pde.Value & LargePageMask) | (guestVa & 0x1FFFFFUL);
            _gvaPhysCache[key] = r2 & PageMask;
            return r2;
        }
        ulong? pte = ReadPhysU64((pde.Value & LongModePageFrameMask) + ((guestVa >> 12) & 0x1FF) * 8);
        if (!pte.HasValue || (pte.Value & 1) == 0) return null;
        ulong res = (pte.Value & LongModePageFrameMask) | (guestVa & PageOffsetMask);
        _gvaPhysCache[key] = res & PageMask;
        return res;
    }

    public byte[] ReadGva(ulong guestCr3, ulong guestVa, int size)
    {
        byte[] result = new byte[size];
        int copied = 0;
        while (copied < size)
        {
            ulong cur = guestVa + (ulong)copied;
            int chunk = Math.Min(size - copied, (int)(PageSize - (cur & PageOffsetMask)));
            ulong? pa = TranslateGuestVa(guestCr3, cur);
            if (!pa.HasValue) return null;
            byte[] part = ReadGuestPhysical(pa.Value, chunk);
            if (part == null) return null;
            Buffer.BlockCopy(part, 0, result, copied, chunk);
            copied += chunk;
        }
        return result;
    }

    public bool WriteGva(ulong guestCr3, ulong guestVa, byte[] data)
    {
        int copied = 0;
        while (copied < data.Length)
        {
            ulong cur = guestVa + (ulong)copied;
            int chunk = Math.Min(data.Length - copied, (int)(PageSize - (cur & PageOffsetMask)));
            ulong? pa = TranslateGuestVa(guestCr3, cur);
            if (!pa.HasValue) return false;
            byte[] slice = new byte[chunk];
            Buffer.BlockCopy(data, copied, slice, 0, chunk);
            if (!WriteGuestPhysical(pa.Value, slice)) return false;
            copied += chunk;
        }
        return true;
    }
}
