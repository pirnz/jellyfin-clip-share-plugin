using System;
using System.Collections.Generic;

namespace Jellyfin.Plugin.ClipShare.Models;

public class ShareLink
{
    public Guid Id { get; set; }
    public Guid ClipId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? MaxViews { get; set; }
    public int ViewCount { get; set; }
    public string? PasswordHash { get; set; }
    public bool IsActive { get; set; }
    public List<string> AllowedIPs { get; set; } = new();

    public bool IsExpired => ExpiresAt.HasValue && DateTime.UtcNow > ExpiresAt;
    public bool IsViewLimitExceeded => MaxViews.HasValue && ViewCount >= MaxViews;
}
