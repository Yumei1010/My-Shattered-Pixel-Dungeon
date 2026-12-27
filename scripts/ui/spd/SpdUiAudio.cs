using Godot;

namespace MyShatteredPixelDungeon.scripts.ui.spd;

/// <summary>
/// 桌面端 UI 音频与基础显示设置状态（无头模式下自动静音，不干扰自动化验证）。
/// </summary>
public static class SpdUiAudio
{
    private static readonly Dictionary<string, AudioStream?> StreamCache = [];

    // 主线程跟踪仍在树中的一次性音效。设置变更立即生效，独立于背景音乐。
    private static readonly Dictionary<AudioStreamPlayer, float> ActiveSfx = [];
    private static readonly HashSet<Godot.Timer> PendingSfx = [];

    public static bool BackgroundMusic { get; set; } = true;
    public static bool MusicMuted { get; set; }
    public static bool SfxMuted
    {
        get;
        set
        {
            field = value;
            if (value) RefreshSfx();
        }
    }
    public static float MusicVolumeLinear { get; set; } = 0.65f;
    public static float SfxVolumeLinear
    {
        get;
        set
        {
            field = Math.Clamp(value, 0f, 1f);
            RefreshSfx();
        }
    } = 1f;

    // SPDSettings.SFXVol 使用平方曲线。相同单声道素材在 4.0.4 的双声道输出
    // 实测约为原始振幅的 0.40（miss / hit_strong），Godot 的默认输出是 1.0。
    private static float SfxGain => .4f * SfxVolumeLinear * SfxVolumeLinear;

    public static bool IsHeadless =>
        string.Equals(DisplayServer.GetName(), "headless", StringComparison.OrdinalIgnoreCase);

    public static void PlayClick(Node host) => PlaySfx(host, "click.mp3");

    internal static void PrepareSfx(params ReadOnlySpan<string> files)
    {
        if (IsHeadless || SfxMuted || SfxVolumeLinear <= .001f) return;
        foreach (var file in files) LoadSfx(file);
    }

    private static AudioStream? LoadSfx(string fileName)
    {
        if (!StreamCache.TryGetValue(fileName, out var stream))
        {
            var path = SpdUiAtlas.SoundsRoot + fileName;
            stream = ResourceLoader.Exists(path) ? GD.Load<AudioStream>(path) : null;
            if (stream is null)
                GD.PushError($"Missing or invalid sound effect: {path}");
            StreamCache[fileName] = stream;
        }
        return stream;
    }

    public static bool PlaySfx(Node host, string fileName, float volumeScale = 1.0f, float pitch = 1.0f, string? followUp = null)
    {
        if (IsHeadless || SfxMuted || SfxVolumeLinear <= 0.001f || volumeScale <= 0f ||
            !GodotObject.IsInstanceValid(host) || !host.IsInsideTree() || host.IsQueuedForDeletion())
            return false;

        var stream = LoadSfx(fileName);
        if (stream is null)
            return false;

        var player = new AudioStreamPlayer
        {
            Stream = stream,
            VolumeLinear = SfxGain * volumeScale,
            PitchScale = pitch
        };
        // 仅在自然播完后接续。静音、换层或离开页面都会先注销播放器。
        player.Finished += () =>
        {
            if (!ActiveSfx.ContainsKey(player)) return;
            Release(player);
            if (followUp != null) PlaySfx(host, followUp);
        };
        player.TreeExiting += () => Release(player);
        host.AddChild(player);
        ActiveSfx.Add(player, volumeScale);
        player.Play();
        if (player.Playing) return true;
        Release(player);
        return false;
    }

    internal static void PlayDelayed(Node host, string fileName, double delay)
    {
        if (IsHeadless || SfxMuted || SfxVolumeLinear <= .001f || !host.IsInsideTree() ||
            host.IsQueuedForDeletion() || LoadSfx(fileName) == null) return;

        // 用页面子节点计时。离开地牢、换层和静音会取消尚未触发的重击。
        var timer = new Godot.Timer { OneShot = true, WaitTime = delay };
        timer.Timeout += () =>
        {
            if (!PendingSfx.Remove(timer)) return;
            timer.QueueFree();
            PlaySfx(host, fileName);
        };
        timer.TreeExiting += () => PendingSfx.Remove(timer);
        host.AddChild(timer);
        PendingSfx.Add(timer);
        timer.Start();
    }

    private static void CancelDelayed(Node? host = null)
    {
        foreach (var timer in PendingSfx.ToArray())
            if (host == null || host.IsAncestorOf(timer))
            {
                PendingSfx.Remove(timer);
                timer.Stop();
                timer.QueueFree();
            }
    }

    public static void StopSfx(Node host)
    {
        if (!GodotObject.IsInstanceValid(host)) return;
        CancelDelayed(host);
        foreach (var player in ActiveSfx.Keys.ToArray())
            if (host.IsAncestorOf(player)) Release(player);
    }

    private static void RefreshSfx()
    {
        if (SfxMuted || SfxVolumeLinear <= .001f) CancelDelayed();
        foreach (var (player, scale) in ActiveSfx.ToArray())
        {
            if (SfxMuted || SfxVolumeLinear <= 0.001f)
                Release(player);
            else
                player.VolumeLinear = SfxGain * scale;
        }
    }

    private static void Release(AudioStreamPlayer player)
    {
        if (!ActiveSfx.Remove(player)) return;
        player.Stop();
        player.QueueFree();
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
