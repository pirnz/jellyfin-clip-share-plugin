using System;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;
using Jellyfin.Plugin.ClipShare.Services;
using MediaBrowser.Controller.Net;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.ClipShare.Api;

[ApiController]
[Route("ClipShare")]
public class ClipController : ControllerBase
{
    private readonly ClipService _clipService;
    private readonly ShareService _shareService;
    private readonly ClipRepository _repository;

    public ClipController(
        ClipService clipService,
        ShareService shareService,
        ClipRepository repository)
    {
        _clipService = clipService;
        _shareService = shareService;
        _repository = repository;
    }

    [HttpPost("Bookmark")]
    public async Task<ActionResult> CreateBookmark([FromBody] CreateBookmarkRequest request)
    {
        if (string.IsNullOrEmpty(request.Title))
        {
            return BadRequest(new { error = "Title is required" });
        }

        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var clip = await _clipService.CreateBookmarkAsync(
            request.MediaItemId,
            userId,
            request.Timestamp,
            request.Title,
            request.Note ?? string.Empty);

        if (clip == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create bookmark" });
        }

        return Ok(new { bookmarkId = clip.Id, created = true });
    }

    [HttpPost("Create")]
    public async Task<ActionResult> CreateClip([FromBody] CreateClipRequest request)
    {
        if (string.IsNullOrEmpty(request.Title))
        {
            return BadRequest(new { error = "Title is required" });
        }

        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var clip = await _clipService.CreateFullClipAsync(
            request.MediaItemId,
            userId,
            request.StartTime,
            request.EndTime,
            request.Title,
            request.Description ?? string.Empty);

        if (clip == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to create clip" });
        }

        return Ok(new { clipId = clip.Id, status = "processing", estimatedTime = 45 });
    }

    [HttpGet("Clips")]
    public async Task<ActionResult> ListClips(int skip = 0, int limit = 50)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var clips = await _repository.GetClipsByUserAsync(userId, skip, limit);
        var total = await _repository.GetClipCountByUserAsync(userId);

        return Ok(new
        {
            items = clips,
            total = total,
            hasMore = (skip + limit) < total
        });
    }

    [HttpDelete("Clips/{clipId}")]
    public async Task<ActionResult> DeleteClip(Guid clipId)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        try
        {
            var success = await _clipService.DeleteClipAsync(clipId, userId);
            if (!success)
            {
                return NotFound(new { error = "Clip not found" });
            }

            return Ok(new { deleted = true });
        }
        catch (UnauthorizedAccessException)
        {
            return Forbid();
        }
    }

    [HttpPost("Bookmark/{bookmarkId}/Convert")]
    public async Task<ActionResult> ConvertBookmarkToClip(Guid bookmarkId, [FromBody] ConvertBookmarkRequest request)
    {
        var userId = GetCurrentUserId();
        if (userId == Guid.Empty)
        {
            return Unauthorized();
        }

        var bookmark = await _clipService.GetClipAsync(bookmarkId);
        if (bookmark == null)
        {
            return NotFound(new { error = "Bookmark not found" });
        }

        if (bookmark.UserId != userId)
        {
            return Forbid();
        }

        if (bookmark.Type != ClipType.Bookmark)
        {
            return BadRequest(new { error = "Item is not a bookmark" });
        }

        var endTime = bookmark.StartTime.Add(TimeSpan.FromSeconds(request.Duration ?? 30));

        var clip = await _clipService.CreateFullClipAsync(
            bookmark.MediaItemId,
            userId,
            bookmark.StartTime,
            endTime,
            bookmark.Title,
            bookmark.Description);

        if (clip == null)
        {
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to convert bookmark" });
        }

        return Ok(new { clipId = clip.Id, status = "processing" });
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

public class CreateBookmarkRequest
{
    public Guid MediaItemId { get; set; }
    public TimeSpan Timestamp { get; set; }
    public string? Title { get; set; }
    public string? Note { get; set; }
}

public class CreateClipRequest
{
    public Guid MediaItemId { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string? Title { get; set; }
    public string? Description { get; set; }
    public bool Transcode { get; set; }
    public string? Quality { get; set; }
}

public class ConvertBookmarkRequest
{
    public int? Duration { get; set; }
    public bool Transcode { get; set; }
}
