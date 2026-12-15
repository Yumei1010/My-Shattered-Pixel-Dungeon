// GPL-3.0-or-later. Shattered Pixel Dungeon 4.0.3 (0fbf411d), RegularLevel and levels/builders.
// Pixel Dungeon © 2012–2015 Oleg Dolya. Shattered Pixel Dungeon © 2014–2026 Evan Debenham.
using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.random;
using static MyShatteredPixelDungeon.scripts.world.generation.DungeonRoomKind;

namespace MyShatteredPixelDungeon.scripts.world.generation;

public enum SewerLayoutKind { Loop, FigureEight }

public sealed record SewerLayoutResult(SewerLayoutKind Kind, ImmutableArray<int> InitialOrder,
    ImmutableArray<int> FailedAttemptLinkCounts, RoomLayout? Layout)
{
    public bool Succeeded => Layout is not null;
    public int Attempts => FailedAttemptLinkCounts.Length + (Succeeded ? 1 : 0);
}

/// <summary>先确定布局形状，再向房间工厂请求一次初始集合，所有重试共用该集合。</summary>
public static class SewerLayoutBuilder
{
    public static SewerLayoutResult Build(IRandomStream random,
        Func<IRandomStream, ImmutableArray<SewerRoomSpec>> createRooms, int maxAttempts = 256,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(random);
        ArgumentNullException.ThrowIfNull(createRooms);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxAttempts, 1);
        cancellationToken.ThrowIfCancellationRequested();
        var shape = Shape.Roll(random);

        var rooms = createRooms(random);
        if (rooms.IsDefaultOrEmpty || rooms.Length < 3 || rooms.Count(r => r.Kind == Entrance) != 1
            || rooms.Count(r => r.Kind == Exit) != 1 || rooms.Count(r => r.Kind == Standard) != rooms.Length - 2)
            throw new ArgumentException("Expected one entrance, one exit and standard rooms.", nameof(createRooms));
        var order = Enumerable.Range(0, rooms.Length).ToList();
        Shuffle(order, random);
        var initial = order.Select(i => rooms[i]).ToArray();

        // 双环共用房间的身份跨尝试保留。坐标、连接和临时房间仅归本轮所有。
        int? junction = null;
        var failed = ImmutableArray.CreateBuilder<int>();
        for (int i = 0; i < maxAttempts; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var attempt = new Attempt(random, initial, shape, cancellationToken);
            var layout = attempt.Build(ref junction);
            if (layout is not null) return new(shape.Kind, [.. order], failed.ToImmutable(), layout);
            failed.Add(attempt.InitialLinkCount());
        }
        return new(shape.Kind, [.. order], failed.ToImmutable(), null);
    }

    private static void Shuffle(List<int> ids, IRandomStream rng)
    {
        for (int i = ids.Count - 1; i > 0; i--)
        {
            var j = rng.NextInt(i + 1);
            (ids[i], ids[j]) = (ids[j], ids[i]);
        }
    }

    private readonly record struct Shape(SewerLayoutKind Kind, float Strength, float Phase)
    {
        public static Shape Roll(IRandomStream rng) => rng.NextInt(2) == 0
            ? new(SewerLayoutKind.Loop, rng.NextFloat(0.65f), rng.NextFloat(0.5f))
            : new(SewerLayoutKind.FigureEight, rng.NextFloat(0.3f, 0.8f), 0);

        public float Turn(float progress)
        {
            var t = progress + Phase;
            double bend = 256 * Math.Pow(t % 0.5 - 0.25, 5) + 0.25 + Math.Floor(t * 2) / 2;
            return 360f * (float)(Strength * bend + (1f - Strength) * t - Phase);
        }
    }

    // 按剩余权重无放回地抽取连接房数量。双环共用同一个主路配额。
    private sealed class TunnelCounts(int singles, int doubles)
    {
        private int _zero, _one, _two;

        public int Draw(IRandomStream rng)
        {
            if (_zero + _one + _two == 0) (_zero, _one, _two) = (singles, singles, doubles);
            var roll = rng.NextFloat(_zero + _one + _two);
            if (roll < _zero) { _zero--; return 0; }
            if (roll < _zero + _one) { _one--; return 1; }
            _two--;
            return 2;
        }
    }

    private sealed class Attempt
    {
        private readonly IRandomStream _rng;
        private readonly SewerRoomSpec[] _initial;
        private readonly Shape _shape;
        private readonly CancellationToken _token;
        private readonly RoomLayout _graph;
        private readonly RoomPlacement _placement;
        private readonly TunnelCounts _counts = new(2, 1);
        private int _nextId;

        public Attempt(IRandomStream rng, SewerRoomSpec[] initial, Shape shape, CancellationToken token)
        {
            _rng = rng;
            _initial = initial;
            _shape = shape;
            _token = token;
            _nextId = initial.Length;
            _graph = new RoomLayout(initial.Sum(room => room.StandardCost));
            _placement = new RoomPlacement(_graph, rng, initial.Length);
        }

        public int InitialLinkCount()
        {
            int links = 0;
            for (int i = 0; i < _initial.Length; i++) links += _graph.Connections(i).Count();
            return links;
        }

        private void WeightRooms(List<int> ids)
        {
            int count = ids.Count;
            for (int i = 0; i < count; i++)
            {
                var id = ids[i];
                if (id >= _initial.Length) continue;
                for (int j = 1; j < _initial[id].ConnectionWeight; j++) ids.Add(id);
            }
        }

        public RoomLayout? Build(ref int? junction)
        {
            var ids = Enumerable.Range(0, _initial.Length).ToList();
            int entrance = ids.Single(i => _initial[i].Kind == Entrance);
            int exit = ids.Single(i => _initial[i].Kind == Exit);
            ids.Remove(entrance);
            ids.Remove(exit);
            WeightRooms(ids);
            Shuffle(ids, _rng);
            var seen = new HashSet<int>();
            ids.RemoveAll(id => !seen.Add(id));
            Shuffle(ids, _rng);
            _rng.NextFloat(); // 主路长度抖动固定为 3，仍消耗一次抽样。
            int remaining = ids.Count / 4 + 3;
            int count = 0;
            while (count < ids.Count && remaining > 0)
                remaining -= _initial[ids[count++]].StandardCost;
            if (_shape.Kind == SewerLayoutKind.FigureEight && junction is null)
            {
                junction = ids.Take(count).MaxBy(id => _initial[id].Dimensions.Min);
                count = Math.Min(count + 1, ids.Count);
            }
            var main = ids.GetRange(0, count);
            var branches = ids.GetRange(count, ids.Count - count);
            List<int> first;
            List<int>? second = null;
            if (junction is int shared)
            {
                main.Remove(shared);
                branches.Remove(shared);
                float heading = _rng.NextFloat(360);
                var split = main.Count / 2 + (main.Count % 2 == 1 ? _rng.NextInt(2) : 0);
                var left = PlanRing(shared, main.Take(split), entrance);
                var right = PlanRing(shared, main.Skip(split), exit);
                _placement.Start(shared, _initial[shared]);
                first = [shared];
                second = [shared];
                if (!CloseRing(left, first, heading) || !CloseRing(right, second, heading + 180)) return null;
            }
            else
            {
                _placement.Start(entrance, _initial[entrance]);
                float heading = _rng.NextFloat(360);
                first = [entrance];
                if (!CloseRing(PlanRing(entrance, main, exit), first, heading)) return null;
            }

            if (!GrowBranches(first, second, branches)) return null;
            // 未连通的相邻房间会从两端分别尝试。已连边不再消耗随机数。
            for (int a = 0; a < _nextId; a++)
            for (int b = 0; b < _nextId; b++)
                if (a != b && !_graph.TryGetConnection(a, b, out _) &&
                    _graph[a].TrySharedWall(_graph[b], out _) && _rng.NextFloat() < 0.30f)
                    _graph.TryConnect(a, b);
            return _graph.IsTopologyComplete() ? _graph : null;
        }

        private readonly record struct Step(int? Id, SewerRoomSpec Spec);

        private List<Step> PlanRing(int root, IEnumerable<int> main, int stairs)
        {
            List<int> route = [root, .. main];
            route.Insert((route.Count + 1) / 2, stairs);
            var plan = new List<Step>();
            foreach (var id in route)
            {
                plan.Add(new(id, _initial[id]));
                int n = _counts.Draw(_rng);
                while (n-- > 0) plan.Add(new(null, SewerRoomFactory.RollConnector(_rng)));
            }
            return plan;
        }

        private bool CloseRing(List<Step> plan, List<int> path, float start)
        {
            for (int i = 1; i < plan.Count; i++)
            {
                var step = plan[i];
                int id = step.Id ?? _nextId++;
                var heading = start + _shape.Turn((float)i / plan.Count);
                if (!_placement.Attach(path[^1], id, step.Spec, heading)) return false;
                path.Add(id);
            }
            var target = RoomPlacement.Center(_graph[path[0]]);
            while (!_graph.TryConnect(path[^1], path[0]))
            {
                _token.ThrowIfCancellationRequested();
                if (path.Count >= 128) return false;
                var spec = SewerRoomFactory.RollConnector(_rng);
                var heading = RoomPlacement.Heading(_graph[path[^1]], target);
                if (!_placement.Attach(path[^1], _nextId, spec, heading,
                    _shape.Kind == SewerLayoutKind.Loop ? path : null)) return false;
                path.Add(_nextId++);
            }
            return true;
        }

        private (float X, float Y) Centroid(List<int> ring)
        {
            float x = 0, y = 0;
            foreach (int id in ring)
            {
                var center = RoomPlacement.Center(_graph[id]);
                x += center.X;
                y += center.Y;
            }
            return (x / ring.Count, y / ring.Count);
        }

        private bool GrowBranches(List<int> first, List<int>? second, List<int> branches)
        {
            var centerA = Centroid(first);
            var centerB = second is null ? centerA : Centroid(second);
            List<int> parents = second is null ? [.. first] : [.. first.Skip(1), .. second];
            WeightRooms(parents);
            var counts = new TunnelCounts(1, 0);
            int failures = 0;
            foreach (int id in branches)
            {
                while (true)
                {
                    _token.ThrowIfCancellationRequested();
                    if (failures > 100) return false;
                    var parent = parents[_rng.NextInt(parents.Count)];
                    bool tunnel = counts.Draw(_rng) == 1;
                    if (tunnel)
                    {
                        if (!TryBranch(parent, _nextId, SewerRoomFactory.RollConnector(_rng), 3))
                        {
                            failures++;
                            continue;
                        }
                        parent = _nextId++;
                    }
                    if (!TryBranch(parent, id, _initial[id], 10))
                    {
                        if (tunnel) _placement.Remove(--_nextId);
                        failures++;
                        continue;
                    }
                    if (tunnel && _rng.NextInt(3) <= 1) parents.Add(parent);
                    if (_rng.NextInt(3) == 0)
                        for (int i = 0; i < _initial[id].ConnectionWeight; i++) parents.Add(id);
                    break;
                }
            }
            return true;

            bool TryBranch(int parent, int id, SewerRoomSpec spec, int tries)
            {
                var center = first.Contains(parent) ? centerA : centerB;
                var aim = RoomPlacement.Heading(_graph[parent], center);
                if (aim < 0) aim += 360;
                while (tries-- > 0)
                {
                    float angle = _rng.NextFloat(360);
                    for (int i = 0; i < 4; i++)
                    {
                        float candidate = _rng.NextFloat(360);
                        if (Math.Abs(aim - candidate) < Math.Abs(aim - angle)) angle = candidate;
                    }
                    if (_placement.Attach(parent, id, spec, angle)) return true;
                }
                return false;
            }
        }
    }
}
