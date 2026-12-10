using System.Collections.Immutable;
using MyShatteredPixelDungeon.scripts.world.grid;

namespace MyShatteredPixelDungeon.scripts.world.visibility;

/// <summary>
/// 维护单层的当前可见（Visible）、已探索记忆（Visited）与地图揭示（Mapped）三层分离状态。
/// 失明或清空当前视野不会擦除 Visited / Mapped。
/// </summary>
public sealed class FloorVisibilityState
{
    private readonly bool[] _visible;
    private readonly bool[] _visited;
    private readonly bool[] _mapped;

    public GridSize Size { get; }

    public FloorVisibilityState(GridSize size)
    {
        if (!size.IsValid)
            throw new ArgumentException("GridSize must be valid.", nameof(size));

        Size = size;
        _visible = new bool[size.Length];
        _visited = new bool[size.Length];
        _mapped = new bool[size.Length];
    }

    public bool IsVisible(int cell) => Size.ContainsCell(cell) && _visible[cell];
    public bool IsVisited(int cell) => Size.ContainsCell(cell) && _visited[cell];
    public bool IsMapped(int cell) => Size.ContainsCell(cell) && _mapped[cell];

    public void ApplyCurrentFov(ReadOnlySpan<bool> currentFov)
    {
        if (currentFov.Length != Size.Length)
            throw new ArgumentException($"FOV length ({currentFov.Length}) must equal grid length ({Size.Length}).", nameof(currentFov));

        for (var i = 0; i < currentFov.Length; i++)
        {
            var vis = currentFov[i];
            _visible[i] = vis;
            if (vis)
                _visited[i] = true;
        }
    }

    public void ClearCurrentVisibility() => Array.Clear(_visible);

    public void MarkMapped(int cell)
    {
        if (!Size.ContainsCell(cell))
            throw new ArgumentOutOfRangeException(nameof(cell), cell, $"Cell must be in [0, {Size.Length - 1}].");

        _mapped[cell] = true;
    }

    public void RevealAllMapped() => Array.Fill(_mapped, true);

    public void RestoreState(ReadOnlySpan<bool> visible, ReadOnlySpan<bool> visited, ReadOnlySpan<bool> mapped)
    {
        if (visible.Length != Size.Length || visited.Length != Size.Length || mapped.Length != Size.Length)
            throw new ArgumentException($"Visibility arrays must all have length {Size.Length}.");

        visible.CopyTo(_visible);
        visited.CopyTo(_visited);
        mapped.CopyTo(_mapped);
    }

    public ImmutableArray<bool> CaptureVisible() => [.. _visible];
    public ImmutableArray<bool> CaptureVisited() => [.. _visited];
    public ImmutableArray<bool> CaptureMapped() => [.. _mapped];
}
