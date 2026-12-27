using System;
using SilverDashboard.Core;
using Avalonia.Threading;

namespace SilverDashboard.Services;

/// <summary>AudioControl implementation that reports playback failures through the dashboard error handler.</summary>
public sealed class DashboardAudioControl : AudioControl
{
    private DashboardAudioControl(string path) : base(path)
    {
    }

    public static DashboardAudioControl? Load(string path)
    {
        try
        {
            return new DashboardAudioControl(path);
        }
        catch (Exception ex)
        {
            ReportError("AUDIO_LOAD", ex.Message, path);
            return null;
        }
    }

    public override void Play() => Run("AUDIO_PLAYBACK", base.Play);
    public override void Pause() => Run("AUDIO_PLAYBACK", base.Pause);
    public override void Stop() => Run("AUDIO_PLAYBACK", base.Stop);
    public override void SetVolume(float volume) => Run("AUDIO_PLAYBACK", () => base.SetVolume(volume));

    public override bool TrySeek(TimeSpan target)
    {
        try
        {
            return base.TrySeek(target);
        }
        catch (Exception ex)
        {
            ReportError("AUDIO_PLAYBACK", ex.Message, Source);
            return false;
        }
    }

    public override void Dispose() => Run("AUDIO_PLAYBACK", base.Dispose);

    private void Run(string code, Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            ReportError(code, ex.Message, Source);
        }
    }

    private static void ReportError(string code, string details, string? location = null)
    {
        if (Dispatcher.UIThread.CheckAccess())
            ErrorHandler.ShowError(code, details, location);
        else
            Dispatcher.UIThread.Post(() => ErrorHandler.ShowError(code, details, location));
    }
}
