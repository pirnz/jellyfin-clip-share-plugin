using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Data;
using Jellyfin.Plugin.ClipShare.Models;
using Jellyfin.Plugin.ClipShare.Services;
using Xunit;

namespace Jellyfin.Plugin.ClipShare.Tests.Services;

public class ShareServiceTests : IAsyncLifetime
{
    private string _tempDir = string.Empty;
    private ClipRepository? _repository;
    private ShareService? _shareService;
    private Guid _testClipId;

    public async Task InitializeAsync()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString());
        Directory.CreateDirectory(_tempDir);
        _repository = new ClipRepository(_tempDir);
        _shareService = new ShareService(_repository);

        var clip = new Clip
        {
            Id = Guid.NewGuid(),
            MediaItemId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            Title = "Test Clip",
            StartTime = TimeSpan.Zero,
            EndTime = TimeSpan.FromMinutes(5),
            CreatedAt = DateTime.UtcNow,
            Type = ClipType.FullClip
        };

        var created = await _repository.InsertClipAsync(clip);
        _testClipId = created!.Id;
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
    public async Task CreateShareLink_WithValidInput_ReturnsShareLink()
    {
        var expiresAt = DateTime.UtcNow.AddDays(7);

        var result = await _shareService!.CreateShareLinkAsync(_testClipId, expiresAt, 50);

        Assert.NotNull(result);
        Assert.Equal(_testClipId, result.ClipId);
        Assert.NotEmpty(result.Token);
        Assert.Equal(50, result.MaxViews);
        Assert.Equal(0, result.ViewCount);
        Assert.True(result.IsActive);
    }

    [Fact]
    public async Task CreateShareLink_WithPassword_HashesPassword()
    {
        var password = "test-password";
        var result = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, password);

        Assert.NotNull(result);
        Assert.NotEmpty(result.PasswordHash);
        Assert.NotEqual(password, result.PasswordHash);
    }

    [Fact]
    public async Task CreateShareLink_WithAllowedIPs_StoresIPs()
    {
        var allowedIPs = new List<string> { "192.168.1.1", "10.0.0.1" };
        var result = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, null, allowedIPs);

        Assert.NotNull(result);
        Assert.Equal(2, result.AllowedIPs.Count);
        Assert.Contains("192.168.1.1", result.AllowedIPs);
        Assert.Contains("10.0.0.1", result.AllowedIPs);
    }

    [Fact]
    public async Task GetShareLink_WithValidToken_ReturnsShareLink()
    {
        var created = await _shareService!.CreateShareLinkAsync(_testClipId);
        Assert.NotNull(created);

        var retrieved = await _shareService.GetShareLinkAsync(created.Token);

        Assert.NotNull(retrieved);
        Assert.Equal(created.Token, retrieved.Token);
    }

    [Fact]
    public async Task ValidateAccess_WithActiveLinkNoRestrictions_ReturnsTrue()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId);
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink);

        Assert.True(result);
    }

    [Fact]
    public async Task ValidateAccess_WithExpiredLink_ReturnsFalse()
    {
        var expiresAt = DateTime.UtcNow.AddHours(-1);
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, expiresAt);
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink);

        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAccess_WithExceededViewLimit_ReturnsFalse()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, null, 1);
        Assert.NotNull(shareLink);
        await _shareService.IncrementViewCountAsync(shareLink.Token);
        var reloaded = await _shareService.GetShareLinkAsync(shareLink.Token);
        Assert.NotNull(reloaded);

        var result = await _shareService.ValidateAccessAsync(reloaded);

        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAccess_WithPasswordProtectionCorrectPassword_ReturnsTrue()
    {
        var password = "secret";
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, password);
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink, password);

        Assert.True(result);
    }

    [Fact]
    public async Task ValidateAccess_WithPasswordProtectionWrongPassword_ReturnsFalse()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, "secret");
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink, "wrong-password");

        Assert.False(result);
    }

    [Fact]
    public async Task ValidateAccess_WithIPWhitelistAllowedIP_ReturnsTrue()
    {
        var allowedIPs = new List<string> { "192.168.1.1" };
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, null, allowedIPs);
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink, null, "192.168.1.1");

        Assert.True(result);
    }

    [Fact]
    public async Task ValidateAccess_WithIPWhitelistDeniedIP_ReturnsFalse()
    {
        var allowedIPs = new List<string> { "192.168.1.1" };
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId, null, null, null, allowedIPs);
        Assert.NotNull(shareLink);

        var result = await _shareService.ValidateAccessAsync(shareLink, null, "10.0.0.1");

        Assert.False(result);
    }

    [Fact]
    public async Task IncrementViewCount_IncrementsViewCount()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId);
        Assert.NotNull(shareLink);
        Assert.Equal(0, shareLink.ViewCount);

        await _shareService.IncrementViewCountAsync(shareLink.Token);
        var reloaded = await _shareService.GetShareLinkAsync(shareLink.Token);

        Assert.NotNull(reloaded);
        Assert.Equal(1, reloaded.ViewCount);
    }

    [Fact]
    public async Task RevokeShareLink_RevokesLink()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId);
        Assert.NotNull(shareLink);
        Assert.True(shareLink.IsActive);

        await _shareService.RevokeShareLinkAsync(shareLink.Token);
        var reloaded = await _shareService.GetShareLinkAsync(shareLink.Token);

        Assert.NotNull(reloaded);
        Assert.False(reloaded.IsActive);
    }

    [Fact]
    public async Task ValidateAccess_WithInactiveLink_ReturnsFalse()
    {
        var shareLink = await _shareService!.CreateShareLinkAsync(_testClipId);
        Assert.NotNull(shareLink);
        await _shareService.RevokeShareLinkAsync(shareLink.Token);
        var reloaded = await _shareService.GetShareLinkAsync(shareLink.Token);

        var result = await _shareService.ValidateAccessAsync(reloaded!);

        Assert.False(result);
    }
}
