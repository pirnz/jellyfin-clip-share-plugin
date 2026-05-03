using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;

namespace Jellyfin.Plugin.ClipShare.Services;

public class ShareService
{
    private readonly ClipRepository _repository;

    public ShareService(ClipRepository repository)
    {
        _repository = repository;
    }

    public async Task<ShareLink?> CreateShareLinkAsync(
        Guid clipId,
        DateTime? expiresAt = null,
        int? maxViews = null,
        string? password = null,
        List<string>? allowedIPs = null)
    {
        var token = GenerateToken();

        var shareLink = new ShareLink
        {
            Id = Guid.NewGuid(),
            ClipId = clipId,
            Token = token,
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = expiresAt,
            MaxViews = maxViews,
            ViewCount = 0,
            PasswordHash = password != null ? HashPassword(password) : null,
            IsActive = true,
            AllowedIPs = allowedIPs ?? new List<string>()
        };

        return await _repository.InsertShareLinkAsync(shareLink);
    }

    public async Task<ShareLink?> GetShareLinkAsync(string token)
    {
        return await _repository.GetShareLinkAsync(token);
    }

    public async Task<bool> ValidateAccessAsync(ShareLink shareLink, string? password = null, string? clientIp = null)
    {
        if (!shareLink.IsActive)
        {
            return false;
        }

        if (shareLink.IsExpired)
        {
            return false;
        }

        if (shareLink.IsViewLimitExceeded)
        {
            return false;
        }

        if (!string.IsNullOrEmpty(shareLink.PasswordHash))
        {
            if (string.IsNullOrEmpty(password) || !VerifyPassword(password, shareLink.PasswordHash))
            {
                return false;
            }
        }

        if (shareLink.AllowedIPs.Count > 0 && !string.IsNullOrEmpty(clientIp))
        {
            if (!IsIpAllowed(clientIp, shareLink.AllowedIPs))
            {
                return false;
            }
        }

        return true;
    }

    public async Task<bool> IncrementViewCountAsync(string token)
    {
        return await _repository.IncrementShareLinkViewCountAsync(token);
    }

    public async Task<bool> RevokeShareLinkAsync(string token)
    {
        return await _repository.RevokeShareLinkAsync(token);
    }

    private static string GenerateToken()
    {
        const string chars = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz";
        using var rng = RandomNumberGenerator.Create();
        var tokenBytes = new byte[32];
        rng.GetBytes(tokenBytes);

        var sb = new StringBuilder();
        foreach (var b in tokenBytes)
        {
            sb.Append(chars[b % chars.Length]);
        }

        return sb.ToString();
    }

    private static string HashPassword(string password)
    {
        using var sha256 = SHA256.Create();
        var hashedBytes = sha256.ComputeHash(Encoding.UTF8.GetBytes(password));
        return Convert.ToBase64String(hashedBytes);
    }

    private static bool VerifyPassword(string password, string hash)
    {
        var hashOfInput = HashPassword(password);
        return hashOfInput == hash;
    }

    private static bool IsIpAllowed(string clientIp, List<string> allowedIPs)
    {
        return allowedIPs.Contains(clientIp);
    }
}
