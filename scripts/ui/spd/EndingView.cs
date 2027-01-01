// SPD 4.0.3 (0fbf411d), GameScene.gameOver and WndGame. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class EndingView : Control
{
    [Signal] public delegate void RestartRequestedEventHandler();
    [Signal] public delegate void MenuRequestedEventHandler();
    private float _endTime;

    internal void Bind(bool won)
    {
        var group = this;
        Caption(group, "Victory", MenuWidgets.Local("冒险胜利", "冒險勝利", "Victory")).Visible = won;
        var banner = group.GetNode<TextureRect>("GameOverBanner");
        banner.Visible = !won;
        if (!won) banner.Texture = SpdUiAtlas.GetBannerGameOver();

        void Add(string name, string key, string icon, Action action)
        {
            string text = T(key);
            var font = SpdTypography.DialogFont(9);
            int w = Math.Min(104, 2 + Mathf.CeilToInt(font.GetStringSize(text, fontSize: 9).X));
            int width = Math.Max(80, w + 24);
            var button = BindButton(group.GetNode<Button>(name), action);
            button.Size = new(width, 20);
            button.Position = new((128 - width) / 2, button.Position.Y);
            int left = (width - w - 18) / 2;
            Art(button, icon, left, 2, 16);
            Text(button, text, left + 18, 0, w, 20, font: font);
        }
        Add("RestartRunButton", "scenes.startscene.new", "enter", () => EmitSignal(SignalName.RestartRequested));
        Add("GameOverMenuButton", "windows.wndkeybindings.menu", "prefs", () => EmitSignal(SignalName.MenuRequested));
    }

    internal void Animate(float delta, Vector2 size, float lift)
    {
        _endTime += delta;
        Position = new Vector2(size.X / 2 - 64, size.Y / 2 - 50 - lift).Round();
        if (_endTime - delta >= 2) return;
        float alpha = Math.Min(1, _endTime / 2);
        foreach (var child in GetChildren().OfType<Control>())
        {
            child.Modulate = new Color(Colors.White, child is Button ? alpha * alpha : alpha);
            if (child is Button button) button.Disabled = alpha < .25f;
        }
    }
}
