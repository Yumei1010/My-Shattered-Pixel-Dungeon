using MyShatteredPixelDungeon.global;
using Microsoft.Extensions.Logging;
using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon.query;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.items;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public partial class DungeonPage
{
    // 只保留材料的实例号，结算后的数量、名称和储能重新取自事件快照。
    private sealed record AlchemyReturn(long Session, long Sequence, int Pot, int[] Slots);
    private AlchemyReturn? _alchemyReturn;

    private static bool AtAlchemyPot(DungeonViewSnapshot snap, int cell) =>
        snap.Size.IsInteriorCell(cell) && snap.Visible[cell] && snap.Terrain[cell] == TerrainType.Alchemy &&
        snap.Size.ChebyshevDistance(snap.Hero.Cell, cell) == 1;

    private bool TryOpenAlchemyPot(DungeonViewSnapshot snap, int cell)
    {
        if (!AtAlchemyPot(snap, cell)) return false;
        OpenAlchemy(snap, cell, []);
        return true;
    }

    private bool TryResumeAlchemy(DungeonViewSnapshot snap)
    {
        var pending = _alchemyReturn;
        _alchemyReturn = null;
        if (pending != null && (pending.Session != _viewSession.SessionToken ||
            pending.Sequence != snap.Hero.Alchemy.Sequence)) pending = null;
        int pot = pending is { Pot: >= 0 } && AtAlchemyPot(snap, pending.Pot) ? pending.Pot : -1;
        if (snap.Hero.Alchemy.Choice is { } paid)
        {
            // 已付费后不能离开，Esc 只重显同一批候选。
            _alchemyReturn = pending;
            OpenTrinketChoice(snap, paid, pot);
            return true;
        }

        if (snap.Hero.ToolkitId == 0 && pot < 0) return false;
        ItemSnapshot[] slots = pending == null ? [] :
            [.. pending.Slots.Select(id => snap.Hero.Backpack.FirstOrDefault(i => i.ItemId == id)).OfType<ItemSnapshot>()];
        if (snap.Hero.ToolkitId > 0) OpenToolkit(snap, slots);
        else OpenAlchemy(snap, pot, slots);
        return true;
    }

    private void SubmitAlchemy(HeroIntent intent, int pot, ItemSnapshot[]? materials = null)
    {
        DispatchHeroIntent(intent);
        if (HasPendingIntentRequest)
            _alchemyReturn = new(_viewSession.SessionToken, intent.AlchemySequence + 1, pot,
                intent.Kind == HeroIntentKind.EnergizeItem && materials != null
                    ? [.. materials.Select(m => m.ItemId)] : []);
    }

    private void OpenTrinketChoice(DungeonViewSnapshot snap, TrinketChoice choice, int pot)
    {
        CancelAutoWalk();
        CancelAimingMode();
        var modal = SpdChromeWindow.Create("选择饰品", SpdIconType.Info, width: 460);
        modal.Name = "TrinketChoice";
        ArtifactHint(modal, "已经支付能量。选择一件饰品后才能继续。");
        foreach (var (index, id) in choice.Options.Index())
        {
            var def = ItemCatalog.Get(id);
            var button = AlchemyButton(modal, snap, modal.Body, $"Trinket{index}", def.NameZh, () =>
            {
                var confirm = SpdChromeWindow.Create(def.NameZh, SpdIconType.Info, width: 460);
                ArtifactHint(confirm, def.DescriptionZh);
                AddSnapshotChoice(confirm, snap, "ConfirmTrinket", "选择", () =>
                {
                    if (modal.IsQueuedForDeletion()) return;
                    modal.Close();
                    SubmitAlchemy(HeroIntent.ChooseTrinket(snap.Hero.Alchemy.Sequence, choice.Catalyst, index), pot);
                });
                AddSnapshotChoice(confirm, snap, "BackToTrinkets", "返回", null);
                AddChild(confirm);
            }, def.SpriteRect);
            button.TooltipText = def.DescriptionZh;
        }
        AddChild(modal);
    }

    private Button AlchemyButton(SpdChromeWindow modal, DungeonViewSnapshot snap, Control parent, string key,
        string caption, Action activate, ItemSpriteRect? sprite = null, bool enabled = true)
    {
        var button = SpdUiAtlas.CreateStyledButton(caption, fontSize: 15, chromeScale: 2,
            textColor: enabled ? SpdUiAtlas.BodyWhite : SpdUiAtlas.DimGrey);
        button.Name = key;
        button.CustomMinimumSize = new Vector2(0, 42);
        button.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        button.Disabled = !enabled;
        if (sprite is { Width: > 0 } icon)
        {
            var box = button.GetChild<HBoxContainer>(0);
            var glyph = new TextureRect
            {
                Texture = SpdUiAtlas.GetItemSprite(icon), CustomMinimumSize = new Vector2(28, 28),
                ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize, StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
                MouseFilter = MouseFilterEnum.Ignore
            };
            box.AddChild(glyph);
            box.MoveChild(glyph, 0);
        }
        button.Pressed += () =>
        {
            if (!enabled || modal.IsQueuedForDeletion() || HasPendingIntentRequest) return;
            if (!ReferenceEquals(snap, _latestSnapshot)) { modal.Close(); return; }
            SpdUiAudio.PlayClick(this);
            activate();
        };
        parent.AddChild(button);
        return button;
    }

    private void OpenAlchemy(DungeonViewSnapshot snap, int pot, ItemSnapshot[] materials)
    {
        CancelAutoWalk();
        CancelAimingMode();
        var hero = snap.Hero;
        var kit = hero.ToolkitId > 0 ? OwnedItem(hero, hero.ToolkitId) : null;
        var modal = SpdChromeWindow.Create(kit?.DisplayNameZh ?? "炼金釜", SpdIconType.Info, width: 580);
        modal.Name = kit != null ? "ToolkitEnergy" : "AlchemyPot";
        var energy = SpdUiAtlas.CreatePixelLabel($"炼金能量 {hero.AlchemyEnergy}" +
            (kit == null ? "" : $"     工具箱储能 {kit.CurCharges}（优先使用）"), 17, SpdUiAtlas.TitleGold);
        energy.Name = "AlchemyEnergy";
        modal.Body.AddChild(energy);
        bool replacing = false;
        modal.Closed += () =>
        {
            if (kit != null && !replacing && ReferenceEquals(snap, _latestSnapshot))
                DispatchHeroIntent(HeroIntent.CancelAlchemy(hero.Alchemy.Sequence));
        };
        void Replace(Action next)
        {
            if (modal.IsQueuedForDeletion() || !ReferenceEquals(snap, _latestSnapshot)) return;
            replacing = true;
            modal.Close();
            next();
        }
        void Submit(HeroIntent intent) => Replace(() => SubmitAlchemy(intent, pot, materials));
        void Edit(ItemSnapshot[] slots) => Replace(() => OpenAlchemy(snap, pot, slots));

        var row = new HBoxContainer();
        modal.Body.AddChild(row);
        for (int i = 0; i < 3; i++)
        {
            int slot = i;
            var item = materials.ElementAtOrDefault(slot);
            var button = AlchemyButton(modal, snap, row, $"Ingredient{slot}", item == null ? "＋" : "移除", () =>
            {
                if (item != null) Edit([.. materials.Where((_, n) => n != slot)]);
                else OpenIngredientPicker(snap, materials, selected => Edit([.. materials, selected]));
            }, item?.SpriteRect);
            button.TooltipText = item?.DisplayNameZh ?? "选择材料";
        }

        var controls = new HBoxContainer();
        modal.Body.AddChild(controls);
        AlchemyButton(modal, snap, controls, "EnergizeItem", "转化为能量", () =>
            OpenEnergyPicker(snap, materials, (item, count) =>
                Submit(HeroIntent.Energize(hero.Alchemy.Sequence, item.ItemId, count, pot))));
        AlchemyButton(modal, snap, controls, "ClearIngredients", "清空", () => Edit([]), enabled: materials.Length > 0);
        AlchemyButton(modal, snap, controls, "CloseToolkit", kit == null ? "离开" : "收起", modal.Close);
        AddChild(modal);
        if (materials.Length == 0)
        {
            ArtifactHint(modal, "点击 ＋ 放入一至三份材料，点击已放入的材料将其移除。");
            return;
        }

        var ids = materials.Select(m => m.ItemId).ToArray();
        int first = ids[0], second = ids.ElementAtOrDefault(1), third = ids.ElementAtOrDefault(2);
        PreviewRecipes(modal, snap, first, second, third, preview =>
        {
            if (preview.Recipes.IsEmpty) ArtifactHint(modal, "材料不足或无法组合，请添加或更换材料。");
            foreach (var offer in preview.Recipes)
            {
                var product = offer.Product == null ? null : ItemCatalog.Get(offer.Product);
                string title = offer.Recipe switch
                {
                    "upgrade_trinket" => $"升级 {product!.NameZh} +{materials[0].Level + 1}",
                    "trinket_catalyst" => "选择饰品",
                    "seed_to_potion" => "药剂",
                    "scroll_to_stone" when product == null => "未知符石",
                    "scroll_to_exotic" when product == null => "未知秘卷",
                    "potion_to_exotic" when product == null => "未知合剂",
                    _ => product?.NameZh ?? "未知产物"
                };
                bool enough = offer.Energy - (kit?.CurCharges ?? 0) <= hero.AlchemyEnergy;
                string quantity = offer.Quantity == 1 ? "" : offer.Quantity == 0 ? " × ?" : $" × {offer.Quantity}";
                string cost = offer.Units > 1 ? $"消耗 {offer.Units} 件 · " : "";
                string caption = $"{title}{quantity}    {cost}{offer.Energy} 能量" + (enough ? "" : "（不足）");
                AlchemyButton(modal, snap, modal.Body, "Brew_" + offer.Recipe, caption,
                    () => Submit(HeroIntent.Brew(preview.Sequence, offer.Recipe, first, second, third, pot)),
                    product?.SpriteRect, enough).TooltipText = product?.DescriptionZh ?? title;
            }
        });
    }

    private static int AvailableUnits(ItemSnapshot item, ItemSnapshot[] materials)
    {
        int used = materials.Count(m => m.ItemId == item.ItemId);
        if (used > 0 && (item.Category == ItemCategory.MissileWeapon || item.DefinitionId == ItemDefinitionId.LiquidMetal))
            return 0;
        return item.Quantity - used;
    }

    private void OpenIngredientPicker(DungeonViewSnapshot snap, ItemSnapshot[] materials, Action<ItemSnapshot> select)
    {
        var picker = SpdChromeWindow.Create("选择材料", SpdIconType.Info, width: 500);
        picker.Name = "AlchemyPicker";
        foreach (var item in snap.Hero.Backpack)
        {
            if (item.Category == ItemCategory.Bag) continue;
            int available = AvailableUnits(item, materials);
            bool suitable = !item.Equippable && item.Category != ItemCategory.SpiritBow &&
                            (item.Category != ItemCategory.MissileWeapon || item.Upgradable);
            AlchemyButton(picker, snap, picker.Body, $"Material{item.ItemId}",
                $"{item.DisplayNameZh}    可用 {available}", () => { picker.Close(); select(item); },
                item.SpriteRect, suitable && !item.Cursed && available > 0);
        }
        AddSnapshotChoice(picker, snap, "BackToAlchemy", "返回", null);
        AddChild(picker);
    }

    private void OpenEnergyPicker(DungeonViewSnapshot snap, ItemSnapshot[] materials, Action<ItemSnapshot, int> convert)
    {
        var picker = SpdChromeWindow.Create("转化为能量", SpdIconType.Info, width: 500);
        picker.Name = "EnergyPicker";
        foreach (var item in snap.Hero.Backpack)
        {
            int available = AvailableUnits(item, materials);
            // 能量规则只取物品类型和堆数，不构造带随机初始状态的法器。
            var input = new ItemInstance { ItemId = item.ItemId, DefinitionId = item.DefinitionId, Quantity = item.Quantity };
            var options = new[] { 1, item.Quantity }.Distinct().Where(n => n <= available)
                .Select(n => (Count: n, Energy: AlchemyEnergy.Value(input, n))).Where(o => o.Energy > 0).ToArray();
            if (options.Length == 0) continue;
            AlchemyButton(picker, snap, picker.Body, $"EnergySource{item.ItemId}", item.DisplayNameZh, () =>
            {
                var confirm = SpdChromeWindow.Create(item.DisplayNameZh, SpdIconType.Info, width: 480);
                if (item.Category == ItemCategory.Trinket)
                    ArtifactHint(confirm, "转化后将永久失去这件饰品和它的效果。");
                ArtifactHint(confirm, item.DescriptionZh);
                foreach (var (count, value) in options)
                    AddSnapshotChoice(confirm, snap, $"Energize{item.ItemId}_{count}", $"转化 {count} 件 → {value} 能量",
                        () => { picker.Close(); convert(item, count); });
                AddSnapshotChoice(confirm, snap, "CancelEnergy", "取消", null);
                AddChild(confirm);
            }, item.SpriteRect);
        }
        if (picker.Body.GetChildCount() == 0) ArtifactHint(picker, "没有可用的物品。");
        AddSnapshotChoice(picker, snap, "BackToAlchemy", "返回", null);
        AddChild(picker);
    }

    // 每次更改材料都替换窗口。窗口实例同时标识本次预览，旧请求不能覆盖新槽位。
    private async void PreviewRecipes(SpdChromeWindow modal, DungeonViewSnapshot snap, int first, int second,
        int third, Action<AlchemyPreview> show)
    {
        if (_activeRunId is not { } run) return;
        var session = _viewSession.SessionToken;
        var logger = GameEntryPoint.Architecture.Logger<DungeonPage>();
        AlchemyPreview? result = null;
        try
        {
            result = await GameEntryPoint.Architecture.Requests.SendAsync(new GetAlchemyRecipesQuery(run, first, second, third)).ConfigureAwait(false);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Failed to preview alchemy recipes.");
        }
        Callable.From(() =>
        {
            if (!IsSessionCallbackValid(session) || !IsInstanceValid(modal) || modal.IsQueuedForDeletion() ||
                !modal.IsInsideTree() || !ReferenceEquals(snap, _latestSnapshot)) return;
            if (result?.Sequence != snap.Hero.Alchemy.Sequence)
                ArtifactHint(modal, "无法获取配方，请重新选择材料。");
            else show(result);
        }).CallDeferred();
    }
}
