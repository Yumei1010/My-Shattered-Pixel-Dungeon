// SPD 4.0.3 (0fbf411d), GameLog and GLog. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya, Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.cqrs.persistence;
using MyShatteredPixelDungeon.scripts.presentation;
using MyShatteredPixelDungeon.scripts.world.generation;
using MyShatteredPixelDungeon.scripts.world.items;
using static MyShatteredPixelDungeon.scripts.presentation.MessageTone;
using static MyShatteredPixelDungeon.scripts.ui.spd.MenuWidgets;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class AdventureText
{
    public static IEnumerable<AdventureLine> Read(DungeonViewSnapshot snap, int start = 0, bool hud = false)
    {
        for (int i = start; i < snap.RecentLogs.Length; i++)
        {
            // 旧档的原文和结构化物品名都可能带有旧前缀。只处理物品名，保留鉴定提示。
            string text = snap.RecentLogs[i].Replace("拾取了 _未鉴定", "拾取了 _", StringComparison.Ordinal);
            var detail = snap.LogMessages.IsDefault ? null : snap.LogMessages[i];
            // 旧档只保存原文。仅识别无歧义的固定句，不从旧文本反推物品身份。
            detail ??= text switch
            {
                "_你降入了地牢的第1层。_" => new(AdventureAction.Descend, Amount: 1),
                "_【冒险家指南】_ 已记入日志。" => new(AdventureAction.Journal, ItemDefinitionId.Guidebook),
                "你在周围仔细搜索，没有发现隐藏机关。" => new(AdventureAction.Search),
                _ => null
            };
            // 逐击数值由角色飘字承担。完整战斗过程仍可在人物页查阅。
            if (hud && detail?.Action is AdventureAction.HistoryOnly or AdventureAction.Miss or AdventureAction.Hit
                or AdventureAction.Surprise or AdventureAction.Throw or AdventureAction.ThrowMiss
                or AdventureAction.Dodge or AdventureAction.Wounded or AdventureAction.Ankh) continue;
            if (detail is { Action: AdventureAction.Descend or AdventureAction.Return or AdventureAction.Resurrected })
            {
                foreach (var line in Arrival(detail)) yield return line;
            }
            else yield return detail == null ? new(EquipmentText(text), NewLine: true) : Format(detail, text);
        }
    }

    internal static string FeelingDescription(SewerFeeling feeling) =>
        T($"levels.level$feeling.{feeling.ToString().ToLowerInvariant()}_desc");

    internal static IEnumerable<AdventureLine> Arrival(AdventureMessage message)
    {
        string verb = message.Action switch
        {
            AdventureAction.Descend => "descend",
            AdventureAction.Resurrected => "resurrect",
            _ => "return"
        };
        yield return new(T("scenes.gamescene." + verb).Replace("%d", message.Amount.ToString()), Highlight, true);
        var feeling = (SewerFeeling)message.Extra;
        if (feeling != SewerFeeling.Normal && Enum.IsDefined(feeling))
            yield return new(FeelingDescription(feeling), Warning, true);
    }

    public static string PickedUp(string name)
    {
        string line = T("actors.hero.hero.you_now_have").Replace("%s", name);
        return line.Length == 0 ? line : char.ToUpperInvariant(line[0]) + line[1..];
    }

    // 未鉴定物品只翻译拾取时已显示的名字，保留当时的数量和等级。
    private static IEnumerable<KeyValuePair<string, string>> AppearanceNames(
        IReadOnlyList<AppearanceDescriptor> appearances, string prefix) =>
        appearances.Select(a => new KeyValuePair<string, string>(prefix + a.LabelId.ToLowerInvariant(), a.UnidentifiedNameZh));

    private static readonly Lazy<KeyValuePair<string, string>[]> ItemNames = new(() =>
        Table("items", "zhs").Where(kv => kv.Key.EndsWith(".name", StringComparison.Ordinal) && kv.Value.Length > 0)
            .Concat(AppearanceNames(RunIdentificationTable.PotionAppearances, "items.potions.potion."))
            .Concat(AppearanceNames(RunIdentificationTable.ScrollAppearances, "items.scrolls.scroll."))
            .Concat(AppearanceNames(RunIdentificationTable.PotionAppearances, "items.potions.exotic.exoticpotion.")
                .Select(a => KeyValuePair.Create(a.Key, a.Value.Replace("药剂", "合剂"))))
            .Concat(AppearanceNames(RunIdentificationTable.ScrollAppearances, "items.scrolls.exotic.exoticscroll.")
                .Select(a => KeyValuePair.Create(a.Key, a.Value.Replace("卷轴", "秘卷"))))
            .Concat(AppearanceNames(RunIdentificationTable.RingAppearances, "items.rings.ring."))
            .OrderByDescending(kv => kv.Value.Length).ToArray());

    private static readonly string[] AlternateItemNames = [ItemDefinitionId.ThrowingStone, ItemDefinitionId.MysteryMeat];

    internal static string Item(string name)
    {
        const string legacyPrefix = "未鉴定";
        if (name.StartsWith(legacyPrefix, StringComparison.Ordinal)) name = name[legacyPrefix.Length..];
        if (name.Length == 0) return name;
        bool Matches(string value) => name.StartsWith(value, StringComparison.Ordinal) &&
            (value.Length == name.Length || name[value.Length] is ' ' or '+' or '-' or '×');

        // 投掷石、神秘生肉的旧存档与拾取投影使用目录名，三语界面都沿用物品窗词条。
        foreach (string id in AlternateItemNames)
        {
            string label = ItemCatalog.Get(id).NameZh;
            if (Matches(label)) return T(DungeonPage.ItemKey(id) + ".name") + name[label.Length..];
        }
        if (Language == "zhs") return name;
        foreach (var (key, value) in ItemNames.Value)
            if (Matches(value) && Table("items").TryGetValue(key, out var label))
                return label + name[value.Length..];
        return name;
    }

    // 穿戴记录只存当时可见的名称。切换语言后仍沿用当时的外观、等级和诅咒提示。
    private static string EquipmentText(string text)
    {
        const string artifact = "你装备了 _";
        const string ring = "你佩戴了 _";
        const string end = "_。";
        const string curse = " 不好！它带有 _诅咒_，无法直接卸下！";
        if (Language == "zhs") return text;
        bool isRing = text.StartsWith(ring, StringComparison.Ordinal);
        if (!isRing && !text.StartsWith(artifact, StringComparison.Ordinal)) return text;

        bool cursed = text.EndsWith(end + curse, StringComparison.Ordinal);
        if (!cursed && !text.EndsWith(end, StringComparison.Ordinal)) return text;
        int start = isRing ? ring.Length : artifact.Length;
        int stop = text.Length - end.Length - (cursed ? curse.Length : 0);
        if (stop <= start) return text;
        string name = text[start..stop];
        if (name.Contains('_')) return text;
        bool marked = cursed && name.StartsWith("诅咒", StringComparison.Ordinal);
        string label = Item(marked ? name["诅咒".Length..] : name);
        if (marked) label = Local("", "詛咒", "cursed ") + label;
        string line = Local(text, $"你{(isRing ? "佩戴" : "裝備")}了 _{label}_。", $"You equip _{label}_.");
        if (!cursed) return line;
        return line + " " + T(isRing ? "items.rings.ring.equip_cursed" : "items.artifacts.artifact.equip_cursed");
    }

    private static AdventureLine Format(AdventureMessage message, string fallback)
    {
        var (action, subject, n, extra) = message;
        string name = subject ?? "";
        string Mob() => name switch
        {
            "RatKing" or "MirrorImage" or "Sheep" => T("actors.mobs.npcs." + name.ToLowerInvariant() + ".name"),
            "SadGhost" => T("actors.mobs.npcs.ghost.name"),
            "GhostHero" => T("items.artifacts.driedrose$ghosthero.name"),
            "EarthGuardian" => T("items.wands.wandoflivingearth$earthguardian.name"),
            "Ward" => T("items.wands.wandofwarding$ward.name_1"),
            "Lotus" => T("items.wands.wandofregrowth$lotus.name"),
            "NewbornFireElemental" => T("actors.mobs.elemental$newbornfireelemental.name"),
            "Sentry" => T("levels.rooms.special.sentryroom$sentry.name"),
            _ => Table("actors").GetValueOrDefault("actors.mobs." + name.ToLowerInvariant() + ".name", name)
        };
        string Guide() => T("items.journal." + (name switch
        {
            ItemDefinitionId.Guidebook => "guidebook",
            ItemDefinitionId.GuidePage => "guidepage",
            ItemDefinitionId.AlchemyPage => "alchemypage",
            ItemDefinitionId.RegionLorePageSewers => "regionlorepage$sewers",
            _ => "documentpage"
        }) + ".name");
        AdventureLine Yell(string speaker, string line)
        {
            string key = "actors.mobs." + speaker + ".";
            string title = T(key + "name");
            title = TitleCase(title);
            return new($"{title}: \"{T(key + line)}\"", Negative, true);
        }
        string Eat()
        {
            var food = ItemCatalog.All.FirstOrDefault(d => d.Category == ItemCategory.Food && d.NameZh == name);
            if (food == null) return fallback;
            var text = Table("items");
            return text.GetValueOrDefault(MenuLibrary.CatalogItemKey(food.Id) + ".eat_msg", text["items.food.food.eat_msg"]);
        }
        AdventureLine Badge()
        {
            string? id = MenuLibrary.BadgeIds.FirstOrDefault(pair => pair.Value == (PlayerBadges)n).Key;
            if (id == null) return new(fallback, Highlight, true);
            var table = Table("misc");
            string key = "badges$badge." + id;
            string title = table[key + ".title"];
            if (extra == 1) title += " (" + table[key + ".desc"] + ")";
            return new(table[extra == 1 ? "badges.new" : "badges.endorsed"].Replace("%s", title), Highlight, true);
        }
        return action switch
        {
            AdventureAction.Badge => Badge(),
            AdventureAction.ScrollIdentifiedItem => new(T("items.scrolls.scrollofidentify.it_is").Replace("%s", Item(name))),
            AdventureAction.UpgradeRemovedCurse => new(T("items.scrolls.scrollofupgrade.remove_curse"), Positive),
            AdventureAction.MaskUsed => new(T("items.tengusmask.used"), Positive),
            AdventureAction.UpgradeWeakenedCurse => new(T("items.scrolls.scrollofupgrade.weaken_curse"), Positive),
            AdventureAction.UpgradeLostHardening => new(T(name == "armor" ? "items.armor.armor.hardening_gone" : "items.weapon.weapon.hardening_gone"), Warning),
            AdventureAction.UpgradeLostModifier => new(T(name == "armor" ? "items.armor.armor.incompatible" : "items.weapon.weapon.incompatible"), Warning),
            AdventureAction.BeaconSet => new(T("items.spells.beaconofreturning.set")),
            AdventureAction.RingIdentified => new(T("items.rings.ring.identify"), Positive),
            AdventureAction.ShardIdentified => new(T("items.trinkets.shardofoblivion.identify"), Positive),
            AdventureAction.WandIdentified => new(T("items.wands.wand.identify"), Positive),
            AdventureAction.WandCurse => new(T("items.wands.wand.curse_discover").Replace("%s", Item(name)), Negative),
            AdventureAction.DrinkHealthWell => new(T("actors.blobs.waterofhealth.procced"), Positive),
            AdventureAction.DrinkAwarenessWell => new(T("actors.blobs.waterofawareness.procced"), Positive),
            AdventureAction.ChainsStronger => new(T("items.artifacts.etherealchains$chainsrecharge.levelup"), Positive),
            AdventureAction.CloakStronger => new(T("items.artifacts.cloakofshadows$cloakstealth.levelup"), Positive),
            AdventureAction.TalismanStronger => new(T("items.artifacts.talismanofforesight.levelup"), Positive),
            AdventureAction.KeyStronger => new(T("items.artifacts.skeletonkey.levelup"), Positive),
            AdventureAction.TomeStronger => new(T("items.artifacts.holytome.levelup"), Positive),
            AdventureAction.ArmbandStronger => new(T("items.artifacts.masterthievesarmband.level_up"), Positive),
            AdventureAction.HornStronger => new(T("items.artifacts.hornofplenty.levelup"), Positive),
            AdventureAction.HornMax => new(T("items.artifacts.hornofplenty.maxlevel"), Positive),
            AdventureAction.HornStored => new(T("items.artifacts.hornofplenty.feed")),
            AdventureAction.HornEat => new(T("items.artifacts.hornofplenty.eat")),
            AdventureAction.SandalsStronger => new(T("items.artifacts.sandalsofnature.levelup"), Positive),
            AdventureAction.SandalsFed => new(T("items.artifacts.sandalsofnature.absorb_seed")),
            AdventureAction.SpellbookInfused => new(T("items.artifacts.unstablespellbook.infuse_scroll")),
            AdventureAction.ChalicePrick => new(T("items.artifacts.chaliceofblood.onprick"), Warning),
            AdventureAction.ChaliceDeath => new(T("items.artifacts.chaliceofblood.ondeath"), Negative, true),
            AdventureAction.RoseMissing => new(T("items.artifacts.driedrose$petal.no_rose"), Warning),
            AdventureAction.RoseFull => new(T("items.artifacts.driedrose$petal.no_room")),
            AdventureAction.RoseStronger => new(T("items.artifacts.driedrose$petal.levelup")),
            AdventureAction.RoseMax => new(T("items.artifacts.driedrose$petal.maxlevel"), Positive),
            AdventureAction.HourglassMissing => new(T("items.artifacts.timekeepershourglass$sandbag.no_hourglass"), Warning),
            AdventureAction.HourglassStronger => new(T("items.artifacts.timekeepershourglass$sandbag.levelup")),
            AdventureAction.HourglassMax => new(T("items.artifacts.timekeepershourglass$sandbag.maxlevel"), Positive),
            AdventureAction.StoleItem => new(T("items.artifacts.masterthievesarmband.stole_item").Replace("%s", Item(name))),
            AdventureAction.StealFailed => new(T("items.artifacts.masterthievesarmband.failed_steal")),
            AdventureAction.NothingToSteal => new(T("items.artifacts.masterthievesarmband.no_steal"), Warning),
            AdventureAction.LockedChest => new(T("actors.hero.hero.locked_chest"), Warning, NewLine: true),
            AdventureAction.LungeNoTarget => new(T("items.weapon.melee.meleeweapon.ability_no_target"), Warning),
            AdventureAction.WardBadLocation => new(T("items.wands.wandofwarding.bad_location"), Warning),
            AdventureAction.SacrificeWorthy => new(T("actors.blobs.sacrificialfire.worthy"), Warning),
            AdventureAction.SacrificeUnworthy => new(T("actors.blobs.sacrificialfire.unworthy"), Warning),
            AdventureAction.SacrificeReward => new(T("actors.blobs.sacrificialfire.reward"), Warning),
            AdventureAction.Alarm => new(T("levels.traps.alarmtrap.alarm"), Warning),
            AdventureAction.DistantDeath => new(T("actors.mobs.mob.died")),
            AdventureAction.CrabBlock => new(T("actors.mobs.greatcrab.noticed"), Negative),
            AdventureAction.PotionEffect => name switch
            {
                ItemDefinitionId.PotionHealing => new(T("items.potions.potionofhealing.heal"), Positive),
                ItemDefinitionId.PotionStrength => new(T("items.potions.potionofstrength.msg").Replace("%d", n.ToString()), Positive),
                ItemDefinitionId.ElixirMight => new(T("items.potions.elixirs.elixirofmight.msg").Replace("%d", n.ToString()), Positive),
                ItemDefinitionId.PotionMindVision => new(T("items.potions.potionofmindvision." + (n > 0 ? "see_mobs" : "see_none"))),
                ItemDefinitionId.PotionInvisibility => new(T("items.potions.potionofinvisibility.invisible")),
                ItemDefinitionId.PotionLevitation => new(T("items.potions.potionoflevitation.float")),
                ItemDefinitionId.PotionHaste => new(T("items.potions.potionofhaste.energetic"), Warning),
                ItemDefinitionId.PotionPurity => new(T("items.potions.potionofpurity.protected"), Warning),
                ItemDefinitionId.ElixirFeatherFall => new(T("items.potions.elixirs.elixiroffeatherfall.light"), Positive),
                _ => new(fallback)
            },
            AdventureAction.PickUp or AdventureAction.Key => new(PickedUp(Item(name))),
            AdventureAction.Gold => new(PickedUp(T("items.gold.name"))),
            AdventureAction.Dew => new(T("items.waterskin.collected")),
            AdventureAction.Drink => new(Local($"你恢复了 {n} 点生命。", $"你恢復了 {n} 點生命。", $"You recover {n} HP."), Positive),
            AdventureAction.Journal => new(PickedUp(Guide())),
            AdventureAction.Search => new(Local(fallback, "你在周圍仔細搜索，沒有發現隱藏機關。", "You search the area and find nothing.")),
            AdventureAction.Discover => new(Local(fallback, $"搜索發現 {n} 扇暗門、{extra} 處陷阱。",
                $"You search the area. Hidden doors found: {n}. Hidden traps found: {extra}."), Highlight),
            AdventureAction.Miss => new(Local(fallback, $"{Mob()} 閃避了你的攻擊。", $"The {Mob()} dodges your attack.")),
            AdventureAction.Hit => new(Local(fallback, $"你擊中了{Mob()}，造成 {n} 點傷害。", $"You hit the {Mob()} for {n} damage.")),
            AdventureAction.Surprise => new(Local(fallback, $"突襲！你對{Mob()}造成 {n} 點傷害。",
                $"Surprise! You hit the {Mob()} for {n} damage."), Positive),
            AdventureAction.Throw => new(Local(fallback, $"{(extra == 1 ? "突襲！" : "")}投擲命中{Mob()}，造成 {n} 點傷害。",
                $"{(extra == 1 ? "Surprise! " : "")}Your shot hits the {Mob()} for {n} damage."), extra == 1 ? Positive : Normal),
            AdventureAction.ThrowMiss => new(Local(fallback, $"{Mob()}躲過了你的投擲。", $"The {Mob()} dodges your shot.")),
            AdventureAction.Shatter => new(Local(fallback, $"{Item(name)}耗盡了耐久。", $"Your {Item(name)} breaks."), Warning),
            AdventureAction.Dodge => new(Local(fallback, $"你閃避了{Mob()}的攻擊。", $"You dodge the {Mob()}'s attack.")),
            AdventureAction.Wounded => new(Local(fallback, $"{Mob()}擊中了你，造成 {n} 點傷害。",
                $"The {Mob()} hits you for {n} damage."), Negative),
            AdventureAction.Defeat => new(T("actors.char.defeat").Replace("%s", Mob())),
            AdventureAction.LevelUp => new(T("actors.hero.hero.new_level"), Positive, true),
            AdventureAction.TalentPoint => new(T("actors.hero.hero.new_talent"), Positive, true),
            AdventureAction.Hungry => new(T("actors.buffs.hunger.onhungry"), Warning),
            AdventureAction.BuffDeath => new(Table("actors").GetValueOrDefault($"actors.buffs.{name}.ondeath", fallback), Negative, true),
            AdventureAction.Starved => new(T("actors.buffs.hunger.ondeath"), Negative, true),
            AdventureAction.Inscribe => new(T("items.stylus.inscribed"), Positive),
            AdventureAction.IntuitionCorrect => new(T("items.stones.stoneofintuition$wndguess.correct"), Positive, true),
            AdventureAction.IntuitionIncorrect => new(T("items.stones.stoneofintuition$wndguess.incorrect"), Warning, true),
            AdventureAction.Eat => new(Eat()),
            AdventureAction.Starving => new(T("actors.buffs.hunger.onstarving"), Negative),
            AdventureAction.RatAwake => Yell("npcs.ratking", "not_sleeping"),
            AdventureAction.RatBusy => Yell("npcs.ratking", "what_is_it"),
            AdventureAction.GooNotice => Yell("goo", "notice"),
            AdventureAction.GooCharge => new(T("actors.mobs.goo.pumpup"), Warning),
            AdventureAction.GooEnraged => Yell("goo", "gluuurp"),
            AdventureAction.GooSlain => Yell("goo", "defeated"),
            AdventureAction.GooMiss => new(Local(fallback, "你閃避了黏咕的蓄力猛擊！", "You dodge Goo's slam.")),
            AdventureAction.GooSlam => new(Local(fallback, $"黏咕的猛擊造成了 {n} 點傷害！",
                $"Goo slams you for {n} damage!"), Negative),
            AdventureAction.GhostReward => new(Local(fallback, T("actors.mobs.npcs.ghost.find_me"), T("actors.mobs.npcs.ghost.find_me")), Highlight),
            AdventureAction.Revive => new(T("actors.hero.hero.revive"), Warning, true),
            AdventureAction.Ankh => new(Local(fallback, "十字架正在生效，請選擇至多兩件保留的物品。",
                "Your ankh activates. Choose up to two items to keep."), Highlight, true),
            AdventureAction.Exit => new(Local(fallback, "已抵達下水道出口。", "You reach the sewer exit."), Highlight, true),
            _ => new(fallback, NewLine: true)
        };
    }
}
