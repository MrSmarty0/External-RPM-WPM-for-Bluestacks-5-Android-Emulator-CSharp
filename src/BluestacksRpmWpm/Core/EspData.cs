using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;

namespace BluestacksRpmWpm;

public struct Vec3
{
    public float X, Y, Z;
    public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
    public bool IsZero => X == 0f && Y == 0f && Z == 0f;
    public float DistanceTo(Vec3 o)
    {
        float dx = X - o.X, dy = Y - o.Y, dz = Z - o.Z;
        return (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
    }
    public static Vec3 Lerp(Vec3 a, Vec3 b, float t) =>
        new(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t);
    public static Vec3 Normalize(Vec3 v)
    {
        float len = (float)Math.Sqrt(v.X * v.X + v.Y * v.Y + v.Z * v.Z);
        return len > 1e-6f ? new Vec3(v.X / len, v.Y / len, v.Z / len) : default;
    }
    public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
    public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
    public static Vec3 operator *(Vec3 a, float s) => new(a.X * s, a.Y * s, a.Z * s);
}

public sealed class PlayerEntity
{
    public uint Address;
    public long ID;
    public uint Level;
    public string Name = "";
    public string WeaponName = "";
    public short GunID;
    public short Health;
    public bool IsDead;
    public bool IsKnocked;
    public bool IsVisible;
    public Bool3 IsTeam = Bool3.Unknown;
    public bool IsKnown;
    public bool IsBot;
    public bool IsFemale;
    public float Distance;
    public Vec3 Head;
    public Vec3 Neck;
    public Vec3 Spine;
    public Vec3 Hip;
    public Vec3 Groin;
    public Vec3 Root;
    public Vec3 RootBone;
    public Vec3 LeftShoulder;
    public Vec3 RightShoulder;
    public Vec3 LeftElbow;
    public Vec3 RightElbow;
    public Vec3 LeftWrist;
    public Vec3 LeftWristJoint;
    public Vec3 RightWrist;
    public Vec3 RightWristJoint;
    public Vec3 LeftHand;
    public Vec3 RightHand;
    public Vec3 LeftCalf;
    public Vec3 RightCalf;
    public Vec3 LeftAnkle;
    public Vec3 RightAnkle;
    public Vec3 LeftFoot;
    public Vec3 RightFoot;
}

public sealed class EspConfig
{
    public volatile bool MasterEsp = true;
    public volatile bool Snaplines = true;
    public volatile int LineOrigin = 1; // 1 = Top, 2 = Bottom
    public volatile bool RainbowLines = false;
    public volatile bool GlowLines = false;
    public float GlowRadius = 8.0f;
    public float GlowFeather = 2.0f;
    public float LineThickness = 1.2f;

    public volatile bool BoxEnabled = true;
    public volatile int BoxStyle = 2; // 1 = Full, 2 = Corner
    public volatile bool FilledBox = false;
    public Color FillColor = Color.FromArgb(45, 255, 255, 255);

    public volatile bool Skeleton = false;
    public float SkeletonThickness = 1.2f;

    public volatile bool HealthBar = true;
    public volatile int HealthStyle = 2; // 0=Off, 1=Left, 2=Right, 3=Bottom, 4=TextOnly, 5=TopGlow

    public volatile bool ShowName = true;
    public volatile bool ShowDistance = true;
    public volatile bool ShowWeapon = true;
    public volatile bool MocoTriangle = false;
    public volatile bool ShowLevel = false;
    public volatile bool ShowId = false;
    public volatile bool ShowNearEnemyCount = false;

    public volatile bool HeadDot = true;
    public float HeadDotSize = 2.0f;

    public volatile bool ShowBots = true;
    public volatile bool IgnoreKnocked = false;
    public volatile bool Wukong = false;
    public volatile bool RGB = false;

    public Color LinesColor = Color.White;
    public Color BoxColor = Color.White;
    public Color SkeletonColor = Color.White;
    public Color NameColor = Color.White;
    public Color DistColor = Color.White;
    public Color HeadDotColor = Color.Red;

    public float MaxDistance = 500f;
    public volatile bool IsFfMax = false;
}

public static class EspData
{
    public static ulong Il2CppBase;
    public static volatile bool InMatch;
    public static volatile bool LocalIsDead;
    public static readonly float[] ViewMatrix = new float[16];
    public static readonly object MatrixLock = new();
    public static readonly ConcurrentDictionary<uint, PlayerEntity> Entities = new();
    private static ulong _detectedInitBase;

    public static void DataLoop(EspConfig cfg, Func<bool> isRunning)
    {
        while (isRunning())
        {
            if (BluestacksMemory.IsReady && Il2CppBase != 0)
            {
                try { Update(cfg); } catch { }
                if (InMatch)
                    Thread.Sleep(0);
                else
                    Thread.Sleep(50);
            }
            else
            {
                InMatch = false;
                Entities.Clear();
                Thread.Sleep(100);
            }
        }
    }

    private static Vec3? GetTransformPosition(uint transformObj)
    {
        if (transformObj == 0) return null;
        uint transform = BluestacksMemory.ReadUInt32(transformObj + 0x8) ?? 0;
        if (transform == 0) return null;
        uint matrixObj = BluestacksMemory.ReadUInt32(transform + Offsets.MatrixFromGameObject) ?? 0;
        uint index = BluestacksMemory.ReadUInt32(transform + Offsets.TransformIndex) ?? 0xFFFFFFFF;
        if (matrixObj == 0 || index > 0xFFFF) return null;

        uint matrixList = BluestacksMemory.ReadUInt32(matrixObj + 0x18) ?? 0;
        uint matrixIndices = BluestacksMemory.ReadUInt32(matrixObj + 0x1C) ?? 0;
        if (matrixList == 0 || matrixIndices == 0) return null;

        byte[] initBytes = BluestacksMemory.RawRead(matrixList + (ulong)(0x30 * index), 12);
        if (initBytes == null) return null;
        float rx = BitConverter.ToSingle(initBytes, 0);
        float ry = BitConverter.ToSingle(initBytes, 4);
        float rz = BitConverter.ToSingle(initBytes, 8);

        int idx = BluestacksMemory.ReadInt32(matrixIndices + (ulong)(4 * index)) ?? -1;
        int tries = 0;
        while (idx >= 0)
        {
            tries++;
            if (tries == 50) break;
            if ((uint)idx > 0xFFFF) break;
            byte[] tBytes = BluestacksMemory.RawRead(matrixList + (ulong)(0x30 * idx), 0x30);
            if (tBytes == null) break;

            float tx = BitConverter.ToSingle(tBytes, 0x00);
            float ty = BitConverter.ToSingle(tBytes, 0x04);
            float tz = BitConverter.ToSingle(tBytes, 0x08);
            float qx = BitConverter.ToSingle(tBytes, 0x10);
            float qy = BitConverter.ToSingle(tBytes, 0x14);
            float qz = BitConverter.ToSingle(tBytes, 0x18);
            float qw = BitConverter.ToSingle(tBytes, 0x1C);
            float sx = BitConverter.ToSingle(tBytes, 0x20);
            float sy = BitConverter.ToSingle(tBytes, 0x24);
            float sz = BitConverter.ToSingle(tBytes, 0x28);

            float mx = rx * sx, my = ry * sy, mz = rz * sz;
            rx = tx + mx + (mx * ((qy * qy * -2f) - (qz * qz * 2f))) + (my * ((qw * qz * -2f) - (qy * qx * -2f))) + (mz * ((qz * qx * 2f) - (qw * qy * -2f)));
            ry = ty + my + (mx * ((qx * qy * 2f) - (qw * qz * -2f))) + (my * ((qz * qz * -2f) - (qx * qx * 2f))) + (mz * ((qw * qx * -2f) - (qz * qy * -2f)));
            rz = tz + mz + (mx * ((qw * qy * -2f) - (qx * qz * -2f))) + (my * ((qy * qz * 2f) - (qw * qx * -2f))) + (mz * ((qx * qx * -2f) - (qy * qy * 2f)));

            idx = BluestacksMemory.ReadInt32(matrixIndices + (ulong)(4 * idx)) ?? -1;
        }
        return tries == 50 ? null : new Vec3(rx, ry, rz);
    }

    private static Vec3? GetNodePosition(uint nodeObj)
    {
        if (nodeObj == 0) return null;
        uint transform = BluestacksMemory.ReadUInt32(nodeObj + 0x8) ?? 0;
        return GetTransformPosition(transform);
    }

    public static PointF WorldToScreen(float[] m, Vec3 pos, int w, int h)
    {
        float cw = m[3] * pos.X + m[7] * pos.Y + m[11] * pos.Z + m[15];
        if (cw < 0.001f) return new PointF(-1, -1);
        float cx = m[0] * pos.X + m[4] * pos.Y + m[8] * pos.Z + m[12];
        float cy = m[1] * pos.X + m[5] * pos.Y + m[9] * pos.Z + m[13];
        float x = (w * 0.5f) * (1f + cx / cw);
        float y = (h * 0.5f) * (1f - cy / cw);
        return new PointF(x, y);
    }

    private static ulong ResolveInitBase(EspConfig cfg)
    {
        ulong preferred = cfg.IsFfMax ? Offsets.InitBaseMax : Offsets.InitBase;
        if ((BluestacksMemory.ReadUInt32(Il2CppBase + preferred) ?? 0) != 0)
            return preferred;
        if (_detectedInitBase != 0 && (BluestacksMemory.ReadUInt32(Il2CppBase + _detectedInitBase) ?? 0) != 0)
            return _detectedInitBase;
        foreach (ulong cand in Offsets.InitBaseCandidates)
        {
            if ((BluestacksMemory.ReadUInt32(Il2CppBase + cand) ?? 0) != 0)
            {
                _detectedInitBase = cand;
                return cand;
            }
        }
        return preferred;
    }

    private static void ReadBoneInto(uint entity, Bones bone, ref Vec3 target)
    {
        uint bonePtr = BluestacksMemory.ReadUInt32(entity + (uint)bone) ?? 0;
        if (bonePtr == 0) return;
        Vec3? pos = GetNodePosition(bonePtr);
        if (pos.HasValue) target = pos.Value;
    }

    public static void Update(EspConfig cfg)
    {
        if (!BluestacksMemory.IsReady || Il2CppBase == 0)
        {
            InMatch = false;
            Entities.Clear();
            return;
        }

        ulong initOff = ResolveInitBase(cfg);
        uint basePtr = BluestacksMemory.ReadUInt32(Il2CppBase + initOff) ?? 0;
        uint gf = basePtr != 0 ? (BluestacksMemory.ReadUInt32(basePtr) ?? 0) : 0;
        uint sgf = gf != 0 ? (BluestacksMemory.ReadUInt32(gf + Offsets.StaticClass) ?? 0) : 0;
        uint curGame = sgf != 0 ? (BluestacksMemory.ReadUInt32(sgf) ?? 0) : 0;
        if (curGame == 0)
        {
            InMatch = false;
            Entities.Clear();
            return;
        }

        uint curMatch = BluestacksMemory.ReadUInt32(curGame + Offsets.CurrentMatch) ?? 0;
        byte status = curMatch != 0 ? (BluestacksMemory.RawRead(curMatch + Offsets.MatchStatus, 1)?[0] ?? 0) : (byte)0;
        if (curMatch == 0 || status != 1)
        {
            InMatch = false;
            Entities.Clear();
            return;
        }

        uint localPlayer = BluestacksMemory.ReadUInt32(curMatch + Offsets.LocalPlayer) ?? 0;
        if (localPlayer == 0) return;

        bool localDead = BluestacksMemory.ReadBool(localPlayer + Offsets.PlayerIsDead);
        uint localObs = BluestacksMemory.ReadUInt32(localPlayer + Offsets.CurrentObserver) ?? 0;
        LocalIsDead = localDead || localObs != 0;

        ulong camOff = cfg.IsFfMax ? Offsets.MainCameraTransformMax : Offsets.MainCameraTransform;
        uint mainTf = BluestacksMemory.ReadUInt32(localPlayer + camOff) ?? 0;
        Vec3 mainCam = GetTransformPosition(mainTf) ?? new Vec3();

        uint followCam = BluestacksMemory.ReadUInt32(localPlayer + Offsets.FollowCamera) ?? 0;
        uint cam = followCam != 0 ? (BluestacksMemory.ReadUInt32(followCam + Offsets.Camera) ?? 0) : 0;
        uint camBase = cam != 0 ? (BluestacksMemory.ReadUInt32(cam + 0x8) ?? 0) : 0;
        if (camBase == 0) return;

        byte[] vmBytes = BluestacksMemory.RawRead(camBase + Offsets.ViewMatrix, 64);
        if (vmBytes == null) return;
        lock (MatrixLock)
        {
            for (int i = 0; i < 16; i++) ViewMatrix[i] = BitConverter.ToSingle(vmBytes, i * 4);
        }

        uint dict = BluestacksMemory.ReadUInt32(curGame + Offsets.DictionaryEntities) ?? 0;
        int count = dict != 0 ? (BluestacksMemory.ReadInt32(dict + 0x10) ?? 0) : 0;
        uint entries = dict != 0 ? (BluestacksMemory.ReadUInt32(dict + 0xC) ?? 0) : 0;
        if (count < 1 || count > 10000 || entries == 0) return;

        byte[] dictRaw = BluestacksMemory.RawRead(entries + 0x10, count * 16);
        if (dictRaw == null) return;

        var liveSet = new HashSet<uint>();
        int localTeam = BluestacksMemory.ReadInt32(localPlayer + Offsets.TeamModeID) ?? -1;

        for (int i = 0; i < count; i++)
        {
            int hash = BitConverter.ToInt32(dictRaw, i * 16);
            uint ent = BitConverter.ToUInt32(dictRaw, i * 16 + 12);
            if (hash < 0 || ent == 0 || ent == localPlayer) continue;

            liveSet.Add(ent);

            if (!Entities.TryGetValue(ent, out var player))
            {
                player = new PlayerEntity { Address = ent };
                Entities[ent] = player;
            }

            if (player.IsTeam == Bool3.True) continue;

            uint avMgr = BluestacksMemory.ReadUInt32(ent + Offsets.AvatarManager) ?? 0;
            uint av = avMgr != 0 ? (BluestacksMemory.ReadUInt32(avMgr + Offsets.Avatar) ?? 0) : 0;
            player.IsVisible = av != 0 && BluestacksMemory.ReadBool(av + Offsets.AvatarIsVisible);

            if (player.IsTeam == Bool3.Unknown)
            {
                uint avData = av != 0 ? (BluestacksMemory.ReadUInt32(av + Offsets.AvatarData) ?? 0) : 0;
                if (avData != 0)
                {
                    bool isTeam = BluestacksMemory.ReadBool(avData + Offsets.AvatarDataIsTeam);
                    player.IsTeam = isTeam ? Bool3.True : Bool3.False;
                    player.IsKnown = !isTeam;
                }
                else if (localTeam >= 0)
                {
                    int? enemyTeam = BluestacksMemory.ReadInt32(ent + Offsets.TeamModeID);
                    if (enemyTeam.HasValue)
                    {
                        player.IsTeam = enemyTeam.Value == localTeam ? Bool3.True : Bool3.False;
                        player.IsKnown = enemyTeam.Value != localTeam;
                    }
                }
            }

            if (player.IsTeam == Bool3.True || !player.IsKnown) continue;

            player.IsBot = BluestacksMemory.ReadBool(ent + Offsets.IsClientBot);

            uint shadowBase = BluestacksMemory.ReadUInt32(ent + (cfg.IsFfMax ? Offsets.ShadowStateMax : Offsets.ShadowState)) ?? 0;
            int pose = shadowBase != 0 ? (BluestacksMemory.ReadInt32(shadowBase + Offsets.XPose) ?? 0) : 0;
            player.IsKnocked = pose == 8 || pose == 9;

            if (cfg.IgnoreKnocked && player.IsKnocked)
            {
                player.IsDead = true;
                player.Health = 0;
                player.Distance = 9999f;
                continue;
            }

            player.IsDead = BluestacksMemory.ReadBool(ent + Offsets.PlayerIsDead);
            if (player.IsDead) continue;

            string readName = BluestacksMemory.ReadUnityString(BluestacksMemory.ReadUInt32(ent + Offsets.PlayerName) ?? 0);
            if (!string.IsNullOrEmpty(readName))
                player.Name = readName;
            else if (string.IsNullOrEmpty(player.Name))
                player.Name = player.IsBot ? "BOT" : "Player";

            if (cfg.HealthBar)
            {
                uint dataPool = BluestacksMemory.ReadUInt32(ent + Offsets.PlayerData) ?? 0;
                uint poolObj = dataPool != 0 ? (BluestacksMemory.ReadUInt32(dataPool + 0x8) ?? 0) : 0;
                uint hpPool = poolObj != 0 ? (BluestacksMemory.ReadUInt32(poolObj + 0x10) ?? 0) : 0;
                if (hpPool != 0)
                {
                    uint healthAddr = BluestacksMemory.ReadUInt32(hpPool + 0xC) ?? 0;
                    if (healthAddr > 0x10000)
                        player.Health = BluestacksMemory.ReadInt16(healthAddr) ?? player.Health;
                    else
                        player.Health = BluestacksMemory.ReadInt16(hpPool + 0x10) ?? player.Health;
                }
            }

            ReadBoneInto(ent, Bones.Head, ref player.Head);
            ReadBoneInto(ent, Bones.Root, ref player.Root);
            ReadBoneInto(ent, Bones.RootBone, ref player.RootBone);

            if (!player.Head.IsZero && !mainCam.IsZero)
                player.Distance = mainCam.DistanceTo(player.Head);

            if (cfg.ShowWeapon)
            {
                uint weapon = BluestacksMemory.ReadUInt32(ent + Offsets.Weapon) ?? 0;
                uint weaponData = weapon != 0 ? (BluestacksMemory.ReadUInt32(weapon + Offsets.WeaponData) ?? 0) : 0;
                if (weaponData != 0)
                {
                    short? wid = BluestacksMemory.ReadInt16(weaponData + Offsets.WeaponID);
                    if (wid.HasValue)
                    {
                        player.GunID = wid.Value;
                        player.WeaponName = Namegun.GetGunName(wid.Value);
                    }
                }
                else
                {
                    player.GunID = 0;
                    player.WeaponName = "";
                }
            }

            if ((cfg.ShowLevel && player.Level == 0) || (cfg.ShowId && player.ID == 0))
            {
                uint profile = BluestacksMemory.ReadUInt32(ent + Offsets.PlayerBaseProfileInfo) ?? 0;
                if (profile != 0)
                {
                    if (cfg.ShowLevel && player.Level == 0)
                    {
                        uint? lvl = BluestacksMemory.ReadUInt32(profile + Offsets.ProfileLevel);
                        if (lvl.HasValue && lvl.Value > 0 && lvl.Value <= 200)
                            player.Level = lvl.Value;
                    }
                    if (cfg.ShowId && player.ID == 0)
                    {
                        byte[] idBytes = BluestacksMemory.RawRead(profile + 0x10, 8);
                        if (idBytes != null)
                        {
                            long uid = BitConverter.ToInt64(idBytes, 0);
                            if (uid > 1000) player.ID = uid;
                        }
                    }
                }
                if (player.ID == 0) player.ID = ent;
            }

            if (cfg.Skeleton)
            {
                ReadBoneInto(ent, Bones.Neck, ref player.Neck);
                player.Spine = player.Neck;
                ReadBoneInto(ent, Bones.Hip, ref player.Hip);
                ReadBoneInto(ent, Bones.LeftShoulder, ref player.LeftShoulder);
                ReadBoneInto(ent, Bones.RightShoulder, ref player.RightShoulder);
                ReadBoneInto(ent, Bones.LeftElbow, ref player.LeftElbow);
                ReadBoneInto(ent, Bones.RightElbow, ref player.RightElbow);
                ReadBoneInto(ent, Bones.LeftWrist, ref player.LeftWrist);
                player.LeftWristJoint = player.LeftWrist;
                ReadBoneInto(ent, Bones.RightWristJoint, ref player.RightWristJoint);
                player.RightWrist = player.RightWristJoint;
                ReadBoneInto(ent, Bones.LeftHand, ref player.LeftHand);
                ReadBoneInto(ent, Bones.LeftCalf, ref player.LeftCalf);
                player.LeftAnkle = player.LeftCalf;
                ReadBoneInto(ent, Bones.RightCalf, ref player.RightCalf);
                player.RightAnkle = player.RightCalf;
                ReadBoneInto(ent, Bones.LeftFoot, ref player.LeftFoot);
                ReadBoneInto(ent, Bones.RightFoot, ref player.RightFoot);
            }
        }

        foreach (var k in Entities.Keys)
        {
            if (!liveSet.Contains(k))
                Entities.TryRemove(k, out _);
        }

        InMatch = true;
    }
}
