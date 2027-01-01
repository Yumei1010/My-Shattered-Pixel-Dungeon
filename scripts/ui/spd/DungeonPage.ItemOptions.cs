using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record ItemOption(string Name, string Text, Action Choose, bool Enabled = true,
        ItemSpriteRect? Icon = null, string? Info = null, Action? Hold = null);

    // 选物仍由背包处理。确认和效果选择共用物品标题、逻辑倍率和可滚动的选项区。
    private void ShowItemOptions(DungeonViewSnapshot snapshot, string name, string title, ItemSpriteRect? icon,
        string message, IEnumerable<ItemOption> options, Action? cancel = null, bool requireChoice = false, int bodyWidth = 144,
        bool infoIcon = false, string? titleIcon = null, bool centerOnScreen = false)
    {
        if (!ReferenceEquals(_latestSnapshot, snapshot) || !HasActiveViewSession) return;
        CancelAutoWalk();
        var layer = MenuLayer.Open(this, name);
        layer.RequireChoice = requireChoice;
        var session = ViewSessionToken;
        var choices = options.ToArray();
        var panel = (ItemOptionsView)InventoryDialog(layer, "item_options", bodyWidth + 12, 56, centerOnScreen);
        panel.Bind(title, icon, message, choices.Select(o => new ItemOptionsView.Entry(
            o.Name, o.Text, o.Enabled, o.Icon, !string.IsNullOrWhiteSpace(o.Info), o.Hold != null)).ToArray(),
            bodyWidth, infoIcon, titleIcon, (button, click, hold) => BindHold(button, click, hold, owner: layer));

        bool finished = false;
        bool Current() => session == ViewSessionToken && ReferenceEquals(_latestSnapshot, snapshot)
            && HasActiveViewSession && !HasPendingIntentRequest;
        bool Available(int index) => !finished && (uint)index < (uint)choices.Length && Current() && CanUseInventory(layer);
        layer.Dismissed += () =>
        {
            if (finished) return;
            finished = true;
            if (Current()) cancel?.Invoke();
        };
        panel.OptionRequested += (index, held) =>
        {
            if (!Available(index) || !choices[index].Enabled) return;
            var action = held ? choices[index].Hold : choices[index].Choose;
            if (action == null) return;
            finished = true;
            layer.Close();
            if (Current()) action();
        };
        panel.InfoRequested += index =>
        {
            if (!Available(index) || string.IsNullOrWhiteSpace(choices[index].Info)) return;
            var option = choices[index];
            ShowItemOptions(snapshot, "ItemOptionInfo", TitleCase(option.Text), null, option.Info!,
                [], bodyWidth: 120, infoIcon: true);
        };
    }
}
