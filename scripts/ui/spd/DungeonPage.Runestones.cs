// SPD 4.0.3 (0fbf411d), InventoryStone, StoneOfIntuition.WndGuess, StoneOfAugmentation.WndAugment.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham. GPL-3.0-or-later.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;
using static MyShatteredPixelDungeon.scripts.world.items.ItemDefinitionId;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private void OpenStonePicker(ItemSnapshot stone)
    {
        if (_latestSnapshot is not { } snapshot) return;
        CancelAutoWalk();
        if (snapshot.Hero.Buffs.Any(b => b.Kind == BuffKind.MagicImmune))
        {
            AppendLocalHint(MenuWidgets.Local("驱魔期间无法使用符石。", "驅魔期間無法使用符石。", "You cannot use runestones while magic immune."));
            return;
        }

        string prompt = T(MenuLibrary.CatalogItemKey(stone.DefinitionId) + ".inv_title");
        PickItem(snapshot, prompt, item => item != null && RunestoneRules.Selectable(stone.DefinitionId,
            ItemCatalog.Get(item.DefinitionId), item.CanDetectMagic, item.TypeIdentified), item =>
        {
            if (item == null) return;
            if (stone.DefinitionId == StoneOfIntuition) OpenStoneGuess(snapshot, stone, item);
            else if (stone.DefinitionId == StoneOfAugmentation) OpenAugment(snapshot, stone, item);
            else DispatchHeroIntent(HeroIntent.UseItem(stone.ItemId, item.ItemId));
        }, mainBag: true);
    }

    private void OpenStoneGuess(DungeonViewSnapshot snapshot, ItemSnapshot stone, ItemSnapshot target)
    {
        var known = snapshot.IdentificationCatalog.Where(i => i.IsKnown).Select(i => i.DefinitionId).ToHashSet();
        var guesses = RunestoneRules.Guesses(ItemCatalog.Get(target.DefinitionId), known.Contains).ToArray();
        if (guesses.Length == 0) return;
        var group = target.Category switch { ItemCategory.Ring => "rings", ItemCategory.Scroll => "scrolls", _ => "potions" };
        var layer = MenuLayer.Open(this, "StoneOption");
        var panel = InventoryDialog(layer, "stone_guess", 132, 112);
        // 标题与确认按钮沿用本局未知外观。候选只显示类型图标，不暴露本局颜色和种类的对应关系。
        InventoryIcon(panel, target.SpriteRect, 6, 6).StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        var title = TitleCase(ItemTitle(target, includeLevel: false));
        int titleSize = GuessFontSize(title, 102);
        Text(panel, title, 24, 6, 102, 16, titleSize, SpdUiAtlas.TitleGold, HorizontalAlignment.Left, SpdTypography.DialogFont(titleSize));
        var prompt = BindBody(panel.GetNode<RichTextLabel>("Description"), T("items.stones.stoneofintuition$wndguess.text"));
        prompt.Position = new(6, 24);
        prompt.Size = new(120, 10);
        int top = 25 + prompt.GetContentHeight();
        int confirmY = Math.Max(86, top + 42);
        panel.Size = new(132, confirmY + 26);

        string? selection = null;
        var confirm = Btn(panel, "ConfirmGuess", "", 6, confirmY, 120, 20, () =>
        {
            if (selection == null || layer.IsQueuedForDeletion() || HasPendingIntentRequest) return;
            layer.Close();
            if (ReferenceEquals(snapshot, _latestSnapshot))
                DispatchHeroIntent(HeroIntent.GuessType(stone.ItemId, target.ItemId, selection));
        }, "red_button");
        confirm.Disabled = true;
        confirm.Hide();
        var icon = InventoryIcon(confirm, target.SpriteRect, 0, 2);
        icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
        var name = Text(confirm, "", 20, 0, 98, 20);
        name.Name = "GuessName";

        static int GuessFontSize(string text, int width)
        {
            int size = 9;
            while (size > 5 && SpdTypography.DialogFont(size).GetStringSize(text, fontSize: size).X > width) size--;
            return size;
        }

        int columns = guesses.Length <= 5 ? guesses.Length : (guesses.Length + 1) / 2;
        if (guesses.Length <= 5) top += 10;
        for (int i = 0; i < guesses.Length; i++)
        {
            string guess = guesses[i];
            int row = i / columns;
            int count = Math.Min(columns, guesses.Length - row * columns);
            int x = (132 - count * 20) / 2 + (i % columns) * 20;
            var button = Btn(panel, "Guess_" + guess, "", x, top + row * 20, 20, 20, () =>
            {
                selection = guess;
                name.Text = TitleCase(Table("items").GetValueOrDefault(MenuLibrary.CatalogItemKey(guess) + ".name",
                    ItemCatalog.Get(guess).NameZh));
                int fontSize = GuessFontSize(name.Text, 98);
                var font = SpdTypography.DialogFont(fontSize);
                name.AddThemeFontOverride("font", font);
                name.AddThemeFontSizeOverride("font_size", fontSize);
                name.AddThemeConstantOverride("outline_size", SpdTypography.Outline(fontSize));
                float width = Math.Min(98, font.GetStringSize(name.Text, fontSize: fontSize).X);
                icon.Position = new(Mathf.Floor((102 - width) / 2), 2);
                name.Position = new(icon.Position.X + 18, 0);
                name.Size = new(Mathf.Ceil(width) + 1, 20);
                confirm.Disabled = false;
                confirm.Show();
            }, "");
            var glyph = Art(button, "item_icons/" + MenuLibrary.TypeIcon(group, guess), 3, 3, 14);
            glyph.Name = "TypeIcon";
            // 每帧的裁切尺寸不同，按原图两倍显示，保留戒指、卷轴图标的留白。
            glyph.Size = glyph.Texture.GetSize() * 2;
            glyph.Position = (button.Size - glyph.Size) / 2;
        }
    }

    private void OpenAugment(DungeonViewSnapshot snapshot, ItemSnapshot stone, ItemSnapshot target)
    {
        const string key = "items.stones.stoneofaugmentation$wndaugment.";
        var message = T(key + "choice");
        if (target.Augment != EquipmentAugment.None) message += "\n\n" + T(key + "already");
        var options = new List<ItemOption>();
        foreach (var aug in Enum.GetValues<EquipmentAugment>().OrderBy(a => a == EquipmentAugment.None))
        {
            if (target.Augment == aug || !EquipmentRules.ValidAugment(ItemCatalog.Get(target.DefinitionId), aug)) continue;
            options.Add(new($"Augment{aug}", T(key + aug.ToString().ToLowerInvariant()),
                () => DispatchHeroIntent(HeroIntent.AugmentEquipment(stone.ItemId, target.ItemId, aug))));
        }
        // WndAugment 的返回和取消都只退一层，继续选装备，不消耗符石。
        void Reselect() => OpenStonePicker(stone);
        options.Add(new("CancelAugment", T(key + "cancel"), Reselect));
        var title = TitleCase(ItemTitle(target)) + (target.Quantity > 1 ? $" x{target.Quantity}" : "");
        ShowItemOptions(snapshot, "StoneOption", title, target.SpriteRect, message, options, Reselect, bodyWidth: 120);
    }
}
