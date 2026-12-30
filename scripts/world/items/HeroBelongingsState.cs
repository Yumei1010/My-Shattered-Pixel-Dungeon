using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.world.items;

public sealed record StarterOptions(bool QuickWaterskin = true, bool AllowArmor = true);

/// <summary>
/// 英雄随身装备栏（武器/护甲/双戒指）、20 格背包、单局药水/卷轴/戒指识别表与快捷槽绑定权威状态。
/// </summary>
public sealed class HeroBelongingsState
{
    internal Func<bool>? MagicSuppressed { get; set; }
    public const int BackpackCapacity = 20;

    private readonly List<ItemInstance> _backpack = [];
    private readonly Dictionary<int, int> _missileUpgrades = [];
    public IReadOnlyDictionary<int, int> MissileUpgrades => _missileUpgrades;

    public bool IsObsoleteMissile(ItemInstance item) =>
        _missileUpgrades.TryGetValue(item.MissileSetId, out var minimum) && item.Level < minimum;

    public void UpgradeEquipment(ItemInstance target, IRandomStream rng)
    {
        var category = target.Definition.Category;
        if (!target.CanUpgrade || FindOwnedAnywhere(target.ItemId) != target ||
            category is not (ItemCategory.Armor or ItemCategory.Weapon or ItemCategory.MissileWeapon))
            throw new InvalidOperationException("Expected an owned, upgradable weapon or armor.");

        if (category == ItemCategory.Armor)
            SealRules.Upgrade(target, rng);
        else
        {
            WeaponModifierRules.BeforeUpgrade(target, rng);
            if (category == ItemCategory.MissileWeapon) UpgradeMissile(target);
            else
            {
                target.Level++;
                if (target.ImbuedWandId != null) WandAndRingRules.AddWandCharge(target, 1);
            }
        }
        // 投掷物仍有诅咒附魔时保留绑定，近战和护甲解除绑定。
        target.Cursed = target.Cursed && category == ItemCategory.MissileWeapon && WeaponModifierRules.IsCurse(target.Modifier);
    }

    internal void UpgradeMissile(ItemInstance target)
    {
        // 无组别的旧档无法识别散落件，首次升级仅修复耐久，之后按新组追踪。
        if (target.MissileSetId == 0)
        {
            if (target.Quantity <= ItemInstance.MissileSetSize) target.MissileSetId = target.ItemId;
        }
        else
            target.Quantity = ItemInstance.MissileSetSize;
        target.Level++;
        target.Durability = EquipmentRules.MaxMissileDurability;
        if (target.MissileSetId == 0) return;
        InvalidateOlderMissiles(target.MissileSetId, target.Level);
    }

    internal void TransmuteMissile(ItemInstance target, int newSetId)
    {
        int previous = target.MissileSetId;
        target.MissileSetId = target.Quantity > ItemInstance.MissileSetSize ? 0 : newSetId;
        if (previous != 0) InvalidateOlderMissiles(previous, int.MaxValue);
    }

    internal void InvalidateOlderMissiles(int set, int level)
    {
        _missileUpgrades[set] = level;
        // 同组还可能被分放在主包和枪套。
        foreach (var old in _backpack.Where(IsObsoleteMissile).ToArray())
        {
            QuickSlots.OnItemRemoved(old, false);
            _backpack.Remove(old);
            old.Retired = true;
        }
    }

    public ItemInstance? EquippedWeapon { get; private set; }
    public ItemInstance? EquippedArmor { get; private set; }
    public ItemInstance? EquippedRing1 { get; private set; }
    public ItemInstance? EquippedRing2 { get; private set; }
    // 一局中每种神器只分配一次。离包不归还候选，允许原实例从地上或别层拾回。
    private readonly Dictionary<string, int> _artifactIds = new(StringComparer.Ordinal);
    public IReadOnlyDictionary<string, int> ArtifactIds => _artifactIds;
    internal bool CanClaimArtifact(string id, int instanceId) =>
        _artifactIds.TryGetValue(id, out int allocated) ? allocated == instanceId : !_artifactIds.ContainsValue(instanceId);

    public ItemInstance? EquippedArtifact1 { get; private set; }
    public ItemInstance? EquippedArtifact2 { get; private set; }
    public IEnumerable<ItemInstance> EquippedArtifacts
    {
        get
        {
            if (EquippedArtifact1 != null) yield return EquippedArtifact1;
            if (EquippedArtifact2 != null) yield return EquippedArtifact2;
        }
    }

    public ItemInstance? Artifact(string id) => EquippedArtifact1?.DefinitionId == id ? EquippedArtifact1 :
        EquippedArtifact2?.DefinitionId == id ? EquippedArtifact2 : null;

    public RunIdentificationTable Identification { get; } = new();
    public HeroQuickSlotsState QuickSlots { get; } = new();
    public IReadOnlyList<ItemInstance> Backpack => _backpack;
    public IReadOnlySet<string> IdentifiedTypes => Identification.KnownTypes;
    public int UsedSlots => _backpack.Count(UsesRootSlot);
    public bool IsBackpackFull => UsedSlots >= BackpackCapacity;

    public void InitializeStarterLoadout(
        string heroClassId,
        Func<int> allocateItemId,
        IRandomStream? rng = null, StarterOptions? options = null)
    {
        Identification.InitializeDeterministic(rng, heroClassId);
        InitializeStarterEquipment(heroClassId, allocateItemId, options);
    }

    internal void InitializeStarterEquipment(string heroClassId, Func<int> allocateItemId, StarterOptions? options = null)
    {
        _backpack.Clear();
        _missileUpgrades.Clear();
        EquippedRing1 = null;
        EquippedRing2 = null;
        EquippedArtifact1 = EquippedArtifact2 = null;
        _artifactIds.Clear();
        QuickSlots.Reset();

        heroClassId = heroClassId.ToLowerInvariant();
        var starterWeaponId = ItemCatalog.GetStarterWeaponId(heroClassId);
        EquippedWeapon = new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = starterWeaponId,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false,
            CursedKnown = true
        };

        options ??= new StarterOptions();
        EquippedArmor = !options.AllowArmor ? null : new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.ArmorCloth,
            Quantity = 1,
            Level = 0,
            Identified = true,
            Cursed = false,
            CursedKnown = true
        };

        if (heroClassId == "warrior" && EquippedArmor != null) EquippedArmor.Seal = new SealLink(allocateItemId(), 0);
        _backpack.Add(new ItemInstance { ItemId = allocateItemId(), DefinitionId = ItemDefinitionId.VelvetPouch });
        _backpack.Add(new ItemInstance
        {
            ItemId = allocateItemId(),
            DefinitionId = ItemDefinitionId.Ration,
            Quantity = 1,
            Identified = true
        });

        // HeroClass.initHero 先放职业物品和投武，水袋按设置补到首个空位。
        int nextSlot = 0;
        if (heroClassId == "huntress")
        {
            var bow = ItemInstance.Create(allocateItemId(), ItemDefinitionId.SpiritBow, 1, 0, true, false);
            bow.CursedKnown = true;
            _backpack.Add(bow);
            QuickSlots.BindItem(nextSlot++, bow);
        }
        else if (heroClassId is "rogue" or "cleric")
        {
            string id = heroClassId == "rogue" ? ItemDefinitionId.CloakOfShadows : ItemDefinitionId.HolyTome;
            EquippedArtifact1 = ItemInstance.Create(allocateItemId(), id, 1, 0, true, false);
            _artifactIds.Add(id, EquippedArtifact1.ItemId);
            QuickSlots.BindItem(nextSlot++, EquippedArtifact1);
        }
        else if (ItemCatalog.GetStarterWandId(heroClassId) is { } starterWandId)
        {
            EquippedWeapon.SetImbuement(starterWandId, WandAndRingRules.StaffCapacity(ItemCatalog.Get(starterWandId), 0));
            QuickSlots.BindItem(nextSlot++, EquippedWeapon);
        }
        else if (heroClassId == "duelist")
        {
            QuickSlots.BindItem(nextSlot++, EquippedWeapon);
        }

        if (ItemCatalog.GetStarterMissile(heroClassId) is { } starterMissile)
        {
            var missile = new ItemInstance
            {
                ItemId = allocateItemId(),
                DefinitionId = starterMissile.DefinitionId,
                Quantity = starterMissile.Quantity,
                Identified = true,
                CursedKnown = true,
                Durability = EquipmentRules.MaxMissileDurability
            };
            _backpack.Add(missile);
            QuickSlots.BindItem(nextSlot++, missile);
        }

        if (options.QuickWaterskin) QuickSlots.BindWaterskin(nextSlot);
    }

    public void Restore(
        ItemInstance? equippedWeapon,
        ItemInstance? equippedArmor,
        IEnumerable<ItemInstance> backpackItems,
        IEnumerable<string> identifiedTypes,
        ItemInstance? equippedRing1 = null,
        ItemInstance? equippedRing2 = null,
        IReadOnlyDictionary<string, string>? potionLabels = null,
        IReadOnlyDictionary<string, string>? scrollLabels = null,
        IReadOnlyDictionary<string, string>? ringLabels = null,
        IReadOnlyList<QuickSlotBinding>? quickSlots = null,
        IReadOnlyDictionary<int, int>? missileUpgrades = null,
        ItemInstance? artifact1 = null, ItemInstance? artifact2 = null,
        IReadOnlyDictionary<string, int>? artifactIds = null)
    {
        EquippedWeapon = equippedWeapon;
        EquippedArmor = equippedArmor;
        EquippedRing1 = equippedRing1;
        EquippedRing2 = equippedRing2;
        EquippedArtifact1 = artifact1;
        EquippedArtifact2 = artifact2;
        _artifactIds.Clear();
        if (artifactIds != null)
            foreach (var pair in artifactIds) _artifactIds.Add(pair.Key, pair.Value);
        _backpack.Clear();
        _missileUpgrades.Clear();
        _backpack.AddRange(backpackItems);
        if (missileUpgrades != null)
            foreach (var pair in missileUpgrades) _missileUpgrades.Add(pair.Key, pair.Value);

        if (potionLabels is not null && scrollLabels is not null && ringLabels is not null)
        {
            Identification.Restore(potionLabels, scrollLabels, ringLabels, identifiedTypes);
        }
        else
        {
            Identification.InitializeDeterministic(null, "warrior");
            foreach (var id in identifiedTypes)
                Identification.MarkTypeIdentified(id);
        }

        if (quickSlots is not null)
            QuickSlots.RestoreSlots(quickSlots);
        else
            QuickSlots.Reset();
    }

    public bool IsTypeIdentified(string definitionId) => Identification.IsTypeIdentified(definitionId);

    public bool MarkTypeIdentified(string definitionId)
    {
        var newlyLearned = Identification.MarkTypeIdentified(definitionId);

        foreach (var item in _backpack)
        {
            if (RunIdentificationTable.KnowledgeKey(item.DefinitionId) == RunIdentificationTable.KnowledgeKey(definitionId) && !item.Definition.Upgradable)
                item.Identified = true;
        }
        return newlyLearned;
    }

    public const int BagCapacity = 19;

    // 原版 items/bags 的 canHold 还按具体物品判断，任务物品和炼金材料不能整类收纳。
    internal static bool Fits(string bag, ItemDefinition item) => bag switch
    {
        ItemDefinitionId.VelvetPouch => item.Category is ItemCategory.Seed or ItemCategory.Runestone
            || item.Id is ItemDefinitionId.GooBlob or ItemDefinitionId.MetalShard,
        ItemDefinitionId.PotionBandolier => item.Category is ItemCategory.Potion or ItemCategory.Waterskin
            or ItemCategory.Brew or ItemCategory.Elixir || item.Id == ItemDefinitionId.LiquidMetal,
        ItemDefinitionId.ScrollHolder => item.Category is ItemCategory.Scroll or ItemCategory.Spell
            || item.Id is ItemDefinitionId.Stylus or ItemDefinitionId.ArcaneResin,
        ItemDefinitionId.MagicalHolster => item.Category is ItemCategory.Wand or ItemCategory.MissileWeapon or ItemCategory.Bomb,
        _ => false
    };

    private static bool UsesRootSlot(ItemInstance i) => i.ContainerId == 0 && i.Definition.Category != ItemCategory.Bag;

    internal static bool ValidLayout(IReadOnlyList<ItemInstance> items)
    {
        var bags = items.Where(i => i.Definition.Category == ItemCategory.Bag).ToArray();
        if (bags.Any(i => i.ContainerId != 0) || bags.DistinctBy(i => i.DefinitionId).Count() != bags.Length ||
            items.Count(UsesRootSlot) > BackpackCapacity) return false;
        foreach (var group in items.Where(i => i.ContainerId != 0).GroupBy(i => i.ContainerId))
        {
            var bag = bags.FirstOrDefault(i => i.ItemId == group.Key);
            if (bag == null || group.Count() > BagCapacity ||
                group.Any(i => !Fits(bag.DefinitionId, i.Definition))) return false;
        }
        return true;
    }

    internal bool SharesItemIdWith(HeroBelongingsState other) => EnumerateAllOwned().Any(i =>
        !other.IdAvailable(i.ItemId) || i.Seal is { } seal && !other.IdAvailable(seal.ItemId) ||
        i.GhostWeapon is { } weapon && !other.IdAvailable(weapon.ItemId) ||
        i.GhostArmor is { } armor && !other.IdAvailable(armor.ItemId));

    private bool IdAvailable(int id) => id > 0 && !EnumerateAllOwned().Any(i => i.ItemId == id || i.Seal?.ItemId == id ||
        i.GhostWeapon?.ItemId == id || i.GhostArmor?.ItemId == id);

    private bool HasRoom(int id) => id == 0 ? !IsBackpackFull : _backpack.Count(i => i.ContainerId == id) < BagCapacity;

    // 预检与提交共用目标选择，袋满时仍可合并，否则回退到主包。
    private bool PlanCollection(ItemInstance item, out int container, out ItemInstance? match, bool canDropDarts = false)
    {
        ArgumentNullException.ThrowIfNull(item);
        container = 0;
        match = null;
        if (item.Retired || item.ContainerId != 0 || item.Quantity <= 0 || !IdAvailable(item.ItemId) ||
            !ItemCatalog.TryGet(item.DefinitionId, out var def) || def.Category == ItemCategory.Document || IsObsoleteMissile(item) || (!def.Stackable && item.Quantity != 1) ||
            item.Seal is { } seal && (seal.ItemId == item.ItemId || !IdAvailable(seal.ItemId))) return false;
        if (def.Category == ItemCategory.Artifact &&
            (!CanClaimArtifact(def.Id, item.ItemId) || Artifact(def.Id) != null || FindFirstInBackpackByDefinition(def.Id) != null))
            return false;
        if (def.Category == ItemCategory.Bag)
            return FindFirstInBackpackByDefinition(item.DefinitionId) == null;

        var effective = ApplyTypeKnowledgeView(item);
        ItemInstance? Stack(int id) => _backpack.FirstOrDefault(i => i.ContainerId == id && i.CanStackWith(effective));
        var bag = _backpack.FirstOrDefault(i => Fits(i.DefinitionId, def));
        if (bag != null && ((match = Stack(bag.ItemId)) != null || HasRoom(bag.ItemId)))
            container = bag.ItemId;
        else
            match = Stack(0);
        if (match == null) return HasRoom(container);
        if (match.Quantity > int.MaxValue - item.Quantity) return false;
        // 无地面上下文时，先确认返还的普通镖也能收下，否则整个操作不生效。
        if (!canDropDarts && DartRules.IsTipped(item.DefinitionId))
        {
            int plain = match.MergeTips(item).Plain;
            if (plain > 0) return CanCollect(ItemInstance.Create(item.ItemId, ItemDefinitionId.Dart, plain, 0, true, false));
        }
        return true;
    }

    public bool CanCollect(ItemInstance candidate) => PlanCollection(candidate, out _, out _);

    public bool TryCollect(ItemInstance item) => TryCollect(item, out _);

    internal bool TryCollect(ItemInstance item, out ItemInstance? collected, Action<int>? dropDarts = null)
    {
        collected = null;
        if (!PlanCollection(item, out var container, out var match, dropDarts != null)) return false;
        collected = match ?? item;
        if (item.Definition.Category == ItemCategory.Artifact)
        {
            if (item.Artifact == null) item.InitializeMagicState();
            _artifactIds[item.DefinitionId] = item.ItemId;
        }
        if (item.Definition.Category == ItemCategory.Wand && item.MaxCharges <= 0)
            item.InitializeMagicState();
        if (item.Definition.Category == ItemCategory.Ring)
        {
            if (item.Identified) MarkTypeIdentified(item.DefinitionId);
            else if (!item.IdentificationReady && item.UsesLeftToId <= 0) item.UsesLeftToId = WandAndRingRules.RingLevelsToIdentify;
        }
        if (item.Definition.Category != ItemCategory.Artifact && !item.Definition.Upgradable && IsTypeIdentified(item.DefinitionId))
            item.Identified = true;
        if (match != null)
        {
            int plain = MergeInto(match, item);
            if (match.Quantity > 0) QuickSlots.OnItemCollected(match);
            else collected = null;
            if (plain > 0)
            {
                var darts = ItemInstance.Create(item.ItemId, ItemDefinitionId.Dart, plain, 0, true, false);
                if (TryCollect(darts, out var stored)) collected ??= stored;
                else if (dropDarts != null) dropDarts(plain);
                else throw new InvalidOperationException("Dart collection failed after validation.");
            }
            return true;
        }
        item.ContainerId = container;
        _backpack.Add(item);
        if (item.Definition.Category == ItemCategory.Bag)
        {
            if (item.BagContents != null)
            {
                foreach (var stored in item.BagContents)
                {
                    if (IsObsoleteMissile(stored)) continue;
                    if (!stored.Definition.Upgradable && IsTypeIdentified(stored.DefinitionId))
                        stored.Identified = true;
                    _backpack.Add(stored);
                    QuickSlots.OnItemCollected(stored);
                }
                item.BagContents = null;
            }
            Organize(item);
        }
        QuickSlots.OnItemCollected(item);
        return true;
    }

    private int MergeInto(ItemInstance stack, ItemInstance source)
    {
        int plain = stack.MergeStack(source);
        if (stack.Quantity == 0)
        {
            _backpack.Remove(stack);
            stack.Retired = true;
            QuickSlots.OnItemRemoved(stack, false);
        }
        return plain;
    }

    private void Organize(ItemInstance bag)
    {
        foreach (var item in _backpack)
            if (UsesRootSlot(item) && Fits(bag.DefinitionId, item.Definition) && HasRoom(bag.ItemId))
                item.ContainerId = bag.ItemId;
    }

    public bool TryTransfer(int itemId, int targetId) => TryTransfer(itemId, targetId, null);

    internal bool TryTransfer(int itemId, int targetId, Func<int>? allocateItemId)
    {
        if (FindInBackpack(itemId) is not { } item || item.Definition.Category == ItemCategory.Bag ||
            item.ContainerId == targetId) return false;
        if (targetId != 0 && (FindInBackpack(targetId) is not { } bag || !Fits(bag.DefinitionId, item.Definition)))
            return false;
        var match = _backpack.FirstOrDefault(i => i.ContainerId == targetId && i.CanStackWith(item));
        if (match != null)
        {
            if (match.Quantity > int.MaxValue - item.Quantity) return false;
            var slot = QuickSlots.FindSlotForItem(itemId);
            int position = _backpack.IndexOf(item);
            _backpack.RemoveAt(position);
            // 来源腾出的空格也可接收普通镖。若已有普通镖堆溢出，保持原样。
            ItemInstance? darts = null;
            int plain = DartRules.IsTipped(item.DefinitionId) ? match.MergeTips(item).Plain : 0;
            if (plain > 0)
            {
                darts = ItemInstance.Create(item.ItemId, ItemDefinitionId.Dart, plain, 0, true, false);
                if (!PlanCollection(darts, out _, out var existing))
                {
                    _backpack.Insert(position, item);
                    return false;
                }
                // 仅新建堆需要分配 ID，防止迟到的转移命令命中刚返还的普通镖。
                if (existing == null && allocateItemId != null)
                    darts = ItemInstance.Create(allocateItemId(), ItemDefinitionId.Dart, plain, 0, true, false);
            }
            MergeInto(match, item);
            QuickSlots.OnItemRemoved(item, false);
            if (match.Quantity > 0 && slot >= 0 && QuickSlots.FindSlotForItem(match.ItemId) < 0)
                QuickSlots.BindItem(slot, match);
            if (darts != null && !TryCollect(darts))
                throw new InvalidOperationException("Dart transfer failed after validation.");
            return true;
        }
        if (!HasRoom(targetId)) return false;
        item.ContainerId = targetId;
        return true;
    }

    public ItemInstance? FindInBackpack(int itemId) =>
        _backpack.FirstOrDefault(i => i.ItemId == itemId);

    public ItemInstance? FindOwnedAnywhere(int itemId)
    {
        if (EquippedWeapon?.ItemId == itemId) return EquippedWeapon;
        if (EquippedArmor?.ItemId == itemId) return EquippedArmor;
        if (EquippedRing1?.ItemId == itemId) return EquippedRing1;
        if (EquippedRing2?.ItemId == itemId) return EquippedRing2;
        if (EquippedArtifact1?.ItemId == itemId) return EquippedArtifact1;
        if (EquippedArtifact2?.ItemId == itemId) return EquippedArtifact2;
        return FindInBackpack(itemId);
    }

    public ItemInstance? FindFirstInBackpackByDefinition(string definitionId) =>
        _backpack.FirstOrDefault(i => string.Equals(i.DefinitionId, definitionId, StringComparison.Ordinal));

    public ItemInstance? FindFirstInBackpackByCategory(ItemCategory category) =>
        _backpack.FirstOrDefault(i => i.Definition.Category == category);

    public int CountByCategory(ItemCategory category)
    {
        var total = 0;
        foreach (var item in _backpack)
        {
            if (item.Definition.Category == category)
                total += item.Quantity;
        }
        return total;
    }

    public int CountByDefinition(string definitionId)
    {
        var total = 0;
        foreach (var item in _backpack)
        {
            if (string.Equals(item.DefinitionId, definitionId, StringComparison.Ordinal))
                total += item.Quantity;
        }
        return total;
    }

    /// <summary>
    /// 按数量拆分或整组移出（满足 ITEM-02 拆 1、拆部分、移除全部数量守恒与唯一归属）。
    /// </summary>
    public bool TrySplitOrRemoveFromBackpack(
        int itemId,
        int quantity,
        Func<int> allocateItemId,
        out ItemInstance? detached,
        bool convertToPlaceholderOnEmpty = false)
    {
        detached = null;
        if (quantity <= 0)
            return false;

        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
            return false;

        var existing = _backpack[index];
        if (existing.Definition.Category == ItemCategory.Bag || quantity > existing.Quantity)
            return false;

        if (quantity == existing.Quantity)
        {
            _backpack.RemoveAt(index);
            QuickSlots.OnItemRemoved(existing, convertToPlaceholderOnEmpty);
            detached = existing.ReleaseOwnership();
            return true;
        }

        if (!existing.Definition.Stackable)
            return false;

        var id = allocateItemId();
        if (!IdAvailable(id)) return false;
        detached = existing.CloneWithNewId(id, quantity);
        if (existing.Definition.Category == ItemCategory.MissileWeapon)
            detached.Durability = EquipmentRules.MaxMissileDurability;
        if (detached.Modifier?.Id == WeaponModifierRules.Explosive)
            detached.Modifier = new(WeaponModifierRules.Explosive);
        existing.Quantity -= quantity;
        return true;
    }

    internal void ConsumeForConversion(ItemInstance item, int quantity) => Consume(item, quantity, false);

    private void Consume(ItemInstance item, int quantity, bool placeholder)
    {
        if (quantity <= 0 || quantity > item.Quantity || item.Retired || !_backpack.Contains(item))
            throw new InvalidOperationException("Invalid backpack consumption.");
        if (quantity < item.Quantity)
        {
            item.Quantity -= quantity;
            return;
        }
        _backpack.Remove(item);
        item.ContainerId = 0;
        item.Retired = true;
        QuickSlots.OnItemRemoved(item, placeholder);
    }

    public bool TryTransferArmor(int classArmorId, int donorId, int transferRank)
    {
        if (FindOwnedAnywhere(classArmorId) is not { ClassArmor: not null } receiver
            || FindOwnedAnywhere(donorId) is not { Definition.Category: ItemCategory.Armor } donor
            || donor == receiver || donor.Seal != null && receiver.Seal != null) return false;

        // 原版 TRANSFER 会消耗供甲。穿戴中的供甲直接腾出装备栏，不需要额外背包位。
        if (donor == EquippedArmor)
        {
            EquippedArmor = null;
            donor.Retired = true;
            QuickSlots.OnItemRemoved(donor, false);
        }
        else Consume(donor, 1, false);
        ClassArmorRules.Absorb(receiver, donor, transferRank);
        return true;
    }

    public bool TryAugment(int stoneId, int targetId, EquipmentAugment choice)
    {
        var target = FindOwnedAnywhere(targetId);
        if (FindInBackpack(stoneId)?.DefinitionId != ItemDefinitionId.StoneOfAugmentation
            || target == null || target.Augment == choice || !EquipmentRules.ValidAugment(target.Definition, choice))
            return false;

        if (!TryConsumeOneFromBackpack(stoneId, out _)) return false;
        target.Augment = choice;
        return true;
    }

    public bool TryImbueStaff(int staffId, int wandId, IRandomStream rng)
    {
        if (FindOwnedAnywhere(staffId) is not { DefinitionId: ItemDefinitionId.MagesStaff } staff ||
            FindInBackpack(wandId) is not { Definition.Category: ItemCategory.Wand, Quantity: 1 } wand)
            return false;

        long level = WandAndRingRules.ImbuedLevel(staff.PermanentLevel, wand.PermanentLevel);
        if (level + (staff.Bonuses.CurseInfused ? 1 + level / 6 : 0) > int.MaxValue) return false;
        var charges = staff.CurCharges + wand.CurCharges;
        if (wand.Cursed && (!staff.Cursed || !WeaponModifierRules.IsCurse(staff.Modifier)))
        {
            staff.Modifier = WeaponModifierRules.Roll(rng, staff.Modifier, curse: true);
            staff.Cursed = staff.CursedKnown = true;
        }
        staff.Level = (int)level;
        staff.SetImbuement(wand.DefinitionId, charges, wand.PartialCharge, wand.Regrowth);
        Consume(wand, 1, false);
        return true;
    }

    public bool TryConsumeOneFromBackpack(int itemId, out ItemInstance? consumedDefinition)
    {
        consumedDefinition = null;
        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
            return false;

        var item = _backpack[index];
        if (item.Definition.Category == ItemCategory.Bag) return false;
        consumedDefinition = item;
        Consume(item, 1, true);
        return true;
    }

    public bool TryEquipFromBackpack(int itemId, out ItemInstance? equipped, out string errorZh)
    {
        equipped = null;
        errorZh = string.Empty;

        var index = _backpack.FindIndex(i => i.ItemId == itemId);
        if (index < 0)
        {
            errorZh = "背包中未找到该物品。";
            return false;
        }

        var candidate = _backpack[index];
        var category = candidate.Definition.Category;
        if (category is not (ItemCategory.Weapon or ItemCategory.Armor or ItemCategory.Ring or ItemCategory.Artifact))
        {
            errorZh = $"{candidate.FormatDisplayNameZh(Identification)} 无法装备。";
            return false;
        }

        if (category == ItemCategory.Weapon)
        {
            if (EquippedWeapon is { Cursed: true })
            {
                errorZh = $"当前装备的 _{EquippedWeapon.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法卸下！";
                return false;
            }

            var previous = EquippedWeapon;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedWeapon = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }

        if (category == ItemCategory.Armor)
        {
            if (EquippedArmor is { Cursed: true })
            {
                errorZh = $"当前穿戴的 _{EquippedArmor.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法脱下！";
                return false;
            }

            var previous = EquippedArmor;
            _backpack.RemoveAt(index);
            candidate.CursedKnown = true;
            EquippedArmor = candidate;
            if (previous is not null)
                _backpack.Insert(index, previous);
            equipped = candidate;
            return true;
        }

        // 保留旧存档的双戒槽位。两类各有一个专槽，只有一个可共用的第二槽。
        bool artifact = category == ItemCategory.Artifact;
        var first = artifact ? EquippedArtifact1 : EquippedRing1;
        var second = artifact ? EquippedArtifact2 : EquippedRing2;
        bool sharedFree = artifact ? EquippedRing1 == null || EquippedRing2 == null : EquippedArtifact2 == null;
        if (artifact && Artifact(candidate.DefinitionId) != null)
        {
            errorZh = "无法重复佩戴同种神器。";
            return false;
        }
        bool useSecond = first != null && sharedFree && (second == null || first.Cursed);
        var replaced = useSecond ? second : first;
        if (replaced is { Cursed: true } && MagicSuppressed?.Invoke() != true)
        {
            errorZh = "可替换的装备带有诅咒，无法卸下。";
            return false;
        }
        _backpack.RemoveAt(index);
        if (replaced != null)
        {
            Deactivate(replaced);
            _backpack.Insert(index, replaced);
        }
        candidate.CursedKnown = true;
        if (artifact)
        {
            if (useSecond && EquippedRing2 != null)
            {
                EquippedRing1 = EquippedRing2;
                EquippedRing2 = null;
            }
            WearArtifact(candidate, useSecond);
        }
        else if (useSecond) EquippedRing2 = candidate;
        else EquippedRing1 = candidate;
        equipped = candidate;
        return true;
    }

    private void WearArtifact(ItemInstance item, bool second)
    {
        if (second) EquippedArtifact2 = item;
        else EquippedArtifact1 = item;
        item.Identified = item.CursedKnown = true;
        if (item.DefinitionId == ItemDefinitionId.AlchemistsToolkit)
            item.Artifact = item.Artifact! with { Timer = 101 };
    }

    // 嬗变是原位替换。旧编号永久退役，候选耗尽时戒指只进背包或落地。
    internal bool ReplaceArtifact(ItemInstance source, ItemInstance result)
    {
        bool worn = Artifact(source.DefinitionId) == source;
        int slot = QuickSlots.FindSlotForItem(source.ItemId);
        if (worn)
        {
            QuickSlots.OnItemRemoved(source, false);
            source.Retired = true;
            if (result.Artifact == null) RemoveArtifact(source);
            else
            {
                Deactivate(source);
                WearArtifact(result, source == EquippedArtifact2);
                _artifactIds.Add(result.DefinitionId, result.ItemId);
            }
        }
        else ConsumeForConversion(source, 1);
        if ((!worn || result.Artifact == null) && !TryCollect(result)) return false;
        if (slot >= 0 && result.Definition.QuickSlottable) QuickSlots.BindItem(slot, result);
        return true;
    }

    private static void Deactivate(ItemInstance item)
    {
        if (item.Artifact is { } state)
            item.Artifact = state with { Timer = 0, Active = false, Warning = false, DelayedPresses = default, Awareness = default };
    }

    private void RemoveArtifact(ItemInstance item)
    {
        Deactivate(item);
        if (item == EquippedArtifact1) EquippedArtifact1 = EquippedArtifact2;
        EquippedArtifact2 = null;
    }

    internal bool TryUnequipArtifact(int id)
    {
        var item = EquippedArtifacts.FirstOrDefault(i => i.ItemId == id);
        if (item == null || IsBackpackFull || item.Cursed && MagicSuppressed?.Invoke() != true) return false;
        RemoveArtifact(item);
        _backpack.Add(item);
        return true;
    }

    // 专用袋整体落地，不能通过普通拆组、出售或消耗物品的入口带走内容物。
    internal ItemInstance DetachBag(ItemInstance bag)
    {
        var contents = _backpack.Where(i => i.ContainerId == bag.ItemId).ToArray();
        for (int index = 0; index < contents.Length; index++)
        {
            var stored = contents[index];
            _backpack.Remove(stored);
            QuickSlots.OnItemRemoved(stored, false);
            contents[index] = stored.ReleaseOwnership();
            contents[index].ContainerId = bag.ItemId;
        }
        _backpack.Remove(bag);
        QuickSlots.OnItemRemoved(bag, false);
        var detached = bag.ReleaseOwnership();
        detached.BagContents = contents.Length > 0 ? contents : null;
        return detached;
    }

    // 放下和扔出直接转移所有权，背包满时也不需要中间槽位。
    public bool TryDetachForGround(int itemId, int quantity, Func<int> allocateItemId,
        out ItemInstance? detached, bool keepPlaceholder = false)
    {
        detached = null;
        if (FindInBackpack(itemId) is { Definition.Category: ItemCategory.Bag } or
            { DefinitionId: ItemDefinitionId.CorpseDust or ItemDefinitionId.EscapeCrystal }) return false;
        if (FindInBackpack(itemId) != null)
            return TrySplitOrRemoveFromBackpack(itemId, quantity, allocateItemId, out detached, keepPlaceholder);

        if (quantity != 1 || FindOwnedAnywhere(itemId) is not { Quantity: 1 } equipped ||
            equipped.Cursed && (equipped.Artifact == null || MagicSuppressed?.Invoke() != true))
            return false;

        if (EquippedWeapon == equipped) EquippedWeapon = null;
        else if (EquippedArmor == equipped) EquippedArmor = null;
        else if (EquippedRing1 == equipped) EquippedRing1 = null;
        else if (EquippedRing2 == equipped) EquippedRing2 = null;
        else if (equipped.Artifact != null) RemoveArtifact(equipped);
        else return false;
        QuickSlots.OnItemRemoved(equipped, false);
        detached = equipped.ReleaseOwnership();
        return true;
    }

    public bool TryUnequipWeapon(out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (EquippedWeapon is null)
        {
            errorZh = "当前未装备武器。";
            return false;
        }
        if (EquippedWeapon.Cursed)
        {
            errorZh = $"_{EquippedWeapon.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法卸下！";
            return false;
        }
        if (IsBackpackFull)
        {
            errorZh = "背包已满，无法卸下当前武器。";
            return false;
        }

        unequipped = EquippedWeapon;
        EquippedWeapon = null;
        _backpack.Add(unequipped);
        return true;
    }

    public bool TryUnequipArmor(out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (EquippedArmor is null)
        {
            errorZh = "当前未穿戴护甲。";
            return false;
        }
        if (EquippedArmor.Cursed)
        {
            errorZh = $"_{EquippedArmor.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法脱下！";
            return false;
        }
        if (IsBackpackFull)
        {
            errorZh = "背包已满，无法脱下当前护甲。";
            return false;
        }

        unequipped = EquippedArmor;
        EquippedArmor = null;
        _backpack.Add(unequipped);
        return true;
    }

    public bool TryUnequipRing(int slotIndex, out ItemInstance? unequipped, out string errorZh)
    {
        unequipped = null;
        errorZh = string.Empty;
        if (slotIndex is not (0 or 1))
        {
            errorZh = "无效的戒指槽位。";
            return false;
        }

        var current = slotIndex == 0 ? EquippedRing1 : EquippedRing2;
        if (current is null)
        {
            errorZh = $"戒指槽 {slotIndex + 1} 当前为空。";
            return false;
        }
        if (current.Cursed)
        {
            errorZh = $"_{current.FormatDisplayNameZh(Identification)}_ 带有诅咒，无法摘下！";
            return false;
        }
        if (IsBackpackFull)
        {
            errorZh = "背包已满，无法摘下当前戒指。";
            return false;
        }

        unequipped = current;
        if (slotIndex == 0) EquippedRing1 = null;
        else EquippedRing2 = null;
        _backpack.Add(unequipped);
        return true;
    }

    internal void LeaveBackpack(GroundHeapState heap, int first, int second, bool mining = false)
    {
        foreach (var item in EnumerateAllOwned().ToArray())
        {
            if (item.ItemId == first || item.ItemId == second || mining && item.DefinitionId == ItemDefinitionId.Pickaxe) continue;
            if (item == EquippedWeapon) EquippedWeapon = null;
            else if (item == EquippedArmor) EquippedArmor = null;
            else if (item == EquippedRing1) EquippedRing1 = null;
            else if (item == EquippedRing2) EquippedRing2 = null;
            else if (item == EquippedArtifact1 || item == EquippedArtifact2) RemoveArtifact(item);
            else _backpack.Remove(item);
            item.ContainerId = 0;
            QuickSlots.OnItemRemoved(item, true);
            heap.Items.Add(item);
        }
        foreach (var kept in _backpack) kept.ContainerId = 0;
    }

    public IEnumerable<ItemInstance> EnumerateAllOwned()
    {
        if (EquippedWeapon is not null) yield return EquippedWeapon;
        if (EquippedArmor is not null) yield return EquippedArmor;
        if (EquippedRing1 is not null) yield return EquippedRing1;
        if (EquippedRing2 is not null) yield return EquippedRing2;
        if (EquippedArtifact1 != null) yield return EquippedArtifact1;
        if (EquippedArtifact2 != null) yield return EquippedArtifact2;
        foreach (var item in _backpack)
            yield return item;
    }

    public ImmutableArray<string> CaptureIdentifiedTypes() => [.. Identification.KnownTypes];

    private ItemInstance ApplyTypeKnowledgeView(ItemInstance item) =>
        item.Definition.Category != ItemCategory.Artifact && !item.Definition.Upgradable && IsTypeIdentified(item.DefinitionId) && !item.Identified
            ? new ItemInstance
            {
                ItemId = item.ItemId,
                DefinitionId = item.DefinitionId,
                Quantity = item.Quantity,
                Level = item.Level,
                Identified = true,
                Cursed = item.Cursed
            }
            : item;
}
