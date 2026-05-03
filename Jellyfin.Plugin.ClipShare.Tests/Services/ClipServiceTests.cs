using System;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;
using Jellyfin.Plugin.ClipShare.Services;
using Xunit;

namespace Jellyfin.Plugin.ClipShare.Tests.Services;

public class ClipServiceTests : IAsyncLifetime
{
    private string _tempDir = string.Empty;
    private ClipRepository? _repository;
    private ClipService? _clipService;

    public async Task InitializeAsync()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
        _repository = new ClipRepository(_tempDir);
        _clipService = new ClipService(_repository, Path.Combine(_tempDir, "clipshare"));
        await Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
        await Task.CompletedTask;
    }

    [Fact]
    public async Task CreateBookmark_WithValidInput_ReturnsClip()
    {
        var mediaItemId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var timestamp = TimeSpan.FromMinutes(10);
        var title = "Test Bookmark";
        var description = "Test Description";

        var result = await _clipService!.CreateBookmarkAsync(mediaItemId, userId, timestamp, title, description);

        Assert.NotNull(result);
        Assert.Equal(mediaItemId, result.MediaItemId);
        Assert.Equal(userId, result.UserId);
        Assert.Equal(timestamp, result.StartTime);
        Assert.Equal(timestamp, result.EndTime);
        Assert.Equal(title, result.Title);
        Assert.Equal(description, result.Description);
        Assert.Equal(ClipType.Bookmark, result.Type);
        Assert.True(result.IsProcessed);
    }

    [Fact]
    public async Task CreateFullClip_WithValidInput_ReturnsClip()
    {
        var mediaItemId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var startTime = TimeSpan.FromMinutes(10);
        var endTime = TimeSpan.FromMinutes(15);
        var title = "Test Clip";
        var description = "Test Description";

        var result = await _clipService!.CreateFullClipAsync(mediaItemId, userId, startTime, endTime, title, description);

        Assert.NotNull(result);
        Assert.Equal(mediaItemId, result.MediaItemId);
        Assert.Equal(userId, result.UserId);
        Assert.Equal(startTime, result.StartTime);
        Assert.Equal(endTime, result.EndTime);
        Assert.Equal(title, result.Title);
        Assert.Equal(description, result.Description);
        Assert.Equal(ClipType.FullClip, result.Type);
        Assert.False(result.IsProcessed);
    }

    [Fact]
    public async Task GetClip_WithValidId_ReturnsClip()
    {
        var mediaItemId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await _clipService!.CreateBookmarkAsync(mediaItemId, userId, TimeSpan.FromMinutes(10), "Test", "Desc");
        Assert.NotNull(created);

        var retrieved = await _clipService.GetClipAsync(created.Id);

        Assert.NotNull(retrieved);
        Assert.Equal(created.Id, retrieved.Id);
        Assert.Equal(created.Title, retrieved.Title);
    }

    [Fact]
    public async Task GetClip_WithInvalidId_ReturnsNull()
    {
        var result = await _clipService!.GetClipAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    [Fact]
    public async Task DeleteClip_WithValidIdAndOwner_DeletesClip()
    {
        var mediaItemId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var created = await _clipService!.CreateBookmarkAsync(mediaItemId, userId, TimeSpan.FromMinutes(10), "Test", "Desc");
        Assert.NotNull(created);

        var result = await _clipService.DeleteClipAsync(created.Id, userId);

        Assert.True(result);
        var retrieved = await _clipService.GetClipAsync(created.Id);
        Assert.Null(retrieved);
    }

    [Fact]
    public async Task DeleteClip_WithUnauthorizedUser_ThrowsException()
    {
        var mediaItemId = Guid.NewGuid();
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();
        var created = await _clipService!.CreateBookmarkAsync(mediaItemId, userId, TimeSpan.FromMinutes(10), "Test", "Desc");
        Assert.NotNull(created);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => _clipService.DeleteClipAsync(created.Id, otherUserId));
    }

    [Fact]
    public void GetClipFilePath_ReturnsValidPath()
    {
        var clipId = Guid.NewGuid();
        var path = _clipService!.GetClipFilePath(clipId);

        Assert.NotNull(path);
        Assert.Contains(clipId.ToString(), path);
        Assert.EndsWith(".mp4", path);
    }

    [Fact]
    public void GetThumbnailPath_ReturnsValidPath()
    {
        var clipId = Guid.NewGuid();
        var path = _clipService!.GetThumbnailPath(clipId);

        Assert.NotNull(path);
        Assert.Contains(clipId.ToString(), path);
        Assert.EndsWith(".jpg", path);
    }
}
