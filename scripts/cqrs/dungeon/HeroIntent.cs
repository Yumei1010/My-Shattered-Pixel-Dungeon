using MyShatteredPixelDungeon.scripts.model.dungeon;
using MyShatteredPixelDungeon.scripts.model.actor;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

public enum HeroIntentKind
{
    StepOrAttack = 0,
    MoveToCell = 1,
    WaitTurn = 2,
    SearchAround = 3,
    DescendStairs = 4,
    AscendStairs = 5,
    UseQuickItem = 6,
    EquipItem = 7,
    UnequipWeapon = 8,
    UnequipArmor = 9,
    UseItem = 10,
    DropItem = 11,
    ThrowItem = 12,
    ZapWand = 13,
    UnequipRing = 14,
    BindQuickSlot = 15,
    ClearQuickSlot = 16,
    Rest = 17,
    Attack = 18,
    TrainTalent, DetachSeal, AffixSeal, TransferItem, TipDarts, CleanDarts, AugmentEquipment,
    WearCrown, WearCrownRandomly, ChooseArmorAbility, TransferArmor, Shoot, ResolvePotion, ResolveScroll, LightThrow, Resurrect, ImbueStaff, DismissWard, UseArtifact, UnequipArtifact,
    WearMask, EndWithAmulet, KeepAmulet, BeginAscent, GiveWandmaker, Mine, GiveSmith, OpenTokenDoor, EscapeVault, PickaxeStrike, ClaimMirror, Brew, EnergizeItem, ChooseTrinket, CancelAlchemy, ClaimGhostReward, WalkToCell, RestStep, PickUp,
    WriteItemNote, ReadJournalPage, TrainRandomTalent, WriteJournalNote, Jump, OpenHeap, WearMaskRandomly, RapierLunge
}

public enum QuickItemKind
{
    Waterskin = 0,
    HealingPotion = 1,
    Ration = 2,
    StrengthPotion = 3,
    UpgradeScroll = 4,
    IdentifyScroll = 5
}

public sealed record ItemNoteChange(ItemNote? Previous, string? Title, string Body);
public sealed record JournalNoteChange(int Index, JournalNote? Previous, JournalNote? Next);

public sealed record JumpOrigin(int Depth, int Cell);
public sealed record HeapTarget(int Depth, GroundHeapKind Kind);

public sealed record HeroIntent(
    HeroIntentKind Kind,
    int DeltaX = 0,
    int DeltaY = 0,
    int TargetCell = -1,
    QuickItemKind QuickItem = QuickItemKind.Waterskin,
    int ItemId = 0,
    int TargetItemId = 0,
    int Quantity = 1,
    int SlotIndex = 0,
    ActorId TargetActor = default,
    WarriorTalent Talent = default,
    int ExpectedRank = -1,
    int GlyphChoice = -1,
    EquipmentAugment Augment = EquipmentAugment.None,
    ArmorAbility? Ability = null,
    int TalentTier = 0,
    bool DiscardPotion = false,
    int ScrollSlot = 0,
    int ScrollOption = -1,
    bool DiscardScroll = false,
    string? Guess = null, ArtifactAction Action = default, string? Subclass = null,
    long AlchemySequence = -1, string? Recipe = null, int ThirdItemId = 0,
    ItemNoteChange? Note = null, int ReservedIngredients = 0, JournalNoteChange? JournalEdit = null)
{
    public const int WaterskinQuickSlotItemId = -1;

    public static HeroIntent RapierLunge(int itemId, int cell) => new(HeroIntentKind.RapierLunge, ItemId: itemId, TargetCell: cell);
    public static HeroIntent ReadJournalPage(int index) => new(HeroIntentKind.ReadJournalPage, SlotIndex: index);
    public static HeroIntent WriteJournalNote(JournalNote? next, int index = -1, JournalNote? previous = null) =>
        new(HeroIntentKind.WriteJournalNote, JournalEdit: new(index, previous, next));
    public static HeroIntent WriteNote(int id, string? title, string body = "", ItemNote? previous = null) =>
        new(HeroIntentKind.WriteItemNote, ItemId: id, Note: new(previous, title, body));

    public static HeroIntent AlchemizeItem(int spell, int target, int quantity = 1, bool sell = false) =>
        new(HeroIntentKind.UseItem, ItemId: spell, TargetItemId: target, Quantity: quantity, SlotIndex: sell ? 1 : 0);
    public static HeroIntent ReturnToBeacon(int itemId) => new(HeroIntentKind.UseItem, ItemId: itemId, SlotIndex: 1);
    public static HeroIntent CastAt(int itemId, int cell) => new(HeroIntentKind.UseItem, ItemId: itemId, TargetCell: cell);
    public static HeroIntent Brew(long sequence, string recipe, int first, int second = 0, int third = 0, int pot = -1) =>
        new(HeroIntentKind.Brew, ItemId: first, TargetItemId: second, ThirdItemId: third, TargetCell: pot,
            AlchemySequence: sequence, Recipe: recipe);
    public static HeroIntent Energize(long sequence, int id, int count, int pot = -1, int reserved = 0) =>
        new(HeroIntentKind.EnergizeItem, ItemId: id, Quantity: count, TargetCell: pot, AlchemySequence: sequence,
            ReservedIngredients: reserved);
    public static HeroIntent ChooseTrinket(long sequence, int catalyst, int index) =>
        new(HeroIntentKind.ChooseTrinket, ItemId: catalyst, SlotIndex: index, AlchemySequence: sequence);
    public static HeroIntent CancelAlchemy(long sequence) => new(HeroIntentKind.CancelAlchemy, AlchemySequence: sequence);

    public static HeroIntent WearMaskRandomly(int id) => new(HeroIntentKind.WearMaskRandomly, ItemId: id);
    public static HeroIntent WearMask(int id, string subclass) =>
        new(HeroIntentKind.WearMask, ItemId: id, Subclass: subclass);

    public static HeroIntent WearCrown(int crownId, int armorId, ArmorAbility ability) =>
        new(HeroIntentKind.WearCrown, ItemId: crownId, TargetItemId: armorId, Ability: ability);
    public static HeroIntent WearCrownRandomly(int crownId, int armorId) =>
        new(HeroIntentKind.WearCrownRandomly, ItemId: crownId, TargetItemId: armorId);
    public static HeroIntent ChooseArmorAbility(int armorId, ArmorAbility ability) =>
        new(HeroIntentKind.ChooseArmorAbility, TargetItemId: armorId, Ability: ability);
    public static HeroIntent TransferArmor(int classArmorId, int donorId) =>
        new(HeroIntentKind.TransferArmor, ItemId: classArmorId, TargetItemId: donorId);

    public static HeroIntent Train(WarriorTalent talent, int expectedRank) =>
        new(HeroIntentKind.TrainTalent, Talent: talent, ExpectedRank: expectedRank);
    public static HeroIntent TrainRandom(int tier, int expectedPoints, bool all) =>
        new(HeroIntentKind.TrainRandomTalent, TalentTier: tier, ExpectedRank: expectedPoints, Quantity: all ? expectedPoints : 1);
    public static HeroIntent Detach(int armorId) => new(HeroIntentKind.DetachSeal, ItemId: armorId);
    public static HeroIntent Affix(int source, int armorId, int choice = -1) =>
        new(HeroIntentKind.AffixSeal, ItemId: source, TargetItemId: armorId, GlyphChoice: choice);
    public static HeroIntent Step(int dx, int dy) => new(HeroIntentKind.StepOrAttack, DeltaX: dx, DeltaY: dy);
    public JumpOrigin? JumpFrom { get; init; }
    public static HeroIntent Jump(int depth, int from, int target) =>
        new(HeroIntentKind.Jump, TargetCell: target) { JumpFrom = new(depth, from) };

    public HeapTarget? Heap { get; init; }
    public static HeroIntent OpenHeap(int depth, int cell, GroundHeapKind kind) =>
        new(HeroIntentKind.OpenHeap, TargetCell: cell) { Heap = new(depth, kind) };

    // 指针路径每次只走一步，普通地面物品由到达后的独立操作拾取。
    public static HeroIntent WalkTo(int cell) => new(HeroIntentKind.WalkToCell, TargetCell: cell);
    public static HeroIntent MoveTo(int cell) => new(HeroIntentKind.MoveToCell, TargetCell: cell);
    public static HeroIntent DismissWard(ActorId actor, int cell) =>
        new(HeroIntentKind.DismissWard, TargetCell: cell, TargetActor: actor);
    public static HeroIntent Attack(ActorId actor, int cell) =>
        new(HeroIntentKind.Attack, TargetCell: cell, TargetActor: actor);
    public static HeroIntent RestStep() => new(HeroIntentKind.RestStep);
    public static HeroIntent Rest() => new(HeroIntentKind.Rest);
    public static HeroIntent PickUp(int cell, int itemId) =>
        new(HeroIntentKind.PickUp, TargetCell: cell, ItemId: itemId);

    public static HeroIntent Wait() => new(HeroIntentKind.WaitTurn);
    public static HeroIntent Search() => new(HeroIntentKind.SearchAround);
    public static HeroIntent Descend() => new(HeroIntentKind.DescendStairs);
    public static HeroIntent Ascend() => new(HeroIntentKind.AscendStairs);
    public static HeroIntent Use(QuickItemKind item) => new(HeroIntentKind.UseQuickItem, QuickItem: item);
    public static HeroIntent Artifact(int itemId, ArtifactAction action, int targetItemId = 0, int cell = -1, int option = 0) =>
        new(HeroIntentKind.UseArtifact, ItemId: itemId, Action: action, TargetItemId: targetItemId, TargetCell: cell, ScrollOption: option);
    public static HeroIntent UnequipArtifact(int itemId) => new(HeroIntentKind.UnequipArtifact, ItemId: itemId);
    public static HeroIntent Equip(int itemId) => new(HeroIntentKind.EquipItem, ItemId: itemId);
    public static HeroIntent UnequipWeapon() => new(HeroIntentKind.UnequipWeapon);
    public static HeroIntent UnequipArmor() => new(HeroIntentKind.UnequipArmor);
    public static HeroIntent UnequipRing(int ringSlotIndex) => new(HeroIntentKind.UnequipRing, SlotIndex: ringSlotIndex);
    public static HeroIntent UseItem(int itemId, int targetItemId = 0) => new(HeroIntentKind.UseItem, ItemId: itemId, TargetItemId: targetItemId);
    public static HeroIntent ReadScroll(int itemId, int target = 0, int cell = -1, int slot = 0, bool pending = false,
        int option = -1, bool discard = false) => new(pending ? HeroIntentKind.ResolveScroll : HeroIntentKind.UseItem,
            ItemId: itemId, TargetItemId: target, TargetCell: cell, ScrollSlot: slot, ScrollOption: option, DiscardScroll: discard);
    public static HeroIntent DrinkAt(int itemId, int cell) => new(HeroIntentKind.UseItem, ItemId: itemId, TargetCell: cell);
    public static HeroIntent DrinkForTier(int itemId, int tier) => new(HeroIntentKind.UseItem, ItemId: itemId, TalentTier: tier);
    public static HeroIntent ResolvePotion(int itemId, int targetItemId = 0, int cell = -1, int tier = 0, bool discard = false) =>
        new(HeroIntentKind.ResolvePotion, ItemId: itemId, TargetItemId: targetItemId, TargetCell: cell, TalentTier: tier, DiscardPotion: discard);
    public static HeroIntent GuessType(int stoneId, int targetId, string guess) =>
        new(HeroIntentKind.UseItem, ItemId: stoneId, TargetItemId: targetId, Guess: guess);
    public static HeroIntent AugmentEquipment(int stoneId, int targetId, EquipmentAugment choice) =>
        new(HeroIntentKind.AugmentEquipment, ItemId: stoneId, TargetItemId: targetId, Augment: choice);
    public static HeroIntent TipDarts(int dartId, int seedId, bool all = false) =>
        new(HeroIntentKind.TipDarts, ItemId: dartId, TargetItemId: seedId, Quantity: all ? 0 : 1);
    public static HeroIntent CleanDarts(int dartId, bool all = false) =>
        new(HeroIntentKind.CleanDarts, ItemId: dartId, Quantity: all ? 0 : 1);
    public static HeroIntent Transfer(int itemId, int containerId) =>
        new(HeroIntentKind.TransferItem, ItemId: itemId, TargetItemId: containerId);
    public static HeroIntent Drop(int itemId, int quantity = 1) => new(HeroIntentKind.DropItem, ItemId: itemId, Quantity: quantity);
    public static HeroIntent Shoot(int bowId, int targetCell) => new(HeroIntentKind.Shoot, TargetCell: targetCell, ItemId: bowId);
    public static HeroIntent LightThrow(int itemId, int cell) => new(HeroIntentKind.LightThrow, ItemId: itemId, TargetCell: cell);
    public static HeroIntent Resurrect(int first = 0, int second = 0) => new(HeroIntentKind.Resurrect, ItemId: first, TargetItemId: second);
    public static HeroIntent Throw(int itemId, int targetCell) => new(HeroIntentKind.ThrowItem, TargetCell: targetCell, ItemId: itemId);
    public static HeroIntent Imbue(int staffId, int wandId) =>
        new(HeroIntentKind.ImbueStaff, ItemId: staffId, TargetItemId: wandId);
    public static HeroIntent Zap(int wandItemId, int targetCell) => new(HeroIntentKind.ZapWand, TargetCell: targetCell, ItemId: wandItemId);
    public static HeroIntent BindQuickSlot(int slotIndex, int itemId) => new(HeroIntentKind.BindQuickSlot, ItemId: itemId, SlotIndex: slotIndex);
    public static HeroIntent BindQuickSlotWaterskin(int slotIndex) => new(HeroIntentKind.BindQuickSlot, ItemId: WaterskinQuickSlotItemId, SlotIndex: slotIndex);
    public static HeroIntent ClearQuickSlot(int slotIndex) => new(HeroIntentKind.ClearQuickSlot, SlotIndex: slotIndex);
}
