using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.dev.asset_preview;

public partial class AssetPreviewPage
{
    private Label? _titleLabel;
    private Label? _scopeNoticeLabel;
    private Button? _modeAnimationButton;
    private Button? _modeAtlasButton;
    private Button? _quitButton;

    private Control? _animationControlsPanel;
    private Control? _atlasControlsPanel;
    private VBoxContainer? _actorButtonsContainer;
    private GridContainer? _animationButtonsContainer;
    private Button? _playPauseButton;
    private Button? _prevFrameButton;
    private Button? _nextFrameButton;
    private Button? _scale1xButton;
    private Button? _scale2xButton;
    private Button? _scale4xButton;
    private CheckButton? _guidesToggleButton;

    private VBoxContainer? _atlasButtonsContainer;
    private Button? _atlasScale1xButton;
    private Button? _atlasScale2xButton;
    private Button? _atlasScale4xButton;

    private Control? _animationViewportPanel;
    private Control? _atlasViewportPanel;
    private AssetPreviewStage? _previewStage;
    private AnimatedSprite2D? _actorSprite;
    private Label? _atlasHeaderLabel;
    private TextureRect? _atlasTextureRect;
    private Label? _metadataLabel;

    private OptionButton? _audioSelector;
    private Button? _audioPlayButton;
    private Button? _audioStopButton;
    private Label? _audioStatusLabel;
    private AudioStreamPlayer? _audioPlayer;

    private readonly List<(Button Button, Action Handler)> _actorButtonBindings = [];
    private readonly List<(Button Button, Action Handler)> _animationButtonBindings = [];
    private readonly List<(Button Button, Action Handler)> _atlasButtonBindings = [];

    private void InitializeDependencies()
    {
        _titleLabel = GetNode<Label>("%TitleLabel");
        _scopeNoticeLabel = GetNode<Label>("%ScopeNoticeLabel");
        _modeAnimationButton = GetNode<Button>("%ModeAnimationButton");
        _modeAtlasButton = GetNode<Button>("%ModeAtlasButton");
        _quitButton = GetNode<Button>("%QuitButton");

        _animationControlsPanel = GetNode<Control>("%AnimationControlsPanel");
        _atlasControlsPanel = GetNode<Control>("%AtlasControlsPanel");
        _actorButtonsContainer = GetNode<VBoxContainer>("%ActorButtonsContainer");
        _animationButtonsContainer = GetNode<GridContainer>("%AnimationButtonsContainer");
        _playPauseButton = GetNode<Button>("%PlayPauseButton");
        _prevFrameButton = GetNode<Button>("%PrevFrameButton");
        _nextFrameButton = GetNode<Button>("%NextFrameButton");
        _scale1xButton = GetNode<Button>("%Scale1xButton");
        _scale2xButton = GetNode<Button>("%Scale2xButton");
        _scale4xButton = GetNode<Button>("%Scale4xButton");
        _guidesToggleButton = GetNode<CheckButton>("%GuidesToggleButton");

        _atlasButtonsContainer = GetNode<VBoxContainer>("%AtlasButtonsContainer");
        _atlasScale1xButton = GetNode<Button>("%AtlasScale1xButton");
        _atlasScale2xButton = GetNode<Button>("%AtlasScale2xButton");
        _atlasScale4xButton = GetNode<Button>("%AtlasScale4xButton");

        _animationViewportPanel = GetNode<Control>("%AnimationViewportPanel");
        _atlasViewportPanel = GetNode<Control>("%AtlasViewportPanel");
        _previewStage = GetNode<AssetPreviewStage>("%PreviewStage");
        _actorSprite = GetNode<AnimatedSprite2D>("%ActorSprite");
        _atlasHeaderLabel = GetNode<Label>("%AtlasHeaderLabel");
        _atlasTextureRect = GetNode<TextureRect>("%AtlasTextureRect");
        _metadataLabel = GetNode<Label>("%MetadataLabel");

        _audioSelector = GetNode<OptionButton>("%AudioSelector");
        _audioPlayButton = GetNode<Button>("%AudioPlayButton");
        _audioStopButton = GetNode<Button>("%AudioStopButton");
        _audioStatusLabel = GetNode<Label>("%AudioStatusLabel");
        _audioPlayer = GetNode<AudioStreamPlayer>("%AudioPlayer");
    }
}
