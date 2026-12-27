using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.tiles;
using static MyShatteredPixelDungeon.scripts.cqrs.dungeon.DungeonFeedbackKind;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private enum Gesture { PickUp, Drop, Reach, Search, Talk, Equip, Eat, Drink, Read }

    private sealed class Interaction(Gesture kind, ActorClip clip, float duration, bool left, Vector2 direction, Texture2D? held)
    {
        public readonly Gesture Kind = kind;
        public readonly bool FacingLeft = left;
        public readonly Texture2D? Held = held;
        public int Target;
        public GroundHeapKind? Heap;
        public DungeonFloatingText? OpeningPopup;
        public int DoorTile = DungeonTileSheetRules.NullTile;
        public float Time;
        public float Progress => Time / duration;
        public const float Contact = .32f;
        public Texture2D Frame => clip.Sample(Progress * clip.Duration);

        // 先伸手，动作中段停留，收手时回到原来的落脚点。位移只用于绘制。
        public float Reach => Mathf.SmoothStep(0, Contact, Progress) * (1 - Mathf.SmoothStep(.62f, 1, Progress));
        public Vector2 Offset => Kind switch
        {
            Gesture.Reach => (direction * 2.5f + Vector2.Down * .5f) * Reach,
            Gesture.PickUp or Gesture.Drop => new Vector2(FacingLeft ? -1 : 1, 1.5f) * Reach,
            Gesture.Search => Vector2.Down * Mathf.Sin(Progress * Mathf.Pi),
            Gesture.Talk => Vector2.Down * Mathf.Sin(Progress * Mathf.Pi) * 1.25f,
            _ => Vector2.Zero
        };
    }

    private Interaction? _interaction;
    private Interaction? BeforeContact => _interaction is { Kind: Gesture.Reach, Progress: < Interaction.Contact } ? _interaction : null;
    public string HeroInteraction => _interaction?.Kind.ToString() ?? "";

    // 只从已接收的本次操作产生动作，不用日志文案推断，也不向回合演出追加等待。
    internal void StartInteraction(DungeonViewSnapshot before, DungeonViewSnapshot after,
        ImmutableArray<DungeonFeedbackEvent> feedback, HeroIntent? intent)
    {
        _interaction = null;
        var hero = after.Hero;
        if (intent == null || !hero.IsAlive || hero.PendingResurrection || before.Hero.Cell != hero.Cell ||
            feedback.Any(f => f.Kind is HeroMoved or HeroTeleported or HeroDied or HeroAttackHit or HeroSurpriseHit
                or HeroAttackMiss or ProjectileThrown or WandZapped)) return;

        int cell = hero.Cell;
        void Play(Gesture kind, float duration, int target = -1, Texture2D? held = null, GroundHeapKind? heap = null)
        {
            var dir = target < 0 ? Vector2.Zero :
                (CellToCenter(after.Size, target) - CellToCenter(after.Size, cell)).Normalized();
            string animation = kind switch { Gesture.Read => "read", Gesture.Talk => "idle", _ => "operate" };
            _interaction = new(kind, Clip(HeroArt(hero), animation), duration, dir.X == 0 ? hero.FacingLeft : dir.X < 0, dir, held)
            {
                Target = target, Heap = heap
            };
            if (kind == Gesture.Reach && heap == null)
                _interaction.DoorTile = DungeonTileSheetRules.ResolveTerrainTile(before.Size, before.Terrain.AsSpan(),
                    before.TileVariance.AsSpan(), target, before.Depth);
        }

        foreach (var cue in feedback)
        {
            switch (cue.Kind)
            {
                case ItemPickedUp when cue.OpenedHeap != null && cue.SourceCell == intent.TargetCell &&
                    before.Visible[cue.SourceCell] && after.Visible[cue.SourceCell]:
                    Play(Gesture.Reach, .38f, cue.SourceCell, heap: cue.OpenedHeap);
                    return;
                case ItemPickedUp when cue.PickedUpItemId != null && cue.SourceCell == cell:
                    Play(Gesture.PickUp, .24f);
                    return;
                case DoorOpened when intent.Kind is HeroIntentKind.StepOrAttack or HeroIntentKind.WalkToCell or HeroIntentKind.MoveToCell &&
                    before.Size.AreAdjacent(cell, cue.TargetCell) && before.Visible[cue.TargetCell] &&
                    before.Terrain[cue.TargetCell] is TerrainType.LockedDoor or TerrainType.CrystalDoor or TerrainType.LockedExit:
                    // 穿过普通门沿用跑步，敌人和投掷物开门不让英雄伸手。
                    int target = intent.Kind == HeroIntentKind.StepOrAttack
                        ? cell + intent.DeltaX + intent.DeltaY * before.Size.Width : intent.TargetCell;
                    if (target != cue.TargetCell) break;
                    Play(Gesture.Reach, .36f, target);
                    return;
                case SearchPulse when cue.SourceCell == cell:
                    Play(Gesture.Search, .32f);
                    return;
                case GhostSpoke:
                    Play(Gesture.Talk, .32f, cue.SourceCell);
                    return;
            }
        }

        var old = before.Hero;
        if (intent.DiscardPotion || intent.DiscardScroll || hero.PendingScroll != null || hero.PendingPotion != null) return;
        switch (intent.Kind)
        {
            case HeroIntentKind.UseQuickItem when intent.QuickItem == QuickItemKind.Waterskin && hero.DewCharges < old.DewCharges:
                Play(Gesture.Drink, .42f, held: SpdUiAtlas.GetItemWaterskin());
                break;
            case HeroIntentKind.ResolveScroll when old.PendingScroll is { FromResin: false }:
                Play(Gesture.Read, .5f);
                break;
            case HeroIntentKind.ResolvePotion when old.PendingPotion is { } potion:
                Play(Gesture.Drink, .42f, held: SpdUiAtlas.GetItemSprite(potion.DefinitionId));
                break;
            case HeroIntentKind.UseItem:
                // 只有实际消耗才举起道具，保留未鉴定时玩家看到的外观。
                var item = old.Backpack.FirstOrDefault(i => i.ItemId == intent.ItemId);
                if (item == null || hero.Backpack.Any(i => i.ItemId == item.ItemId && i.Quantity >= item.Quantity)) break;
                if (item.Category == ItemCategory.Scroll) Play(Gesture.Read, .5f);
                else if (item.Category is ItemCategory.Food or ItemCategory.Potion)
                    Play(item.Category == ItemCategory.Food ? Gesture.Eat : Gesture.Drink, .42f,
                        held: SpdUiAtlas.GetItemSprite(item.SpriteRect));
                break;
            default:
                if (feedback.Any(f => f.Kind == EquipmentChanged && f.SourceCell == cell))
                    Play(intent.Kind == HeroIntentKind.DropItem ? Gesture.Drop : Gesture.Equip, .28f);
                break;
        }
    }

    private void DrawHeldItem(Interaction action, Vector2 center, Color tint)
    {
        if (action.Held is not { } icon) return;
        float side = action.FacingLeft ? -1 : 1;
        float reach = action.Reach;
        var hand = new Vector2(side * (7 - 1.5f * reach), -1 - 3.5f * reach);
        var size = icon.GetSize();
        size *= 7f * _tileZoom / Math.Max(size.X, size.Y);
        float tilt = action.Kind == Gesture.Drink ? -side * reach * .85f : 0;
        DrawSetTransform((center + hand * _tileZoom).Round(), tilt, Vector2.One);
        DrawTextureRect(icon, new Rect2(-size / 2, size), false, new Color(tint, tint.A * reach));
        DrawSetTransform(Vector2.Zero, 0, Vector2.One);
    }
}
