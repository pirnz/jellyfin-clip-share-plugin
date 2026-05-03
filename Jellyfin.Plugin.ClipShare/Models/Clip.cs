using System;

namespace Jellyfin.Plugin.ClipShare.Models;

public enum ClipType
{
    Bookmark,
    FullClip
}

public class Clip
{
    public Guid Id { get; set; }
    public Guid MediaItemId { get; set; }
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public DateTime CreatedAt { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public long FileSize { get; set; }
    public bool IsProcessed { get; set; }
    public string? ThumbnailPath { get; set; }
    public ClipType Type { get; set; }
    public bool IsBookmark => Type == ClipType.Bookmark;
}
