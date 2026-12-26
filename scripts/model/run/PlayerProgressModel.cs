using MyShatteredPixelDungeon.scripts.cqrs.persistence;

namespace MyShatteredPixelDungeon.scripts.model.run;

// 同一配置目录内跨局保留。查询前不启动磁盘记录，独立的无标题场景和模拟宿主不污染玩家数据。
public sealed class PlayerProgressModel
{
    public PlayerProgress? Current { get; internal set; }
    internal string? Directory { get; set; }
    internal string? ReadError { get; set; }
    internal bool Dirty { get; set; }
}
