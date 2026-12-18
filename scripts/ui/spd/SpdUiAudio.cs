using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端 UI 音频与基础显示设置状态（无头模式下自动静音，不干扰自动化验证）。
/// </summary>
public static class SpdUiAudio
{
    private static readonly Dictionary<string, AudioStream?> StreamCache = [];

    public static bool BackgroundMusic { get; set; } = true;
    public static bool MusicMuted { get; set; }
    public static bool SfxMuted { get; set; }
    public static float MusicVolumeLinear { get; set; } = 0.65f;
    public static float SfxVolumeLinear { get; set; } = 0.80f;

    public static bool IsHeadless =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    public static void PlayClick(Node host) => PlaySfx(host, "click.mp3");

    public static void PlaySfx(Node host, string fileName, float volumeScale = 1.0f)
    {
        if (IsHeadless || SfxMuted || SfxVolumeLinear <= 0.001f || !GodotObject.IsInstanceValid(host))
            return;

        if (!StreamCache.TryGetValue(fileName, out var stream))
        {
            stream = GD.Load<AudioStream>(SpdUiAtlas.SoundsRoot + fileName);
            StreamCache[fileName] = stream;
        }
        if (stream is null)
            return;

        var player = new AudioStreamPlayer
        {
            Stream = stream,
            VolumeDb = Mathf.LinearToDb(Mathf.Clamp(SfxVolumeLinear * volumeScale, 0.001f, 1f))
        };
        player.Finished += () =>
        {
            if (GodotObject.IsInstanceValid(player))
                player.QueueFree();
        };
        host.AddChild(player);
        player.Play();
    }

    public static void ApplyMusicState(AudioStreamPlayer? musicPlayer)
    {
        if (musicPlayer is null || !GodotObject.IsInstanceValid(musicPlayer))
            return;

        if (IsHeadless)
        {
            if (musicPlayer.Playing) musicPlayer.Stop();
            return;
        }

        if (!musicPlayer.HasMeta("focus_hook"))
        {
            // 播放器能多次进退树。树事件只装一次，窗口事件只在树内持有。
            musicPlayer.SetMeta("focus_hook", true);
            Window? window = null;
            void Pause() => musicPlayer.StreamPaused = !BackgroundMusic;
            void Resume() => musicPlayer.StreamPaused = false;
            void Enter()
            {
                window = musicPlayer.GetWindow();
                window.FocusExited += Pause;
                window.FocusEntered += Resume;
                RefreshPlayback(musicPlayer);
            }
            void Exit()
            {
                if (window != null)
                {
                    window.FocusExited -= Pause;
                    window.FocusEntered -= Resume;
                    window = null;
                }
                musicPlayer.Stop();
            }
            musicPlayer.TreeEntered += Enter;
            musicPlayer.TreeExiting += Exit;
            if (musicPlayer.IsInsideTree()) Enter();
            return;
        }

        if (musicPlayer.IsInsideTree()) RefreshPlayback(musicPlayer);
    }

    private static void RefreshPlayback(AudioStreamPlayer musicPlayer)
    {
        if (MusicMuted || MusicVolumeLinear <= 0.001f)
        {
            musicPlayer.Stop();
            return;
        }
        musicPlayer.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(MusicVolumeLinear, 0.001f, 1f));
        if (!musicPlayer.Playing)
            musicPlayer.Play();
    }
}
