// SPD 4.0.3 (0fbf411d), InterlevelScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class InterlevelView : Control
{
    [Signal] public delegate void ContinueRequestedEventHandler();
    [Signal] public delegate void FoldRequestedEventHandler(bool folded);
    private AtlasTexture? _entryCrop;
    private float _entryFocus;
    internal TextureRect ArtNode { get; private set; } = null!;
    internal Label Loading { get; private set; } = null!;
    internal Control Story { get; private set; } = null!;
    internal Button Restore { get; private set; } = null!;

    internal void Bind()
    {
        // 导出场景中也要覆盖整个视口，只有 Overlay 使用逻辑像素。
        this.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        this.GetNode<ColorRect>("Black").SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        ArtNode = this.GetNode<TextureRect>("Sewers");
        ArtNode.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        this.ZIndex = 100;
        this.Show();
        var story = this.GetNode<Control>("Overlay/Story");
        Story = story;
        var shade = MenuLayer.AddWindowShadow(story.GetParent<Control>());
        void FitStoryShadow() => MenuLayer.FitShadow(shade, story);
        story.ItemRectChanged += FitStoryShadow;
        story.VisibilityChanged += FitStoryShadow;
        Loading = this.GetNode<Label>("Overlay/Loading");
        story.Hide();
        FitStoryShadow();
        var text = story.GetNode<Label>("StoryText");
        var next = text.GetNode<Button>("Actions/Continue");
        MenuWidgets.Skin(next, "grey_button_tr");
        next.Pressed += () => EmitSignal(SignalName.ContinueRequested);
        var fold = text.GetNode<Button>("Actions/Fold");
        fold.GetNode<TextureRect>("Glyph").FlipV = true;
        Restore = this.GetNode<Button>("RestoreStory");
        fold.Pressed += () => EmitSignal(SignalName.FoldRequested, true);
        Restore.Pressed += () => EmitSignal(SignalName.FoldRequested, false);
    }

    internal void SetRegion(string art, float focus)
    {
        _entryFocus = focus;
        var image = GD.Load<Texture2D>($"res://assets/shattered/splashes/{art}.jpg");
        _entryCrop = new AtlasTexture { Atlas = image };
        ArtNode.Texture = _entryCrop;
        ArtNode.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
    }

    internal void LayoutEntryArt()
    {
        if (_entryCrop == null || Size.Y <= 0 || Size.X <= 0) return;
        var image = _entryCrop.Atlas.GetSize();
        float width = Math.Min(image.X, image.Y * Size.Aspect());
        float left = Mathf.Clamp(_entryFocus - width / 2, 0, image.X - width);
        _entryCrop.Region = new Rect2(left, 0, width, image.Y);
        float half = Size.X >= Size.Y ? 90 : 62.5f;
        Story.OffsetLeft = -half;
        Story.OffsetRight = half;
    }
}
