using System.Collections.Immutable;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.tiles;
using MyShatteredPixelDungeon.scripts.world.mechanics;
using static MyShatteredPixelDungeon.scripts.cqrs.dungeon.DungeonFeedbackKind;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed partial class SpdDungeonCanvas
{
    private enum Gesture { Reach, Search, Talk, Eat, Drink, Read, Inscribe, Runestone, Plant, Bless, Operate, Steal }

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

    private sealed class ItemLanding(int itemId, int cell, int? fromCell)
    {
        public readonly int ItemId = itemId;
        public readonly int? FromCell = fromCell;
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
    private readonly Node2D _scrollLight = new()
    {
        Name = "ScrollLight", Material = new CanvasItemMaterial { BlendMode = CanvasItemMaterial.BlendModeEnum.Add }
    };
    private float _identificationTime = 2;
    private Vector2 _identificationOrigin;
    private readonly List<ItemLanding> _landings = [];
    private readonly Dictionary<int, int> _groundTops = [];
    private ImageTexture? _itemMask;

    private ImageTexture ItemMask()
    {
        if (_itemMask != null) return _itemMask;
        using var atlas = SpdUiAtlas.ItemsTexture.GetImage();
        atlas.Convert(Image.Format.Rgba8);
        byte[] bytes = atlas.GetData();
        for (int i = 0; i < bytes.Length; i += 4) bytes[i] = bytes[i + 1] = bytes[i + 2] = 255;
        using var mask = Image.CreateFromData(atlas.GetWidth(), atlas.GetHeight(), false, Image.Format.Rgba8, bytes);
        return _itemMask = ImageTexture.CreateFromImage(mask);
    }

    private void UpdateGroundTops(DungeonViewSnapshot snapshot)
    {
        _groundTops.Clear();
        foreach (var item in snapshot.KnownItems)
            if (!item.Hidden || !_groundTops.ContainsKey(item.Cell)) _groundTops[item.Cell] = item.ItemId;
    }

    public string HeroInteraction => _interaction?.Kind.ToString() ?? "";

    // 仅对本轮新落地或数量增加的可见物品播放，不能把移入视野的旧物品算作掉落。
    internal void StartLanding(DungeonViewSnapshot before, DungeonViewSnapshot after, int cell, string? thrown = null, int? fromCell = null)
    {
        if (thrown != null) DungeonFeedbackAudio.PlayLanding(this, before, after, cell, thrown);
        if (!before.Size.ContainsCell(cell) || !before.Visible[cell] || !after.Visible[cell]) return;
        var item = after.KnownItems.LastOrDefault(i => i.Cell == cell && !i.Hidden);
        if (item == null || before.KnownItems.Any(old => old.Cell == cell && !old.Hidden &&
            old.ItemId == item.ItemId && old.Quantity >= item.Quantity)) return;
        _landings.RemoveAll(drop => drop.Cell == cell || drop.ItemId == item.ItemId);
        _landings.Add(new(item.ItemId, cell, fromCell));
    }

    private void AdvanceInteractions(float dt)
    {
        AdvanceDrinkFlares();
        for (int i = _scrollEffects.Count - 1; i >= 0; i--)
            if (_animClock - _scrollEffects[i].Start >= 1.6f) _scrollEffects.RemoveAt(i);
        if (_identificationTime < 2) _identificationTime += dt;
        if (_heroIcon != null && (_heroIcon.Time += dt) >= 1.4f) _heroIcon = null;
        for (int i = _landings.Count - 1; i >= 0; i--)
        {
            var drop = _landings[i];
            if (_interaction?.Heap != null && _interaction.Target == drop.Cell) continue;
            bool starting = drop.Time == 0;
            drop.Time += dt;
            bool landed = drop.Time >= ItemLanding.Duration;
            if (starting || landed) ShowLanding(drop, starting, landed);
            if (landed) _landings.RemoveAt(i);
        }
        if (_interaction != null && (_interaction.Time += dt) >= _interaction.Duration) _interaction = null;
    }

    // ItemSprite.drop 和 Speck.COIN。宝箱动作结束后才弹出金币，同一格只为堆顶物品播一次。
    private void ShowLanding(ItemLanding drop, bool starting, bool landed)
    {
        if (_snapshot is not { } snap || !snap.Visible[drop.Cell]) return;
        var top = snap.KnownItems.LastOrDefault(item => item.Cell == drop.Cell && !item.Hidden);
        if (top == null || top.ItemId != drop.ItemId) return;
        if (starting && top.DefinitionId == ItemDefinitionId.Gold)
        {
            var coins = SpawnField(snap, drop.Cell, "healing", "coin", .04f, false, 5, true);
            var preset = (Resource)coins.Get("preset").AsGodotObject();
            preset.Set("texture", GD.Load<Texture2D>("res://resource/art/specks/coin.tres"));
            _bursts.Add(coins);
            SpdUiAudio.PlaySfx(this, "gold.mp3", 1, (float)GD.RandRange(.9, 1.1));
        }
        if (!landed) return;
        string sound = snap.Terrain[drop.Cell] switch
        {
            TerrainType.Water or TerrainType.CustomDecoWater => "water.mp3",
            TerrainType.EmptySp => "sturdy.mp3",
            TerrainType.Grass or TerrainType.Embers or TerrainType.FurrowedGrass => "grass.mp3",
            _ => "step.mp3"
        };
        bool wet = sound == "water.mp3";
        if (wet) _ripples.Add((drop.Cell, 0));
        SpdUiAudio.PlaySfx(this, sound, .8f, (float)(wet ? GD.RandRange(1.0, 1.45) : GD.RandRange(1.16, 1.25)));
    }

    private void PlayUseSound(DungeonViewSnapshot before, DungeonViewSnapshot after,
        ImmutableArray<DungeonFeedbackEvent> feedback, HeroIntent intent)
    {
        var hero = after.Hero;
        // 水袋装满时直接饮下的露珠只发出治疗反馈。
        if (intent.Kind == HeroIntentKind.PickUp && !feedback.Any(f => f.Kind == ItemPickedUp) &&
            before.KnownItems.Any(item => item.ItemId == intent.ItemId && item.DefinitionId == ItemDefinitionId.Dewdrop) &&
            !after.KnownItems.Any(item => item.ItemId == intent.ItemId))
            SpdUiAudio.PlaySfx(this, "dewdrop.mp3");
        if (intent.DiscardScroll || hero.PendingScroll != null) return;
        if (feedback.FirstOrDefault(f => f.Kind == SpellbookRead) is { Kind: SpellbookRead } book)
            PlayScrollSound(book.Label);
        else if (intent.Kind == HeroIntentKind.ResolveScroll && before.Hero.PendingScroll is { FromResin: false, FromBook: false } pending)
            PlayScrollSound(pending.DefinitionId);
        else if (intent.Kind == HeroIntentKind.UseQuickItem && after.TurnCount > before.TurnCount)
        {
            if (intent.QuickItem == QuickItemKind.Ration) SpdUiAudio.PlaySfx(this, "eat.mp3");
            if (intent.QuickItem is QuickItemKind.UpgradeScroll or QuickItemKind.IdentifyScroll)
                SpdUiAudio.PlaySfx(this, "read.mp3");
        }
        else if (intent.Kind == HeroIntentKind.UseItem &&
            before.Hero.Backpack.FirstOrDefault(i => i.ItemId == intent.ItemId) is { } used &&
            !hero.Backpack.Any(i => i.ItemId == used.ItemId && i.Quantity >= used.Quantity))
        {
            if (used.Category == ItemCategory.Scroll) PlayScrollSound(used.DefinitionId);
            else if (used.Category == ItemCategory.Food)
            {
                if (used.DefinitionId == ItemDefinitionId.ChocolateAmulet) SpdUiAudio.PlaySfx(this, "mimic.mp3");
                SpdUiAudio.PlaySfx(this, used.DefinitionId is ItemDefinitionId.RainbowPotion or
                    ItemDefinitionId.SparklingPotion ? "drink.mp3" : "eat.mp3");
            }
        }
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
        if (intent != null) PlayUseSound(before, after, feedback, intent);
        if (intent is { Kind: HeroIntentKind.UseArtifact })
            ShowArtifactFeedback(before, intent, feedback);
        if (!hero.IsAlive || hero.PendingResurrection)
        {
            _heroIcon = null;
            _scrollEffects.Clear();
            _identificationTime = 2;
        }
        if (intent == null || !hero.IsAlive || hero.PendingResurrection || before.Hero.Cell != hero.Cell ||
            feedback.Any(f => f.Kind is HeroMoved or HeroTeleported or HeroDied or HeroAttackHit or HeroSurpriseHit
                or HeroAttackMiss or ProjectileThrown or WandZapped)) return;

        int cell = hero.Cell;
        void Play(Gesture kind, int target = -1, GroundHeapKind? heap = null)
        {
            int dx = target < 0 ? 0 : target % after.Size.Width - cell % after.Size.Width;
            string animation = kind switch { Gesture.Read => "read", Gesture.Talk => "idle", Gesture.Steal => "attack", _ => "operate" };
            StartHeroPose(hero, dx);
            _interaction = new(kind, Clip(HeroArt(hero), animation), _heroLooksLeft, target) { Heap = heap };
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
        // 以实际饮用事件为准，首选、弃用和吃药果不会误播。紊乱魔药沿用已抽出的药效。
        if (feedback.FirstOrDefault(c => c.Kind == PotionDrunk) is { Kind: PotionDrunk } drink)
        {
            if (drink.Label == ItemDefinitionId.PotionDragonsBreath) PrepareDragonsBreath(before, intent.TargetCell);
            else Play(Gesture.Drink);
            ShowUseIcon(drink.Label);
            ShowDrink(before, after, drink.Label);
            return;
        }
        if (intent.DiscardPotion || intent.DiscardScroll || hero.PendingScroll != null || hero.PendingPotion != null) return;
        if (feedback.FirstOrDefault(f => f.Kind == SpellbookRead) is { Kind: SpellbookRead } book)
        {
            Play(Gesture.Read);
            ShowScroll(hero, book.Label, intent.TargetItemId);
            ShowUseIcon(book.Label);
            return;
        }
        if (feedback.Any(f => f.Kind == ArmorInscribed))
        {
            Play(Gesture.Inscribe);
            ShowEnchanting(hero, intent.TargetItemId, ItemDefinitionId.Stylus);
            return;
        }
        // 首次猜测不会扣除符石，按已经结算的回合播放动作。
        if (intent.Kind is HeroIntentKind.UseItem or HeroIntentKind.AugmentEquipment &&
            after.TurnCount > before.TurnCount && old.Backpack.Any(i => i.ItemId == intent.ItemId && RunestoneRules.Inventory(i.DefinitionId)))
        {
            Play(Gesture.Runestone);
            if (intent.Guess != null && feedback.Any(f => f.Kind == ItemIdentified))
                ShowIdentification();
            if (old.Backpack.Any(i => i.ItemId == intent.ItemId && i.DefinitionId == ItemDefinitionId.StoneOfEnchantment))
                ShowEnchanting(hero, intent.TargetItemId, ItemDefinitionId.StoneOfEnchantment);
            SpdUiAudio.PlaySfx(this, "read.mp3");
            return;
        }
        switch (intent.Kind)
        {
            case HeroIntentKind.UseArtifact when intent.Action is ArtifactAction.HolyWeapon or ArtifactAction.HolyWard:
                Play(Gesture.Bless);
                SpdUiAudio.PlaySfx(this, "read.mp3");
                var blessed = intent.Action == ArtifactAction.HolyWeapon ? hero.EquippedWeapon : hero.EquippedArmor;
                if (blessed != null) ShowEnchanting(hero, blessed.ItemId, ItemDefinitionId.HolyTome);
                break;
            case HeroIntentKind.UseArtifact when intent.Action is ArtifactAction.Snack or ArtifactAction.Eat:
                Play(Gesture.Eat);
                ShowUseIcon(ItemDefinitionId.HornOfPlenty);
                break;
            case HeroIntentKind.UseArtifact when intent.Action == ArtifactAction.Steal:
                Play(Gesture.Steal, intent.TargetCell);
                break;
            case HeroIntentKind.UseArtifact when intent.Action is ArtifactAction.Stealth or ArtifactAction.Prick or
                ArtifactAction.Summon or ArtifactAction.Energize or ArtifactAction.Store or ArtifactAction.Add or
                ArtifactAction.Feed or ArtifactAction.Insert:
                Play(Gesture.Operate, intent.TargetCell);
                break;
            case HeroIntentKind.UseQuickItem when intent.QuickItem == QuickItemKind.IdentifyScroll && feedback.Any(f => f.Kind == ItemIdentified):
                Play(Gesture.Read);
                ShowIdentification();
                break;
            case HeroIntentKind.UseQuickItem when intent.QuickItem == QuickItemKind.Waterskin && hero.DewCharges < old.DewCharges:
                Play(Gesture.Drink);
                break;
            case HeroIntentKind.ResolveScroll when old.PendingScroll is { FromResin: false, FromBook: false } scroll:
                Play(Gesture.Read);
                ShowScroll(hero, scroll.DefinitionId, scroll.TargetId);
                ShowUseIcon(scroll.DefinitionId);
                break;
            case HeroIntentKind.UseItem:
                var item = old.Backpack.FirstOrDefault(i => i.ItemId == intent.ItemId);
                if (item?.DefinitionId == ItemDefinitionId.ShardOfOblivion && feedback.Any(f => f.Kind == ItemIdentified))
                {
                    Play(Gesture.Operate);
                    SpdUiAudio.PlaySfx(this, "teleport.mp3");
                    ShowIdentification();
                    break;
                }
                if (item == null || hero.Backpack.Any(i => i.ItemId == item.ItemId && i.Quantity >= item.Quantity)) break;
                if (item.Category == ItemCategory.Scroll)
                {
                    Play(Gesture.Read);
                    ShowScroll(hero, item.DefinitionId, intent.TargetItemId);
                }
                else if (item.Category == ItemCategory.Food) Play(Gesture.Eat);
                else if (item.Category == ItemCategory.Seed) Play(Gesture.Plant);
                else break;
                ShowUseIcon(item.DefinitionId);
                break;
        }
    }

    private void HeroBurst(DungeonViewSnapshot before, string scene, string profile, int count, bool light)
    {
        var effect = SpawnField(before, before.Hero.Cell, scene, profile, .04f, light, count);
        TrackActorEmitter(effect, null, MapOrigin);
        _bursts.Add(effect);
    }

    // 仅在已结算的使用动作上播放，神圣法术、锁链、预知护符和打开宝箱各自有独立反馈。
    private void ShowArtifactFeedback(DungeonViewSnapshot before,
        HeroIntent intent, ImmutableArray<DungeonFeedbackEvent> feedback)
    {
        int cell = before.Hero.Cell;

        switch (intent.Action)
        {
            case ArtifactAction.Snack or ArtifactAction.Eat:
                SpdUiAudio.PlaySfx(this, "eat.mp3");
                break;
            case ArtifactAction.Stealth:
                if (before.Hero.EquippedArtifact1 is { DefinitionId: ItemDefinitionId.CloakOfShadows, Artifact.Active: false } ||
                    before.Hero.EquippedArtifact2 is { DefinitionId: ItemDefinitionId.CloakOfShadows, Artifact.Active: false })
                    SpdUiAudio.PlaySfx(this, "meld.mp3");
                break;
            case ArtifactAction.Prick:
                int damage = feedback.FirstOrDefault(f => f.Kind == BuffDamage && f.SourceCell == cell && f.TargetCell == cell).PrickDamage;
                if (damage == 0) break;
                SpdUiAudio.PlaySfx(this, "cursed.mp3");
                HeroBurst(before, "spark", "shadow_curse", 4 + damage / 10, false);
                break;
            case ArtifactAction.Steal:
                SpdUiAudio.PlayDelayed(this, "hit.mp3", .125);
                if (feedback.Any(f => f.Kind == ArmbandSurprise))
                {
                    _impacts.Add(new Impact(intent.TargetCell, null, true, 0, 0, Colors.White, Origin: SpriteCenter(before, intent.TargetCell)));
                    SpdUiAudio.PlayDelayed(this, "hit_strong.mp3", .125);
                }
                break;
            case ArtifactAction.Insert:
                if (!feedback.Any(f => f.OpenedHeap != null))
                    SpdUiAudio.PlaySfx(this, "unlock.mp3");
                if (!before.Size.AreAdjacent(cell, intent.TargetCell) ||
                    before.Terrain[intent.TargetCell] is not (TerrainType.Door or TerrainType.OpenDoor or TerrainType.LockedDoor or TerrainType.HeroLockedDoor)
                    && !feedback.Any(f => f.OpenedHeap != null))
                    SpdUiAudio.PlayDelayed(this, "teleport.mp3", .2);
                break;
            case ArtifactAction.Energize:
                SpdUiAudio.PlaySfx(this, "drink.mp3");
                SpdUiAudio.PlayDelayed(this, "puff.mp3", .5);
                break;
            case ArtifactAction.Add:
                SpdUiAudio.PlaySfx(this, "burning.mp3");
                HeroBurst(before, "elmo", "elmo", 12, true);
                break;
            case ArtifactAction.Feed:
                SpdUiAudio.PlaySfx(this, "plant.mp3");
                break;
            case ArtifactAction.Root:
                var ray = Ballistica.Cast(before.Size, before.Terrain.AsSpan(), [], cell, intent.TargetCell, BallisticaFlags.StopTarget);
                foreach (int c in ray.SubPathToCollision())
                    _bursts.Add(SpawnField(before, c, "leaf", "leaf", .04f, false, 6));
                var sandals = before.Hero.EquippedArtifact1?.ItemId == intent.ItemId
                    ? before.Hero.EquippedArtifact1 : before.Hero.EquippedArtifact2;
                var tint = new Color(sandals?.Artifact?.Seed switch
                {
                    ItemDefinitionId.SeedRotberry => "cc0022",
                    ItemDefinitionId.SeedFirebloom => "ff7f00",
                    ItemDefinitionId.SeedSwiftthistle => "ccbb00",
                    ItemDefinitionId.SeedSungrass => "2ee62e",
                    ItemDefinitionId.SeedIcecap => "66b3ff",
                    ItemDefinitionId.SeedStormvine => "195d80",
                    ItemDefinitionId.SeedSorrowmoss => "a15ce5",
                    ItemDefinitionId.SeedMageroyal => "ff4cd2",
                    ItemDefinitionId.SeedEarthroot => "67583d",
                    ItemDefinitionId.SeedStarflower => "404040",
                    ItemDefinitionId.SeedFadeleaf => "919999",
                    _ => "d9d9d9"
                });
                _impacts.Add(new Impact(intent.TargetCell, null, false, 6, -MathF.PI / 2, tint, MathF.PI / 2,
                    CellToCenter(before.Size, intent.TargetCell)));
                SpdUiAudio.PlaySfx(this, "plant.mp3");
                SpdUiAudio.PlayDelayed(this, "trample.mp3", .25);
                break;
        }
    }

    private void ShowDrink(DungeonViewSnapshot before, DungeonViewSnapshot after, string id)
    {
        int cell = before.Hero.Cell;

        switch (id)
        {
            case ItemDefinitionId.PotionExperience:
            case ItemDefinitionId.PotionDivineInspiration:
            case ItemDefinitionId.PotionCleansing:
                var tint = id == ItemDefinitionId.PotionCleansing ? Color.FromHtml("ff4cd2") : Colors.Yellow;
                _drinkFlares.Add(new(HeroVisualCenter + HeroAnchor, tint, _animClock,
                    id == ItemDefinitionId.PotionDivineInspiration));
                break;
            case ItemDefinitionId.PotionInvisibility:
                SpdUiAudio.PlaySfx(this, "meld.mp3");
                break;
            case ItemDefinitionId.ElixirMight:
                SpawnPopup(before.Size, cell, "1", Colors.Lime, "strength");
                break;
            case ItemDefinitionId.ElixirDragonsBlood:
                SpdUiAudio.PlaySfx(this, "burning.mp3");
                HeroBurst(before, "flame", "flame", 10, true);
                break;
            case ItemDefinitionId.ElixirIcyTouch:
                HeroBurst(before, "spark", "snow", 5, false);
                break;
            case ItemDefinitionId.ElixirToxicEssence:
                HeroBurst(before, "poison_splash", "poison_splash", 10, true);
                break;
            case ItemDefinitionId.ElixirFeatherFall:
                HeroBurst(before, "steam", "jet", 20, false);
                break;
        }
        SpdUiAudio.PlaySfx(this, "drink.mp3");
        foreach (var buff in after.Hero.Buffs.AsSpan())
        {
            bool positive = buff.Kind is BuffKind.Invisibility or BuffKind.AquaHealing or BuffKind.FireImbue
                or BuffKind.FrostImbue or BuffKind.ToxicImbue;
            if (!positive && buff.Kind is not (BuffKind.Frost or BuffKind.Chill or BuffKind.Roots or BuffKind.Burning
                or BuffKind.Paralysis or BuffKind.Corrosion)) continue;
            if (before.Hero.Buffs.Any(old => old.Kind == buff.Kind)) continue;
            SpawnPopup(before.Size, cell, HeroEffectText.Describe(buff).Name,
                positive ? Colors.Lime : Color.FromHtml("ff8800"));
        }
    }

    // Flare.show 在施放时的位置旋转两秒，画在地面与角色之间。
    private sealed record DrinkFlare(Vector2 Center, Color Tint, float Start, bool Inspiration)
    {
        public int Chimes;
    }
    private readonly List<DrinkFlare> _drinkFlares = [];

    private void AdvanceDrinkFlares()
    {
        for (int i = _drinkFlares.Count - 1; i >= 0; i--)
        {
            var flare = _drinkFlares[i];
            float age = _animClock - flare.Start;
            if (age >= 2) _drinkFlares.RemoveAt(i);
            else if (flare.Inspiration && flare.Chimes < 2 && age >= .3f * (1 + flare.Chimes))
            {
                SpdUiAudio.PlaySfx(this, "levelup.mp3", .7f, 1.2f);
                flare.Chimes++;
            }
        }
    }

    private void DrawDrinkFlares(Vector2 origin)
    {
        foreach (var flare in _drinkFlares)
        {
            float age = _animClock - flare.Start;
            float intensity = Mathf.Clamp(Math.Min(age / .5f, (2 - age) / 1.5f), 0, 1);
            if (intensity <= 0) continue;
            var center = origin + flare.Center * _tileZoom;
            float radius = 32 * intensity * _tileZoom;
            Color[] fade = [new Color(flare.Tint, intensity), new Color(flare.Tint, 0), new Color(flare.Tint, 0)];
            Vector2[] ray = [center, default, default];
            for (int i = 0; i < 6; i++)
            {
                float angle = (age + .25f + i / 3f) * MathF.PI;
                ray[1] = center + Vector2.FromAngle(angle) * radius;
                ray[2] = center + Vector2.FromAngle(angle + MathF.PI / 6) * radius;
                DrawPolygon(ray, fade);
            }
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

    // 由具体的主动鉴定动作触发。物品变为已知本身不产生飘字或问号。
    private void ShowIdentification()
    {
        _identificationOrigin = HeroVisualCenter + HeroAnchor + Vector2.Up * TileBaseSize;
        _identificationTime = 0;
    }

    // Identification 的蓝色粒子在原地聚成问号再散开，不占用对局随机流。
    private static readonly Vector2[] QuestionMark =
    [
        new(-1, -3), new(0, -3), new(1, -3), new(-1, -2), new(1, -2),
        new(1, -1), new(0, 0), new(1, 0), new(0, 1), new(0, 3)
    ];

    private void DrawScrollLight()
    {
        if (_snapshot == null) return;
        foreach (var effect in _scrollEffects)
        {
            if (effect.Source != ItemDefinitionId.Stylus) continue;
            var origin = MapOrigin + (HeroVisualCenter + HeroAnchor) * _tileZoom;
            for (int i = 0; i < 10; i++)
            {
                float age = _animClock - effect.Start - i * .05f;
                if (age is <= 0 or >= .5f) continue;
                var direction = Vector2.FromAngle(effect.Start + i * 2.4f);
                var diameter = Vector2.One * ((1 + age * 8) * _tileZoom);
                var point = origin + direction * ((16 + i * 7 % 17) * age * _tileZoom);
                var color = new Color("ff0044").Lerp(new Color("220066"), age * 2);
                _scrollLight.DrawRect(new Rect2(point - diameter / 2, diameter), new Color(color, 1 - age * 2));
            }
        }
        if (_identificationTime >= 2) return;
        float t = _identificationTime;
        float intensity = Mathf.Pow(1 - Mathf.Abs(1 - t), 2);
        var center = MapOrigin + _identificationOrigin * _tileZoom;
        var size = Vector2.One * (3 * intensity * _tileZoom);
        for (int i = 0; i < QuestionMark.Length * 2; i++)
        {
            var start = Vector2.FromAngle(i * 2.4f) * 8;
            var point = start.Lerp(QuestionMark[i / 2] * 3, t * (1 - t / 8));
            var pos = (center + point * _tileZoom - size / 2).Round();
            _scrollLight.DrawRect(new Rect2(pos, size), new Color(.27f, .54f, .8f, intensity));
        }
    }

    private void DrawHeroIcon()
    {
        DrawScrollEffects();
        if (_heroIcon is not { } icon) return;
        float scale = Math.Min(1, icon.Time / .2f);
        var center = MapOrigin + (HeroVisualCenter + Vector2.Up * (HeroHeight - FeetOffset + 8)) * _tileZoom;
        var size = icon.Texture.GetSize() * (scale * _tileZoom);
        _statusLayer.DrawTextureRect(icon.Texture, new Rect2((center - size / 2).Round(), size), false,
            new Color(icon.Tint, Math.Min(scale, (1.4f - icon.Time) / .4f)));
    }
}
