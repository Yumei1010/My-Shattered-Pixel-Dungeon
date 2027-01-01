// SPD 4.0.3 (0fbf411d), GameScene, BossHealthBar, BloodParticle. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.generation;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private BossBarView _bossBarPanel = null!;

    private void BuildBossHealthBar()
    {
        _bossBarPanel = UiScenes.Add<BossBarView>(this, "panel/dungeon/boss_bar");
        _bossBarPanel.Bind();
        _bossBarPanel.InfoRequested += () =>
        {
            if (!CanAcceptMapInput() || _latestSnapshot is not { ActiveBoss: { } boss } snap) return;
            var mob = snap.VisibleMobs.FirstOrDefault(m => m.ActorId == boss.ActorId);
            if (mob == null || !snap.Visible[mob.Cell]) return;
            InterruptInput();
            ShowCellInfo(snap, mob.Cell);
        };
    }

    private void LayoutBossBar()
    {
        _bossBarPanel.Scale = _hud.Scale;
        _bossBarPanel.Position = new Vector2((Size.X - 128 * _hud.Scale.X) / 2, 7 * _hud.Scale.Y).Round();
        _aimBannerPanel.Place(Size.X, _hud.Scale, _bossBarPanel.Visible);
    }

    private void RefreshBossBar(DungeonViewSnapshot snap)
    {
        _bossBarPanel.Refresh(snap);
        LayoutBossBar();
    }
}
