using System.Collections.Generic;

namespace BluestacksRpmWpm;

public static class Namegun
{
    public readonly struct GunInfo
    {
        public readonly string Name;
        public readonly string Icon;
        public readonly bool IsSpecial;
        public readonly bool HasLevels;

        public GunInfo(string name, string icon, bool isSpecial = false, bool hasLevels = false)
        {
            Name = name;
            Icon = icon;
            IsSpecial = isSpecial;
            HasLevels = hasLevels;
        }
    }

    private static readonly Dictionary<int, GunInfo> GunData = new()
    {
        { 6016, new GunInfo("CALL AIRDROP", "", true) },
        { 10006, new GunInfo("DROP TRUCK", "", true) },
        { -15524 + 25000, new GunInfo("Mini Healing Drone", "", true) },
        { -15521 + 25000, new GunInfo("Mini Healing Drone (1 USE)", "", true) },
        { 21001, new GunInfo("Heal Pistol", "\ue066", true) },
        { 21002, new GunInfo("M590", "\ue084", true) },

        { 0, new GunInfo("AK47", "\ue074") },
        { 2, new GunInfo("M4A1", "\ue075") },
        { 80, new GunInfo("M4A1-I", "\ue075", false, true) },
        { 81, new GunInfo("M4A1-II", "\ue075", false, true) },
        { 82, new GunInfo("M4A1-III", "\ue075", false, true) },
        { 6, new GunInfo("AK47", "\ue074") },
        { 11, new GunInfo("M14", "\ue079") },
        { 63, new GunInfo("M14-I", "\ue079", false, true) },
        { 126, new GunInfo("M14-II", "\ue079", false, true) },
        { 127, new GunInfo("M14-III", "\ue079", false, true) },
        { 12, new GunInfo("SCAR", "\ue078") },
        { 178, new GunInfo("SCAR-I", "\ue078", false, true) },
        { 179, new GunInfo("SCAR-II", "\ue078", false, true) },
        { 180, new GunInfo("SCAR-III", "\ue078", false, true) },
        { 14, new GunInfo("GROZA", "\ue07b") },
        { 70, new GunInfo("GROZA-X", "\ue07b", false, true) },
        { 24, new GunInfo("FAMAS", "\ue07a") },
        { 67, new GunInfo("FAMAS-I", "\ue07a", false, true) },
        { 130, new GunInfo("FAMAS-II", "\ue07a", false, true) },
        { 131, new GunInfo("FAMAS-III", "\ue07a", false, true) },
        { 28, new GunInfo("XM8", "\ue077") },
        { 33, new GunInfo("AN94", "\ue07d") },
        { 39, new GunInfo("Plasma", "\ue07c") },
        { 46, new GunInfo("AUG", "\ue076") },
        { 193, new GunInfo("AUG-I", "\ue076", false, true) },
        { 194, new GunInfo("AUG-II", "\ue076", false, true) },
        { 195, new GunInfo("AUG-III", "\ue076", false, true) },
        { 47, new GunInfo("PARAFAL", "\ue07f") },
        { 57, new GunInfo("SNIPER", "\ue07e") },
        { 73, new GunInfo("G36-ASSAULT", "\ue087") },
        { 74, new GunInfo("G36-RANGE", "\ue087") },

        { 18, new GunInfo("SKS", "\ue071") },
        { 26, new GunInfo("SVD", "\ue070") },
        { 72, new GunInfo("SVD-Y", "\ue070", false, true) },
        { 48, new GunInfo("Woodpecker", "\ue073") },
        { 89, new GunInfo("AC80", "\ue072") },

        { 19, new GunInfo("M249", "\ue06f") },
        { 71, new GunInfo("M249-X", "\ue06f", false, true) },
        { 30, new GunInfo("M60", "\ue06e") },
        { 61, new GunInfo("M60-I", "\ue06e", false, true) },
        { 122, new GunInfo("M60-II", "\ue06e", false, true) },
        { 123, new GunInfo("M60-III", "\ue06e", false, true) },
        { 54, new GunInfo("Kord", "") },

        { 7, new GunInfo("UMP", "\ue063") },
        { 8, new GunInfo("MP5", "\ue061") },
        { 60, new GunInfo("MP5-I", "\ue061", false, true) },
        { 120, new GunInfo("MP5-II", "\ue061", false, true) },
        { 121, new GunInfo("MP5-III", "\ue061", false, true) },
        { 13, new GunInfo("VSS", "\ue065") },
        { 62, new GunInfo("VSS-I", "\ue065", false, true) },
        { 124, new GunInfo("VSS-II", "\ue065", false, true) },
        { 125, new GunInfo("VSS-III", "\ue065", false, true) },
        { 15, new GunInfo("MP40", "\ue064") },
        { 32, new GunInfo("P90", "\ue069") },
        { 35, new GunInfo("CG15", "\ue067") },
        { 43, new GunInfo("THOMPSON", "\ue06b") },
        { 49, new GunInfo("Vector", "\ue06a") },
        { 69, new GunInfo("DOUBLE-VECTOR", "\ue088") },
        { 88, new GunInfo("MAC10", "\ue06d") },
        { 228, new GunInfo("MAC10-I", "\ue06d", false, true) },
        { 229, new GunInfo("MAC10-II", "\ue06d", false, true) },
        { 230, new GunInfo("MAC10-III", "\ue06d", false, true) },
        { 150, new GunInfo("Bizon", "\ue06c") },

        { 5, new GunInfo("M1014", "\ue059") },
        { 184, new GunInfo("M1014-I", "\ue059", false, true) },
        { 185, new GunInfo("M1014-II", "\ue059", false, true) },
        { 186, new GunInfo("M1014-III", "\ue059", false, true) },
        { 29, new GunInfo("SPAS12", "\ue05a") },
        { 41, new GunInfo("M1887", "\ue05d") },
        { 119, new GunInfo("M1887-X", "\ue05d", false, true) },
        { 50, new GunInfo("MAG-7", "\ue05b") },
        { 86, new GunInfo("EXTRA AMMO", "\ue05f") },
        { 181, new GunInfo("Trogon-Shotgun", "\ue05e") },
        { 182, new GunInfo("Trogon-Grenade", "\ue05e") },

        { 4, new GunInfo("AWM", "\ue04f") },
        { 65, new GunInfo("AWM-Y", "\ue04f", false, true) },
        { 21, new GunInfo("Kar98K", "\ue050", false, true) },
        { 64, new GunInfo("Kar98K-I", "\ue050", false, true) },
        { 128, new GunInfo("Kar98K-II", "\ue050", false, true) },
        { 129, new GunInfo("Kar98K-III", "\ue050", false, true) },
        { 45, new GunInfo("M82B", "\ue053") },
        { 75, new GunInfo("M24", "\ue054") },
        { 78, new GunInfo("HEALING FIELD", "") },
        { 197, new GunInfo("VSK94", "\ue056") },

        { 3, new GunInfo("USP", "\ue04e") },
        { 56, new GunInfo("USP-2", "\ue060", false, true) },
        { 9, new GunInfo("Desert Eagle", "\ue051") },
        { 10, new GunInfo("G18", "\ue052") },
        { 20, new GunInfo("M1873", "\ue057") },
        { 25, new GunInfo("M500", "\ue058") },
        { 55, new GunInfo("M1917", "\ue05c") },
        { 58, new GunInfo("Mini Uzi", "\ue062") },
        { 93, new GunInfo("Healing Gun", "\ue066") },

        { 16, new GunInfo("Pan", "\ue04a") },
        { 17, new GunInfo("Machete", "\ue04b") },
        { 27, new GunInfo("Bat", "\ue04c") },
        { 34, new GunInfo("Katana", "\ue04d") },
        { 51, new GunInfo("Scythe", "\ue04d") },
        { 53, new GunInfo("FF Knife", "\ue085") },
        { 1, new GunInfo("Fist", "\ue005") },

        { 601, new GunInfo("Grenade", "\ue080") },
        { 603, new GunInfo("Smoke Grenade", "\ue086") },
        { 1201, new GunInfo("Gloo Wall", "\ue081") },
        { 1204, new GunInfo("Gloo Wall", "\ue081") },
        { 602, new GunInfo("Flash Grenade", "\ue082") },
        { 608, new GunInfo("Freeze Bomb", "\ue083") },

        { 23, new GunInfo("M79", "") },
        { 36, new GunInfo("RGS-50", "") },
        { 196, new GunInfo("FGL-24", "") },
        { 100, new GunInfo("Flamethrower", "\ue068") },
        { 99, new GunInfo("Shield Gun", "") },
        { 617, new GunInfo("Gel Breaker", "") },
        { 1401, new GunInfo("Landmines", "") },
        { 1006, new GunInfo("Mini Drone", "") },
        { 1015, new GunInfo("Supply Crate", "") },
    };

    public static string GetGunName(short gunId)
    {
        int adjusted = gunId < 0 ? gunId + 25000 : gunId;
        if (GunData.TryGetValue(adjusted, out var info) && (!string.IsNullOrEmpty(info.Name) || info.IsSpecial))
            return info.Name;
        return "";
    }

    public static string GetBaseName(string fullName)
    {
        if (string.IsNullOrEmpty(fullName)) return "";
        int dash = fullName.LastIndexOf('-');
        if (dash >= 0)
        {
            string suffix = fullName.Substring(dash + 1);
            if (suffix is "I" or "II" or "III" or "X" or "Y" or "2")
                return fullName.Substring(0, dash);
        }
        return fullName;
    }

    public static string GetGunIcon(short gunId)
    {
        int adjusted = gunId < 0 ? gunId + 25000 : gunId;
        if (!GunData.TryGetValue(adjusted, out var info)) return "";
        if (!string.IsNullOrEmpty(info.Icon)) return info.Icon;
        return info.Name ?? "";
    }
}
