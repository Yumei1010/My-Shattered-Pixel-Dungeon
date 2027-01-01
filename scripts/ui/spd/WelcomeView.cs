// Shattered Pixel Dungeon 4.0.3 (0fbf411d), WelcomeScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class WelcomeView : Control
{
    [Signal] public delegate void AcceptedEventHandler(bool changes);

    internal void Bind(Control banner, bool fresh)
    {
        const string prefix = "scenes.welcomescene.";
        string message = fresh ? T("journal.document.intros.dungeon.body") :
            DesktopPreferences.LastVersion > DesktopPreferences.CurrentVersion ? T(prefix + "what_msg") :
            T(prefix + "patch_intro") + "\n\n" + T(prefix + "patch_bugfixes") + "\n" + T(prefix + "patch_translations");
        var scroll = GetNode<ScrollContainer>("WelcomeText");
        var text = BindBody(scroll.GetNode<RichTextLabel>("Message"), message);
        float lineWidth = text.GetParsedText().Split('\n').Max(line => MenuWidgets.Font.GetStringSize(line, fontSize: 6).X);
        float messageWidth = Math.Min(300, Mathf.Ceil(lineWidth) + 2);
        var enter = GetNode<Button>("WelcomeContinue");
        var changes = GetNode<Button>("WelcomeChanges");
        BindButton(enter, () => EmitSignal(SignalName.Accepted, false), fresh ? "" : T(prefix + "continue"));
        changes.Visible = !fresh;
        if (fresh)
        {
            enter.Size = new(232, 20);
            WelcomeCaption(enter, "enter", T("scenes.titlescene.enter"));
        }
        else
        {
            BindButton(changes, () => EmitSignal(SignalName.Accepted, true));
            WelcomeCaption(changes, "changes", T("scenes.titlescene.changes"));
        }

        void Layout()
        {
            var size = Size;
            // 横版欢迎页按标题区底部定位入口。窄窗和三倍缩放时不能沿用固定屏高比例。
            float topRegion = Math.Max(banner.Size.Y - 6, size.Y * .45f);
            float y = Mathf.Round(Math.Min(topRegion + 60, size.Y - 24));
            enter.Position = new(Mathf.Round(size.X / 2) - 116, y);
            changes.Position = enter.Position + new Vector2(116, 0);
            float width = Math.Min(size.X - 20, messageWidth);
            float top = Mathf.Ceil(banner.Position.Y + banner.Size.Y) + 2;
            float space = Math.Max(1, y - top - 2);
            float height = Math.Min(space, text.GetContentHeight() + 3);
            scroll.Size = new(width, height);
            scroll.Position = new(Mathf.Round((size.X - width) / 2), top + Mathf.Floor((space - height) / 2));
        }
        Resized += Layout;
        text.Resized += Layout;
        Layout();
    }

    private static void WelcomeCaption(Button button, string icon, string caption)
    {
        const float gap = 2;
        const float iconSize = 14;
        var font = SpdTypography.DialogFont(9);
        float width = Math.Min(button.Size.X - iconSize - gap, Mathf.Ceil(font.GetStringSize(caption, fontSize: 9).X) + 2);
        float left = Mathf.Floor((button.Size.X - width - iconSize - gap) / 2);
        Art(button, icon, left, 3, iconSize);
        Text(button, caption, left + iconSize + gap, 0, width, button.Size.Y, font: font);
    }
}
