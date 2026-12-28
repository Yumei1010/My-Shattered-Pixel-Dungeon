// SPD 4.0.3 (0fbf411d), ItemSprite.Glowing, Weapon.Enchantment and Armor.Glyph. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using Godot;
using MyShatteredPixelDungeon.scripts.simulation.buffs;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.items;
using Glyph = MyShatteredPixelDungeon.scripts.world.items.ArmorGlyphRules;
using Enchant = MyShatteredPixelDungeon.scripts.world.items.WeaponModifierRules;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal sealed class EquipmentGlow
{
    private const string Holy = "holy";
    private Shader? _shader;
    private readonly Dictionary<(string Id, float Period), ShaderMaterial> _materials = [];

    internal static Color Tint(string? id) => Color.FromHtml(id switch
        {
            Enchant.Blazing or Glyph.Brimstone => "ff4400",
            Enchant.Chilling => "00ffff",
            Holy or Enchant.Kinetic or Glyph.Swiftness => "ffff00",
            Enchant.Venomous => "4400aa",
            Enchant.Blocking or Glyph.Flow => "0000ff",
            Enchant.Blooming => "008800",
            Enchant.Eldritch or Glyph.Stone => "222222",
            Enchant.Elastic => "ff00ff",
            Enchant.Lucky => "00ff00",
            Enchant.Projecting or Glyph.Viscosity => "8844cc",
            Enchant.Unstable => "999999",
            Enchant.Vorpal => "aa6666",
            Enchant.Corrupting => "440066",
            Enchant.Crystal => "0088ff",
            Enchant.Grim => "000000",
            Enchant.Vampiric or Glyph.Thorns => "660022",
            Glyph.Affection => "ff4488",
            Glyph.AntiMagic => "88eeff",
            Glyph.Camouflage => "448822",
            Glyph.Entanglement => "663300",
            Glyph.Obfuscation => "888888",
            Enchant.Shocking or Glyph.Repulsion or Glyph.Potential => "ffffff",
            _ => "000000"
        });

    // 快照只提供已显现的附魔和刻印。空槽、未显现的诅咒和占位符都应清掉上次的材质。
    internal ShaderMaterial? For(ItemSnapshot? item, HeroSnapshot? hero) =>
        item == null ? null : Material(item.Category, item.Modifier, GlowId(item, hero));

    // 神圣武器和神圣护甲仅覆盖当前装备，诅咒保留自己的颜色。
    internal static string? GlowId(ItemSnapshot item, HeroSnapshot? hero)
    {
        if (hero != null && !hero.Buffs.IsDefaultOrEmpty &&
            (hero.EquippedWeapon?.ItemId == item.ItemId && !Enchant.IsCurse(item.Modifier) &&
                hero.Buffs.Any(b => b.Kind == BuffKind.HolyWeapon) ||
             hero.EquippedArmor?.ItemId == item.ItemId && item.Glyph?.Grade != GlyphGrade.Curse &&
                hero.Buffs.Any(b => b.Kind == BuffKind.HolyWard))) return Holy;
        return item.Modifier?.Id ?? item.Glyph?.Id;
    }

    internal ShaderMaterial? ForPickup(GroundItemSnapshot item) =>
        Material(ItemCatalog.Get(item.DefinitionId).Category, item.Modifier, item.Modifier?.Id ?? item.Glyph?.Id);

    private static float Period(string id, ItemCategory category, WeaponModifier? modifier) => id switch
    {
        Enchant.Shocking => .5f,
        Glyph.Potential => .6f,
        Enchant.Crystal when category != ItemCategory.MissileWeapon => DurabilityPeriod(modifier!.Visual),
        Enchant.Explosive => DurabilityPeriod(modifier!.Durability),
        _ => 1
    };

    // 地图共享画布不能逐物品切换材质，按图集原有的透明轮廓覆盖同一脉冲色。
    internal static Color? GroundTint(GroundItemSnapshot item, float time)
    {
        if ((item.Modifier?.Id ?? item.Glyph?.Id) is not { } id) return null;
        float period = Period(id, ItemCatalog.Get(item.DefinitionId).Category, item.Modifier);
        return new Color(Tint(id), .6f * Mathf.PingPong(time / period, 1));
    }

    private ShaderMaterial? Material(ItemCategory category, WeaponModifier? modifier, string? id)
    {
        if (id == null) return null;
        float period = Period(id, category, modifier);
        if (_materials.TryGetValue((id, period), out var material)) return material;
        _shader ??= new Shader
        {
            Code = """
                shader_type canvas_item;
                render_mode unshaded;
                uniform vec3 glow;
                uniform float period = 1.0;
                varying vec4 vertex_tint;
                void vertex() { vertex_tint = COLOR; }
                void fragment() {
                    vec4 pixel = texture(TEXTURE, UV);
                    float phase = 1.0 - abs(mod(TIME / period, 2.0) - 1.0);
                    COLOR = vec4(mix(pixel.rgb, glow, phase * 0.6), pixel.a) * vertex_tint;
                }
                """
        };
        var tint = Tint(id);
        material = new ShaderMaterial { Shader = _shader };
        material.SetShaderParameter("glow", new Vector3(tint.R, tint.G, tint.B));
        material.SetShaderParameter("period", period);
        _materials.Add((id, period), material);
        return material;
    }

    private static float DurabilityPeriod(float durability) => durability > 50 ? 1 : durability > 10 ? .5f : .25f;
}
