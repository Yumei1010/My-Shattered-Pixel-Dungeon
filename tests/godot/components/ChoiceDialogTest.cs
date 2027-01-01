using Godot;
using MyShatteredPixelDungeon.scripts.ui.spd;

namespace MyShatteredPixelDungeon.GodotTests;

public sealed class ChoiceDialogTest : INativeTest
{
    public string Name => "Spell, intuition and quest choice isolation and layout";

    public async Task RunAsync(NativeTestContext context)
    {
        var surface = context.AddNode(new Control { Size = new(360, 260) });
        context.Runner.AddChild(surface);
        T Open<T>(string path) where T : ItemDialogView => UiScenes.Add<T>(surface, "panel/dungeon/" + path);
        static void Press(Button button) => button.EmitSignal(BaseButton.SignalName.Pressed);
        var requests = new List<string>();
        var sprite = InventoryViewTest.SampleHero().Backpack[0].SpriteRect;

        var holds = new List<Action>();
        SpellChoiceView Tome(bool info)
        {
            var view = Open<SpellChoiceView>("spells");
            view.Bind(sprite, info, "Tome", "Help",
                [new("Light", "hero_icons/guiding_light", "Light", true),
                 new("Ward", "hero_icons/holy_ward", "Ward", false)],
                (button, click, hold) => { button.Pressed += click; holds.Add(hold); });
            view.CastRequested += i => requests.Add($"cast {i}");
            view.InfoRequested += i => requests.Add($"info {i}");
            view.BindQuickRequested += i => requests.Add($"bind {i}");
            view.ToggleRequested += () => requests.Add("toggle");
            return view;
        }
        var cast = Tome(false);
        var inspect = Tome(true);
        Press(cast.GetNode<Button>("SpellRow/Light"));
        Press(inspect.GetNode<Button>("SpellRow/Ward"));
        holds[1]();
        holds[2]();
        Press(cast.GetNode<Button>("ToggleSpellInfo"));
        cast.QueueFree();
        holds[0]();
        inspect.Hide();
        holds[3]();
        context.Equal("cast 0,info 1,bind 1,bind 0,toggle", string.Join(',', requests), "mode and delayed spell holds");

        requests.Clear();
        StoneGuessView Guess(int count)
        {
            var view = Open<StoneGuessView>("stone_guess");
            view.Bind(sprite, "Potion", "Pick one", Enumerable.Range(0, count).Select(i =>
                new StoneGuessView.Candidate(i.ToString(), $"Potion {i}", "info")).ToArray());
            view.GuessRequested += i => requests.Add($"guess {i}");
            return view;
        }
        var first = Guess(11);
        var second = Guess(1);
        var confirm = first.GetNode<Button>("ConfirmGuess");
        var other = second.GetNode<Button>("ConfirmGuess");
        Press(confirm);
        Press(first.GetNode<Button>("Candidates/Guess_0"));
        Press(first.GetNode<Button>("Candidates/Guess_10"));
        context.True(requests.Count == 0 && !other.Visible && other.Disabled, "selection is local until confirmation");
        context.Equal("Potion 10", confirm.GetNode<Label>("GuessName").Text, "last candidate wins");
        Press(confirm);
        first.Hide();
        Press(confirm);
        context.Equal("guess 10", string.Join(',', requests), "hidden guess ignored");

        requests.Clear();
        QuestChoiceView Quest(string? random)
        {
            var view = Open<QuestChoiceView>("quest_choice");
            view.Bind(sprite, "Quest", "Choose", random, "Back",
                [new("First", new string('长', 240)), new("Second", "Second")]);
            view.ChoiceRequested += i => requests.Add($"pick {i}");
            view.InfoRequested += i => requests.Add($"read {i}");
            view.RandomRequested += () => requests.Add("random");
            view.CancelRequested += () => requests.Add("cancel");
            return view;
        }
        var armor = Quest(null);
        var crown = Quest("Random");
        await context.WaitFrames(4);
        var shuffle = armor.GetNode<Button>("QuestRandom");
        context.True(!shuffle.Visible, "no random action without a crown");
        Press(shuffle);
        Press(crown.GetNode<Button>("QuestRandom"));
        Press((Button)crown.FindChild("SecondInfo", owned: false));
        Press((Button)crown.FindChild("First", owned: false));
        var back = crown.GetNode<Button>("QuestCancel");
        Press(back);
        float height = crown.Size.Y;
        surface.Size = new(240, 142);
        await context.WaitFrames(3);
        context.True(crown.Size.Y < height && back.GetRect().End.Y == crown.Size.Y - 6 &&
            crown.GetNode<ScrollContainer>("Choices").GetRect().End.Y + 2 == back.Position.Y, "cancel stays below list");
        crown.QueueFree();
        Press(back);
        context.Equal("random,read 1,pick 0,cancel", string.Join(',', requests), "independent quest controls");
    }
}
