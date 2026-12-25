namespace BluestacksRpmWpm;

public static class KernelStructs
{
    public const ulong LinuxDirectMapBase = 0xFFFF888000000000UL;
    public const ulong LinuxDirectMapEnd = 0xFFFFC87FFFFFFFFFUL;
    public const ulong LinuxLegacyDirectMapBase = 0xFFFF880000000000UL;
    public const ulong LinuxLegacyDirectMapEnd = 0xFFFFC7FFFFFFFFFFUL;
    public const ulong LinuxKernelImageBase = 0xFFFFFFFF80000000UL;
    public const ulong LinuxKernelImageEnd = 0xFFFFFFFFFF000000UL;

    public const ulong InitTask = 0xFFFFFFFF822147C0UL;

    public const ulong TaskTasksOffset = 0x470;
    public const ulong TaskMmOffset = 0x4C0;
    public const ulong TaskCommOffset = 0x720;

    public const ulong MmMmapOffset = 0x000;
    public const ulong MmPgdOffset = 0x050;
    public const ulong MmArgStartOffset = 0x138;
    public const ulong MmArgEndOffset = 0x140;

    public const ulong VmaVmStartOffset = 0x000;
    public const ulong VmaVmNextOffset = 0x010;
    public const ulong VmaVmFileOffset = 0x0A0;

    public const ulong FileDentryOffset = 0x018;
    public const ulong DentryNameStrPtrOffset = 0x028;
    public const ulong DentryInameOffset = 0x038;

    public static bool IsLikelyGuestKernelPointer(ulong addr) => addr >= 0xFFFF800000000000UL;

    public static ulong? KernelVaToPa(ulong kernelVa)
    {
        if (kernelVa >= LinuxDirectMapBase && kernelVa <= LinuxDirectMapEnd)
            return kernelVa - LinuxDirectMapBase;
        if (kernelVa >= LinuxLegacyDirectMapBase && kernelVa <= LinuxLegacyDirectMapEnd)
            return kernelVa - LinuxLegacyDirectMapBase;
        if (kernelVa >= LinuxKernelImageBase && kernelVa <= LinuxKernelImageEnd)
            return kernelVa - LinuxKernelImageBase;
        return null;
    }

    public static bool MatchesTaskName(string taskName, string packageName)
    {
        if (string.IsNullOrEmpty(packageName)) return true;
        if (string.Equals(taskName, packageName, System.StringComparison.OrdinalIgnoreCase)) return true;
        if (taskName.IndexOf(packageName, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
        if (string.Equals(packageName, "auto", System.StringComparison.OrdinalIgnoreCase))
            return taskName.IndexOf("freefire", System.StringComparison.OrdinalIgnoreCase) >= 0;
        return false;
    }
}
