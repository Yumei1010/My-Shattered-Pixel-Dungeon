using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class NewsView : VBoxContainer
{
    [Signal] public delegate void ArticleRequestedEventHandler(string title, string icon, string description);

    public override void _Ready()
    {
        void Article(string id, string icon, string title, string description)
        {
            var button = GetNode<Button>(id);
            MenuWidgets.BindButton(button, () => EmitSignal(SignalName.ArticleRequested, title, icon, description));
            MenuWidgets.Caption(button, "Headline", title);
        }

        var (sewers, journey, slots, resume) = MenuWidgets.Language switch
        {
            "eng" => ("Warrior · Sewers", "Explore floors 1–5 as the Warrior. Defeat Goo to unlock the exit on floor 5.",
                "Saved games", "Save and return to the title from the game menu. Choose Enter the Dungeon and select your hero to continue. You can keep up to six runs."),
            "zht" => ("戰士 · 下水道", "選擇戰士，探索下水道的五層地下城。擊敗第 5 層的黏咕，開啟出口。",
                "六個存檔欄位", "從遊戲選單儲存並返回標題。點「進入地下城」，選擇戰士存檔即可繼續。新遊戲會使用空欄位。"),
            _ => ("战士 · 下水道", "选择战士，探索下水道的五层地牢。击败第 5 层的粘咕，开启出口。",
                "六个存档槽位", "从游戏菜单保存并返回标题。点“进入地牢”，选择战士存档即可继续。新游戏会使用空槽位。")
        };
        Article("SewersNews", "changes", sewers, journey);
        Article("SavesNews", "enter", slots, resume);
    }
}
