using Godot;
using MyShatteredPixelDungeon.scripts.cqrs.run;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

internal static class RunDetails
{
    public static string Strength(int basis, int effective) => effective == basis
        ? basis.ToString()
        : $"{basis} {(effective > basis ? "+" : "-")} {Math.Abs(effective - basis)}";

    public static string Health(int hp, int max, long shield) =>
        shield > 0 ? $"{hp}+{shield}/{max}" : $"{hp}/{max}";

    public static string Collected(long amount, bool partial) => partial ? $"≥{amount}" : amount.ToString();

    public static void Seed(Label field, long? seed, string? text, Label? caption = null)
    {
        field.Text = text ?? (seed is { } value ? DungeonSeed.Code(value) : "—");
        if (text != null)
        {
            field.AddThemeColorOverride("font_color", SpdUiAtlas.TitleGold);
            caption?.AddThemeColorOverride("font_color", SpdUiAtlas.TitleGold);
        }
        if (field.Text.Length > 11)
        {
            field.MouseFilter = Control.MouseFilterEnum.Pass;
            field.TooltipText = field.Text;
            field.AddThemeFontSizeOverride("font_size", 5);
            field.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        }
    }
}
