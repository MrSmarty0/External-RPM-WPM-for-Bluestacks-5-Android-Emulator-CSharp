using System;
using System.Text;
using System.Threading;

namespace BluestacksRpmWpm;

public static class BluestacksMemory
{
    private static readonly MemoryEngine Engine = new();
    private static ulong _cr3;
    private static ulong _mm;
    private static string _package = "";

    public static bool IsReady => Engine.IsInitialized && _cr3 != 0;
    public static ulong Cr3 => _cr3;
    public static string DetectedPackage => _package;

    public static void ClearCaches() => Engine.ClearCaches();

    public static void Shutdown()
    {
        Engine.Shutdown();
        _cr3 = 0;
        _mm = 0;
        _package = "";
    }

    private static string ReadGuestCStr(ulong kernelVa, int maxLen = 128)
    {
        byte[] raw = Engine.ReadGuestKernel(kernelVa, maxLen);
        if (raw == null) return "";
        int nul = Array.IndexOf(raw, (byte)0);
        int len = nul >= 0 ? nul : raw.Length;
        return Encoding.UTF8.GetString(raw, 0, len).Trim();
    }

    public static bool Setup(string packageName = "auto")
    {
        for (int attempt = 0; attempt < 10; attempt++)
        {
            if (Engine.Initialize("HD-Player.exe"))
            {
                ulong cur = KernelStructs.InitTask;
                var visited = new System.Collections.Generic.HashSet<ulong>();
                for (int i = 0; i < 4096 && KernelStructs.IsLikelyGuestKernelPointer(cur) && visited.Add(cur); i++)
                {
                    ulong mm = Engine.ReadGuestKernelU64(cur + KernelStructs.TaskMmOffset) ?? 0;
                    if (KernelStructs.IsLikelyGuestKernelPointer(mm))
                    {
                        string comm = ReadGuestCStr(cur + KernelStructs.TaskCommOffset, 16);
                        string cmdline = "";
                        ulong argStart = Engine.ReadGuestKernelU64(mm + KernelStructs.MmArgStartOffset) ?? 0;
                        ulong argEnd = Engine.ReadGuestKernelU64(mm + KernelStructs.MmArgEndOffset) ?? 0;
                        ulong pgdVa = Engine.ReadGuestKernelU64(mm + KernelStructs.MmPgdOffset) ?? 0;
                        ulong cr3 = KernelStructs.KernelVaToPa(pgdVa) ?? 0;

                        if (cr3 != 0 && argStart != 0 && argEnd > argStart)
                        {
                            int len = (int)Math.Min(128, argEnd - argStart);
                            byte[] rawCmd = Engine.ReadGva(cr3, argStart, len);
                            if (rawCmd != null)
                            {
                                int nul = Array.IndexOf(rawCmd, (byte)0);
                                cmdline = Encoding.UTF8.GetString(rawCmd, 0, nul >= 0 ? nul : rawCmd.Length);
                            }
                        }

                        if (cr3 != 0 && (KernelStructs.MatchesTaskName(cmdline, packageName) || KernelStructs.MatchesTaskName(comm, packageName)))
                        {
                            _mm = mm;
                            _cr3 = cr3;
                            _package = !string.IsNullOrEmpty(cmdline) ? cmdline : comm;
                            return true;
                        }
                    }

                    ulong nxt = Engine.ReadGuestKernelU64(cur + KernelStructs.TaskTasksOffset) ?? 0;
                    if (nxt == 0) break;
                    cur = nxt - KernelStructs.TaskTasksOffset;
                }
            }
            Engine.Shutdown();
            Thread.Sleep(500);
        }
        return false;
    }

    public static ulong GetModuleBase(string moduleName, int index = 1)
    {
        if (!IsReady || _mm == 0) return 0;
        ulong vma = Engine.ReadGuestKernelU64(_mm + KernelStructs.MmMmapOffset) ?? 0;
        int hits = 0;
        for (int i = 0; i < 8192 && KernelStructs.IsLikelyGuestKernelPointer(vma); i++)
        {
            ulong vmFile = Engine.ReadGuestKernelU64(vma + KernelStructs.VmaVmFileOffset) ?? 0;
            if (KernelStructs.IsLikelyGuestKernelPointer(vmFile))
            {
                ulong dentry = Engine.ReadGuestKernelU64(vmFile + KernelStructs.FileDentryOffset) ?? 0;
                if (KernelStructs.IsLikelyGuestKernelPointer(dentry))
                {
                    ulong namePtr = Engine.ReadGuestKernelU64(dentry + KernelStructs.DentryNameStrPtrOffset) ?? 0;
                    string name = KernelStructs.IsLikelyGuestKernelPointer(namePtr) ? ReadGuestCStr(namePtr, 96) : "";
                    if (string.IsNullOrEmpty(name))
                        name = ReadGuestCStr(dentry + KernelStructs.DentryInameOffset, 32);

                    if (string.Equals(name, moduleName, StringComparison.OrdinalIgnoreCase))
                    {
                        hits++;
                        if (hits == index)
                            return Engine.ReadGuestKernelU64(vma + KernelStructs.VmaVmStartOffset) ?? 0;
                    }
                }
            }
            vma = Engine.ReadGuestKernelU64(vma + KernelStructs.VmaVmNextOffset) ?? 0;
        }
        return 0;
    }

    public static byte[] RawRead(ulong addr, int size)
    {
        if (!IsReady || addr <= 0x1000) return null;
        return KernelStructs.IsLikelyGuestKernelPointer(addr)
            ? Engine.ReadGuestKernel(addr, size)
            : Engine.ReadGva(_cr3, addr, size);
    }

    public static bool RawWrite(ulong addr, byte[] data)
    {
        if (!IsReady || addr <= 0x1000 || data == null || data.Length == 0) return false;
        return Engine.WriteGva(_cr3, addr, data);
    }

    public static uint? ReadUInt32(ulong addr)
    {
        byte[] b = RawRead(addr, 4);
        return b == null ? null : BitConverter.ToUInt32(b, 0);
    }

    public static int? ReadInt32(ulong addr)
    {
        byte[] b = RawRead(addr, 4);
        return b == null ? null : BitConverter.ToInt32(b, 0);
    }

    public static short? ReadInt16(ulong addr)
    {
        byte[] b = RawRead(addr, 2);
        return b == null ? null : BitConverter.ToInt16(b, 0);
    }

    public static bool ReadBool(ulong addr)
    {
        byte[] b = RawRead(addr, 1);
        return b != null && b[0] != 0;
    }

    public static float? ReadSingle(ulong addr)
    {
        byte[] b = RawRead(addr, 4);
        return b == null ? null : BitConverter.ToSingle(b, 0);
    }

    public static string ReadUnityString(ulong strPtr)
    {
        if (strPtr == 0) return "";
        int len = ReadInt32(strPtr + 0x8) ?? 0;
        if (len <= 0 || len > 64) return "";
        byte[] raw = RawRead(strPtr + 0xC, len * 2);
        if (raw == null) return "";
        return Encoding.Unicode.GetString(raw).TrimEnd('\0');
    }

    public static bool WriteUInt32(ulong addr, uint value) => RawWrite(addr, BitConverter.GetBytes(value));
    public static bool WriteSingle(ulong addr, float value) => RawWrite(addr, BitConverter.GetBytes(value));
}
