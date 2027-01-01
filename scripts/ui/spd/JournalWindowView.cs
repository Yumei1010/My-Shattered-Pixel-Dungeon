// SPD 4.0.3 (0fbf411d), Window, ShadowBox. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class JournalWindowView : Panel
{
    [Signal] public delegate void TabSelectedEventHandler(int index);
    internal Action Cycle { get; private set; } = null!;
    internal Action<Vector2> PositionPanel { get; private set; } = null!;
    internal Control Body => GetNode<Control>("TabBody");

    internal void Bind(float width, float height, string[] icons, int initial, bool journal, bool fullPage, bool right)
    {
        var panel = this;
        panel.Size = new(width, height);
        if (fullPage) panel.ThemeTypeVariation = "toast_panel";

        var tabs = new List<Button>();
        var body = panel.GetNode<Control>("TabBody");
        int active = initial;
        void Select(int index)
        {
            if (!IsVisibleInTree() || IsQueuedForDeletion()) return;
            active = index;
            for (int i = 0; i < tabs.Count; i++)
            {
                var b = tabs[i];
                bool selected = i == index;
                Skin(b, selected ? "tab_selected" : "tab_unselected");
                b.Size = new(width / icons.Length, journal ? 25 : selected ? 26 : 23);
                var icon = b.GetChild<TextureRect>(0);
                if (journal)
                {
                    // 未选中的图标上沿收进框下，保留图集像素比例，不挤压成正方形。
                    icon.StretchMode = TextureRect.StretchModeEnum.KeepCentered;
                    icon.ClipContents = true;
                    icon.Size = new(icon.Texture.GetWidth(), selected ? 16 : 13);
                    icon.Position = new(Mathf.Round((b.Size.X - icon.Size.X) / 2), selected ? 3 : 5);
                    icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.4f);
                    continue;
                }
                var skin = b.GetThemeStylebox("normal");
                var inset = skin.GetOffset();
                var area = b.Size - skin.GetMinimumSize();
                float side = Math.Min(16, Math.Min(area.X, area.Y));
                icon.Size = Vector2.One * side;
                icon.Position = (inset + (area - icon.Size) / 2).Round();
                icon.Modulate = selected ? Colors.White : Colors.White.Darkened(.45f);
            }
            foreach (var item in body.GetChildren()) { body.RemoveChild(item); item.QueueFree(); }
            int margin = fullPage ? 4 : 6;
            body.Position = new(margin, margin);
            body.Size = new(width - 2 * margin, height - 2 * margin);
            EmitSignal(SignalName.TabSelected, index);
        }
        for (int i = 0; i < icons.Length; i++)
        {
            int index = i;
            float w = width / icons.Length;
            var b = UiScenes.Add<Button>(panel, "component/common/tab");
            b.Name = $"Tab{i}";
            b.Position = new Vector2(i * w, height - 6).Round();
            BindButton(b, () => Select(index));
            b.GetNode<TextureRect>("Icon").Texture = ArtTexture(icons[i]);
            tabs.Add(b);
        }
        panel.MoveChild(body, -1);
        Cycle = () => Select((active + 1) % icons.Length);
        Select(initial);
        PositionPanel = s =>
        {
            if (fullPage && height != s.Y - 42)
            {
                height = s.Y - 42;
                panel.Size = new(width, height);
                foreach (var tab in tabs) tab.Position = new(tab.Position.X, height - 6);
                Select(active);
            }
            panel.Position = new Vector2(Math.Clamp((s.X - width) / 2 + (right ? (int)(s.X / 6) : 0), 0, Math.Max(0, s.X - width)),
                fullPage ? 20 : (s.Y - height - 20) / 2).Round();
        };
    }
}
