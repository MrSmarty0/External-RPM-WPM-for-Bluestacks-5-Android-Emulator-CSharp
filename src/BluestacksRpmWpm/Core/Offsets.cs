namespace BluestacksRpmWpm;

public enum Bool3
{
    True,
    False,
    Unknown
}

public enum Bones : uint
{
    Head = 0x4DC,
    Root = 0x4F0,
    RootBone = 0x4F4,
    Hip = 0x4E0,
    Neck = 0x4E4,
    Groin = 0x4EC,
    LeftAnkle = 0x4F8,
    RightAnkle = 0x4FC,
    LeftFoot = 0x500,
    RightFoot = 0x504,
    LeftHand = 0x508,
    RightHand = 0x4D8,
    LeftShoulder = 0x510,
    RightShoulder = 0x514,
    LeftElbow = 0x524,
    RightElbow = 0x520,
    LeftWrist = 0x51C,
    RightWrist = 0x518,
    LeftCalf = 0x4F8,
    RightCalf = 0x4FC,
    LeftWristJoint = 0x51C,
    RightWristJoint = 0x518,
}

public static class Offsets
{
    public const ulong InitBase = 0xA150120;
    public const ulong GameFacade = 0xA3E7334;
    public const ulong InitBaseMax = 0xA278514;
    public const ulong GameFacadeMax = 0xA515030;

    public static readonly ulong[] InitBaseCandidates =
    {
        0xA278514,
        0xA150120,
        0xA515030,
        0xA4632F0,
        0xA342EFC,
        0xA5BC344,
    };

    public const ulong StaticClass = 0x5C;

    public const ulong CurrentMatch = 0x50;
    public const ulong DictionaryEntities = 0x6C;
    public const ulong MatchStatus = 0x8C;
    public const ulong LocalPlayer = 0x94;

    public const ulong PlayerData = 0x48;
    public const ulong PlayerIsDead = 0x50;
    public const ulong XPose = 0x78;
    public const ulong CurrentObserver = 0xB4;
    public const ulong PlayerName = 0x35C;
    public const ulong IsClientBot = 0x364;
    public const ulong TeamModeID = 0x294;
    public const ulong PlayerBaseProfileInfo = 0x1A74;
    public const ulong ProfileAccountId = 0x8;
    public const ulong ProfileLevel = 0x14;
    public const ulong Weapon = 0x474;
    public const ulong WeaponData = 0x58;
    public const ulong WeaponID = 0x14;

    public const ulong AvatarManager = 0x544;
    public const ulong Avatar = 0xA8;
    public const ulong AvatarIsVisible = 0x99;
    public const ulong AvatarData = 0x14;
    public const ulong AvatarDataIsTeam = 0x59;

    public const ulong MainCameraTransform = 0x2C8;
    public const ulong MainCameraTransformMax = 0x2CC;
    public const ulong FollowCamera = 0x4D4;
    public const ulong Camera = 0x18;
    public const ulong ViewMatrix = 0xE0;
    public const ulong MatrixFromGameObject = 0x1C;
    public const ulong TransformIndex = 0x20;

    public const ulong ShadowState = 0x1DB8;
    public const ulong ShadowStateMax = 0x1DC0;

    public const ulong BoneHead = 0x4DC;
    public const ulong BoneRoot = 0x4F0;
}
