// SPD 4.0.3 (0fbf411d), tiles/FogOfWar.java and WallBlockingTilemap.java. GPL-3.0-or-later.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Buffers.Binary;
using MyShatteredPixelDungeon.scripts.cqrs.dungeon;
using MyShatteredPixelDungeon.scripts.world.grid;
using MyShatteredPixelDungeon.scripts.world.tiles;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

public static class DungeonFog
{
    private const int Hidden = 3;

    // 每格两个横向样本，纵向重复两次。内墙的左右两半可能朝向不同的房间。
    public static byte[] Rasterize(DungeonViewSnapshot snapshot, bool bright)
    {
        var size = snapshot.Size;
        int w = size.Width, stride = 2 * w * 4;
        var pixels = new byte[size.Length * 16];
        var discoverable = TerrainRules.BuildDiscoverableMask(size, snapshot.Terrain.AsSpan());
        ReadOnlySpan<uint> rgba = [0u, bright ? 0x00000077u : 0x00000099u,
            bright ? 0x19338877u : 0x19336699u, 0x000000ffu];

        bool Wall(int c) => DungeonTileSheetRules.IsWallStitchable(snapshot.Terrain[c]);
        int Shade(int c) => snapshot.Visible[c] ? 0 :
            !snapshot.MappedOnly.IsDefaultOrEmpty && snapshot.MappedOnly[c] ? 2 :
            snapshot.Visited[c] ? 1 : Hidden;

        int Side(int c, int dx, int shade)
        {
            if (c % w + dx < 0 || c % w + dx >= w) return Hidden;
            int side = c + dx;
            int darker = Math.Max(shade, Shade(side));
            if (!Wall(side)) return darker;
            return Wall(side + w) ? Hidden : Math.Max(darker, Shade(side + w));
        }

        for (int c = 0; c < size.Length; c++)
        {
            int left = discoverable[c] ? Shade(c) : Hidden, right = left;
            if (left != Hidden && Wall(c))
            {
                if (c + w >= size.Length) left = right = Hidden;
                else if (!Wall(c + w)) left = right = Math.Max(left, Shade(c + w));
                else (left, right) = (Side(c, -1, left), Side(c, 1, right));
            }
            int offset = c / w * 2 * stride + c % w * 8;
            BinaryPrimitives.WriteUInt32BigEndian(pixels.AsSpan(offset), rgba[left]);
            BinaryPrimitives.WriteUInt32BigEndian(pixels.AsSpan(offset + 4), rgba[right]);
            pixels.AsSpan(offset, 8).CopyTo(pixels.AsSpan(offset + stride));
        }
        return pixels;
    }

    // 黑色的墙顶遮片位于线性过滤的雾层下方，阻止相邻格透出未探索房间。
    public static int WallBlock(DungeonViewSnapshot snapshot, int cell)
    {
        int w = snapshot.Size.Width;
        if (!snapshot.Size.IsInteriorCell(cell)) return -1;
        bool Wall(int c) => DungeonTileSheetRules.IsWallStitchable(snapshot.Terrain[c]);
        bool Known(int c) => snapshot.Visible[c] || snapshot.Visited[c];
        bool Seen(int c) => Known(c) && (!Wall(c) || c + w >= snapshot.Size.Length ||
            Wall(c + w) || Known(c + w));
        bool Open(int c) => !Wall(c) && Seen(c);

        int below = cell + w, above = cell - w;
        bool sideOpen = Open(cell - 1) || Open(cell + 1) || Open(below - 1) || Open(below + 1);
        if (!Wall(cell))
            return !Seen(cell) && Wall(below) && Seen(below) && !sideOpen ? 3 : -1;
        if (!Wall(below))
        {
            bool fromAbove = Open(above) || Open(above - 1) && Wall(cell - 1) ||
                Open(above + 1) && Wall(cell + 1);
            return fromAbove && !sideOpen && !Seen(below) ? 2 : -1;
        }
        if (!Seen(above - 1) && !Seen(above) && !Seen(above + 1) && !Seen(cell) && !Seen(below))
            return -1;
        bool Block(int dx) => !Open(below + dx) &&
            (Wall(cell + dx) || !Seen(above + dx) && !Seen(cell + dx));
        return (Block(1) ? 1 : 0) + (Block(-1) ? 2 : 0) - 1;
    }
}
