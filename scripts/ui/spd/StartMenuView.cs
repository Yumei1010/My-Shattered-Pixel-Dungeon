using Godot;
using MyShatteredPixelDungeon.scripts.persistence;
using MyShatteredPixelDungeon.scripts.cqrs.persistence.events;
using MyShatteredPixelDungeon.scripts.cqrs.run;
using static MyShatteredPixelDungeon.scripts.ui.spd.SaveWidgets;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class StartMenuView : Control
{
    [Signal] public delegate void BackRequestedEventHandler();
    [Signal] public delegate void NewAdventureRequestedEventHandler();
    [Signal] public delegate void SortRequestedEventHandler();

    [Signal] public delegate void SlotSelectedEventHandler(string id);

    public override void _Ready()
    {
        GetNode<Label>("%StartTitle").Text = T("scenes.startscene.title");
        BindAction(this, "BackButton", () => EmitSignal(SignalName.BackRequested));
        BindAction(this, "NewAdventureButton", () => EmitSignal(SignalName.NewAdventureRequested), T("scenes.startscene.new"));
        BindAction(this, "SortButton", () => EmitSignal(SignalName.SortRequested));
        StyleSaveText(this);
    }

    internal void Refresh(SaveSlotSummaryReadyEvent[] slots, int capacity, bool byLevel)
    {
        var rows = GetNode<VBoxContainer>("%Slots");
        foreach (var old in rows.GetChildren())
        {
            rows.RemoveChild(old);
            old.QueueFree();
        }
        foreach (var slot in slots)
        {
            var row = UiScenes.Create<SaveSlotView>("menu/start_menu/save_slot");
            row.Name = "SavedRun_" + slot.SlotId;
            rows.AddChild(row);
            row.Bind(slot);
            row.Selected += () =>
            {
                if (row.IsVisibleInTree() && !row.IsQueuedForDeletion())
                    EmitSignal(SignalName.SlotSelected, slot.SlotId);
            };
        }
        GetNode<Button>("%NewAdventureButton").Visible = slots.Length < capacity;
        var sort = GetNode<Button>("%SortButton");
        sort.Visible = slots.Length >= 2;
        // 单槽按画布居中，多槽给标题和底部排序留出空间。删除后也重新计算。
        GetNode<CenterContainer>("ListCenter").OffsetTop = sort.Visible ? 16 : 0;
        GetNode<VBoxContainer>("%Entries").AddThemeConstantOverride("separation", sort.Visible ? 4 : 8);
        sort.Text = T(byLevel ? "scenes.startscene.sort_level" : "scenes.startscene.sort_recent");
    }
}
