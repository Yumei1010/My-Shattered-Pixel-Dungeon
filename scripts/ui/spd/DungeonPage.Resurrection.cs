// SPD 4.0.3 (0fbf411d), WndResurrect. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static string ReviveText(string name) => T("windows.wndresurrect." + name);

    private void OpenResurrection(DungeonViewSnapshot snapshot)
    {
        var hero = snapshot.Hero;
        var layer = MenuLayer.Open(this, "ResurrectionChoice");
        layer.RequireChoice = true;
        var panel = UiScenes.Create<ResurrectionView>("panel/dungeon/resurrection");
        layer.Mount(panel);
        panel.Bind(i => WindowSlot(panel, $"KeepSlot{i + 1}", null, false, Vector2.Zero, new(36, 36)));
        int[] keep = [hero.EquippedWeapon?.ItemId ?? 0, hero.EquippedArmor?.ItemId ?? 0];
        bool Current() => CanUseModal(layer) && ReferenceEquals(_latestSnapshot, snapshot) && !HasPendingIntentRequest;
        panel.SlotRequested += index =>
        {
            if (!Current() || (uint)index >= keep.Length) return;
            PickItem(snapshot, ReviveText("prompt"),
                item => item == null ? !hero.WaterskinLost : ConsumableRules.CanKeep(ItemCatalog.Get(item.DefinitionId)),
                selected =>
                {
                    if (!Current()) return;
                    int id = selected?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
                    if (keep[1 - index] == id) keep[1 - index] = 0;
                    keep[index] = id;
                    Refresh();
                }, mainBag: true, itemPrefix: "Keep");
        };
        void Refresh()
        {
            foreach (var (index, id) in keep.Index())
                panel.Refresh(index, id == 0, slot => SetSlot(slot, id > 0 ? OwnedItem(hero, id) : null,
                    water: id == HeroIntent.WaterskinQuickSlotItemId));
        }
        void Submit()
        {
            if (!Current()) return;
            layer.Close();
            DispatchHeroIntent(HeroIntent.Resurrect(keep[0], keep[1]));
        }
        panel.ConfirmRequested += () =>
        {
            if (!Current()) return;
            if (keep.Contains(0)) WarnMissingItems(Submit);
            else Submit();
        };
        Refresh();
    }

    private void WarnMissingItems(Action confirm)
    {
        var layer = MenuLayer.Open(this, "MissingItems");
        var panel = UiScenes.Create<MissingItemsView>("panel/dungeon/missing_items");
        layer.Mount(panel);
        panel.Bind(ReviveText);
        panel.CancelRequested += () => { if (CanUseModal(layer)) layer.Close(); };
        panel.ConfirmRequested += () =>
        {
            if (!CanUseModal(layer)) return;
            layer.Close();
            confirm();
        };
    }
}
