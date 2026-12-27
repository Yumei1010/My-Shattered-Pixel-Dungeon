// SPD 4.0.3 (0fbf411d), InterlevelScene. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.random;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private static readonly (string Art, int Left, int Right)[] Regions =
    [
        ("sewers", 180, 485), ("prison", 190, 402), ("caves", 340, 625),
        ("city", 275, 485), ("halls", 145, 400)
    ];
    private TextureRect _entryArt = null!;
    private AtlasTexture? _entryCrop;
    private float _entryFocus, _entrySeconds, _entryDuration;
    private bool _changingFloor, _falling;
    private string _entryCaption = "";
    private int _shownDots;

    private void ResetEntry()
    {
        _entryFadeTween?.Kill();
        _entryFadeTween = null;
        _entryKey = null;
        _changingFloor = false;
        if (IsInstanceValid(_entryArt)) _entryArt.Modulate = Colors.White;
    }

    private void ConfigureEntry(int depth, string mode)
    {
        int region = Math.Clamp((depth - 1) / 5, 0, Regions.Length - 1);
        var (art, left, right) = Regions[region];
        // 取景只使用局部随机流，读档和上下楼不推进任何物品或楼层抽样。
        _entryFocus = new JavaRandomStream(unchecked((_seed ?? 0) + region + 1)).NextInt(2) == 0 ? left : right;
        var image = GD.Load<Texture2D>($"res://assets/shattered/splashes/{art}.jpg");
        _entryCrop = new AtlasTexture { Atlas = image };
        _entryArt.Texture = _entryCrop;
        _entryArt.StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered;
        _entrySeconds = 0;
        _entryDuration = 1.34f;
        _falling = mode == "fall";
        _entryCaption = MenuWidgets.T("scenes.interlevelscene$mode." + mode);
        _entryLoading.Text = _falling ? _entryCaption : _entryCaption + ".";
        _entryLoading.Modulate = Colors.White;
        _entryLoading.OffsetRight = _falling ? -4 : -12;
        _entryLoading.OffsetLeft = -130;
        _entryLoading.OffsetBottom = -4;
        _entryLoading.OffsetTop = -18;
        _shownDots = 1;
        _entryStory!.GetNode<Label>("StoryText").Text = MenuWidgets.T($"journal.document.intros.{art}.body");
        LayoutEntryArt();
    }

    private void LayoutEntryArt()
    {
        if (_entryCrop == null || Size.Y <= 0 || Size.X <= 0) return;
        var image = _entryCrop.Atlas.GetSize();
        float width = Math.Min(image.X, image.Y * Size.Aspect());
        float left = Mathf.Clamp(_entryFocus - width / 2, 0, image.X - width);
        _entryCrop.Region = new Rect2(left, 0, width, image.Y);
        float half = Size.X >= Size.Y ? 90 : 62.5f;
        _entryStory!.OffsetLeft = -half;
        _entryStory.OffsetRight = half;
    }

    private void PresentEntry(int depth)
    {
        ConfigureEntry(depth, _enteredFromFreshRun ? "descend" : "continue");
        if (_enteredFromFreshRun) _entryStory!.Show();
        else FadeEntry();
    }

    private void PresentTravel(DungeonViewSnapshot previous, DungeonViewSnapshot next, HeroIntent? intent,
        ImmutableArray<DungeonFeedbackEvent> feedback, bool newDepth)
    {
        bool fall = feedback.Any(f => f.Kind == DungeonFeedbackKind.FloorChanged && f.DamageSource == DungeonDamageSource.Fall);
        bool returning = intent is { Kind: HeroIntentKind.UseItem } &&
            previous.Hero.Backpack.Any(i => i.ItemId == intent.ItemId && i.DefinitionId == ItemDefinitionId.BeaconOfReturning);
        bool ascending = next.Depth < previous.Depth ||
            next.Depth == previous.Depth && next.FloorId.Branch < previous.FloorId.Branch;
        string mode = fall ? "fall" : returning ? "return" : ascending ? "ascend" : "descend";
        bool story = mode == "descend" && newDepth && next.Depth is 6 or 11 or 16 or 21;

        ResetEntry();
        ConfigureEntry(fall ? previous.Depth : next.Depth, mode);
        _changingFloor = true;
        _entryDuration = story ? 2f : mode is "return" or "fall" || newDepth ? 1.34f : 1f;
        _restoreStory.Hide();
        var overlay = _entry.GetNode<Control>("Overlay");
        overlay.Show();
        overlay.Modulate = Colors.White;
        _entryStory!.Visible = story;
        _entry.Modulate = Colors.White;
        _entryArt.Modulate = new Color(1, 1, 1, 0);
        _entryLoading.Modulate = new Color(1, 1, 1, .33f);
        MoveChild(_entry, -1);
        _entry.Show();
    }

    private void AnimateEntry(float delta)
    {
        _entrySeconds += Math.Min(.1f, delta);
        if (_falling)
        {
            float dx = 2 * Mathf.Sin(51 * _entrySeconds);
            float dy = 2 * Mathf.Cos(39 * _entrySeconds);
            _entryLoading.OffsetRight = -4 + dx;
            _entryLoading.OffsetBottom = -4 + dy;
            _entryLoading.OffsetTop = -18 + dy;
        }
        else
        {
            int dots = 1 + (int)(3 * _entrySeconds / _entryDuration) % 3;
            if (dots != _shownDots)
            {
                _entryLoading.Text = _entryCaption + new string('.', dots);
                _shownDots = dots;
            }
        }

        if (!_changingFloor || _entryFadeTween != null) return;
        bool story = _entryStory!.Visible;
        float remaining = story ? 1 : _entryDuration - _entrySeconds;
        float fade = Mathf.Clamp(Math.Min(_entrySeconds, remaining) * 3, 0, 1);
        _entryArt.Modulate = new Color(1, 1, 1, fade);
        _entryLoading.Modulate = new Color(1, 1, 1, .33f + .67f * fade);
        if (!story && remaining <= 0) FadeEntry();
    }

    private void SetStoryFolded(bool folded)
    {
        if (_entryFadeTween != null || _restoreStory.Visible == folded) return;
        _entryKey = null;
        SpdUiAudio.PlayClick(this);
        var overlay = _entry.GetNode<Control>("Overlay");
        // 淡入淡出期间由整窗按钮拦截点击，恢复操作不能同时命中继续。
        _restoreStory.Show();
        overlay.Show();
        var fade = _entryFadeTween = CreateTween();
        fade.TweenProperty(overlay, "modulate:a", folded ? 0f : 1f, .5);
        fade.TweenCallback(Callable.From(() =>
        {
            overlay.Visible = !folded;
            _restoreStory.Visible = folded;
            _entryFadeTween = null;
        }));
    }

    private void HandleEntryKey(InputEventKey key)
    {
        if (key.Echo || _entryFadeTween != null || _entryStory?.Visible != true) return;
        if (key.Pressed)
        {
            _entryKey = key.Keycode;
            return;
        }
        // 仅响应本页收到的完整按键，忽略上一页迟到的松开事件。
        if (_entryKey != key.Keycode) return;
        _entryKey = null;
        if (_restoreStory.Visible) SetStoryFolded(false);
        else ContinueEntry();
    }

    private void ContinueEntry()
    {
        if (!_entry.Visible || _entryStory?.Visible != true || _entryFadeTween != null || _restoreStory.Visible || _latestSnapshot == null) return;
        _entryKey = null;
        SpdUiAudio.PlayClick(this);
        FadeEntry();
    }

    private void FadeEntry()
    {
        _entryStory?.Hide();
        _entryFadeTween?.Kill();
        var fade = CreateTween();
        _entryFadeTween = fade;
        fade.TweenProperty(_entry, "modulate:a", 0f, .25);
        fade.TweenCallback(Callable.From(() =>
        {
            if (!ReferenceEquals(_entryFadeTween, fade)) return;
            _entryFadeTween = null;
            _changingFloor = false;
            _entry.Hide();
        }));
    }

}
