using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class PageViewsTest : INativeTest
{
    public string Name => "Page views isolate tabs, pause intents and HUD projections";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(480, 300) });
        context.Runner.AddChild(surface);
        var events = new List<string>();
        JournalWindowView Open(string id)
        {
            var panel = UiScenes.Add<JournalWindowView>(surface, "panel/common/tabs");
            panel.TabSelected += index => events.Add(id + index);
            panel.Bind(140, 120, ["journal", "badges"], 0, true, false, false);
            return panel;
        }
        var first = Open("a");
        var second = Open("b");
        first.Cycle();
        first.Hide();
        first.Cycle();
        second.Cycle();
        first.Show();
        first.QueueFree();
        first.Cycle();
        context.Equal("a0,b0,a1,b1", string.Join(',', events), "independent tabs ignore hidden and retired signals");

        var count = 0;
        foreach (var enabled in new[] { true, false })
        {
            var pause = UiScenes.Add<PauseMenuView>(surface, "panel/dungeon/pause");
            pause.Bind(false, enabled);
            pause.SaveRequested += () => count++;
            var save = pause.GetNode<Button>("SaveAndReturnButton");
            context.Equal(!enabled, save.Disabled, "save availability");
            save.EmitSignal(BaseButton.SignalName.Pressed);
            pause.QueueFree();
            save.EmitSignal(BaseButton.SignalName.Pressed);
        }
        context.Equal(1, count, "only live and enabled actions reach the page");

        var status = UiScenes.Add<StatusPaneView>(surface, "panel/dungeon/status_pane");
        status.Bind();
        status.ShowHealth(new(15, 20, 5), 30);
        status.ShowExperience(9, 20, 2);
        context.Equal("15+5/20", status.GetNode<Label>("HpLabel").Text, "shield label");
        context.Equal("9/20", status.ExperienceText, "experience label");
        context.Equal(128f, status.GetNode<TextureRect>("IncomingDamage").Size.X, "projected loss is capped");
        status.ShowHealth(new(10, 20, 0), 0);
        context.True(!status.GetNode<TextureRect>("ShieldBar").Visible &&
            !status.GetNode<TextureRect>("IncomingDamage").Visible, "stale combat bars clear");
        await context.WaitFrames(2);
    }
}
