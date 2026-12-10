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
    ThrowItem = 12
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

public sealed record HeroIntent(
    HeroIntentKind Kind,
    int DeltaX = 0,
    int DeltaY = 0,
    int TargetCell = -1,
    QuickItemKind QuickItem = QuickItemKind.Waterskin,
    int ItemId = 0,
    int TargetItemId = 0,
    int Quantity = 1)
{
    public static HeroIntent Step(int dx, int dy) => new(HeroIntentKind.StepOrAttack, DeltaX: dx, DeltaY: dy);
    public static HeroIntent MoveTo(int cell) => new(HeroIntentKind.MoveToCell, TargetCell: cell);
    public static HeroIntent Wait() => new(HeroIntentKind.WaitTurn);
    public static HeroIntent Search() => new(HeroIntentKind.SearchAround);
    public static HeroIntent Descend() => new(HeroIntentKind.DescendStairs);
    public static HeroIntent Ascend() => new(HeroIntentKind.AscendStairs);
    public static HeroIntent Use(QuickItemKind item) => new(HeroIntentKind.UseQuickItem, QuickItem: item);
    public static HeroIntent Equip(int itemId) => new(HeroIntentKind.EquipItem, ItemId: itemId);
    public static HeroIntent UnequipWeapon() => new(HeroIntentKind.UnequipWeapon);
    public static HeroIntent UnequipArmor() => new(HeroIntentKind.UnequipArmor);
    public static HeroIntent UseItem(int itemId, int targetItemId = 0) => new(HeroIntentKind.UseItem, ItemId: itemId, TargetItemId: targetItemId);
    public static HeroIntent Drop(int itemId, int quantity = 1) => new(HeroIntentKind.DropItem, ItemId: itemId, Quantity: quantity);
    public static HeroIntent Throw(int itemId, int targetCell) => new(HeroIntentKind.ThrowItem, TargetCell: targetCell, ItemId: itemId);
}
