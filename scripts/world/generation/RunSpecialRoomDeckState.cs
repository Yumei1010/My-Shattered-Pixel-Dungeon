// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), SpecialRoom.java, SecretRoom.java, Dungeon.java.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.SewerRoomStyle;

namespace MyShatteredPixelDungeon.scripts.world.generation;

/// <summary>
/// 跨楼层特殊房与秘密房房池状态（对应原版 SpecialRoom.runSpecials / pitNeededDepth 与 SecretRoom.runSecrets / regionSecretsThisRun）：
/// - 单局初始化一次，按层消耗并轮转至队尾，保证同局不短周期重复；
/// - 同一楼层至多 1 间水晶钥匙房与 1 间药水谜题房；
/// - 若第 D 层生成 WeakFloorRoom，则第 D+1 层强制补出 PitRoom；
/// - 下水道章节（第 3 或 4 层）必出 1 间 LaboratoryRoom。
/// </summary>
public sealed class RunSpecialRoomDeckState
{
    public static readonly ImmutableArray<SewerRoomStyle> EquipSpecials =
    [
        WeakFloor, Crypt, Pool, Armory, Sentry, Statue, CrystalVault, CrystalChoice, Sacrifice
    ];

    public static readonly ImmutableArray<SewerRoomStyle> ConsumableSpecials =
    [
        Runestone, Garden, Library, Storage, Treasury, MagicWell, ToxicGas, MagicalFire, Traps, CrystalPath
    ];

    public static readonly ImmutableHashSet<SewerRoomStyle> CrystalKeySpecials =
    [
        Pit, CrystalVault, CrystalChoice, CrystalPath
    ];

    public static readonly ImmutableHashSet<SewerRoomStyle> PotionSpawnSpecials =
    [
        Pool, Sentry, Storage, ToxicGas, MagicalFire, Traps
    ];

    public static readonly ImmutableArray<SewerRoomStyle> AllSecrets =
    [
        SecretGarden, SecretLaboratory, SecretLibrary,
        SecretLarder, SecretWell, SecretRunestone,
        SecretArtillery, SecretChestChasm, SecretHoneypot,
        SecretHoard, SecretMaze, SecretSummoning
    ];

    private static readonly float[] BaseRegionSecrets = [2f, 2.25f, 2.5f, 2.75f, 3.0f];

    private List<SewerRoomStyle> RunSpecials { get; } = [];
    public int PitNeededDepth { get; private set; } = -1;
    public int LabRoomsSpawned { get; private set; }
    private List<SewerRoomStyle> RunSecrets { get; } = [];
    private int[] RegionSecretsRemaining { get; } = new int[5];

    public bool IsInitialized => RunSpecials.Count > 0 && RunSecrets.Count > 0;

    public static RunSpecialRoomDeckState CreateInitialized(IRandomStream rng)
    {
        var deck = new RunSpecialRoomDeckState();
        deck.InitForRun(rng);
        return deck;
    }

    /// <summary>
    /// 按原版 SpecialRoom.initForRun() + SecretRoom.initForRun() 顺序初始化整局房池。
    /// </summary>
    public void InitForRun(IRandomStream rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        InitSpecialsForRun(rng);
        InitSecretsForRun(rng);
    }

    private void InitSpecialsForRun(IRandomStream rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        RunSpecials.Clear();

        var equip = new List<SewerRoomStyle>(EquipSpecials);
        var cons = new List<SewerRoomStyle>(ConsumableSpecials);
        Shuffle(equip, rng);
        Shuffle(cons, rng);

        // 原版 SpecialRoom.initForRun：因消耗型多 1 间，先放 1 间消耗型，再按装备/消耗交替排列。
        RunSpecials.Add(cons[0]);
        cons.RemoveAt(0);

        while (equip.Count > 0 || cons.Count > 0)
        {
            if (equip.Count > 0)
            {
                RunSpecials.Add(equip[0]);
                equip.RemoveAt(0);
            }
            if (cons.Count > 0)
            {
                RunSpecials.Add(cons[0]);
                cons.RemoveAt(0);
            }
        }

        PitNeededDepth = -1;
        LabRoomsSpawned = 0;
    }

    private void InitSecretsForRun(IRandomStream rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        for (int i = 0; i < RegionSecretsRemaining.Length; i++)
        {
            float baseVal = BaseRegionSecrets[i];
            RegionSecretsRemaining[i] = (int)baseVal;
            if (rng.NextFloat() < baseVal % 1f)
                RegionSecretsRemaining[i]++;
        }

        RunSecrets.Clear();
        RunSecrets.AddRange(AllSecrets);
        Shuffle(RunSecrets, rng);
    }

    // 只重放房池，避免重建前几层地图。生成重试和访问顺序都不改变已选房型。
    public static ImmutableArray<SewerRoomSpec> PlanForDepth(long rootSeed, int depth)
    {
        if (depth is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(depth));
        var rng = new JavaRandomStream(rootSeed);
        var deck = CreateInitialized(rng);
        for (int d = 1; d < depth; d++)
        {
            deck.RollSpecialsForFloor(d, false, rng);
            deck.RollSecretsForFloor(d, false, rng);
        }
        return [.. deck.RollSpecialsForFloor(depth, false, rng), .. deck.RollSecretsForFloor(depth, false, rng)];
    }

    public RoomDeckSnapshot Capture() =>
        new([.. RunSpecials], [.. RunSecrets], [.. RegionSecretsRemaining], PitNeededDepth, LabRoomsSpawned);

    internal static RunSpecialRoomDeckState Restore(RoomDeckSnapshot snapshot)
    {
        var deck = new RunSpecialRoomDeckState
        {
            PitNeededDepth = snapshot.PitNeededDepth,
            LabRoomsSpawned = snapshot.Labs
        };
        deck.RunSpecials.AddRange(snapshot.Specials);
        deck.RunSecrets.AddRange(snapshot.Secrets);
        snapshot.Remaining.CopyTo(deck.RegionSecretsRemaining);
        return deck;
    }

    public RunSpecialRoomDeckState Clone()
    {
        var copy = new RunSpecialRoomDeckState
        {
            PitNeededDepth = PitNeededDepth,
            LabRoomsSpawned = LabRoomsSpawned
        };
        copy.RunSpecials.AddRange(RunSpecials);
        copy.RunSecrets.AddRange(RunSecrets);
        Array.Copy(RegionSecretsRemaining, copy.RegionSecretsRemaining, RegionSecretsRemaining.Length);
        return copy;
    }

    public void CopyFrom(RunSpecialRoomDeckState source)
    {
        ArgumentNullException.ThrowIfNull(source);
        if (ReferenceEquals(source, this)) return;
        RunSpecials.Clear();
        RunSpecials.AddRange(source.RunSpecials);
        PitNeededDepth = source.PitNeededDepth;
        LabRoomsSpawned = source.LabRoomsSpawned;
        RunSecrets.Clear();
        RunSecrets.AddRange(source.RunSecrets);
        Array.Copy(source.RegionSecretsRemaining, RegionSecretsRemaining, RegionSecretsRemaining.Length);
    }

    /// <summary>对应原版 Dungeon.labRoomNeeded()：每章节第 3 层 50%、第 4 层保底 1 间炼金实验室。</summary>
    private bool CheckLabRoomNeeded(int depth, IRandomStream rng)
    {
        int region = 1 + depth / 5;
        if (region > LabRoomsSpawned)
        {
            int floorThisRegion = depth % 5;
            if (floorThisRegion >= 4 || (floorThisRegion == 3 && rng.NextInt(2) == 0))
                return true;
        }
        return false;
    }

    /// <summary>对应原版 SewerLevel.specialRooms(forceMax)：forceMax=2，否则 1 + chances({1, 4})。</summary>
    public static int RollSewerSpecialRoomCount(IRandomStream rng, bool forceMax) =>
        forceMax ? 2 : 1 + DrawChances([1f, 4f], rng);

    /// <summary>
    /// 对应原版 RegularLevel.initRooms() 的特殊房抽取段：
    /// 先执行 initForFloor（检测 labRoomNeeded），再依次抽 specials 间（遇 PitRoom 时 specials++）。
    /// </summary>
    public List<SewerRoomSpec> RollSpecialsForFloor(int depth, bool largeFloor, IRandomStream rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (depth is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!IsInitialized)
            InitForRun(rng);

        int specials = RollSewerSpecialRoomCount(rng, largeFloor);
        if (largeFloor) specials++;

        var floorSpecials = new List<SewerRoomStyle>(RunSpecials);
        if (CheckLabRoomNeeded(depth, rng))
        {
            LabRoomsSpawned++;
            floorSpecials.Insert(0, Laboratory);
        }

        var result = new List<SewerRoomSpec>(specials + 1);
        for (int i = 0; i < specials; i++)
        {
            var style = DrawOneSpecial(depth, floorSpecials, rng);
            if (style == Pit) specials++;
            result.Add(new SewerRoomSpec(DungeonRoomKind.Special, RoomSizeCategory.Normal, style));
        }

        return result;
    }

    private SewerRoomStyle DrawOneSpecial(int depth, List<SewerRoomStyle> floorSpecials, IRandomStream rng)
    {
        if (depth == PitNeededDepth)
        {
            PitNeededDepth = -1;
            UseSpecialType(Pit, floorSpecials);
            return Pit;
        }

        if (floorSpecials.Contains(Laboratory))
        {
            UseSpecialType(Laboratory, floorSpecials);
            return Laboratory;
        }

        // Boss 层前一层（如第 4 层）禁止出现 WeakFloorRoom。
        if ((depth + 1) % 5 == 0)
            floorSpecials.Remove(WeakFloor);

        int index = DrawChances([6f, 3f, 1f], rng);
        while (index >= floorSpecials.Count) index--;

        var picked = floorSpecials[index];
        if (picked == WeakFloor)
            PitNeededDepth = depth + 1;

        UseSpecialType(picked, floorSpecials);
        return picked;
    }

    private void UseSpecialType(SewerRoomStyle style, List<SewerRoomStyle> floorSpecials)
    {
        floorSpecials.Remove(style);
        if (CrystalKeySpecials.Contains(style))
            floorSpecials.RemoveAll(s => CrystalKeySpecials.Contains(s));
        if (PotionSpawnSpecials.Contains(style))
            floorSpecials.RemoveAll(s => PotionSpawnSpecials.Contains(s));
        if (RunSpecials.Remove(style))
            RunSpecials.Add(style);
    }

    /// <summary>对应原版 SecretRoom.secretsForFloor(depth)。</summary>
    private int RollSecretCountForFloor(int depth, IRandomStream rng)
    {
        if (depth <= 1) return 0;
        int floorsLeft = 5 - depth;
        float expected = RegionSecretsRemaining[0] / (float)floorsLeft;
        int count = (int)expected;
        if (rng.NextFloat() < expected - count) count++;
        RegionSecretsRemaining[0] -= count;
        return count;
    }

    /// <summary>对应原版 RegularLevel.initRooms() 的秘密房抽取段。</summary>
    public List<SewerRoomSpec> RollSecretsForFloor(int depth, bool secretFeeling, IRandomStream rng)
    {
        ArgumentNullException.ThrowIfNull(rng);
        if (depth is < 1 or > 4) throw new ArgumentOutOfRangeException(nameof(depth));
        if (!IsInitialized)
            InitForRun(rng);

        int secrets = RollSecretCountForFloor(depth, rng);
        if (secretFeeling) secrets++;

        var result = new List<SewerRoomSpec>(secrets);
        for (int i = 0; i < secrets; i++)
        {
            int index = DrawChances([6f, 3f, 1f], rng);
            while (index >= RunSecrets.Count) index--;
            var picked = RunSecrets[index];
            RunSecrets.RemoveAt(index);
            RunSecrets.Add(picked);
            result.Add(new SewerRoomSpec(DungeonRoomKind.Secret, RoomSizeCategory.Normal, picked));
        }
        return result;
    }

    private static void Shuffle<T>(List<T> list, IRandomStream rng)
    {
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = rng.NextInt(i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
    }

    private static int DrawChances(ReadOnlySpan<float> weights, IRandomStream rng)
    {
        float sum = 0f;
        for (int i = 0; i < weights.Length; i++) sum += weights[i];
        if (sum <= 0f) return 0;
        float roll = rng.NextFloat(sum);
        float acc = 0f;
        for (int i = 0; i < weights.Length; i++)
        {
            acc += weights[i];
            if (roll < acc) return i;
        }
        return weights.Length - 1;
    }
}
