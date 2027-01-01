using Vintagestory.API.Client;

namespace WarhammerOldWorld.Core.Audio.Client;

/// <summary>Мелодія мода. Гра гасить стару тему за дві секунди, а нам потрібен м'якший перехід.</summary>
public sealed class WarhammerTrack : MusicTrack
{
    /// <summary>Секунд, за які ця мелодія стихає.</summary>
    public float FadeSeconds { get; set; } = 4;

    public bool Ended => !loading && (Sound is null || Sound.IsDisposed || Sound.HasStopped);

    public override void FadeOut(float seconds, Action? onFadedOut = null) => base.FadeOut(Math.Max(seconds, FadeSeconds), onFadedOut);
}
