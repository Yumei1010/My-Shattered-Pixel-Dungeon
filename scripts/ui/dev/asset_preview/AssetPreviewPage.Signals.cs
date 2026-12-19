using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.dev.asset_preview;

public partial class AssetPreviewPage
{
    private bool _signalsConnected;

    private void ConnectSignals()
    {
        if (_signalsConnected) return;

        _modeAnimationButton!.Pressed += OnSelectAnimationMode;
        _modeAtlasButton!.Pressed += OnSelectAtlasMode;
        _quitButton!.Pressed += OnQuitPressed;

        _playPauseButton!.Pressed += OnPlayPausePressed;
        _prevFrameButton!.Pressed += OnPrevFramePressed;
        _nextFrameButton!.Pressed += OnNextFramePressed;
        _scale1xButton!.Pressed += OnScale1xPressed;
        _scale2xButton!.Pressed += OnScale2xPressed;
        _scale4xButton!.Pressed += OnScale4xPressed;
        _guidesToggleButton!.Toggled += OnGuidesToggled;

        _atlasScale1xButton!.Pressed += OnAtlasScale1xPressed;
        _atlasScale2xButton!.Pressed += OnAtlasScale2xPressed;
        _atlasScale4xButton!.Pressed += OnAtlasScale4xPressed;

        _actorSprite!.FrameChanged += OnSpriteFrameChanged;
        _actorSprite.AnimationFinished += OnSpriteAnimationFinished;

        _audioSelector!.ItemSelected += OnAudioSelected;
        _audioPlayButton!.Pressed += OnAudioPlayPressed;
        _audioStopButton!.Pressed += OnAudioStopPressed;
        _audioPlayer!.Finished += OnAudioPlaybackFinished;

        _signalsConnected = true;
    }

#if DEBUG
    public override void _UnhandledKeyInput(InputEvent input)
    {
        if (input is not InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape }) return;
        GetViewport().SetInputAsHandled();
        var error = GetTree().ChangeSceneToFile(spd.SpdSessionNavigation.TitlePagePath);
        if (error != Error.Ok) GD.PushError($"Cannot return to title: {error}");
    }
#endif

    public override void _ExitTree()
    {
        // 子节点可能先于父节点退出；清理时只访问缓存引用并检查存活，不重新按唯一名查询。
        if (IsInstanceValid(_actorSprite))
        {
            _actorSprite!.Stop();
            if (_signalsConnected)
            {
                _actorSprite.FrameChanged -= OnSpriteFrameChanged;
                _actorSprite.AnimationFinished -= OnSpriteAnimationFinished;
            }
        }

        if (IsInstanceValid(_audioPlayer))
        {
            _audioPlayer!.Stop();
            _audioPlayer.Stream = null;
            if (_signalsConnected)
            {
                _audioPlayer.Finished -= OnAudioPlaybackFinished;
            }
        }

        if (_signalsConnected)
        {
            if (IsInstanceValid(_modeAnimationButton)) _modeAnimationButton!.Pressed -= OnSelectAnimationMode;
            if (IsInstanceValid(_modeAtlasButton)) _modeAtlasButton!.Pressed -= OnSelectAtlasMode;
            if (IsInstanceValid(_quitButton)) _quitButton!.Pressed -= OnQuitPressed;

            if (IsInstanceValid(_playPauseButton)) _playPauseButton!.Pressed -= OnPlayPausePressed;
            if (IsInstanceValid(_prevFrameButton)) _prevFrameButton!.Pressed -= OnPrevFramePressed;
            if (IsInstanceValid(_nextFrameButton)) _nextFrameButton!.Pressed -= OnNextFramePressed;
            if (IsInstanceValid(_scale1xButton)) _scale1xButton!.Pressed -= OnScale1xPressed;
            if (IsInstanceValid(_scale2xButton)) _scale2xButton!.Pressed -= OnScale2xPressed;
            if (IsInstanceValid(_scale4xButton)) _scale4xButton!.Pressed -= OnScale4xPressed;
            if (IsInstanceValid(_guidesToggleButton)) _guidesToggleButton!.Toggled -= OnGuidesToggled;

            if (IsInstanceValid(_atlasScale1xButton)) _atlasScale1xButton!.Pressed -= OnAtlasScale1xPressed;
            if (IsInstanceValid(_atlasScale2xButton)) _atlasScale2xButton!.Pressed -= OnAtlasScale2xPressed;
            if (IsInstanceValid(_atlasScale4xButton)) _atlasScale4xButton!.Pressed -= OnAtlasScale4xPressed;

            if (IsInstanceValid(_audioSelector)) _audioSelector!.ItemSelected -= OnAudioSelected;
            if (IsInstanceValid(_audioPlayButton)) _audioPlayButton!.Pressed -= OnAudioPlayPressed;
            if (IsInstanceValid(_audioStopButton)) _audioStopButton!.Pressed -= OnAudioStopPressed;

            _signalsConnected = false;
        }

        ClearButtonBindings(_actorButtonBindings);
        ClearButtonBindings(_animationButtonBindings);
        ClearButtonBindings(_atlasButtonBindings);

        _loadedSpriteFrames.Clear();
        _loadedTextures.Clear();
        _loadedAudios.Clear();
    }

    private static void ClearButtonBindings(List<(Button Button, Action Handler)> bindings)
    {
        foreach (var (button, handler) in bindings)
        {
            if (IsInstanceValid(button))
            {
                button.Pressed -= handler;
            }
        }

        bindings.Clear();
    }

    private void OnSelectAnimationMode() => SetViewMode(PreviewViewMode.MappedAnimation);
    private void OnSelectAtlasMode() => SetViewMode(PreviewViewMode.RegisteredAtlas);
    private void OnQuitPressed() => GetTree().Quit();
    private void OnScale1xPressed() => SetAnimationScale(1);
    private void OnScale2xPressed() => SetAnimationScale(2);
    private void OnScale4xPressed() => SetAnimationScale(4);
    private void OnAtlasScale1xPressed() => SetAtlasScale(1);
    private void OnAtlasScale2xPressed() => SetAtlasScale(2);
    private void OnAtlasScale4xPressed() => SetAtlasScale(4);
    private void OnPrevFramePressed() => StepFrame(-1);
    private void OnNextFramePressed() => StepFrame(1);
}
