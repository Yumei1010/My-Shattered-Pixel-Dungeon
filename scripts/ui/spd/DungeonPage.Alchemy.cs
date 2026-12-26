// SPD 4.0.3 (0fbf411d), AlchemyScene, Recipe and TrinketCatalyst. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private const string AlchKey = "scenes.alchemyscene.";
    private sealed record CraftRequest(RequestId Id, HeroIntent Intent, RecipeOffer? Offer);

    // 材料只是对当前背包的引用。只有业务确认后才根据新快照更新数量与能量。
    private sealed class Workbench(long session, DungeonViewSnapshot snap, int pot, MenuLayer layer)
    {
        public readonly long Session = session;
        public readonly int Pot = pot;
        public readonly MenuLayer Layer = layer;
        public readonly AlchemyBackdrop Background = new() { Name = "AlchemyBubbles" };
        public readonly ShaderMaterial ArrowTint = SelectedIcon();
        public readonly Control Frame = new();
        public Control? Content;
        public DungeonViewSnapshot Snapshot = snap;
        public readonly int[] Slots = new int[3];
        public ItemSnapshot[] Last = [];
        public ItemSnapshot? Result;
        public CraftRequest? Pending;
        public Action? Craft;
        public ItemSnapshot? Kit => Snapshot.Hero.ToolkitId == 0 ? null : OwnedItem(Snapshot.Hero, Snapshot.Hero.ToolkitId);
        public int Energy => Snapshot.Hero.AlchemyEnergy + (Kit?.CurCharges ?? 0);
        public ItemSnapshot? At(int i) => Slots[i] == 0 ? null : OwnedItem(Snapshot.Hero, Slots[i]);
        public int Available(ItemSnapshot item) => Available(item, Slots);
        public static int Available(ItemSnapshot item, int[] slots)
        {
            int used = slots.Count(id => id == item.ItemId);
            return used > 0 && (item.Category == ItemCategory.MissileWeapon || item.DefinitionId == ItemDefinitionId.LiquidMetal)
                ? 0 : item.Quantity - used;
        }
    }

    private Workbench? _bench;
    private bool _splitGuide;
    private int _guidePage;

    private static bool AtAlchemyPot(DungeonViewSnapshot snap, int cell) =>
        snap.Size.IsInteriorCell(cell) && snap.Visible[cell] && snap.Terrain[cell] == TerrainType.Alchemy &&
        snap.Size.ChebyshevDistance(snap.Hero.Cell, cell) == 1;

    private bool TryOpenAlchemyPot(DungeonViewSnapshot snap, int cell)
    {
        if (!AtAlchemyPot(snap, cell)) return false;
        OpenAlchemy(snap, cell);
        return true;
    }

    private bool Current(Workbench bench) => ReferenceEquals(bench, _bench) && bench.Session == ViewSessionToken
        && ReferenceEquals(bench.Snapshot, _latestSnapshot) && !bench.Layer.IsQueuedForDeletion()
        && !bench.Layer.Busy && !HasPendingIntentRequest;

    private void OpenAlchemy(DungeonViewSnapshot snap, int pot)
    {
        CancelAutoWalk();
        CancelAimingMode();
        var layer = MenuLayer.Open(this, snap.Hero.ToolkitId == 0 ? "AlchemyPot" : "ToolkitEnergy");
        var bench = _bench = new Workbench(ViewSessionToken, snap, pot, layer);
        if (snap.Hero.Alchemy.Choice is { } choice) bench.Slots[0] = choice.Catalyst;
        layer.Mount(bench.Frame);
        bench.Frame.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        bench.Frame.AddChild(bench.Background);
        bench.Background.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        layer.HandleKey = key => AlchemyKey(bench, key);
        layer.Resized += () => { if (Current(bench)) DrawWorkbench(bench); };
        layer.Dismissed = () =>
        {
            if (_bench != bench) return;
            _bench = null;
            var hero = bench.Snapshot.Hero;
            if (hero.ToolkitId != 0 && ReferenceEquals(bench.Snapshot, _latestSnapshot) && hero.Alchemy.Choice == null)
                DispatchHeroIntent(HeroIntent.CancelAlchemy(hero.Alchemy.Sequence));
        };
        DrawWorkbench(bench);
        if (snap.Hero.Alchemy.Choice is { } paid) OpenTrinketChoice(bench, paid);
    }

    private bool TryResumeAlchemy(DungeonViewSnapshot snap)
    {
        if (_bench == null)
        {
            if (snap.Hero.ToolkitId != 0) OpenToolkit(snap);
            else if (snap.Hero.Alchemy.Choice != null) OpenAlchemy(snap, -1);
            else return false;
            return true;
        }

        var bench = _bench;
        if (bench.Pending is not { } request) return false;
        bench.Pending = null;
        bench.Layer.Busy = false;
        if (bench.Session != ViewSessionToken || request.Id != _cueRequest ||
            request.Intent.AlchemySequence + 1 != snap.Hero.Alchemy.Sequence)
        {
            if (!ReferenceEquals(bench.Snapshot, snap)) bench.Layer.Close();
            else if (snap.Hero.Alchemy.Choice is { } pending) OpenTrinketChoice(bench, pending);
            return true;
        }

        // 从待领取旧档进入可能没有有效工作台，结清后回到地牢。
        if (snap.Hero.ToolkitId == 0 && !AtAlchemyPot(snap, bench.Pot) && snap.Hero.Alchemy.Choice == null)
        {
            bench.Layer.Close();
            return true;
        }
        var before = bench.Snapshot.Hero;
        bool converted = request.Intent.Kind == HeroIntentKind.EnergizeItem;
        // 催化剂先付费，选定饰物才清空台面并播放制成气泡。
        if (!converted && snap.Hero.Alchemy.Choice == null)
        {
            bench.Last = [.. bench.Slots.Where(id => id != 0).Select(id => OwnedItem(before, id)!)];
            Array.Clear(bench.Slots);
            bench.Result = snap.Hero.Backpack.FirstOrDefault(i => OwnedItem(before, i.ItemId) is not { } old ||
                i.Quantity > old.Quantity || i.Level > old.Level);
            if (bench.Result != null) bench.Result = bench.Result with { Quantity = request.Offer?.Quantity ?? 1 };
        }
        bench.Snapshot = snap;
        if (snap.Hero.Alchemy.Choice == null) bench.Background.Burst();
        DrawWorkbench(bench);
        if (snap.Hero.Alchemy.Choice is { } paid) OpenTrinketChoice(bench, paid);
        else if (converted) OpenEnergyPicker(bench);
        return true;
    }

    private void SubmitAlchemy(Workbench bench, HeroIntent intent, RecipeOffer? offer = null)
    {
        if (!Current(bench)) return;
        DispatchHeroIntent(intent);
        if (_inFlightIntentRequestId is not { } request) return;
        bench.Layer.Busy = true;
        bench.Pending = new(request, intent, offer);
    }

    private bool AlchemyKey(Workbench bench, Key key)
    {
        if (!Current(bench) || _picker != null || GetChildren().LastOrDefault(n =>
            n is (SpdChromeWindow or MenuLayer) && !n.IsQueuedForDeletion()) != bench.Layer) return true;
        switch (key)
        {
            case Key.J: ToggleGuide(bench); break;
            case Key.F or Key.I:
                int empty = Array.IndexOf(bench.Slots, 0);
                if (empty >= 0) SelectMaterial(bench, empty);
                break;
            case Key.R: RepeatRecipe(bench); break;
            case Key.X: OpenEnergyPicker(bench); break;
            case Key.C or Key.Enter or Key.KpEnter: bench.Craft?.Invoke(); break;
            case Key.Escape or Key.Backspace:
                if (!bench.Slots.Any(i => i != 0)) return false;
                ResetIngredients(bench);
                break;
            default: return false;
        }
        return true;
    }

    private void ResetIngredients(Workbench bench)
    {
        if (!Current(bench)) return;
        Array.Clear(bench.Slots);
        bench.Result = null;
        DrawWorkbench(bench);
    }

    private static int[]? RepeatIds(Workbench bench)
    {
        if (bench.Last.Length == 0 || bench.Slots.Any(id => id != 0)) return null;
        var result = new int[3];
        int next = 0;
        // 原版按种类开启重复。重复用到同一堆时，只把还剩下的份数放回台面。
        foreach (var last in bench.Last)
        {
            var similar = bench.Snapshot.Hero.Backpack.Where(i => i.CanBrew && i.DefinitionId == last.DefinitionId
                && i.Level == last.Level);
            if (!similar.Any()) return null;
            if (similar.FirstOrDefault(i => Workbench.Available(i, result) > 0) is { } match)
                result[next++] = match.ItemId;
        }
        return result;
    }

    private void RepeatRecipe(Workbench bench)
    {
        if (!Current(bench) || RepeatIds(bench) is not { } ids) return;
        ids.CopyTo(bench.Slots, 0);
        bench.Result = null;
        DrawWorkbench(bench);
    }

    private void SelectMaterial(Workbench bench, int slot)
    {
        if (!Current(bench)) return;
        bench.Slots[slot] = 0;
        bench.Result = null;
        DrawWorkbench(bench);
        PickItem(bench.Snapshot, T(AlchKey + "select"),
            item => item is { CanBrew: true } && bench.Available(item) > 0, item =>
            {
                int first = Array.IndexOf(bench.Slots, 0);
                if (!Current(bench) || first < 0) return;
                bench.Slots[first] = item!.ItemId;
                DrawWorkbench(bench);
            }, available: bench.Available, itemPrefix: "Material");
    }
}
