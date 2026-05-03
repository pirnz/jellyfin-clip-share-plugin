using System;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;

namespace Jellyfin.Plugin.ClipShare.Services;

public class ClipService
{
    private readonly ClipRepository _repository;
    private readonly string _clipStoragePath;

    public ClipService(ClipRepository repository, string clipStoragePath)
    {
        _repository = repository;
        _clipStoragePath = clipStoragePath;
        EnsureStorageDirectory();
    }

    private void EnsureStorageDirectory()
    {
        if (!Directory.Exists(_clipStoragePath))
        {
            Directory.CreateDirectory(_clipStoragePath);
        }
    }

    public async Task<Clip?> CreateBookmarkAsync(Guid mediaItemId, Guid userId, TimeSpan timestamp, string title, string description)
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = mediaItemId,
            UserId = userId,
            Title = title,
            Description = description,
            StartTime = timestamp,
            EndTime = timestamp,
            CreatedAt = DateTime.UtcNow,
            IsProcessed = true,
            Type = ClipType.Bookmark
        };

        return await _repository.InsertClipAsync(clip);
    }

    public async Task<Clip?> CreateFullClipAsync(Guid mediaItemId, Guid userId, TimeSpan startTime, TimeSpan endTime, string title, string description)
    {
        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = mediaItemId,
            UserId = userId,
            Title = title,
            Description = description,
            StartTime = startTime,
            EndTime = endTime,
            CreatedAt = DateTime.UtcNow,
            IsProcessed = false,
            Type = ClipType.FullClip
        };

        return await _repository.InsertClipAsync(clip);
    }

    public async Task<Clip?> GetClipAsync(Guid id)
    {
        return await _repository.GetClipAsync(id);
    }

    public async Task<bool> DeleteClipAsync(Guid id, Guid userId)
    {
        var clip = await _repository.GetClipAsync(id);
        if (clip == null)
        {
            return false;
        }

        if (clip.UserId != userId)
        {
            throw new UnauthorizedAccessException("User does not have permission to delete this clip");
        }

        if (!string.IsNullOrEmpty(clip.FilePath) && File.Exists(clip.FilePath))
        {
            File.Delete(clip.FilePath);
        }

        if (!string.IsNullOrEmpty(clip.ThumbnailPath) && File.Exists(clip.ThumbnailPath))
        {
            File.Delete(clip.ThumbnailPath);
        }

        return await _repository.DeleteClipAsync(id);
    }

    public string GetClipStoragePath()
    {
        return _clipStoragePath;
    }

    public string GetClipFilePath(Guid clipId)
    {
        ValidatePathSafety(_clipStoragePath);
        return Path.Combine(_clipStoragePath, $"{clipId}.mp4");
    }

    public string GetThumbnailPath(Guid clipId)
    {
        ValidatePathSafety(_clipStoragePath);
        return Path.Combine(_clipStoragePath, $"{clipId}_thumb.jpg");
    }

    private static void ValidatePathSafety(string basePath)
    {
        if (!Path.IsPathRooted(basePath))
        {
            throw new ArgumentException("Storage path must be absolute", nameof(basePath));
        }
    }
}
