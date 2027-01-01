// SPD 4.0.3 (0fbf411d), Badges, BadgesGrid, BadgesList, WndBadge, WndJournal. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class RunBadgesView : ScrollContainer
{
    [Signal] public delegate void BadgeRequestedEventHandler(string id, bool earned);

    internal void Bind(Vector2 space, (string Id, bool Earned)[] entries)
    {
        Size = space;
        var parent = GetNode<Control>("Entries");
        parent.CustomMinimumSize = new(space.X, entries.Length * 18);
        foreach (var (i, entry) in entries.Index())
        {
            var (id, earned) = entry;
            string title = Table("misc")["badges$badge." + id + ".title"];
            var button = Btn(parent, id, "", 0, i * 18, space.X, 18,
                () =>
                {
                    if (IsVisibleInTree() && !IsQueuedForDeletion()) EmitSignal(SignalName.BadgeRequested, id, earned);
                }, "");
            button.TooltipText = title;
            Art(button, "badges/" + id, 0, 1, 16).Modulate = earned ? Colors.White : Colors.White.Darkened(.6f);
            Text(button, title, 20, 0, space.X - 20, 18, 6, null, HorizontalAlignment.Left);
        }
    }
}
