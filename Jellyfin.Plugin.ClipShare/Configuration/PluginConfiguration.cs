using MediaBrowser.Model.Plugins;

namespace Jellyfin.Plugin.ClipShare.Configuration;

public class PluginConfiguration : BasePluginConfiguration
{
    public PluginConfiguration()
    {
        ClipStoragePath = string.Empty;
        DefaultQuality = "720p";
        VideoCodec = "h264";
        AudioCodec = "aac";
    }

    public string ClipStoragePath { get; set; }
    public long MaxClipSizeBytes { get; set; } = 500 * 1024 * 1024;
    public int MaxClipDurationSeconds { get; set; } = 300;
    public int MaxClipsPerUser { get; set; } = 50;
    public long MaxStoragePerUser { get; set; } = 5L * 1024 * 1024 * 1024;
    public bool EnableTranscoding { get; set; } = true;
    public string DefaultQuality { get; set; }
    public string VideoCodec { get; set; }
    public string AudioCodec { get; set; }
    public int DefaultExpirationDays { get; set; } = 30;
    public int MaxExpirationDays { get; set; } = 365;
    public bool RequirePassword { get; set; } = false;
    public bool AllowPublicSharing { get; set; } = true;
    public bool AutoDeleteExpired { get; set; } = true;
    public int CleanupIntervalHours { get; set; } = 24;
    public bool EnableAnalytics { get; set; } = false;
    public string WatermarkText { get; set; } = string.Empty;
    public bool EnableDownloads { get; set; } = true;
}
