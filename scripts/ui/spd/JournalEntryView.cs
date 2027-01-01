// SPD 4.0.3 (0fbf411d), WndJournal.NotesTab. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>笔记、地标与钥匙共用的日志格。详情复用相同的图标与位图角标。</summary>
public sealed partial class JournalEntryView : Button
{
    [Signal] public delegate void OpenRequestedEventHandler(int index);

    internal sealed record Entry(string Name, string Title, Texture2D Texture, int? Number = null);
    private bool _bound;

    internal void Bind(int index, Entry entry)
    {
        if (_bound) throw new InvalidOperationException("Journal entry already bound.");
        _bound = true;
        Name = entry.Name;
        TooltipText = entry.Title;
        DrawIcon(this, entry);
        BindButton(this, () =>
        {
            if (!Disabled && !IsQueuedForDeletion() && IsVisibleInTree())
                EmitSignal(SignalName.OpenRequested, index);
        });
    }

    internal static void DrawIcon(Control host, Entry entry)
    {
        Put(host, UiScenes.Create<TextureRect>("component/common/icon"), 1, 1, 16, 16).Texture = entry.Texture;
        if (entry.Number is { } number)
            RightItemDigits(host, "Quantity", number.ToString(), Colors.White, top: 0, inset: 0);
    }
}
