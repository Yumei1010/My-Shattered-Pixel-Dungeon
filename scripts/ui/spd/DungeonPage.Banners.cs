// SPD 4.0.3 (0fbf411d), BadgeBanner, Banner, BannerSprites, GameScene and PixelScene.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
// SPDX-License-Identifier: GPL-3.0-or-later
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed class BadgeAnimation(TextureRect icon)
    {
        public readonly TextureRect Icon = icon;
        public float Elapsed;
    }

    private readonly List<BadgeAnimation> _badgeAnimations = [];
    private TextureRect? _bossVictory;
    private float _bannerElapsed;

    private float BannerOffset()
    {
        var size = _hud.Size;
        return _inventory.Visible ? Math.Max(0, Math.Min(300 - size.Y, 460 - size.X)) / _hud.Scale.Y : 0;
    }

    private void ClearRewards()
    {
        if (IsInstanceValid(_bossVictory)) _bossVictory!.QueueFree();
        _bossVictory = null;
        foreach (var badge in _badgeAnimations)
            if (IsInstanceValid(badge.Icon)) badge.Icon.QueueFree();
        _badgeAnimations.Clear();
    }

    // 仅消费本次动作产生的反馈。恢复时已有的成就、掉落和解锁状态不能再次触发演出。
    private void ShowReward(DungeonViewSnapshot snapshot, DungeonFeedbackEvent cue)
    {
        if (cue.Kind == DungeonFeedbackKind.BossSlain && snapshot.Hero.IsAlive && _bossVictory == null)
        {
            _bannerElapsed = 0;
            _bossVictory = UiScenes.Add<TextureRect>(_hud, "component/common/sprite");
            _bossVictory.Name = "BossSlainBanner";
            _bossVictory.Texture = SpdUiAtlas.CreateAtlas(SpdUiAtlas.BannersTexture, 0, 157, 127, 68);
            _bossVictory.Size = new(127, 68);
            // 只调整 HUD 内的顺序，暂停窗口及选物层始终在其上方。
            foreach (var badge in _badgeAnimations) badge.Icon.MoveToFront();
        }
        else if (cue.Kind == DungeonFeedbackKind.BadgeEarned)
        {
            var id = MenuLibrary.BadgeIds.FirstOrDefault(pair => pair.Value == (PlayerBadges)cue.Amount).Key;
            if (id == null) return;
            var icon = Art(_hud, "badges/" + id, 0, 0, 16);
            icon.Name = "Earned_" + id;
            icon.PivotOffset = Vector2.One * 8;
            _badgeAnimations.Add(new(icon));
        }
        else return;
        AnimateRewards(0);
    }

    private void AnimateRewards(float delta)
    {
        if (_bossVictory == null && _badgeAnimations.Count == 0) return;
        var center = _hud.Size / 2 - Vector2.Down * BannerOffset();
        if (_bossVictory != null)
        {
            _bannerElapsed += delta;
            if (_bannerElapsed >= 5.6f)
            {
                _bossVictory.QueueFree();
                _bossVictory = null;
            }
            else
            {
                _bossVictory.Position = (center - new Vector2(63.5f, 66)).Round();
                float alpha = Math.Min(_bannerElapsed, 5.6f - _bannerElapsed) / .3f;
                _bossVictory.Modulate = new Color(Colors.White, Math.Min(1, alpha));
            }
        }
        for (int i = _badgeAnimations.Count - 1; i >= 0; i--)
        {
            var anim = _badgeAnimations[i];
            float time = anim.Elapsed += delta;
            if (time >= 3)
            {
                anim.Icon.QueueFree();
                _badgeAnimations.RemoveAt(i);
                continue;
            }
            float intro = Math.Max(0, 1 - time / .25f);
            float alpha = Math.Min(1 - intro, (3 - time) / 1.75f);
            anim.Icon.Modulate = new Color(Colors.White, alpha);
            anim.Icon.Scale = Vector2.One * (3 + 3 * intro);
            float x = (i - (_badgeAnimations.Count - 1) / 2f) * 48;
            anim.Icon.Position = (center + new Vector2(x - 8, -32)).Round();
        }
    }
}
