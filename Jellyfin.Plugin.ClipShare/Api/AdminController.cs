using System;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Jellyfin.Plugin.ClipShare.Api;

[ApiController]
[Route("ClipShare")]
[Authorize(Policy = "RequireAdministrator")]
public class AdminController : ControllerBase
{
    private readonly ClipService _clipService;

    public AdminController(ClipService clipService)
    {
        _clipService = clipService;
    }

    [HttpGet("Stats")]
    public ActionResult GetStats()
    {
        var storagePath = _clipService.GetClipStoragePath();
        long storageUsed = 0;

        if (Directory.Exists(storagePath))
        {
            var info = new DirectoryInfo(storagePath);
            storageUsed = GetDirectorySize(info);
        }

        return Ok(new
        {
            totalClips = 0,
            totalShares = 0,
            storageUsed = FormatBytes(storageUsed),
            activeShares = 0,
            generatedAt = DateTime.UtcNow
        });
    }

    private static long GetDirectorySize(DirectoryInfo directory)
    {
        long size = 0;
        try
        {
            foreach (var file in directory.GetFiles())
            {
                size += file.Length;
            }

            foreach (var subDir in directory.GetDirectories())
            {
                size += GetDirectorySize(subDir);
            }
        }
        catch
        {
        }

        return size;
    }

    private static string FormatBytes(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB", "TB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len = len / 1024;
        }

        return $"{len:0.##} {sizes[order]}";
    }
}
