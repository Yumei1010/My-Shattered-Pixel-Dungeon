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

    public static void Seed(Label field, long? seed, string? text)
    {
        field.Text = text ?? (seed is { } value ? DungeonSeed.Code(value) : "—");
        field.TooltipText = field.Text;
        if (field.Text.Length > 11)
        {
            field.AddThemeFontSizeOverride("font_size", 5);
            field.AutowrapMode = TextServer.AutowrapMode.Arbitrary;
        }
    }
}
