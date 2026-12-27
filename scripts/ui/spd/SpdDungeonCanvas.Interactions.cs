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
    private enum Gesture { Reach, Search, Talk, Eat, Drink, Read, Runestone }

    private sealed class Interaction(Gesture kind, ActorClip clip, bool left, int target)
    {
        public readonly Gesture Kind = kind;
        public readonly bool FacingLeft = left;
        public readonly int Target = target;
        public GroundHeapKind? Heap;
        public int DoorTile = DungeonTileSheetRules.NullTile;
        public float Time;
        public float Duration => Kind == Gesture.Talk ? .32f : clip.Duration;
        public Texture2D Frame => clip.Sample(Time);
    }

    private sealed class ItemLanding(int itemId, int cell)
    {
        public readonly int ItemId = itemId;
        public readonly int Cell = cell;
        public float Time;
        public const float Duration = .4f;
        // 物品从地面弹起，半程高 10 像素。格子和点击位置始终沿用游戏快照。
        public float Height => 250 * Time * (Duration - Time);
    }

    private sealed class HeroIcon(string name, Color tint)
    {
        public readonly Texture2D Texture = GD.Load<Texture2D>($"res://resource/art/spell_icons/{name}.tres");
        public readonly Color Tint = tint;
        public float Time;
    }

    private Interaction? _interaction;
    private HeroIcon? _heroIcon;
    private float _identificationTime = 2;
    private Vector2 _identificationOrigin;
    private readonly List<ItemLanding> _landings = [];
    public string HeroInteraction => _interaction?.Kind.ToString() ?? "";

    // 仅对本轮新落地或数量增加的可见物品播放，不能把移入视野的旧物品算作掉落。
    internal void StartLanding(DungeonViewSnapshot before, DungeonViewSnapshot after, int cell)
    {
        if (!before.Size.ContainsCell(cell) || !before.Visible[cell] || !after.Visible[cell]) return;
        foreach (var item in after.KnownItems)
        {
            if (item.Cell != cell || item.Hidden ||
                before.KnownItems.Any(old => old.Cell == cell && old.ItemId == item.ItemId && old.Quantity >= item.Quantity)) continue;
            _landings.RemoveAll(drop => drop.ItemId == item.ItemId);
            _landings.Add(new(item.ItemId, cell));
        }
    }

    private void AdvanceInteractions(float dt)
    {
        if (_identificationTime < 2) _identificationTime += dt;
        if (_heroIcon != null && (_heroIcon.Time += dt) >= 1.4f) _heroIcon = null;
        for (int i = _landings.Count - 1; i >= 0; i--)
        {
            var drop = _landings[i];
            if (_interaction?.Heap != null && _interaction.Target == drop.Cell) continue;
            if ((drop.Time += dt) >= ItemLanding.Duration) _landings.RemoveAt(i);
        }
        if (_interaction != null && (_interaction.Time += dt) >= _interaction.Duration) _interaction = null;
    }

    // 只响应本次已接收的操作。下次输入可以立刻中断动作，头顶图标独立跟随英雄。
    internal void StartInteraction(DungeonViewSnapshot before, DungeonViewSnapshot after,
        ImmutableArray<DungeonFeedbackEvent> feedback, HeroIntent? intent)
    {
        _interaction = null;
        _castAim = intent?.Kind == HeroIntentKind.ZapWand
            ? (before.Hero.EquippedWeapon?.ItemId == intent.ItemId ? before.Hero.EquippedWeapon
                : before.Hero.Backpack.FirstOrDefault(i => i.ItemId == intent.ItemId))?.Aim ?? default : default;
        var hero = after.Hero;
        if (!hero.IsAlive || hero.PendingResurrection)
        {
            _heroIcon = null;
            _identificationTime = 2;
        }
        if (intent == null || !hero.IsAlive || hero.PendingResurrection || before.Hero.Cell != hero.Cell ||
            feedback.Any(f => f.Kind is HeroMoved or HeroTeleported or HeroDied or HeroAttackHit or HeroSurpriseHit
                or HeroAttackMiss or ProjectileThrown or WandZapped)) return;

        int cell = hero.Cell;
        void Play(Gesture kind, int target = -1, GroundHeapKind? heap = null)
        {
            int dx = target < 0 ? 0 : target % after.Size.Width - cell % after.Size.Width;
            string animation = kind switch { Gesture.Read => "read", Gesture.Talk => "idle", _ => "operate" };
            _interaction = new(kind, Clip(HeroArt(hero), animation), dx == 0 ? hero.FacingLeft : dx < 0, target) { Heap = heap };
            if (kind == Gesture.Reach && heap == null)
                _interaction.DoorTile = DungeonTileSheetRules.ResolveTerrainTile(before.Size, before.Terrain.AsSpan(),
                    before.TileVariance.AsSpan(), target, before.Depth);
            if (heap != null) StartLanding(before, after, target);
        }

        if (intent.Kind == HeroIntentKind.RestStep)
        {
            SpawnActionHint(after.Size, cell, "actors.hero.hero.wait");
            return;
        }
        if (intent.Kind == HeroIntentKind.DropItem)
        {
            StartLanding(before, after, cell);
            return;
        }

        foreach (var cue in feedback)
        {
            switch (cue.Kind)
            {
                case ItemPickedUp when cue.OpenedHeap != null && cue.SourceCell == intent.TargetCell &&
                    before.Visible[cue.SourceCell] && after.Visible[cue.SourceCell]:
                    Play(Gesture.Reach, cue.SourceCell, cue.OpenedHeap);
                    return;
                case DoorOpened when intent.Kind is HeroIntentKind.StepOrAttack or HeroIntentKind.WalkToCell or HeroIntentKind.MoveToCell &&
                    before.Size.AreAdjacent(cell, cue.TargetCell) && before.Visible[cue.TargetCell] &&
                    before.Terrain[cue.TargetCell] is TerrainType.LockedDoor or TerrainType.CrystalDoor or TerrainType.LockedExit:
                    int target = intent.Kind == HeroIntentKind.StepOrAttack
                        ? cell + intent.DeltaX + intent.DeltaY * before.Size.Width : intent.TargetCell;
                    if (target != cue.TargetCell) break;
                    Play(Gesture.Reach, target);
                    return;
                case SearchPulse when cue.SourceCell == cell:
                    SpawnActionHint(after.Size, cell, "actors.hero.hero.search");
                    Play(Gesture.Search);
                    return;
                case GhostSpoke:
                    Play(Gesture.Talk, cue.SourceCell);
                    return;
            }
        }

        var old = before.Hero;
        if (intent.DiscardPotion || intent.DiscardScroll || hero.PendingScroll != null || hero.PendingPotion != null) return;
        // 首次猜测不会扣除符石，按已经结算的回合播放动作。
        if (intent.Kind is HeroIntentKind.UseItem or HeroIntentKind.AugmentEquipment &&
            after.TurnCount > before.TurnCount && old.Backpack.Any(i => i.ItemId == intent.ItemId && RunestoneRules.Inventory(i.DefinitionId)))
        {
            Play(Gesture.Runestone);
            if (!feedback.Any(f => f.Kind == ItemIdentified)) SpdUiAudio.PlaySfx(this, "read.mp3");
            return;
        }
        switch (intent.Kind)
        {
            case HeroIntentKind.UseQuickItem when intent.QuickItem == QuickItemKind.Waterskin && hero.DewCharges < old.DewCharges:
                Play(Gesture.Drink);
                break;
            case HeroIntentKind.ResolveScroll when old.PendingScroll is { FromResin: false } scroll:
                Play(Gesture.Read);
                ShowUseIcon(scroll.DefinitionId);
                break;
            case HeroIntentKind.ResolvePotion when old.PendingPotion is { } potion:
                Play(Gesture.Drink);
                ShowUseIcon(potion.DefinitionId);
                break;
            case HeroIntentKind.UseItem:
                var item = old.Backpack.FirstOrDefault(i => i.ItemId == intent.ItemId);
                if (item == null || hero.Backpack.Any(i => i.ItemId == item.ItemId && i.Quantity >= item.Quantity)) break;
                if (item.Category == ItemCategory.Scroll) Play(Gesture.Read);
                else if (item.Category == ItemCategory.Potion) Play(Gesture.Drink);
                else if (item.Category == ItemCategory.Food) Play(Gesture.Eat);
                else break;
                ShowUseIcon(item.DefinitionId);
                break;
        }
    }

    private void ShowUseIcon(string id)
    {
        _heroIcon = id switch
        {
            ItemDefinitionId.ScrollRecharging => new("charge", Colors.White),
            ItemDefinitionId.ScrollMysticalEnergy => new("charge", Colors.Cyan),
            ItemDefinitionId.ScrollMagicMapping => new("map", Colors.White),
            ItemDefinitionId.PotionHaste => new("haste", Colors.Yellow),
            ItemDefinitionId.PotionStamina => new("haste", new Color(.5f, 1, .5f)),
            ItemDefinitionId.PotionMindVision => new("vision", new Color(1, .77f, .9f)),
            ItemDefinitionId.PotionMagicalSight => new("vision", Colors.White),
            ItemDefinitionId.PotionPurity => new("purity", Colors.White),
            _ when _interaction?.Kind == Gesture.Eat => new("food", Colors.White),
            _ => null
        };
    }

    // Identification 的蓝色粒子在原地聚成问号再散开，不占用对局随机流。
    private static readonly Vector2[] QuestionMark =
    [
        new(-1, -3), new(0, -3), new(1, -3), new(-1, -2), new(1, -2),
        new(1, -1), new(0, 0), new(1, 0), new(0, 1), new(0, 3)
    ];

    private void DrawIdentification()
    {
        float t = _identificationTime;
        float intensity = Mathf.Pow(1 - Mathf.Abs(1 - t), 2);
        var center = MapOrigin + _identificationOrigin * _tileZoom;
        var size = Vector2.One * (3 * intensity * _tileZoom);
        for (int i = 0; i < QuestionMark.Length * 2; i++)
        {
            var start = Vector2.FromAngle(i * 2.4f) * 8;
            var point = start.Lerp(QuestionMark[i / 2] * 3, t * (1 - t / 8));
            var pos = (center + point * _tileZoom - size / 2).Round();
            _statusLayer.DrawRect(new Rect2(pos, size), new Color(.27f, .54f, .8f, intensity));
        }
    }

    private void DrawHeroIcon()
    {
        if (_identificationTime < 2) DrawIdentification();
        if (_heroIcon is not { } icon) return;
        float scale = Math.Min(1, icon.Time / .2f);
        var center = MapOrigin + (HeroVisualCenter + Vector2.Up * (HeroHeight - FeetOffset + 8)) * _tileZoom;
        var size = icon.Texture.GetSize() * (scale * _tileZoom);
        _statusLayer.DrawTextureRect(icon.Texture, new Rect2((center - size / 2).Round(), size), false,
            new Color(icon.Tint, Math.Min(scale, (1.4f - icon.Time) / .4f)));
    }
}
