// SPD 4.0.3 (0fbf411d), AlchemyScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class WorkbenchView : Control
{
    [Signal] public delegate void DismissRequestedEventHandler();
    [Signal] public delegate void ClearRequestedEventHandler();
    [Signal] public delegate void RepeatRequestedEventHandler();
    [Signal] public delegate void GuideRequestedEventHandler();
    [Signal] public delegate void EnergyRequestedEventHandler();
    private const string AlchKey = "scenes.alchemyscene.";

    internal void Bind(int center, bool canClear, bool canRepeat, string count)
    {
        var root = this;
        var size = Size;
        int cx = (int)size.X / 2, cy = (int)size.Y / 2;
        var exit = BindButton(root.GetNode<Button>("CloseToolkit"), () => EmitSignal(SignalName.DismissRequested));
        exit.Position = new(size.X - 20, 0);
        string heading = T(AlchKey + "title");
        var titleFont = SpdTypography.DialogFont(9);
        int textWidth = (int)titleFont.GetStringSize(heading, fontSize: 9).X;
        root.GetNode<TextureRect>("Icon").Position = new(cx - textWidth / 2 - 10, 2);
        Caption(root, "Title", heading, dialog: true).Position = new(cx - 51, 0);
        Caption(root, "Help", T(AlchKey + "text")).Position = new(center - 75, cy - 62);
        root.GetNode<Panel>("Tray").Position = new(center - 69, cy - 50);

        var clear = Btn(root, "ClearIngredients", "", center - 67, cy + 47, 16, 16,
            canClear ? () => EmitSignal(SignalName.ClearRequested) : null, "");
        Art(clear, "close", 2, 2, 12);
        clear.TooltipText = T(AlchKey + "cancel");
        var repeat = Btn(root, "RepeatIngredients", "", center - 51, cy + 47, 16, 16,
            canRepeat ? () => EmitSignal(SignalName.RepeatRequested) : null, "");
        Art(repeat, "repeat", 2, 2, 12);
        repeat.TooltipText = T(AlchKey + "repeat");

        int bottom = (int)size.Y;
        int footer = bottom >= 224 ? cx : center + 32;
        var guide = Btn(root, "AlchemyGuide", "", footer - 19, bottom - 40, 38, 18, () => EmitSignal(SignalName.GuideRequested), "toast_tr");
        Art(guide, "items/alch_page", 2, 2, 13);
        Text(guide, T(AlchKey + "guide"), 14, 0, 22, 18, 7);
        int w = (int)titleFont.GetStringSize(count, fontSize: 9).X + 2;
        int left = footer - w / 2;
        Art(root, "items/energy", left - 16, bottom - 19, 16);
        Text(root, count, left, bottom - 19, w, 16, 9, new Color("44ccff"), font: titleFont).Name = "AlchemyEnergy";
        var energy = Btn(root, "EnergizeItem", "", left + w, bottom - 19, 16, 16, () => EmitSignal(SignalName.EnergyRequested), "");
        Art(energy, "plus", 1, 1, 14);
        energy.TooltipText = T(AlchKey + "energize");

    }

    internal Button Ingredient(int i, int center, int cy, ItemSnapshot? item, string title)
    {
        var input = GetNode<Button>("Ingredient" + i);
        input.Position = new(center - 65, cy - 46 + i * 30);
        Skin(input, "red_button");
        if (item == null) Art(input, "items/something", 6, 6, 16);
        else InventoryIcon(input, item.SpriteRect, 6, 6);
        input.TooltipText = title;
        if (item is { Quantity: > 1 }) ItemDigits(input, item.Quantity.ToString(), 2, 2);
        return input;
    }

    internal void Offer(int i, int cx, int y, RecipeOffer? offer, ItemSnapshot? result, ItemDefinition? product,
        string title, bool paid, Action? craft, Action preview, Material tint)
    {
        var root = this;
        bool enough = craft != null;
        var arrow = Btn(root, "Brew_" + (offer?.Recipe ?? "empty"), "", cx - 15, y - 9, 30, 18, craft, "red_button");
        var glyph = Art(arrow, "arrow", 7, 1, 16);
        if (paid) arrow.Modulate = Colors.White;
        if (enough || paid) glyph.Material = tint;
        else glyph.Modulate = Colors.Black;
        arrow.TooltipText = title;
        if (offer is { Energy: > 0 })
            Text(root, T(AlchKey + "energy") + offer.Energy, cx - 30, y - 15, 60, 8, 6, enough || paid ? new Color("44ccff") : Colors.Red);
        var output = Btn(root, "Output" + i, "", cx + 37, y - 14, 28, 28, offer == null && result == null ? null :
            preview, "toast");
        output.TooltipText = title;
        if (result != null) InventoryIcon(output, result.SpriteRect, 6, 6);
        else if (product != null) InventoryIcon(output, product.SpriteRect, 6, 6);
        else if (offer != null) Art(output, offer.Recipe == "trinket_catalyst" ? "items/trinket_holder" : "items/something", 6, 6, 16);
        int count = offer?.Quantity ?? result?.Quantity ?? 1;
        if (count != 1) ItemDigits(output, count == 0 ? "?" : count.ToString(), 2, 2);
    }
}
