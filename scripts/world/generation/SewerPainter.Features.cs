// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), levels/rooms/standard.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using MyShatteredPixelDungeon.scripts.world.grid;
using static MyShatteredPixelDungeon.scripts.world.grid.TerrainType;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public sealed partial class SewerPainter
{
    private void Reserve(GridPoint position, RoomContentKind kind, int amount = 0,
        VaultPrize? vault = null, plants.PlantKind? seed = null, GroundItemSpec? prize = null, GroundItemSpec? extra = null)
    {
        var request = new RoomContent(Cell(position), kind, amount, vault, seed, prize, extra);
        _content.Add(request);
        _options.OnRoomContent?.Invoke(request, _random);
    }

    private bool Across(DungeonRoom r) => r.Width > r.Height || (r.Width == r.Height && _random.NextInt(2) == 0);

    private void PaintPlants(DungeonRoom r)
    {
        Inset(r, 1, Grass);
        Inset(r, 2, HighGrass);
        Inset(r, 3, Grass);
        var c = PickCenter(r);
        void Plant(int x, int y)
        {
            var p = new GridPoint(x, y);
            Set(p, Grass);
            plants.PlantKind seed;
            int attempts = 0;
            do
            {
                if (++attempts > 4096) throw new InvalidOperationException($"Plant selection exhausted in room {r.Id}.");
                seed = plants.PlantCatalog.RollDefaultSeed(_random);
            } while (seed == plants.PlantKind.Firebloom);
            Reserve(p, RoomContentKind.Plant, seed: seed);
        }
        if (Math.Max(r.Width, r.Height) < 9) Plant(c.X, c.Y);
        else if (Math.Min(r.Width, r.Height) >= 11)
        {
            Fill(r.Left + 2, c.Y, r.Right - 2, c.Y, HighGrass);
            Fill(c.X, r.Top + 2, c.X, r.Bottom - 2, HighGrass);
            Plant(c.X - 1, c.Y - 1);
            Plant(c.X + 1, c.Y - 1);
            Plant(c.X - 1, c.Y + 1);
            Plant(c.X + 1, c.Y + 1);
        }
        else if (Across(r))
        {
            Fill(c.X, r.Top + 2, c.X, r.Bottom - 2, HighGrass);
            Plant(c.X - 1, c.Y);
            Plant(c.X + 1, c.Y);
        }
        else
        {
            Fill(r.Left + 2, c.Y, r.Right - 2, c.Y, HighGrass);
            Plant(c.X, c.Y - 1);
            Plant(c.X, c.Y + 1);
        }
    }

    private void PaintAquarium(DungeonRoom r)
    {
        Inset(r, 2, EmptySp);
        Inset(r, 3, Water);
        int count = (Math.Min(r.Width, r.Height) - 4) / 3;
        var fish = new HashSet<GridPoint>();
        while (fish.Count < count)
        {
            // Piranha.random 在选格前决定变体，重选位置不重抽。
            var kind = _random.NextFloat() < (1f / 50) * (1 + _options.Trinkets.Skull) ? RoomContentKind.PhantomPiranha : RoomContentKind.Piranha;
            GridPoint p;
            int attempts = 0;
            do
            {
                if (++attempts > 4096) throw new InvalidOperationException($"Aquarium placement exhausted in room {r.Id}.");
                p = PickPoint(r, 3);
            } while (!fish.Add(p));
            Reserve(p, kind);
        }
    }

    private void PaintGraves(DungeonRoom r)
    {
        Inset(r, 1, Grass);
        int w = r.Width - 2, h = r.Height - 2;
        int count = Math.Max(w, h) / 2;
        int prize = _random.NextInt(count), shift = _random.NextInt(2);
        for (int i = 0; i < count; i++)
        {
            int along = 1 + shift + i * 2;
            int other = 2 + _random.NextInt(Math.Min(w, h) - 2);
            var position = w > h ? new GridPoint(r.Left + along, r.Top + other)
                                 : new GridPoint(r.Left + other, r.Top + along);
            if (i == prize) Reserve(position, RoomContentKind.TombPrize, prize: _options.Loot?.Draw());
            else Reserve(position, RoomContentKind.TombGold,
                _random.IntRange(30 + 10 * _options.Depth, 60 + 20 * _options.Depth));
        }
    }

    private void PaintStudy(DungeonRoom r, GridPoint[] doors, RoomSizeCategory size)
    {
        Inset(r, 1, Bookshelf);
        Inset(r, 2, EmptySp);
        DrawInside(r, doors, 2, EmptySp);
        if (size == RoomSizeCategory.Large)
        {
            int w = (r.Width - 7) / 2, h = (r.Height - 7) / 2;
            foreach (int dx in new[] { 1, -1 })
            foreach (int dy in new[] { 1, -1 })
            {
                int x = dx > 0 ? r.Left + 3 : r.Right - 3;
                int y = dy > 0 ? r.Top + 3 : r.Bottom - 3;
                Line(new(x, y), new(x + dx * (w - 1), y), Bookshelf);
                Line(new(x, y), new(x, y + dy * (h - 1)), Bookshelf);
            }
        }
        var center = PickCenter(r);
        Set(center, Pedestal);
        var kind = _random.NextInt(2) == 0 ? RoomContentKind.StudyPrize :
            _random.NextInt(2) == 0 ? RoomContentKind.Potion : RoomContentKind.Scroll;
        if (_options.Loot is not { } loot) Reserve(center, kind);
        else
        {
            var prize = kind == RoomContentKind.StudyPrize ? loot.Take() : null;
            if (prize == null)
            {
                if (kind == RoomContentKind.StudyPrize)
                    kind = _random.NextInt(2) == 0 ? RoomContentKind.Potion : RoomContentKind.Scroll;
                prize = loot.Roll(kind == RoomContentKind.Potion ? items.ItemCategory.Potion : items.ItemCategory.Scroll);
            }
            Reserve(center, RoomContentKind.LooseItem, prize: prize);
        }
    }

    private void PaintStripes(DungeonRoom r, RoomSizeCategory size)
    {
        if (size == RoomSizeCategory.Normal)
        {
            Inset(r, 1, EmptySp);
            if (Across(r))
            {
                for (int x = r.Left + 2; x < r.Right; x += 2)
                    Fill(x, r.InnerTop, x, r.InnerBottom, HighGrass);
            }
            else
            {
                for (int y = r.Top + 2; y < r.Bottom; y += 2)
                    Fill(r.InnerLeft, y, r.InnerRight, y, HighGrass);
            }
            return;
        }
        for (int i = 1; i <= (Math.Min(r.Width, r.Height) - 1) / 2; i++)
            Inset(r, i, i % 2 == 1 ? EmptySp : HighGrass);
    }

    private void SplitPlatform(int l, int t, int r, int b)
    {
        int w = r - l + 1, h = b - t + 1;
        if (_random.NextFloat() >= (w * h - 25) / 11f)
        {
            Fill(l, t, r, b, EmptySp);
            return;
        }
        if (w > h || (w == h && _random.NextInt(2) == 0))
        {
            int x = _random.IntRange(l + 2, r - 2);
            SplitPlatform(l, t, x - 1, b);
            SplitPlatform(x + 1, t, r, b);
            int y = _random.NormalIntRange(t, b);
            Fill(x - 1, y, x + 1, y, EmptySp);
        }
        else
        {
            int y = _random.IntRange(t + 2, b - 2);
            SplitPlatform(l, t, r, y - 1);
            SplitPlatform(l, y + 1, r, b);
            int x = _random.NormalIntRange(l, r);
            Fill(x, y - 1, x, y + 1, EmptySp);
        }
    }

    private void PaintFissure(DungeonRoom r)
    {
        if (r.Width * r.Height <= 25)
        {
            Set(PickCenter(r), Chasm);
            return;
        }
        float root = (float)Math.Sqrt(Math.Min(r.Width, r.Height));
        int border = (int)root;
        float chance = (root % 1 + (border - 1) * 0.5f) / border;
        for (int y = r.Top + 2; y <= r.Bottom - 2; y++)
        for (int x = r.Left + 2; x <= r.Right - 2; x++)
        {
            int distance = Math.Min(Math.Min(x - r.Left, r.Right - x), Math.Min(y - r.Top, r.Bottom - y));
            if (distance > border || (distance == border && _random.NextFloat() > chance))
                Set(new(x, y), Chasm);
        }
    }

    private bool RevealNext(ref float progress)
    {
        progress += _options.TrapRevealChance;
        if (progress < 1) return false;
        progress--;
        return true;
    }

    private void PaintBurned(DungeonRoom r)
    {
        float density = Math.Min(1f, 1.48f - (r.Width + r.Height) * 0.03f);
        var mask = TerrainPatch.Create(r.Width - 2, r.Height - 2, density, 2, _random);
        float progress = 0;
        for (int i = 0; i < mask.Length; i++)
        {
            if (!mask[i]) continue;
            int cell = r.InnerLeft + i % (r.Width - 2) + (r.InnerTop + i / (r.Width - 2)) * Width;
            _burned.Add(cell);
            switch (_random.NextInt(5))
            {
                case 0: break;
                case 1: _map[cell] = Embers; break;
                case 2: AddTrap(cell, SewerTrapType.Burning, true); break;
                case 3: AddTrap(cell, SewerTrapType.Burning, RevealNext(ref progress)); break;
                case 4: AddTrap(cell, SewerTrapType.Burning, true, false); break;
            }
        }
    }

    private void PaintMinefield(DungeonRoom r, RoomSizeCategory size)
    {
        int count = (int)Math.Floor(Math.Sqrt(r.Width * r.Height) + 0.5) + (size switch
        {
            RoomSizeCategory.Normal => -3,
            RoomSizeCategory.Large => 3,
            _ => 9
        });
        float progress = 0;
        var offsets = Neighbors();
        for (int attempt = 0; count > 0; attempt++)
        {
            if (attempt >= 4096) throw new InvalidOperationException($"Mine placement exhausted in room {r.Id}.");
            int cell = Cell(PickPoint(r, 1));
            if (_traps.ContainsKey(cell)) continue;
            for (int j = 0; j < 8; j++)
            {
                int adjacent = cell + offsets[_random.NextInt(8)];
                if (_map[adjacent] == Empty) _map[adjacent] = Embers;
            }
            AddTrap(cell, SewerTrapType.Explosive, RevealNext(ref progress));
            count--;
        }
    }
}
