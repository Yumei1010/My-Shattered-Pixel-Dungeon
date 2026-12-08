using System.Globalization;
using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.dev.asset_preview;

/// <summary>
/// A-002 独立开发素材验收台：直接消费 A-001 目录与 SpriteFrames，不涉及游戏业务模型或 CQRS。
/// </summary>
public partial class AssetPreviewPage : Control
{
    private enum PreviewViewMode
    {
        MappedAnimation,
        RegisteredAtlas
    }

    private AssetPreviewCatalog? _catalog;
    private readonly Dictionary<string, SpriteFrames> _loadedSpriteFrames = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Texture2D> _loadedTextures = new(StringComparer.Ordinal);
    private readonly Dictionary<string, AudioStream> _loadedAudios = new(StringComparer.Ordinal);

    private PreviewViewMode _viewMode = PreviewViewMode.MappedAnimation;
    private int _selectedActorIndex;
    private StringName _selectedAnimation = new();
    private bool _isAnimationPlaying;
    private int _animationScale = 4;

    private int _selectedAtlasIndex;
    private int _atlasScale = 2;

    private int _selectedAudioIndex;
    private string _audioStateNote = "已停止（默认）";

    public override void _Ready()
    {
        try
        {
            InitializeDependencies();
            _audioPlayer!.Autoplay = false;
            _audioPlayer.Stop();
            _atlasTextureRect!.TextureFilter = TextureFilterEnum.Nearest;
            _actorSprite!.TextureFilter = TextureFilterEnum.Nearest;

            _catalog = AssetPreviewCatalog.Load();
            _titleLabel!.Text = "素材验收台";
            _scopeNoticeLabel!.Text = $"A-002 开发预览 · 消费 A-001 目录（schema v{_catalog.SchemaVersion} / {_catalog.SourceCommit[..7]}）· 非地牢 Demo / 非可玩游戏";

            BuildActorButtons();
            BuildAtlasButtons();
            PopulateAudioSelector();
            ConnectSignals();

            if (_catalog.MappedAnimations.Count == 0)
                throw new InvalidOperationException("No mapped sprite_frames entries were found in A-001 catalog.");

            if (_catalog.RegisteredTextures.Count == 0)
                throw new InvalidOperationException("No registered texture entries were found in A-001 catalog.");

            if (_catalog.RegisteredAudios.Count == 0)
                throw new InvalidOperationException("No registered audio entries were found in A-001 catalog.");

            _guidesToggleButton!.SetPressedNoSignal(true);
            _previewStage!.SetShowGuides(true);

            SelectActor(0);
            SelectAtlas(0);
            SelectAudioEntry(0, "已停止（默认）");
            SetViewMode(PreviewViewMode.MappedAnimation);
        }
        catch (Exception exception)
        {
            GD.PushError($"Failed to initialize asset preview workbench: {exception}");
            GetTree().Quit(1);
        }
    }

    private void BuildActorButtons()
    {
        ClearContainerButtons(_actorButtonsContainer!, _actorButtonBindings);

        for (var i = 0; i < _catalog!.MappedAnimations.Count; i++)
        {
            var index = i;
            var entry = _catalog.MappedAnimations[i];
            var button = new Button
            {
                Name = $"ActorBtn_{SanitizeNodeName(entry.Id)}",
                Text = FormatActorButtonText(entry),
                ToggleMode = true,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            Action handler = () => SelectActor(index);
            button.Pressed += handler;
            _actorButtonsContainer!.AddChild(button);
            _actorButtonBindings.Add((button, handler));
        }
    }

    private void BuildAnimationButtons(SpriteFrames spriteFrames)
    {
        ClearContainerButtons(_animationButtonsContainer!, _animationButtonBindings);

        foreach (var animName in spriteFrames.GetAnimationNames())
        {
            var captured = new StringName(animName);
            var fps = spriteFrames.GetAnimationSpeed(captured);
            var frameCount = spriteFrames.GetFrameCount(captured);
            var button = new Button
            {
                Name = $"AnimBtn_{SanitizeNodeName(animName)}",
                Text = $"{animName} ({frameCount}f / {fps:0.#}fps)",
                ToggleMode = true,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            Action handler = () => SelectAnimation(captured);
            button.Pressed += handler;
            _animationButtonsContainer!.AddChild(button);
            _animationButtonBindings.Add((button, handler));
        }
    }

    private void BuildAtlasButtons()
    {
        ClearContainerButtons(_atlasButtonsContainer!, _atlasButtonBindings);

        for (var i = 0; i < _catalog!.RegisteredTextures.Count; i++)
        {
            var index = i;
            var entry = _catalog.RegisteredTextures[i];
            var sizeSuffix = entry.PixelSize is { } s ? $" ({s.X}x{s.Y})" : string.Empty;
            var button = new Button
            {
                Name = $"AtlasBtn_{SanitizeNodeName(entry.Id)}",
                Text = $"{entry.Id}{sizeSuffix}",
                ToggleMode = true,
                Alignment = HorizontalAlignment.Left,
                SizeFlagsHorizontal = SizeFlags.ExpandFill
            };
            Action handler = () => SelectAtlas(index);
            button.Pressed += handler;
            _atlasButtonsContainer!.AddChild(button);
            _atlasButtonBindings.Add((button, handler));
        }
    }

    private void PopulateAudioSelector()
    {
        _audioSelector!.Clear();
        for (var i = 0; i < _catalog!.RegisteredAudios.Count; i++)
        {
            var entry = _catalog.RegisteredAudios[i];
            _audioSelector.AddItem($"{entry.Id}  [{entry.SourceSymbol}]", i);
        }
    }

    private void SetViewMode(PreviewViewMode mode)
    {
        _viewMode = mode;
        var isAnimationMode = mode == PreviewViewMode.MappedAnimation;

        _modeAnimationButton!.SetPressedNoSignal(isAnimationMode);
        _modeAtlasButton!.SetPressedNoSignal(!isAnimationMode);

        _animationControlsPanel!.Visible = isAnimationMode;
        _animationViewportPanel!.Visible = isAnimationMode;

        _atlasControlsPanel!.Visible = !isAnimationMode;
        _atlasViewportPanel!.Visible = !isAnimationMode;

        RefreshMetadata();
    }

    private void SelectActor(int index)
    {
        if (_catalog is null || index < 0 || index >= _catalog.MappedAnimations.Count) return;

        _selectedActorIndex = index;
        var entry = _catalog.MappedAnimations[index];
        var spriteFrames = LoadSpriteFrames(entry);

        for (var i = 0; i < _actorButtonBindings.Count; i++)
        {
            _actorButtonBindings[i].Button.SetPressedNoSignal(i == index);
        }

        _actorSprite!.Stop();
        _actorSprite.SpriteFrames = spriteFrames;

        var frameSize = ResolveFrameSize(entry, spriteFrames);
        _previewStage!.Configure(frameSize, _animationScale);
        UpdateAnimationScaleButtons();

        BuildAnimationButtons(spriteFrames);

        var animationNames = spriteFrames.GetAnimationNames();
        if (animationNames.Length == 0)
            throw new InvalidOperationException($"SpriteFrames resource '{entry.ResourcePath}' contains no animations.");

        var initialAnim = spriteFrames.HasAnimation("idle")
            ? new StringName("idle")
            : new StringName(animationNames[0]);
        SelectAnimation(initialAnim);
    }

    private void SelectAnimation(StringName animationName)
    {
        var spriteFrames = _actorSprite!.SpriteFrames;
        if (spriteFrames is null || !spriteFrames.HasAnimation(animationName)) return;

        _selectedAnimation = animationName;
        _actorSprite.Animation = animationName;
        _actorSprite.Frame = 0;
        _actorSprite.FrameProgress = 0.0f;
        _actorSprite.Play(animationName);
        _isAnimationPlaying = true;

        var expectedBtnName = $"AnimBtn_{SanitizeNodeName(animationName.ToString())}";
        foreach (var (button, _) in _animationButtonBindings)
        {
            button.SetPressedNoSignal(button.Name == expectedBtnName);
        }

        UpdatePlayPauseButtonText();
        RefreshMetadata();
    }

    private void OnPlayPausePressed()
    {
        if (!IsInstanceValid(_actorSprite) || _actorSprite!.SpriteFrames is null) return;

        if (_isAnimationPlaying)
        {
            _actorSprite.Pause();
            _isAnimationPlaying = false;
        }
        else
        {
            var sf = _actorSprite.SpriteFrames;
            var frameCount = sf.GetFrameCount(_selectedAnimation);
            var loop = sf.GetAnimationLoopMode(_selectedAnimation) != SpriteFrames.LoopMode.None;
            if (!loop && frameCount > 0 && _actorSprite.Frame >= frameCount - 1)
            {
                _actorSprite.Frame = 0;
                _actorSprite.FrameProgress = 0.0f;
            }

            _actorSprite.Play(_selectedAnimation);
            _isAnimationPlaying = true;
        }

        UpdatePlayPauseButtonText();
        RefreshMetadata();
    }

    private void StepFrame(int delta)
    {
        if (!IsInstanceValid(_actorSprite) || _actorSprite!.SpriteFrames is null) return;

        var sf = _actorSprite.SpriteFrames;
        var frameCount = sf.GetFrameCount(_selectedAnimation);
        if (frameCount <= 0) return;

        _actorSprite.Pause();
        _isAnimationPlaying = false;

        var nextFrame = ((_actorSprite.Frame + delta) % frameCount + frameCount) % frameCount;
        _actorSprite.Frame = nextFrame;
        _actorSprite.FrameProgress = 0.0f;

        UpdatePlayPauseButtonText();
        RefreshMetadata();
    }

    private void SetAnimationScale(int scale)
    {
        _animationScale = scale;
        _previewStage!.SetPixelScale(scale);
        UpdateAnimationScaleButtons();
        RefreshMetadata();
    }

    private void UpdateAnimationScaleButtons()
    {
        _scale1xButton!.SetPressedNoSignal(_animationScale == 1);
        _scale2xButton!.SetPressedNoSignal(_animationScale == 2);
        _scale4xButton!.SetPressedNoSignal(_animationScale == 4);
    }

    private void OnGuidesToggled(bool toggledOn)
    {
        if (!IsInstanceValid(_previewStage)) return;
        _previewStage!.SetShowGuides(toggledOn);
        RefreshMetadata();
    }

    private void OnSpriteFrameChanged()
    {
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        RefreshMetadata();
    }

    private void OnSpriteAnimationFinished()
    {
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        _isAnimationPlaying = false;
        UpdatePlayPauseButtonText();
        RefreshMetadata();
    }

    private void SelectAtlas(int index)
    {
        if (_catalog is null || index < 0 || index >= _catalog.RegisteredTextures.Count) return;

        _selectedAtlasIndex = index;
        var entry = _catalog.RegisteredTextures[index];
        var texture = LoadTexture(entry);

        for (var i = 0; i < _atlasButtonBindings.Count; i++)
        {
            _atlasButtonBindings[i].Button.SetPressedNoSignal(i == index);
        }

        _atlasTextureRect!.Texture = texture;
        ApplyAtlasScale();
        RefreshMetadata();
    }

    private void SetAtlasScale(int scale)
    {
        if (scale is not (1 or 2 or 4))
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "Atlas scale must be 1, 2, or 4.");

        _atlasScale = scale;
        ApplyAtlasScale();
        RefreshMetadata();
    }

    private void ApplyAtlasScale()
    {
        _atlasScale1xButton!.SetPressedNoSignal(_atlasScale == 1);
        _atlasScale2xButton!.SetPressedNoSignal(_atlasScale == 2);
        _atlasScale4xButton!.SetPressedNoSignal(_atlasScale == 4);

        if (_atlasTextureRect!.Texture is null) return;

        var rawSize = new Vector2(_atlasTextureRect.Texture.GetWidth(), _atlasTextureRect.Texture.GetHeight());
        var scaledSize = rawSize * _atlasScale;
        _atlasTextureRect.TextureFilter = TextureFilterEnum.Nearest;
        _atlasTextureRect.ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize;
        _atlasTextureRect.StretchMode = TextureRect.StretchModeEnum.Scale;
        _atlasTextureRect.CustomMinimumSize = scaledSize;
        _atlasTextureRect.Size = scaledSize;

        var entry = _catalog!.RegisteredTextures[_selectedAtlasIndex];
        _atlasHeaderLabel!.Text = $"  完整图集（registered · 仅登记原图，未映射）| {entry.Id} | {(int)rawSize.X}x{(int)rawSize.Y} px | {_atlasScale}x";
    }

    private void OnAudioSelected(long index)
    {
        // 切换条目时必须先停止上一条音频，防止叠加或自动播放。
        SelectAudioEntry((int)index, "已停止（已切换音频，未自动播放）");
    }

    private void SelectAudioEntry(int index, string stateNote)
    {
        if (_catalog is null || index < 0 || index >= _catalog.RegisteredAudios.Count) return;

        _audioPlayer!.Stop();
        _selectedAudioIndex = index;
        _audioSelector!.Select(index);

        var entry = _catalog.RegisteredAudios[index];
        _audioPlayer.Stream = LoadAudio(entry);
        _audioStateNote = stateNote;
        UpdateAudioStatusLabel();
    }

    private void OnAudioPlayPressed()
    {
        if (_catalog is null || !IsInstanceValid(_audioPlayer)) return;

        var entry = _catalog.RegisteredAudios[_selectedAudioIndex];
        var stream = LoadAudio(entry);

        _audioPlayer!.Stop();
        _audioPlayer.Stream = stream;
        _audioPlayer.Play();
        _audioStateNote = "播放中";
        UpdateAudioStatusLabel();
    }

    private void OnAudioStopPressed()
    {
        if (!IsInstanceValid(_audioPlayer)) return;
        _audioPlayer!.Stop();
        _audioStateNote = "已停止";
        UpdateAudioStatusLabel();
    }

    private void OnAudioPlaybackFinished()
    {
        if (!IsInstanceValid(this) || !IsInsideTree()) return;
        _audioStateNote = "已停止（播放结束）";
        UpdateAudioStatusLabel();
    }

    private void UpdateAudioStatusLabel()
    {
        if (_catalog is null || !IsInstanceValid(_audioStatusLabel)) return;

        var entry = _catalog.RegisteredAudios[_selectedAudioIndex];
        _audioStatusLabel!.Text = $"音频 ID: {entry.Id} | 状态: {_audioStateNote} | 目录状态: {entry.Status}（仅预听加载控制）\n路径: {entry.ResourcePath}";
    }

    private void UpdatePlayPauseButtonText()
    {
        if (!IsInstanceValid(_playPauseButton)) return;
        _playPauseButton!.Text = _isAnimationPlaying ? "暂停" : "播放";
    }

    private void RefreshMetadata()
    {
        if (_catalog is null || !IsInstanceValid(_metadataLabel)) return;

        if (_viewMode == PreviewViewMode.MappedAnimation)
        {
            var entry = _catalog.MappedAnimations[_selectedActorIndex];
            var sf = _actorSprite!.SpriteFrames!;
            var fps = sf.GetAnimationSpeed(_selectedAnimation);
            var loop = sf.GetAnimationLoopMode(_selectedAnimation) != SpriteFrames.LoopMode.None;
            var frameCount = sf.GetFrameCount(_selectedAnimation);
            var frameSlot = frameCount > 0 ? Math.Clamp(_actorSprite.Frame, 0, frameCount - 1) : 0;
            var rectText = "N/A";
            if (frameCount > 0 && sf.GetFrameTexture(_selectedAnimation, frameSlot) is AtlasTexture atlas)
            {
                var r = atlas.Region;
                rectText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Rect2({r.Position.X:0}, {r.Position.Y:0}, {r.Size.X:0}, {r.Size.Y:0})");
            }

            var frameSize = _previewStage!.FrameSize;
            var offset = _previewStage.AnchorOffsetLogical;
            var tierText = entry.Tier.HasValue ? $"tier {entry.Tier.Value}" : "不适用（普通鼠）";
            var playState = _isAnimationPlaying ? "播放中" : "已暂停";

            _metadataLabel!.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"模式: 已映射角色动画（status = {entry.Status}） | 资源 ID: {entry.Id}\n" +
                $"资源路径: {entry.ResourcePath} | 源纹理: {entry.SourceTextureId}\n" +
                $"原版依据: {entry.SourceSymbol} | Tier: {tierText} | 原始帧大小: {frameSize.X}x{frameSize.Y} px\n" +
                $"动画: {_selectedAnimation} | fps: {fps:0.#} | 循环: {(loop ? "是" : "否")} | 状态: {playState} | 帧槽位: {frameSlot + 1}/{frameCount}\n" +
                $"当前裁切: {rectText} | 缩放: {_animationScale}x（最近邻） | 默认锚点偏移: ({offset.X:0.#}, {offset.Y:0.#}) px（16px 格底中心 + 6px perspectiveRaise）");
        }
        else
        {
            var entry = _catalog.RegisteredTextures[_selectedAtlasIndex];
            var rawSize = entry.PixelSize is { } s ? $"{s.X}x{s.Y} px" : "未知";
            var mappingHint = entry.Id switch
            {
                "texture.environment.sewers" => "下水道完整图集；Terrain -> 视觉变体 -> 图集坐标映射留待 A-003，此处不伪装为已完成映射。",
                "texture.environment.water0" => "水纹源图；滚动与裁切效果尚未移植，此处仅展示原图。",
                "texture.items" => "物品完整图集；物品帧 ID 留待后续内容包，此处不猜测物品索引。",
                "texture.hero.warrior" => "战士完整图集；已核对的 tier 0/1 帧请切换到“已映射角色动画”模式检查，其余 tier 未映射。",
                "texture.mob.rat" => "鼠完整图集；已核对的首行普通鼠帧请切换到“已映射角色动画”模式检查，其余行未映射。",
                _ => "UI 原始整图；九宫格、图标切分与交互语义留待后续依据，此处仅作整图核对。"
            };

            _metadataLabel!.Text =
                $"模式: 完整图集预览（status = {entry.Status} · 仅登记原图） | 资源 ID: {entry.Id}\n" +
                $"资源路径: {entry.ResourcePath}\n" +
                $"原版路径: {entry.SourcePath} | 原版符号: {entry.SourceSymbol}\n" +
                $"原始尺寸: {rawSize} | 缩放: {_atlasScale}x（最近邻，无平滑重绘）\n" +
                $"边界说明: {mappingHint}";
        }
    }

    private SpriteFrames LoadSpriteFrames(AssetPreviewEntry entry)
    {
        if (_loadedSpriteFrames.TryGetValue(entry.Id, out var cached)) return cached;

        var loaded = GD.Load<SpriteFrames>(entry.ResourcePath)
            ?? throw new InvalidOperationException($"Failed to load SpriteFrames resource: {entry.ResourcePath}");
        _loadedSpriteFrames[entry.Id] = loaded;
        return loaded;
    }

    private Texture2D LoadTexture(AssetPreviewEntry entry)
    {
        if (_loadedTextures.TryGetValue(entry.Id, out var cached)) return cached;

        var loaded = GD.Load<Texture2D>(entry.ResourcePath)
            ?? throw new InvalidOperationException($"Failed to load Texture2D resource: {entry.ResourcePath}");
        _loadedTextures[entry.Id] = loaded;
        return loaded;
    }

    private AudioStream LoadAudio(AssetPreviewEntry entry)
    {
        if (_loadedAudios.TryGetValue(entry.Id, out var cached)) return cached;

        var loaded = GD.Load<AudioStream>(entry.ResourcePath)
            ?? throw new InvalidOperationException($"Failed to load AudioStream resource: {entry.ResourcePath}");
        _loadedAudios[entry.Id] = loaded;
        return loaded;
    }

    private static Vector2I ResolveFrameSize(AssetPreviewEntry entry, SpriteFrames spriteFrames)
    {
        if (entry.FrameSize is { } size) return size;

        var names = spriteFrames.GetAnimationNames();
        if (names.Length > 0 && spriteFrames.GetFrameCount(names[0]) > 0 &&
            spriteFrames.GetFrameTexture(names[0], 0) is AtlasTexture atlas)
        {
            return new Vector2I((int)atlas.Region.Size.X, (int)atlas.Region.Size.Y);
        }

        throw new InvalidOperationException($"Unable to determine frame size for '{entry.Id}'.");
    }

    private static void ClearContainerButtons(Container container, List<(Button Button, Action Handler)> bindings)
    {
        ClearButtonBindings(bindings);
        foreach (var child in container.GetChildren())
        {
            container.RemoveChild(child);
            child.QueueFree();
        }
    }

    private static string FormatActorButtonText(AssetPreviewEntry entry)
    {
        var sizeText = entry.FrameSize is { } s ? $"{s.X}x{s.Y}" : "?";
        return entry.Id switch
        {
            "animation.hero.warrior.tier_0" => $"战士 Warrior · Tier 0 ({sizeText})",
            "animation.hero.warrior.tier_1" => $"战士 Warrior · Tier 1 ({sizeText})",
            "animation.mob.rat" => $"普通鼠 Rat ({sizeText})",
            _ => $"{entry.Id} ({sizeText})"
        };
    }

    private static string SanitizeNodeName(string value)
    {
        return value.Replace('.', '_').Replace('/', '_').Replace(':', '_');
    }
}
