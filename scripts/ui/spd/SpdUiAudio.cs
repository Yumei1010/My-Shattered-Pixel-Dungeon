using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端 UI 音频与基础显示设置状态（无头模式下自动静音，不干扰自动化验证）。
/// </summary>
public static class SpdUiAudio
{
    private static AudioStream? _clickStream;

    public static bool MusicMuted { get; set; }
    public static bool SfxMuted { get; set; }
    public static float MusicVolumeLinear { get; set; } = 0.65f;
    public static float SfxVolumeLinear { get; set; } = 0.80f;

    public static bool IsHeadless =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    public static void PlayClick(Node host)
    {
        if (IsHeadless || SfxMuted || SfxVolumeLinear <= 0.001f || !GodotObject.IsInstanceValid(host))
            return;

        _clickStream ??= GD.Load<AudioStream>(SpdUiAtlas.SoundsRoot + "click.mp3");
        if (_clickStream is null)
            return;

        var player = new AudioStreamPlayer
        {
            Stream = _clickStream,
            VolumeDb = Mathf.LinearToDb(Mathf.Clamp(SfxVolumeLinear, 0.001f, 1f))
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

        if (IsHeadless || MusicMuted || MusicVolumeLinear <= 0.001f)
        {
            if (musicPlayer.Playing)
                musicPlayer.Stop();
            return;
        }

        musicPlayer.VolumeDb = Mathf.LinearToDb(Mathf.Clamp(MusicVolumeLinear, 0.001f, 1f));
        if (!musicPlayer.Playing)
            musicPlayer.Play();
    }
}
