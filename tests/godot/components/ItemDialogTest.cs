using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class ItemDialogTest : INativeTest
{
    public string Name => "Reward, ghost outfit and upgrade dialog signals and layout";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(360, 260) });
        context.Runner.AddChild(surface);
        T Open<T>(string path) where T : ItemDialogView => UiScenes.Add<T>(surface, "panel/dungeon/" + path);
        static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);
        var requests = new List<string>();
        var item = InventoryViewTest.SampleHero().Backpack[0];
        var sprite = item.SpriteRect;
        var header = new RewardView.Header(SpdUiAtlas.GetItemSprite(sprite), "Reward", new string('长', 480));
        var rewards = Open<RewardView>("reward");
        rewards.BindEquipment(header, [new(true, "Armor", sprite, 12), new(false, "Weapon", sprite, 14)]);
        rewards.ChoiceRequested += i => requests.Add($"choice {i}");
        var weapon = rewards.GetNode<Button>("Actions/GhostWeapon");
        var armor = rewards.GetNode<Button>("Actions/GhostArmor");
        context.True(weapon.Position.X < armor.Position.X, "gear order is independent of input order");
        Press(weapon);
        armor.Disabled = true;
        Press(armor);
        armor.Disabled = false;

        var preview = Open<RewardView>("reward");
        preview.BindPreview(header, "Yes", "Choose", "No", "Back");
        preview.ConfirmRequested += () => requests.Add("confirm");
        preview.DismissRequested += () => requests.Add("dismiss");
        Press(preview.GetNode<Button>("Actions/No"));
        preview.Hide();
        Press(preview.GetNode<Button>("Actions/Yes"));
        preview.Show();
        Press(preview.GetNode<Button>("Actions/Yes"));
        Press(armor);
        context.Equal("choice 1,dismiss,confirm,choice 0", string.Join(',', requests), "independent reward instances");

        var outfit = Open<GhostOutfitView>("outfit");
        Action? inspect = null;
        outfit.Bind(sprite, "Outfit", header.Description, item, null, (button, click, hold) =>
        {
            button.Pressed += click;
            inspect = hold;
        });
        outfit.SelectRequested += isWeapon => requests.Add($"pick {isWeapon}");
        outfit.ReclaimRequested += isWeapon => requests.Add($"take {isWeapon}");
        outfit.InspectRequested += isWeapon => requests.Add($"look {isWeapon}");
        requests.Clear();
        inspect!();
        Press(outfit.GetNode<Button>("ReclaimWeapon"));
        Press(outfit.GetNode<Button>("SelectArmor"));
        context.Equal("look True,take True,pick False", string.Join(',', requests), "occupied and empty slots");

        var upgrade = Open<UpgradePreviewView>("upgrade_preview");
        upgrade.Bind(item, sprite, 1, 2, "Upgrade", header.Description, "Item", "Upgrade", "Back",
            [new("Damage", "1-2", "2-3")], [new("Warning", false)]);
        upgrade.UpgradeRequested += () => requests.Add("upgrade");
        upgrade.BackRequested += () => requests.Add("back");
        var confirm = upgrade.GetNode<Button>("ConfirmUpgrade");
        var back = upgrade.GetNode<Button>("UpgradeBack");
        await context.WaitFrames(3);
        var original = new[] { rewards.Size, outfit.Size, upgrade.Size };
        surface.Size = new(320, 150);
        await context.WaitFrames(3);
        context.True(rewards.Size.Y < original[0].Y && outfit.Size.Y < original[1].Y && upgrade.Size.Y < original[2].Y,
            "all long bodies shrink");
        context.True(rewards.GetNode<Control>("Actions").GetRect().End.Y == rewards.Size.Y - 7 &&
            outfit.GetNode<Button>("SelectArmor").GetRect().End.Y == outfit.Size.Y - 8 &&
            confirm.GetRect().End.Y == upgrade.Size.Y - 7, "actions stay below the scrolling bodies");
        surface.Size = new(360, 260);
        await context.WaitFrames(3);
        context.True(rewards.Size == original[0] && outfit.Size == original[1] && upgrade.Size == original[2], "restore layout");

        requests.Clear();
        surface.RemoveChild(upgrade);
        Press(confirm);
        surface.AddChild(upgrade);
        Press(back);
        Press(confirm);
        upgrade.QueueFree();
        Press(confirm);
        rewards.QueueFree();
        Press(weapon);
        outfit.Hide();
        inspect();
        context.Equal("back,upgrade", string.Join(',', requests), "retired controls do not send requests");
    }
}
