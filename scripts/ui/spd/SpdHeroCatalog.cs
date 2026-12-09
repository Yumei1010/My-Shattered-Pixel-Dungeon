using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public sealed record SpdHeroDefinition(
    string Id,
    string TitleZh,
    string ShortDescMarkup,
    string FullDescMarkup,
    string SplashPath,
    string SpritesheetPath,
    int MaxHp,
    int Strength,
    string StartingWeaponZh);

/// <summary>
/// 原版 4.0.3 六大英雄桌面选择页展示目录（文案源自官方 actors_zh.properties，纯展示目录，不替代业务规则 Model）。
/// </summary>
public static class SpdHeroCatalog
{
    public static IReadOnlyList<SpdHeroDefinition> All { get; } =
    [
        new(
            "warrior",
            "战士",
            "战士用他的_破损纹章_生成护盾以额外减免伤害。纹章可以在护甲之间转移，并且可以_携带一级升级_。",
            "战士初始携带一枚_独特的破损纹章_，可使他在生命值半数以下时获得爆发性护盾。纹章可以在护甲之间转移，并且可以携带一级升级。\n\n同时，战士初始携带一柄_破旧的短剑_，_三块投石_，布甲，水袋与绒布包。\n\n战士开局鉴定的物品有：\n_-_ 鉴定卷轴\n_-_ 治疗药剂\n_-_ 盛怒卷轴",
            SpdUiAtlas.SplashesRoot + "warrior.jpg",
            SpdUiAtlas.SpritesRoot + "warrior.png",
            20, 10, "破旧的短剑"),
        new(
            "mage",
            "法师",
            "法师是一位奥术专家，开局持有一根强于法杖的_魔杖_。魔杖可以灌注法师找到的_任何法杖_。",
            "法师初始携带一根_独特的魔杖_。魔杖的自动充能速度显著快于一般法杖，并且有 1 点额外最大充能数。法师可以将地牢中找到的各式法杖灌注到魔杖中。\n\n同时，法师初始携带一根已灌注于魔杖中的_魔弹法杖_、布甲、水袋与绒布包。\n\n法师开局鉴定的物品有：\n_-_ 鉴定卷轴\n_-_ 液火药剂\n_-_ 升级卷轴",
            SpdUiAtlas.SplashesRoot + "mage.jpg",
            SpdUiAtlas.SpritesRoot + "mage.png",
            20, 10, "法师魔杖"),
        new(
            "rogue",
            "盗贼",
            "盗贼能借助他的_暗影斗篷_来躲避和偷袭敌人。他还可以从更远的距离_探测秘密与陷阱_。",
            "盗贼初始携带一件_独特的暗影斗篷_。披上后，盗贼可以随时隐形。\n\n盗贼能从更远的距离_探测秘密与陷阱_。\n\n同时，盗贼初始携带_一柄匕首_，_三把飞刀_，布甲，水袋与绒布包。\n\n盗贼开局鉴定的物品有：\n_-_ 鉴定卷轴\n_-_ 隐形药剂\n_-_ 探地卷轴",
            SpdUiAtlas.SplashesRoot + "rogue.jpg",
            SpdUiAtlas.SpritesRoot + "rogue.png",
            20, 10, "匕首"),
        new(
            "huntress",
            "女猎手",
            "女猎手精通投掷武器，并且具有一把能无限射击的_灵能弓_。女猎手可以穿过高草丛而_不将其践踏成草地_。",
            "女猎手初始携带一把_独特的灵能弓_，可以无限发射魔法箭矢。\n\n女猎手可以穿过高草而_不会践踏高草_。\n\n同时，女猎手初始携带一副_镶钉手套_，布甲，水袋与绒布包。\n\n女猎手开局鉴定的道具有：\n_-_ 鉴定卷轴\n_-_ 灵视药剂\n_-_ 催眠卷轴",
            SpdUiAtlas.SplashesRoot + "huntress.jpg",
            SpdUiAtlas.SpritesRoot + "huntress.png",
            20, 10, "镶钉手套 + 灵能弓"),
        new(
            "duelist",
            "决斗家",
            "决斗家是一名武器大师，她能够用武器使出_独特的武技_。使出的武技_依不同武器而异_。",
            "决斗家初始携带一柄_独特的刺剑_，拥有随时间自然充能的特殊武技。\n\n决斗家持有地牢中的任何武器时都将拥有_不同的武技_。\n\n决斗家初始还携带有_两根飞刺_、布甲、水袋以及绒布袋。\n\n决斗家开局鉴定的物品有：\n_-_ 鉴定卷轴\n_-_ 力量药剂\n_-_ 镜像卷轴",
            SpdUiAtlas.SplashesRoot + "duelist.jpg",
            SpdUiAtlas.SpritesRoot + "duelist.png",
            20, 10, "刺剑"),
        new(
            "cleric",
            "牧师",
            "牧师是一名使用其独特的_神圣法典_引导神圣魔法的神圣施法者。其能通过天赋_学习并升级法术_。",
            "牧师初始携带一本_独特的神圣法典_，可以使其施放各种各样的法术。\n\n牧师的大多数天赋专注于学习或升级法术上。\n\n牧师初始还携带有_一柄权杖_、布甲、水袋以及绒布袋。\n\n牧师开局鉴定的物品有：\n_-_ 鉴定卷轴\n_-_ 净化药剂\n_-_ 祛邪卷轴",
            SpdUiAtlas.SplashesRoot + "cleric.jpg",
            SpdUiAtlas.SpritesRoot + "cleric.png",
            20, 10, "权杖 + 神圣法典")
    ];

    public static SpdHeroDefinition Default => All[0];

    /// <summary>
    /// 原版 HeroSelectScene.HeroBtn 使用第 6 阶护甲行（y=90, 12x15）作为职业选择图标。
    /// </summary>
    public static AtlasTexture GetSelectPortrait(SpdHeroDefinition hero)
    {
        var sheet = GD.Load<Texture2D>(hero.SpritesheetPath);
        return SpdUiAtlas.CreateAtlas(sheet, 0, 90, 12, 15);
    }

    /// <summary>
    /// 原版 StatusPane 使用当前护甲阶（初始布甲 tier 1: x=0, y=15, 12x15）作为头像。
    /// </summary>
    public static AtlasTexture GetHudAvatar(SpdHeroDefinition hero, int armorTier = 1)
    {
        var sheet = GD.Load<Texture2D>(hero.SpritesheetPath);
        return SpdUiAtlas.CreateAtlas(sheet, 0, armorTier * 15, 12, 15);
    }
}
