namespace MyShatteredPixelDungeon.scripts.cqrs.dungeon;

public enum HeroIntentKind
{
    StepOrAttack = 0,
    MoveToCell = 1,
    WaitTurn = 2,
    SearchAround = 3,
    DescendStairs = 4,
    AscendStairs = 5,
    UseQuickItem = 6
}

public enum QuickItemKind
{
    Waterskin = 0,
    HealingPotion = 1,
    Ration = 2
}

public sealed record HeroIntent(
    HeroIntentKind Kind,
    int DeltaX = 0,
    int DeltaY = 0,
    int TargetCell = -1,
    QuickItemKind QuickItem = QuickItemKind.Waterskin)
{
    public static HeroIntent Step(int dx, int dy) => new(HeroIntentKind.StepOrAttack, DeltaX: dx, DeltaY: dy);
    public static HeroIntent MoveTo(int cell) => new(HeroIntentKind.MoveToCell, TargetCell: cell);
    public static HeroIntent Wait() => new(HeroIntentKind.WaitTurn);
    public static HeroIntent Search() => new(HeroIntentKind.SearchAround);
    public static HeroIntent Descend() => new(HeroIntentKind.DescendStairs);
    public static HeroIntent Ascend() => new(HeroIntentKind.AscendStairs);
    public static HeroIntent Use(QuickItemKind item) => new(HeroIntentKind.UseQuickItem, QuickItem: item);
}
