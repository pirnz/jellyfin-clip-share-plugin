using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Services;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.ClipShare.Api;

[ApiController]
[Route("ClipShare")]
public class ShareController : ControllerBase
{
    private readonly ShareService _shareService;
    private readonly ClipService _clipService;

    public ShareController(ShareService shareService, ClipService clipService)
    {
        _shareService = shareService;
        _clipService = clipService;
    }

    [HttpPost("Share/{clipId}")]
    public async Task<ActionResult> GenerateShareLink(Guid clipId, [FromBody] GenerateShareLinkRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var clip = await _clipService.GetClipAsync(clipId);
        if (clip == null)
        {
            return NotFound(new { error = "Clip not found" });
        }

        if (clip.UserId != userId)
        {
            return Forbid();
        }

        DateTime? expiresAt = null;
        if (request.ExpiresInDays.HasValue && request.ExpiresInDays > 0)
        {
            expiresAt = DateTime.UtcNow.AddDays(request.ExpiresInDays.Value);
        }

        var shareLink = await _shareService.CreateShareLinkAsync(
            clipId,
            expiresAt,
            request.MaxViews,
            request.Password,
            request.AllowedIPs);

        if (shareLink == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create share link" });
        }

        return Ok(new
        {
            shareUrl = $"/ClipShare/View/{shareLink.Token}",
            token = shareLink.Token,
            expiresAt = shareLink.ExpiresAt
        });
    }

    [HttpGet("View/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult> ViewClip(string token, [FromQuery] string? password = null)
    {
        var shareLink = await _shareService.GetShareLinkAsync(token);
        if (shareLink == null)
        {
            return NotFound(new { error = "Share link not found" });
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();

        var isValid = await _shareService.ValidateAccessAsync(shareLink, password, clientIp);
        if (!isValid)
        {
            return Unauthorized(new { error = "Access denied" });
        }

        var clip = await _clipService.GetClipAsync(shareLink.ClipId);
        if (clip == null)
        {
            return NotFound(new { error = "Clip not found" });
        }

        await _shareService.IncrementViewCountAsync(token);

        return Ok(new
        {
            clipId = clip.Id,
            title = clip.Title,
            description = clip.Description,
            duration = (clip.EndTime - clip.StartTime).TotalSeconds,
            videoUrl = $"/ClipShare/Video/{shareLink.Token}",
            createdAt = clip.CreatedAt
        });
    }

    [HttpGet("Video/{token}")]
    [AllowAnonymous]
    public async Task<ActionResult> GetVideo(string token)
    {
        var shareLink = await _shareService.GetShareLinkAsync(token);
        if (shareLink == null)
        {
            return NotFound();
        }

        var clientIp = HttpContext.Connection.RemoteIpAddress?.ToString();
        if (!await _shareService.ValidateAccessAsync(shareLink, null, clientIp))
        {
            return Unauthorized();
        }

        var clip = await _clipService.GetClipAsync(shareLink.ClipId);
        if (clip == null)
        {
            return NotFound();
        }

        if (string.IsNullOrEmpty(clip.FilePath) || !System.IO.File.Exists(clip.FilePath))
        {
            return NotFound(new { error = "Video file not found" });
        }

        var fileStream = System.IO.File.OpenRead(clip.FilePath);
        return File(fileStream, "video/mp4", enableRangeProcessing: true);
    }

    [HttpPost("Revoke/{token}")]
    public async Task<ActionResult> RevokeShareLink(string token)
    {
        var shareLink = await _shareService.GetShareLinkAsync(token);
        if (shareLink == null)
        {
            return NotFound(new { error = "Share link not found" });
        }

        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var clip = await _clipService.GetClipAsync(shareLink.ClipId);
        if (clip == null || clip.UserId != userId)
        {
            return Forbid();
        }

        var success = await _shareService.RevokeShareLinkAsync(token);
        return Ok(new { revoked = success });
    }

    private Guid GetCurrentUserId()
    {
        var userClaim = User?.FindFirst("sub");
        if (userClaim != null && Guid.TryParse(userClaim.Value, out var userId))
        {
            return userId;
        }

        return Guid.Empty;
    }
}

public class GenerateShareLinkRequest
{
    public int? ExpiresInDays { get; set; }
    public int? MaxViews { get; set; }
    public string? Password { get; set; }
    public List<string>? AllowedIPs { get; set; }
}
