using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;
using Xunit;

namespace Jellyfin.Plugin.ClipShare.Tests.Data;

public class ClipRepositoryTests : IAsyncLifetime
{
    private string _tempDir = string.Empty;
    private ClipRepository? _repository;

    public async Task InitializeAsync()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
        _repository = new ClipRepository(_tempDir);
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
    public async Task InsertClip_WithValidClip_ReturnsClip()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test Clip",
            Description = "Test Description",
            StartTime = TimeSpan.FromMinutes(10),
            EndTime = TimeSpan.FromMinutes(15),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };

        var result = await _repository!.InsertClipAsync(clip);

        Assert.NotNull(result);
        Assert.Equal(clip.Id, result.Id);
        Assert.Equal(clip.Title, result.Title);
    }

    [Fact]
    public async Task GetClip_WithValidId_ReturnsClip()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test Clip",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(5),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.Bookmark
        };

        await _repository!.InsertClipAsync(clip);
        var result = await _repository.GetClipAsync(clip.Id);

        Assert.NotNull(result);
        Assert.Equal(clip.Id, result.Id);
        Assert.Equal(clip.Title, result.Title);
        Assert.Equal(ClipType.Bookmark, result.Type);
    }

    [Fact]
    public async Task GetClip_WithInvalidId_ReturnsNull()
    {
        var result = await _repository!.GetClipAsync(Guid.NewGuid());
        Assert.Null(result);
    }

    [Fact]
    public async Task GetClipsByUser_ReturnsUserClips()
    {
        var userId = Guid.NewGuid();
        var otherUserId = Guid.NewGuid();

        var clip1 = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = userId,
            Title = "Clip 1",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow.AddHours(-2),
            Type = ClipType.Bookmark
        };

        var clip2 = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = userId,
            Title = "Clip 2",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow.AddHours(-1),
            Type = ClipType.FullClip
        };

        var otherClip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = otherUserId,
            Title = "Other Clip",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.Bookmark
        };

        await _repository!.InsertClipAsync(clip1);
        await _repository.InsertClipAsync(clip2);
        await _repository.InsertClipAsync(otherClip);

        var result = await _repository.GetClipsByUserAsync(userId, 0, 50);

        Assert.NotNull(result);
        Assert.Equal(2, result.Count);
        Assert.All(result, c => Assert.Equal(userId, c.UserId));
    }

    [Fact]
    public async Task GetClipsByUser_WithPagination_ReturnsCorrectResults()
    {
        var userId = Guid.NewGuid();

        for (int i = 0; i < 10; i++)
        {
            var clip = new Clip
            {
                Id = Guid.NewGuid(),
                MediaItemId = Guid.NewGuid(),
                UserId = userId,
                Title = $"Clip {i}",
                StartTime = TimeSpan.Zero,
                EndTime = TimeSpan.FromMinutes(1),
                CreatedAt = DateTime.UtcNow.AddHours(-i),
                Type = ClipType.Bookmark
            };
            await _repository!.InsertClipAsync(clip);
        }

        var page1 = await _repository!.GetClipsByUserAsync(userId, 0, 5);
        var page2 = await _repository.GetClipsByUserAsync(userId, 5, 5);

        Assert.Equal(5, page1.Count);
        Assert.Equal(5, page2.Count);
        Assert.NotEqual(page1[0].Id, page2[0].Id);
    }

    [Fact]
    public async Task GetClipCountByUser_ReturnsCorrectCount()
    {
        var userId = Guid.NewGuid();

        for (int i = 0; i < 5; i++)
        {
            var clip = new Clip
            {
                Id = Guid.NewGuid(),
                MediaItemId = Guid.NewGuid(),
                UserId = userId,
                Title = $"Clip {i}",
                StartTime = TimeSpan.Zero,
                EndTime = TimeSpan.FromMinutes(1),
                CreatedAt = DateTime.UtcNow,
                Type = ClipType.Bookmark
            };
            await _repository!.InsertClipAsync(clip);
        }

        var count = await _repository!.GetClipCountByUserAsync(userId);

        Assert.Equal(5, count);
    }

    [Fact]
    public async Task DeleteClip_RemovesClip()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test Clip",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.Bookmark
        };

        await _repository!.InsertClipAsync(clip);
        var deleted = await _repository.DeleteClipAsync(clip.Id);
        var retrieved = await _repository.GetClipAsync(clip.Id);

        Assert.True(deleted);
        Assert.Null(retrieved);
    }

    [Fact]
    public async Task InsertShareLink_WithValidLink_ReturnsLink()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };
        await _repository!.InsertClipAsync(clip);

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid(),
            ClipId = clip.Id,
            Token = "test-token-123",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };

        var result = await _repository.InsertShareLinkAsync(shareLink);

        Assert.NotNull(result);
        Assert.Equal(shareLink.Token, result.Token);
        Assert.Equal(shareLink.ClipId, result.ClipId);
    }

    [Fact]
    public async Task GetShareLink_WithValidToken_ReturnsLink()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };
        await _repository!.InsertClipAsync(clip);

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid(),
            ClipId = clip.Id,
            Token = "unique-token",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
        await _repository.InsertShareLinkAsync(shareLink);

        var result = await _repository.GetShareLinkAsync("unique-token");

        Assert.NotNull(result);
        Assert.Equal("unique-token", result.Token);
    }

    [Fact]
    public async Task IncrementViewCount_IncrementsCount()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };
        await _repository!.InsertClipAsync(clip);

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid(),
            ClipId = clip.Id,
            Token = "test-token",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
        await _repository.InsertShareLinkAsync(shareLink);

        await _repository.IncrementShareLinkViewCountAsync("test-token");
        var result = await _repository.GetShareLinkAsync("test-token");

        Assert.NotNull(result);
        Assert.Equal(1, result.ViewCount);
    }

    [Fact]
    public async Task RevokeShareLink_DeactivatesLink()
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(1),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };
        await _repository!.InsertClipAsync(clip);

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid(),
            ClipId = clip.Id,
            Token = "revoke-token",
            CreatedAt = DateTime.UtcNow,
            IsActive = true
        };
        await _repository.InsertShareLinkAsync(shareLink);

        await _repository.RevokeShareLinkAsync("revoke-token");
        var result = await _repository.GetShareLinkAsync("revoke-token");

        Assert.NotNull(result);
        Assert.False(result.IsActive);
    }
}
