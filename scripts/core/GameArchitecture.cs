using GFramework.Core.Abstractions.Architectures;
using GFramework.Core.Architectures;
using GFramework.Core.Environment;
using GFramework.Godot.Architectures;
using Godot;
using MyShatteredPixelDungeon.scripts.module;
using MyShatteredPixelDungeon.scripts.persistence;

namespace MyShatteredPixelDungeon.scripts.core;

public sealed class GameArchitecture(IArchitectureConfiguration configuration, IRunSaveStore? saveStore = null)
    : AbstractArchitecture(configuration, new DefaultEnvironment())
{
    protected override void InstallModules()
    {
        // 冒烟脚本可在架构初始化后设置 SPD_SAVE_DIR。Unix 下 CLR 环境副本看不到 Godot 的更新。
        InstallModule(new ApplicationModule(saveStore ?? AtomicFileRunSaveStore.CreateDefault(OS.GetEnvironment)));
    }
}
