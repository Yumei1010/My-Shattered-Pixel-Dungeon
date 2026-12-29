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
        var panel = Box(layer.Surface, "window", 0, 0, 132, 150);
        layer.Mount(panel);
        var icon = Art(panel, "info", 6, 6, 16);
        icon.Texture = SpdUiAtlas.GetItemSprite(ItemCatalog.Get(ItemDefinitionId.Ankh).SpriteRect);
        DialogTitle(panel, ReviveText("title"), 25, 6, 101, 16, HorizontalAlignment.Left);
        var scroll = Put(panel, new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.ShowNever, ScrollDeadzone = 2
        }, 6, 24, 120, 48);
        var body = Rich(scroll, ReviveText("message"));
        body.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        int[] keep = [hero.EquippedWeapon?.ItemId ?? 0, hero.EquippedArmor?.ItemId ?? 0];
        var slots = new Button[2];
        var empty = new Label[2];
        for (int i = 0; i < slots.Length; i++)
        {
            int index = i;
            var slot = slots[i] = WindowSlot(panel, $"KeepSlot{i + 1}", null, false, new(25 + 46 * i, 70), new(36, 36));
            slot.Flat = false;
            Skin(slot, "red_button");
            slot.GetNode<ColorRect>("Background").Hide();
            empty[i] = Text(slot, "?", 0, 0, 36, 36, 16);
            slot.Pressed += () => PickItem(snapshot, ReviveText("prompt"),
                item => item == null ? !hero.WaterskinLost : ConsumableRules.CanKeep(ItemCatalog.Get(item.DefinitionId)),
                selected =>
                {
                    if (!layer.Visible) return;
                    int id = selected?.ItemId ?? HeroIntent.WaterskinQuickSlotItemId;
                    if (keep[1 - index] == id) keep[1 - index] = 0;
                    keep[index] = id;
                    Refresh();
                }, mainBag: true, itemPrefix: "Keep");
        }

        void Refresh()
        {
            for (int i = 0; i < slots.Length; i++)
            {
                if (keep[i] == HeroIntent.WaterskinQuickSlotItemId)
                    SetSlot(slots[i], null, "waterskin", keep[i], $"{hero.DewCharges}/{hero.MaxDewCharges}", false);
                else SetSlot(slots[i], keep[i] == 0 ? null : OwnedItem(hero, keep[i]), inPane: false);
                slots[i].Disabled = false;
                empty[i].Visible = keep[i] == 0;
            }
        }

        void Submit()
        {
            if (!layer.Visible || !ReferenceEquals(_latestSnapshot, snapshot) || HasPendingIntentRequest) return;
            layer.Close();
            DispatchHeroIntent(HeroIntent.Resurrect(keep[0], keep[1]));
        }

        var confirm = Btn(panel, "ConfirmResurrection", ReviveText("confirm"), 6, 120, 120, 20, () =>
        {
            if (!layer.Visible || !MenuLayer.IsTop(layer)) return;
            if (keep[0] == 0 || keep[1] == 0) WarnMissingItems(Submit);
            else Submit();
        }, "red_button");
        void Layout()
        {
            float h = Mathf.Clamp(body.GetContentHeight(), 18, Math.Max(18, layer.Surface.Size.Y - 110));
            scroll.Size = new(120, h);
            for (int i = 0; i < slots.Length; i++) slots[i].Position = new(25 + 46 * i, 34 + h);
            confirm.Position = new(6, 80 + h);
            panel.Size = new(132, 106 + h);
            panel.Position = ((layer.Surface.Size - panel.Size) / 2).Round();
        }
        layer.Resized += Layout;
        body.MinimumSizeChanged += Layout;
        Refresh();
        Layout();
    }

    private void WarnMissingItems(Action confirm)
    {
        var layer = MenuLayer.Open(this, "MissingItems");
        var panel = Box(layer.Surface, "window", 0, 0, 152, 94);
        layer.Mount(panel);
        Art(panel, "warning", 6, 5, 16);
        DialogTitle(panel, ReviveText("warn_title"), 25, 5, 120, 16, HorizontalAlignment.Left);
        var text = Rich(panel, ReviveText("warn_body"));
        text.Size = new(140, 16);
        text.Position = new(6, 23);
        var yes = Btn(panel, "ConfirmMissing", ReviveText("warn_yes"), 6, 46, 140, 18, () =>
        {
            layer.Close();
            confirm();
        }, "red_button");
        var no = Btn(panel, "Reconsider", ReviveText("warn_no"), 6, 66, 140, 18, layer.Close, "red_button");
        void Place()
        {
            int y = 26 + text.GetContentHeight();
            yes.Position = new(6, y);
            no.Position = new(6, y + 20);
            panel.Size = new(152, y + 44);
            panel.Position = ((layer.Surface.Size - panel.Size) / 2).Round();
        }
        layer.Resized += Place;
        text.MinimumSizeChanged += Place;
        Place();
    }
}
