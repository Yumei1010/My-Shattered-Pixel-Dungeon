// SPD 4.0.3 (0fbf411d), Chasm.heroJump. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>按警告文字高度排版。落点和触发窗口后的输入保护由页面持有。</summary>
public sealed partial class JumpConfirmView : ItemDialogView
{
    [Signal] public delegate void JumpRequestedEventHandler();
    [Signal] public delegate void CancelRequestedEventHandler();

    private RichTextLabel _body = null!;

    internal void Bind(string title, string warning, string yes, string no)
    {
        if (_body != null) throw new InvalidOperationException("Jump confirmation already bound.");
        GetNode<TextureRect>("Icon").Texture = SpdUiAtlas.CreateAtlas(
            GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png"), 176, 16, 16, 16);
        FitTitle(GetNode<Label>("Title"), title);
        _body = BindBody(GetNode<RichTextLabel>("Description"), warning);
        BindRequest("JumpYes", yes, SignalName.JumpRequested);
        BindRequest("JumpNo", no, SignalName.CancelRequested);
        _body.MinimumSizeChanged += Fit;
        Fit();
    }

    protected override void Fit()
    {
        if (_body != null && IsInsideTree()) Size = new(152, 72 + _body.GetContentHeight());
    }
}
