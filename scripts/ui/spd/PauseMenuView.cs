using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class PauseMenuView : Panel
{
    [Signal] public delegate void SettingsRequestedEventHandler();
    [Signal] public delegate void SaveRequestedEventHandler();
    [Signal] public delegate void RestartRequestedEventHandler();
    [Signal] public delegate void RankingsRequestedEventHandler();
    [Signal] public delegate void TitleRequestedEventHandler();

    internal void Bind(bool dead, bool canSave)
    {
        var panel = this;
        var surface = GetParentControl();
        void Center() => Position = ((surface.Size - Size) / 2).Round();
        surface.Resized += Center;
        TreeExiting += () => surface.Resized -= Center;
        Center();
        void AddAction(string name, string key, string icon, StringName signal, Color? color = null, bool enabled = true)
        {
            var caption = MenuWidgets.T("windows.wndgame." + key);
            var button = MenuWidgets.BindButton(panel.GetNode<Button>(name), () =>
            {
                if (!IsQueuedForDeletion() && IsVisibleInTree() && enabled) EmitSignal(signal);
            });
            var font = SpdTypography.DialogFont(9);
            float width = Math.Min(100, Mathf.Ceil(font.GetStringSize(caption, fontSize: 9).X) + 2);
            float left = (120 - 18 - width) / 2;
            var image = MenuWidgets.Art(button, icon, left, 2, 16);
            var label = MenuWidgets.Text(button, caption, left + 18, 0, width, 20, color: color, font: font);
            if (!enabled)
            {
                // 原版 StyledButton.enable 只淡化图标和文字，红色底板保持不变。
                button.Disabled = true;
                image.Modulate = label.Modulate = new Color(1, 1, 1, .3f);
            }
        }
        AddAction("DungeonSettingsButton", "settings", "prefs", SignalName.SettingsRequested);
        if (dead)
        {
            AddAction("RestartMenuButton", "start", "enter", SignalName.RestartRequested, SpdUiAtlas.TitleGold);
            AddAction("GameRankingsButton", "rankings", "rankings", SignalName.RankingsRequested);
            AddAction("GameOverTitleButton", "menu", "display_land", SignalName.TitleRequested);
        }
        else AddAction("SaveAndReturnButton", "menu", "display_land", SignalName.SaveRequested, enabled: canSave);
    }
}
