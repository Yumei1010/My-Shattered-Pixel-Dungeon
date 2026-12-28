using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;
using MyShatteredPixelDungeon.scripts.world.plants;
using MyShatteredPixelDungeon.scripts.world.tiles;
using MyShatteredPixelDungeon.scripts.world.traps;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    private sealed record CellSubject(string Title, Texture2D Icon, string ActionKey, string Description,
        MobSnapshot? Mob = null, int ItemLevel = 0, ItemSnapshot? Item = null);

    private static string SceneText(string key) => MenuWidgets.T($"scenes.gamescene.{key}");

    private void ShowCellInfo(DungeonViewSnapshot snap, int cell) => InspectCell(snap, cell, false);
    private void ShowCellMenu(DungeonViewSnapshot snap, int cell) => InspectCell(snap, cell, true);

    private void InspectCell(DungeonViewSnapshot snap, int cell, bool context)
    {
        long session = ViewSessionToken;
        bool Current() => IsSessionCallbackValid(session) && ReferenceEquals(_latestSnapshot, snap)
            && CanAcceptMapInput() && !IsAimingMode;

        if (!Current() || !snap.Size.ContainsCell(cell)) return;
        if (!snap.Visited[cell] && !snap.Visible[cell])
        {
            if (!context) AppendLocalHint(SceneText("dont_know"));
            return;
        }

        CancelAutoWalk();
        var subjects = CellSubjects(snap, cell).ToArray();
        if (!context && subjects.Length == 1)
        {
            Examine(subjects[0]);
            return;
        }

        var first = subjects[0];
        bool multiple = subjects.Length > 1;
        var layer = MenuLayer.Open(this, context ? "CellMenu" : "CellInfo");
        layer.DismissOnPointerExit = context;
        var title = !context ? SceneText("choose_examine") : multiple ? SceneText("multiple") : first.Title;
        var panel = InspectPanel(context, title, multiple ? SpdUiAtlas.GetIcon(SpdIconType.Info) : first.Icon,
            multiple ? null : first.Mob);
        if (context)
        {
            var verb = SceneText(first.ActionKey);
            AddChoice("CellPrimary", multiple ? $"{verb} {first.Title}" : verb, () =>
            {
                if (first.ActionKey != "cancel") OnCanvasCellClicked(cell);
            });
        }
        else
        {
            // 横屏按实际字体给短提示留出一行，长译文和窄屏仍可换行。
            var prompt = panel.GetNode<RichTextLabel>("Body/Description");
            prompt.Text = SceneText("multiple_examine");
            void SizeChoices()
            {
                var space = layer.Surface.Size;
                var width = 120f;
                if (space.X > space.Y)
                {
                    var font = prompt.GetThemeFont("normal_font");
                    var size = prompt.GetThemeFontSize("normal_font_size");
                    width = Math.Clamp(MathF.Ceiling(font.GetStringSize(prompt.Text, fontSize: size).X) + 2, 144, 200);
                }
                panel.CustomMinimumSize = new(Math.Min(width + 12, space.X - 12), 0);
            }
            layer.Resized += SizeChoices;
            prompt.ThemeChanged += SizeChoices;
            SizeChoices();
            panel.GetNode<VBoxContainer>("Body").AddThemeConstantOverride("separation", 4);
            panel.GetNode<VBoxContainer>("Body/Actions").AddThemeConstantOverride("separation", 2);
        }

        int index = 0;
        foreach (var subject in subjects)
        {
            string label = context ? SceneText("examine") + (multiple ? $" {subject.Title}" : "") : subject.Title;
            AddChoice($"CellExamine{index++}", label, () => Examine(subject));
        }
        MountInspectPanel(layer, panel, context ? GetLocalMousePosition() : null);

        void AddChoice(string name, string caption, Action select)
        {
            var button = ItemScene("res://scenes/ui/component/dungeon/item_action.tscn").Instantiate<Button>();
            button.Name = name;
            button.Text = caption;
            button.CustomMinimumSize = new(0, context ? 12 : 18);
            if (context)
            {
                button.AddThemeFontSizeOverride("font_size", 6);
                button.AddThemeConstantOverride("outline_size", SpdTypography.Outline(6));
                foreach (string color in new[] { "font_color", "font_hover_color", "font_pressed_color" })
                    button.AddThemeColorOverride(color, SpdUiAtlas.TitleGold);
            }
            button.Pressed += () =>
            {
                if (!IsInstanceValid(layer) || !layer.IsVisibleInTree() || layer.IsQueuedForDeletion()) return;
                layer.Close();
                // 先让旧菜单退出输入链，再核对会话、投影和上层弹窗。
                if (!Current()) return;
                SpdUiAudio.PlayClick(this);
                select();
            };
            panel.GetNode<VBoxContainer>("Body/Actions").AddChild(button);
        }

        void Examine(CellSubject subject)
        {
            if (subject.ActionKey == "cancel")
            {
                OpenHudHero();
                return;
            }
            var details = InspectPanel(false, subject.Title, subject.Icon, subject.Mob);
            TintItemTitle(details.GetNode<Label>("Body/Header/Title"), subject.ItemLevel);
            var text = details.GetNode<RichTextLabel>("Body/Description");
            if (subject.Item != null)
                details.GetNode<TextureRect>("Body/Header/Icon").StretchMode = TextureRect.StretchModeEnum.KeepCentered;
            StyleItemDescription(text);
            string note = subject.Item == null ? "" : NotePrefix(snap.Hero.NoteFor(subject.Item));
            text.Text = note + SpdUiAtlas.FormatSpdMarkupToBbcode(subject.Description);
            if (subject.Mob is { } mob)
            {
                var header = details.GetNode<Control>("Body/Header");
                var track = MenuWidgets.Put(header.GetNode<Label>("Title"), new ColorRect
                {
                    MouseFilter = MouseFilterEnum.Ignore, Color = new Color("aa0000")
                }, 0, 0, 0, 0);
                track.AnchorRight = track.AnchorTop = track.AnchorBottom = 1;
                track.OffsetTop = -2;
                var hp = new ColorRect { MouseFilter = MouseFilterEnum.Ignore, Color = new Color("00ee00") };
                track.AddChild(hp);
                hp.AnchorRight = Math.Clamp((float)mob.Hp / Math.Max(1, mob.MaxHp), 0, 1);
                hp.AnchorBottom = 1;
            }
            MountInspectPanel(MenuLayer.Open(this, "CellInfo"), details, null, text);
        }
    }

    private static PanelContainer InspectPanel(bool context, string title, Texture2D icon, MobSnapshot? mob)
    {
        string template = context ? "item_context" : "item_detail";
        var panel = ItemScene($"res://scenes/ui/panel/dungeon/{template}.tscn").Instantiate<PanelContainer>();
        panel.GetNode<Control>("Body/Header/Journal").Hide();
        var image = panel.GetNode<TextureRect>("Body/Header/Icon");
        image.Texture = icon;
        image.Modulate = new Color(Colors.White, ActorArt.Opacity(mob));
        panel.GetNode<Label>("Body/Header/Title").Text = title;
        return panel;
    }

    private static void MountInspectPanel(MenuLayer layer, PanelContainer panel, Vector2? pointer,
        RichTextLabel? description = null)
    {
        float? width = null;
        void Place()
        {
            if (description != null) FitDescription(layer.Surface.Size, panel, description, width);
            var space = layer.Surface.Size - panel.Size;
            var origin = pointer is { } mouse ? mouse / layer.Surface.Scale - Vector2.One * 3 : space / 2;
            panel.Position = origin.Clamp(Vector2.Zero, space.Max(Vector2.Zero)).Round();
        }
        panel.MinimumSizeChanged += panel.ResetSize;
        panel.Resized += Place;
        layer.Resized += Place;
        layer.Mount(panel);
        // WndInfoCell 与 WndTitledMessage 都从 120 逻辑像素的正文宽度起步。
        if (description != null) width = ItemDescriptionWidth(description);
        Place();
    }

    private IEnumerable<CellSubject> CellSubjects(DungeonViewSnapshot snap, int cell)
    {
        bool hasObject = false;
        if (snap.Visible[cell] && snap.VisibleMobs.FirstOrDefault(m => m.Cell == cell && m.Hp > 0) is { } mob
            && (mob.Buffs.IsDefaultOrEmpty || !mob.Buffs.Any(b => b.Kind == BuffKind.Invisibility)))
        {
            yield return mob.IsHiddenMimic ? DescribeDisguise(mob, snap.Hero) : DescribeMob(mob, snap.Hero);
            hasObject = true;
        }

        if (!snap.KnownHeaps.IsDefaultOrEmpty && snap.KnownHeaps.FirstOrDefault(h => h.Cell == cell) is { } heap)
        {
            yield return DescribeHeap(heap);
            hasObject = true;
        }
        else if (snap.KnownItems.LastOrDefault(i => !i.Hidden && i.Cell == cell) is { } item)
        {
            string title = AdventureText.Item(item.DisplayNameZh);
            if (item.Details is { } detail)
            {
                title = MenuWidgets.TitleCase(ItemTitle(detail));
                if (detail.Quantity > 1) title += $" x{detail.Quantity}";
                // 地面投影在物品本名之后另外标明页码、点燃及引信状态。
                if (item.DisplayNameZh.StartsWith(detail.DisplayNameZh, StringComparison.Ordinal))
                    title += item.DisplayNameZh[detail.DisplayNameZh.Length..];
            }
            yield return new(title, SpdUiAtlas.GetItemSprite(item.SpriteRect), "pick_up", GroundDescription(snap, item),
                ItemLevel: item.Identified ? item.Level : 0, Item: item.Details);
            hasObject = true;
        }

        if (!snap.KnownPlants.IsDefaultOrEmpty && snap.KnownPlants.FirstOrDefault(p => p.Cell == cell) is { } plant)
        {
            var key = $"plants.{plant.Kind.ToString().ToLowerInvariant()}";
            yield return new(Local(key + ".name", plant.NameZh), Feature(PlantCatalog.GetAtlasTileCoords(plant.Kind)),
                "trample", Local(key + ".desc", MenuWidgets.T("windows.wndinfocell.nothing")));
            hasObject = true;
        }

        if (snap.Hero.Cell == cell)
        {
            yield return new(snap.Hero.NameZh, _avatarRect.Texture, "cancel", "");
            hasObject = true;
        }

        if (!snap.KnownTraps.IsDefaultOrEmpty && snap.KnownTraps.FirstOrDefault(t => t.Cell == cell) is { } trap)
        {
            var key = trap.Kind == TrapKind.ToxicVent ? "levels.rooms.special.toxicgasroom$toxicvent"
                : $"levels.traps.{trap.Kind.ToString().ToLowerInvariant()}trap";
            var description = Local(key + ".desc", TrapCatalog.Get(trap.Kind).DescriptionZh);
            if (!trap.Active && trap.Kind != TrapKind.ToxicVent) description = MenuWidgets.T("windows.wndinfotrap.inactive") + "\n\n" + description;
            yield return new(Local(key + ".name", trap.NameZh), Feature(TrapCatalog.GetAtlasTileCoords(trap.Kind, trap.Active)),
                "interact", description);
            hasObject = true;
        }

        if (!hasObject) yield return DescribeTerrain(snap, cell);
    }

    private static Texture2D Feature((int Col, int Row) tile) => SpdUiAtlas.CreateAtlas(
        GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "terrain_features.png"), tile.Col * 16, tile.Row * 16, 16, 16);

    private static string Local(string key, string fallback) =>
        MenuWidgets.Table(key.Split('.')[0]).TryGetValue(key, out var text) && !text.Contains('%') ? text : fallback;

    private static CellSubject DescribeDisguise(MobSnapshot mob, HeroSnapshot hero)
    {
        var portrait = ActorArt.Mob(mob, hero).Load().GetFrameTexture(mob.Stealthy ? "advanced_hiding" : "hiding", 0);
        if (mob.Variant == MobVariant.EbonyMimic)
            return new(MenuWidgets.T("actors.mobs.ebonymimic.hidden_name"), portrait, "interact",
                MenuWidgets.T("actors.mobs.ebonymimic.hidden_desc"), mob);

        var key = mob.Variant == MobVariant.CrystalMimic ? "items.heap.crystal_chest"
            : mob.Kind == MobKind.GoldenMimic ? "items.heap.locked_chest" : "items.heap.chest";
        string title = MenuWidgets.T(key);
        string description = mob.Variant == MobVariant.CrystalMimic
            ? CrystalChestDescription(mob.CrystalHint) : MenuWidgets.T(key + "_desc");
        if (!mob.Stealthy) description += "\n\n" + MenuWidgets.T("actors.mobs.mimic.hidden_hint");
        return new(title, portrait, "interact", description, mob);
    }

    private static CellSubject DescribeMob(MobSnapshot mob, HeroSnapshot hero)
    {
        if (mob.Kind == MobKind.Ward)
        {
            const string ward = "items.wands.wandofwarding$ward.";
            var tier = Math.Clamp(mob.WardTier, 1, 6);
            var (min, max) = WandAndRingRules.ComputeWandDamageRange(ItemDefinitionId.WandWarding, mob.WardLevel);
            var desc = HeroEffectText.Format(MenuWidgets.T(ward + "desc_" + tier), min, max, tier);
            return new(MenuWidgets.T(ward + "name_" + tier), MobPortrait(mob, hero), "interact", desc, mob);
        }
        if (mob.Statue is { } statue)
        {
            var prefix = statue.ArmorId == null ? "actors.mobs.statue." : "actors.mobs.armoredstatue.";
            var weapon = EquipmentName(statue.WeaponId, EquipmentModifierKey(statue.Enchantment, false));
            var gear = statue.ArmorId is { } armor
                ? HeroEffectText.Format(MenuWidgets.T(prefix + "desc_arm_wep"), weapon,
                    EquipmentName(armor, EquipmentModifierKey(statue.Glyph, true)))
                : HeroEffectText.Format(MenuWidgets.T(prefix + "desc_weapon"), weapon);
            return new(MenuWidgets.T(prefix + "name"), MobPortrait(mob, hero), "attack",
                MenuWidgets.T(prefix + "desc") + "\n\n" + gear, mob);
        }
        var key = mob.Kind switch
        {
            MobKind.SadGhost => "actors.mobs.npcs.ghost",
            MobKind.RatKing => "actors.mobs.npcs.ratking",
            MobKind.Sentry => "levels.rooms.special.sentryroom$sentry",
            _ => $"actors.mobs.{mob.Kind.ToString().ToLowerInvariant()}"
        };
        if (mob.Variant != MobVariant.None) key = $"actors.mobs.{mob.Variant.ToString().ToLowerInvariant()}";
        return new(Local(key + ".name", mob.NameZh), MobPortrait(mob, hero), IsContextEnemy(mob) ? "attack" : "interact",
            Local(key + ".desc", MenuWidgets.T("windows.wndinfocell.nothing")), mob);
    }

    private static Texture2D MobPortrait(MobSnapshot mob, HeroSnapshot? hero) =>
        ActorArt.Mob(mob, hero).Load().GetFrameTexture("idle", 0);

    private static string CrystalChestDescription(ItemCategory? hint) => hint is { } category
        ? MenuWidgets.T("items.heap.crystal_chest_desc").Replace("%s", MenuWidgets.T("items.heap." + ActorStem(category)))
        : MenuWidgets.T("items.heap.locked_chest_desc");

    private static CellSubject DescribeHeap(GroundHeapSnapshot heap)
    {
        var key = "items.heap." + ActorStem(heap.Kind);
        var description = heap.Kind == GroundHeapKind.CrystalChest
            ? CrystalChestDescription(heap.CrystalHint) : Local(key + "_desc", MenuWidgets.T("items.heap.chest_desc"));
        return new(Local(key, heap.NameZh), SpdUiAtlas.GetItemSprite(GroundHeapCatalog.GetSpriteRect(heap.Kind)),
            "interact", description);
    }

    private static string GroundDescription(DungeonViewSnapshot snap, GroundItemSnapshot item)
    {
        if (item.Details is { } detail) return ItemMarkup(snap, detail, item.IsLit);
        var definition = ItemCatalog.Get(item.DefinitionId);
        if (!definition.UsesAppearanceTable || !snap.IdentificationCatalog.IsDefaultOrEmpty &&
            snap.IdentificationCatalog.Any(i => i.DefinitionId == item.DefinitionId && i.IsKnown))
            return MenuWidgets.Table("items").GetValueOrDefault(KnownItemKey(item.DefinitionId, definition.Category) + ".desc", definition.DescriptionZh);
        return UnknownDescription(definition.Category, definition.DescriptionZh);
    }

    private static string UnknownDescription(ItemCategory category, string fallback) =>
        category switch
        {
            ItemCategory.Potion => MenuWidgets.T("items.potions.potion.unknown_desc"),
            ItemCategory.Ring => MenuWidgets.T("items.rings.ring.unknown_desc"),
            ItemCategory.Scroll => MenuWidgets.T("items.scrolls.scroll.unknown_desc"),
            _ => fallback
        };

    private static CellSubject DescribeTerrain(DungeonViewSnapshot snap, int cell)
    {
        var terrain = snap.Terrain[cell];
        string key = terrain switch
        {
            TerrainType.SecretDoor or TerrainType.WallDeco => "wall",
            TerrainType.SecretTrap or TerrainType.Trap or TerrainType.Empty or TerrainType.EmptySp
                or TerrainType.EmptyDeco or TerrainType.CustomDecoEmpty => "floor",
            TerrainType.Door => "closed_door",
            TerrainType.HeroLockedDoor => "locked_door",
            TerrainType.EntranceSp => "entrance",
            TerrainType.StatueSp => "statue",
            TerrainType.CustomDecoWater => "water",
            _ => ActorStem(terrain)
        };
        string name = key == "entrance" ? "entrace" : key;
        string detail = terrain == TerrainType.EmptyDeco ? "empty_deco" : key;
        var levels = MenuWidgets.Table("levels");
        string Read(string suffix, string fallback) => levels.GetValueOrDefault("levels.sewerlevel." + suffix,
            levels.GetValueOrDefault("levels.level." + suffix, fallback));
        var tile = DungeonTileSheetRules.ResolveFlatTile(snap.Size, snap.Terrain.AsSpan(), snap.TileVariance.AsSpan(), cell, snap.Depth);
        var (x, y) = DungeonTileSheetRules.IndexToAtlasCoords(tile == DungeonTileSheetRules.NullTile ? DungeonTileSheetRules.Floor : tile);
        var icon = key == "water" ? SpdUiAtlas.CreateAtlas(GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "water0.png"), 0, 0, 16, 16)
            : SpdUiAtlas.CreateAtlas(GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "tiles_sewers.png"), x * 16, y * 16, 16, 16);
        string title = Read(name + "_name", levels["levels.level.default_name"]);
        var description = Read(detail + "_desc", "");
        void Decor(string prefix, string sheet, int frame)
        {
            title = levels[prefix + "name"];
            description = levels[prefix + "desc"];
            icon = SpdUiAtlas.CreateAtlas(GD.Load<Texture2D>(SpdUiAtlas.EnvironmentRoot + "custom_tiles/" + sheet + ".png"),
                frame * 16, 0, 16, 16);
        }
        if (snap.DistantWellCell == cell)
            Decor("levels.rooms.special.weakfloorroom$hiddenwell.", "weak_floor", snap.Depth / 5);
        else if (!snap.KnownRoomFeatures.IsDefaultOrEmpty && snap.KnownRoomFeatures.FirstOrDefault(t => t.Cell == cell)
                 is { Style: SewerRoomStyle.RatKing } room)
        {
            const string rat = "levels.rooms.secret.ratkingroom$ratkingroomdeco.";
            if (terrain == TerrainType.CustomDeco) Decor(rat + "statue_", "rat_king_room", 4);
            else if (room is { X: 2, Y: 2 }) Decor(rat + "pillow_", "rat_king_room", 3);
            else if (room is { X: >= 1 and <= 3, Y: >= 1 and <= 3 })
            {
                title = levels["tiles.custom.carpet.name"];
                description = levels["tiles.custom.carpet.desc"];
            }
        }
        foreach (var (position, field) in DungeonField.Visible(snap))
        {
            if (position != cell || field.DescriptionKey.Length == 0) continue;
            if (description.Length > 0) description += "\n\n";
            description += MenuWidgets.T(field.DescriptionKey);
        }
        return new(title, icon, "go_here",
            description.Length == 0 ? MenuWidgets.T("windows.wndinfocell.nothing") : description);
    }
}
