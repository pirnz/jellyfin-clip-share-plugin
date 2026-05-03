# Jellyfin Clip Share Plugin - Specification

## 1. Overview

### 1.1 Purpose
A Jellyfin plugin that allows users to create and share short video clips from their media library with friends and family, without granting full library access.

### 1.2 Target Jellyfin Version
- Minimum: Jellyfin 10.8.x
- Target: Jellyfin 10.9.x+

### 1.3 Key Features
- **Quick Bookmark Mode**: One-click to save current moment while watching
- **Advanced Clip Mode**: Extract clips with precise start/end timestamps
- **User Profile Integration**: View and manage all clips/bookmarks in user profile
- Generate shareable links with optional expiration
- Privacy controls (password protection, view limits)
- Transcoding support for compatibility
- Email/SMS sharing integration (optional)
- Admin controls for quota management

---

## 2. Architecture

### 2.1 Plugin Structure
Based on Jellyfin's official plugin template structure:

```
Jellyfin.Plugin.ClipShare/
├── Jellyfin.Plugin.ClipShare/
│   ├── Api/
│   │   ├── ClipController.cs          # REST endpoints for clip operations
│   │   └── ShareController.cs         # Share link generation/validation
│   ├── Configuration/
│   │   ├── PluginConfiguration.cs     # Plugin settings (extends BasePluginConfiguration)
│   │   └── configPage.html            # Admin UI configuration page
│   ├── Services/
│   │   ├── ClipService.cs             # Clip creation/management
│   │   ├── TranscodingService.cs      # Video processing
│   │   └── ShareService.cs            # Share link management
│   ├── Models/
│   │   ├── Clip.cs                    # Clip metadata model
│   │   └── ShareLink.cs               # Share link model
│   ├── Data/
│   │   └── ClipRepository.cs          # Database operations (SQLite)
│   ├── Plugin.cs                       # Main plugin class (extends BasePlugin<PluginConfiguration>)
│   └── Jellyfin.Plugin.ClipShare.csproj
├── build.yaml                          # Plugin build configuration
├── README.md
└── Jellyfin.Plugin.ClipShare.sln
```

### 2.2 Technology Stack
- **Language**: C# (.NET 9.0)
- **Framework**: Jellyfin Plugin SDK
  - `Jellyfin.Model` (v10.11.3+) - Must match server version
  - `Jellyfin.Controller` (v10.11.3+) - Must match server version
- **Database**: SQLite (for clip metadata storage)
- **Video Processing**: FFmpeg (via Jellyfin's IMediaEncoder interface)
- **Web UI**: HTML/CSS/JavaScript (served via plugin configuration page)

---

## 3. Core Functionality

### 3.1 Clip Creation

#### 3.1.1 Clip Metadata
```csharp
public class Clip
{
    public Guid Id { get; set; }
    public Guid MediaItemId { get; set; }      // Source movie/episode ID
    public Guid UserId { get; set; }           // Creator user ID
    public string Title { get; set; }
    public string Description { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public DateTime CreatedAt { get; set; }
    public string FilePath { get; set; }       // Path to generated clip file
    public long FileSize { get; set; }
    public bool IsProcessed { get; set; }      // Transcoding status
    public string ThumbnailPath { get; set; }
    
    // New bookmark-related fields
    public ClipType Type { get; set; }         // Bookmark or FullClip
    public bool IsBookmark => Type == ClipType.Bookmark;
}

public enum ClipType
{
    Bookmark,      // Quick bookmark - just timestamp, no file generated
    FullClip       // Extracted video file with start/end
}
```

**Bookmark vs Full Clip:**
- **Bookmark**: Saves timestamp only, no video file created, instant
- **Full Clip**: Extracts actual video segment, requires processing time

#### 3.1.2 Creation Workflows

**A) Quick Bookmark (Instant)**
1. User clicks bookmark button during playback
2. Plugin saves timestamp + media reference to database
3. No video processing required
4. Returns immediately with bookmark ID
5. User can later convert bookmark to full clip

**B) Full Clip Creation**
1. User clicks clip button and selects duration
2. Plugin validates permissions and quota
3. FFmpeg extracts clip segment
4. Optional transcoding for web compatibility
5. Generate thumbnail from middle frame
6. Store metadata in database
7. Return clip ID to user

#### 3.1.3 FFmpeg Command Template
```bash
ffmpeg -ss {START_TIME} -i "{INPUT_FILE}" -t {DURATION} \
  -c:v libx264 -preset fast -crf 23 \
  -c:a aac -b:a 128k \
  -movflags +faststart \
  "{OUTPUT_FILE}"
```

### 3.2 Share Link Generation

#### 3.2.1 ShareLink Model
```csharp
public class ShareLink
{
    public Guid Id { get; set; }
    public Guid ClipId { get; set; }
    public string Token { get; set; }          // Unique share token
    public DateTime CreatedAt { get; set; }
    public DateTime? ExpiresAt { get; set; }
    public int? MaxViews { get; set; }
    public int ViewCount { get; set; }
    public string PasswordHash { get; set; }   // Optional password
    public bool IsActive { get; set; }
    public List<string> AllowedIPs { get; set; } // Optional IP whitelist
}
```

#### 3.2.2 Token Generation
- Format: `https://jellyfin.domain.com/clipshare/{TOKEN}`
- Token: 32-character cryptographically secure random string
- Base62 encoding for URL-safe tokens

#### 3.2.3 Access Control
- Expiration date checking
- View count limits
- Password verification (bcrypt hashed)
- IP whitelist validation
- Revocation support

### 3.3 Clip Playback

#### 3.3.1 Public Playback Page
```html
<!-- Minimal HTML page for unauthenticated viewing -->
<!DOCTYPE html>
<html>
<head>
    <title>Shared Clip</title>
    <meta name="viewport" content="width=device-width, initial-scale=1">
</head>
<body>
    <div class="clip-container">
        <h2 id="clip-title"></h2>
        <video id="player" controls></video>
        <p id="clip-description"></p>
        <div class="branding">Shared via Jellyfin</div>
    </div>
    <script src="player.js"></script>
</body>
</html>
```

#### 3.3.2 Video Delivery
- Direct file streaming via plugin API endpoint
- Range request support for seeking
- Adaptive bitrate (if multiple transcodes available)
- CORS headers for embedding

---

## 4. API Endpoints

### 4.1 Clip Management

#### POST `/ClipShare/Bookmark`
Create instant bookmark (no video file).

**Request Body:**
```json
{
  "mediaItemId": "uuid",
  "timestamp": "00:15:30",
  "title": "Awesome moment",
  "note": "Remember this scene"
}
```

**Response:**
```json
{
  "bookmarkId": "uuid",
  "created": true
}
```

#### POST `/ClipShare/Create`
Create a new clip from media item (with video extraction).

**Request Body:**
```json
{
  "mediaItemId": "uuid",
  "startTime": "00:15:30",
  "endTime": "00:17:45",
  "title": "Epic Scene",
  "description": "The best part of the movie",
  "transcode": true,
  "quality": "720p"
}
```

**Response:**
```json
{
  "clipId": "uuid",
  "status": "processing",
  "estimatedTime": 45
}
```

#### POST `/ClipShare/Bookmark/{bookmarkId}/Convert`
Convert bookmark to full clip.

**Request Body:**
```json
{
  "duration": 30,  // seconds from bookmark timestamp
  "transcode": true
}
```

#### GET `/ClipShare/Clips`
List all clips/bookmarks for current user.

**Query Parameters:**
- `skip`: Pagination offset
- `limit`: Results per page
- `sortBy`: `createdAt`, `title`, `duration`
- `type`: `bookmark`, `clip`, `all` (default: all)
- `mediaItemId`: Filter by specific media item

**Response:**
```json
{
  "items": [
    {
      "id": "uuid",
      "type": "bookmark",
      "mediaItemId": "uuid",
      "mediaTitle": "The Matrix",
      "timestamp": "00:15:30",
      "title": "Red pill scene",
      "createdAt": "2024-05-03T10:00:00Z",
      "thumbnailUrl": "/api/Items/uuid/Images/Primary?width=300"
    },
    {
      "id": "uuid",
      "type": "clip",
      "mediaItemId": "uuid",
      "mediaTitle": "Inception",
      "startTime": "01:23:45",
      "endTime": "01:25:00",
      "duration": 75,
      "title": "Hallway fight",
      "fileSize": 12582912,
      "isProcessed": true,
      "createdAt": "2024-05-02T15:30:00Z"
    }
  ],
  "total": 42,
  "hasMore": true
}
```

#### DELETE `/ClipShare/Clips/{clipId}`
Delete a clip/bookmark and associated files.

### 4.2 Share Management

#### POST `/ClipShare/Share/{clipId}`
Generate share link for a clip.

**Request Body:**
```json
{
  "expiresInDays": 7,
  "maxViews": 50,
  "password": "optional-password",
  "allowedIPs": ["192.168.1.0/24"]
}
```

**Response:**
```json
{
  "shareUrl": "https://server.com/clipshare/abc123...",
  "token": "abc123...",
  "expiresAt": "2024-05-10T12:00:00Z"
}
```

#### GET `/ClipShare/View/{token}`
Access shared clip (public endpoint).

**Query Parameters:**
- `password`: If password-protected

**Response:**
- HTML page with embedded player
- Or JSON metadata if requested

#### POST `/ClipShare/Revoke/{token}`
Revoke a share link.

### 4.3 Admin Endpoints

#### GET `/ClipShare/Stats`
System-wide statistics.

**Response:**
```json
{
  "totalClips": 1234,
  "totalShares": 5678,
  "storageUsed": "45.2 GB",
  "activeShares": 234
}
```

---

## 5. Configuration Options

### 5.1 Plugin Settings

```csharp
public class PluginConfiguration
{
    // Storage
    public string ClipStoragePath { get; set; }        // Default: {data}/clipshare/
    public long MaxClipSizeBytes { get; set; }         // Default: 500MB
    public int MaxClipDurationSeconds { get; set; }    // Default: 300 (5 min)
    
    // Quotas
    public int MaxClipsPerUser { get; set; }           // Default: 50
    public long MaxStoragePerUser { get; set; }        // Default: 5GB
    
    // Transcoding
    public bool EnableTranscoding { get; set; }        // Default: true
    public string DefaultQuality { get; set; }         // Default: "720p"
    public string VideoCodec { get; set; }             // Default: "h264"
    public string AudioCodec { get; set; }             // Default: "aac"
    
    // Sharing
    public int DefaultExpirationDays { get; set; }     // Default: 30
    public int MaxExpirationDays { get; set; }         // Default: 365
    public bool RequirePassword { get; set; }          // Default: false
    public bool AllowPublicSharing { get; set; }       // Default: true
    
    // Cleanup
    public bool AutoDeleteExpired { get; set; }        // Default: true
    public int CleanupIntervalHours { get; set; }      // Default: 24
    
    // Advanced
    public bool EnableAnalytics { get; set; }          // Track views, default: false
    public string WatermarkText { get; set; }          // Optional watermark
    public bool EnableDownloads { get; set; }          // Allow downloads, default: true
}
```

### 5.2 User Permissions
- **Create Clips**: Which users can create clips
- **Share Externally**: Which users can generate public links
- **Admin**: Manage all clips system-wide

---

## 6. Database Schema

### 6.1 SQLite Tables

The plugin uses SQLite for storing clip and share link metadata. Database file location: `{data-directory}/plugins/configurations/Jellyfin.Plugin.ClipShare.db`

```sql
-- Clips table (supports both bookmarks and full clips)
CREATE TABLE Clips (
    Id TEXT PRIMARY KEY,
    MediaItemId TEXT NOT NULL,
    UserId TEXT NOT NULL,
    Title TEXT NOT NULL,
    Description TEXT,
    Type INTEGER NOT NULL DEFAULT 1,  -- 0=Bookmark, 1=FullClip
    StartTime INTEGER NOT NULL,       -- Milliseconds
    EndTime INTEGER,                  -- Milliseconds (NULL for bookmarks)
    CreatedAt INTEGER NOT NULL,
    FilePath TEXT,                    -- NULL for bookmarks
    FileSize INTEGER DEFAULT 0,
    IsProcessed INTEGER DEFAULT 0,
    ThumbnailPath TEXT
);

-- ShareLinks table
CREATE TABLE ShareLinks (
    Id TEXT PRIMARY KEY,
    ClipId TEXT NOT NULL,
    Token TEXT UNIQUE NOT NULL,
    CreatedAt INTEGER NOT NULL,
    ExpiresAt INTEGER,
    MaxViews INTEGER,
    ViewCount INTEGER DEFAULT 0,
    PasswordHash TEXT,
    AllowedIPs TEXT,  -- JSON array
    IsActive INTEGER DEFAULT 1,
    FOREIGN KEY (ClipId) REFERENCES Clips(Id) ON DELETE CASCADE
);

-- ViewHistory table (optional, for analytics)
CREATE TABLE ViewHistory (
    Id TEXT PRIMARY KEY,
    ShareLinkId TEXT NOT NULL,
    ViewedAt INTEGER NOT NULL,
    IpAddress TEXT,
    UserAgent TEXT,
    FOREIGN KEY (ShareLinkId) REFERENCES ShareLinks(Id) ON DELETE CASCADE
);

-- Indexes for performance
CREATE INDEX idx_clips_userid ON Clips(UserId);
CREATE INDEX idx_clips_mediaid ON Clips(MediaItemId);
CREATE INDEX idx_clips_type ON Clips(Type);
CREATE INDEX idx_clips_userid_type ON Clips(UserId, Type);
CREATE INDEX idx_sharelinks_clipid ON ShareLinks(ClipId);
CREATE INDEX idx_sharelinks_token ON ShareLinks(Token);
CREATE INDEX idx_sharelinks_expires ON ShareLinks(ExpiresAt);
```

---

## 7. Plugin Implementation Details

### 7.1 Main Plugin Class

```csharp
using System;
using MediaBrowser.Common.Configuration;
using MediaBrowser.Common.Plugins;
using MediaBrowser.Model.Serialization;
using Jellyfin.Plugin.ClipShare.Configuration;

namespace Jellyfin.Plugin.ClipShare
{
    public class Plugin : BasePlugin<PluginConfiguration>
    {
        public Plugin(
            IApplicationPaths applicationPaths, 
            IXmlSerializer xmlSerializer
        ) : base(applicationPaths, xmlSerializer)
        {
            Instance = this;
        }

        public override string Name => "Clip Share";
        
        public override Guid Id => Guid.Parse("a1b2c3d4-e5f6-7890-abcd-ef1234567890");
        
        public override string Description => 
            "Create and share video clips from your media library";
        
        public static Plugin? Instance { get; private set; }
    }
}
```

### 7.2 Service Registration (IPluginServiceRegistrator)

Use dependency injection to register services:

```csharp
using MediaBrowser.Controller.Plugins;
using Microsoft.Extensions.DependencyInjection;

namespace Jellyfin.Plugin.ClipShare
{
    public class PluginServiceRegistrator : IPluginServiceRegistrator
    {
        public void RegisterServices(IServiceCollection serviceCollection)
        {
            serviceCollection.AddSingleton<ClipService>();
            serviceCollection.AddSingleton<ShareService>();
            serviceCollection.AddSingleton<TranscodingService>();
            serviceCollection.AddSingleton<ClipRepository>();
        }
    }
}
```

### 7.3 Background Task (IHostedService)

For cleanup of expired clips:

```csharp
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Jellyfin.Plugin.ClipShare.Services
{
    public class CleanupService : IHostedService, IDisposable
    {
        private readonly ILogger<CleanupService> _logger;
        private readonly ShareService _shareService;
        private Timer? _timer;

        public CleanupService(
            ILogger<CleanupService> logger,
            ShareService shareService)
        {
            _logger = logger;
            _shareService = shareService;
        }

        public Task StartAsync(CancellationToken cancellationToken)
        {
            _logger.LogInformation("Cleanup Service started");
            // Run cleanup every hour
            _timer = new Timer(
                DoWork, 
                null, 
                TimeSpan.Zero,
                TimeSpan.FromHours(1)
            );
            return Task.CompletedTask;
        }

        private void DoWork(object? state)
        {
            _shareService.CleanupExpiredLinks();
        }

        public Task StopAsync(CancellationToken cancellationToken)
        {
            _timer?.Change(Timeout.Infinite, 0);
            return Task.CompletedTask;
        }

        public void Dispose()
        {
            _timer?.Dispose();
        }
    }
}
```

### 7.4 Project File (.csproj)

```xml
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <TargetFramework>net9.0</TargetFramework>
    <RootNamespace>Jellyfin.Plugin.ClipShare</RootNamespace>
    <AssemblyVersion>1.0.0.0</AssemblyVersion>
    <FileVersion>1.0.0.0</FileVersion>
    <Nullable>enable</Nullable>
  </PropertyGroup>

  <ItemGroup>
    <PackageReference Include="Jellyfin.Controller" Version="10.11.3">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Jellyfin.Model" Version="10.11.3">
      <ExcludeAssets>runtime</ExcludeAssets>
    </PackageReference>
    <PackageReference Include="Microsoft.Data.Sqlite" Version="8.0.0" />
  </ItemGroup>

  <ItemGroup>
    <EmbeddedResource Include="Configuration\configPage.html" />
  </ItemGroup>
</Project>
```

**Critical Notes:**
- Package versions MUST match your Jellyfin server version
- `ExcludeAssets` prevents runtime conflicts with server libraries
- Configuration page HTML must be embedded resource

---

## 8. Deployment & Distribution

### 8.1 Build Configuration (build.yaml)

```yaml
---
name: "Jellyfin.Plugin.ClipShare"
guid: "a1b2c3d4-e5f6-7890-abcd-ef1234567890"
version: "1.0.0"
targetAbi: "10.11.0"
framework: "net9.0"
owner: "YourUsername"
overview: "Create and share video clips from your media library"
description: >
  Clip Share allows Jellyfin users to extract short clips from movies and TV shows
  and share them with friends and family via secure, expiring links without
  granting full library access.
category: "General"
artifacts:
  - "Jellyfin.Plugin.ClipShare.dll"
changelog: >
  Initial release
```

### 8.2 Plugin Repository (manifest.json)

Create a repository for distribution:

```json
[
  {
    "guid": "a1b2c3d4-e5f6-7890-abcd-ef1234567890",
    "name": "Clip Share",
    "description": "Create and share video clips from your media library",
    "overview": "Share movie and TV clips with friends and family",
    "owner": "YourUsername",
    "category": "General",
    "versions": [
      {
        "version": "1.0.0",
        "changelog": "Initial release",
        "targetAbi": "10.11.0.0",
        "sourceUrl": "https://github.com/username/jellyfin-plugin-clipshare/releases/download/v1.0.0/jellyfin-plugin-clipshare_1.0.0.zip",
        "checksum": "sha256-checksum-here",
        "timestamp": "2024-05-03T00:00:00Z"
      }
    ]
  }
]
```

### 8.3 Installation

**Via Plugin Catalog:**
1. Add repository URL to Jellyfin's plugin repositories
2. Install from catalog in admin dashboard

**Manual Installation:**
1. Build the plugin: `dotnet publish`
2. Copy DLL to: `{jellyfin-data}/plugins/ClipShare/`
3. Restart Jellyfin server

**Installation Paths:**
- **Windows (Direct)**: `%LocalAppData%\jellyfin\plugins\ClipShare\`
- **Windows (Tray)**: `%ProgramData%\Jellyfin\Server\plugins\ClipShare\`
- **Linux**: `/var/lib/jellyfin/plugins/ClipShare/`
- **Docker**: `/config/plugins/ClipShare/`

---

## 9. Security Considerations

### 9.1 Authentication & Authorization
- All API endpoints require valid Jellyfin user session (except public share view)
- Verify user owns clip before allowing modification/deletion
- Rate limiting on clip creation to prevent abuse
- Validate media item access permissions before clip creation

### 9.2 Share Link Security
- Cryptographically secure token generation (32+ bytes)
- Optional password protection (bcrypt hashed)
- IP whitelisting support
- View count limits
- Automatic expiration
- Admin ability to revoke any share link

### 9.3 File System Security
- Store clips in plugin-controlled directory outside web root
- Validate all file paths to prevent directory traversal
- Set appropriate file permissions (read-only for generated clips)
- Clean up orphaned files on clip deletion

### 9.4 Input Validation
- Sanitize all user inputs (titles, descriptions)
- Validate timestamp ranges (prevent negative durations, overflow)
- Limit clip duration (configurable maximum)
- Validate FFmpeg commands to prevent injection

---

## 10. Testing Strategy

### 10.1 Unit Tests
- Clip creation logic
- Share link generation and validation
- Quota enforcement
- Time range validation

### 10.2 Integration Tests
- FFmpeg transcoding workflows
- Database operations
- API endpoint responses
- File system operations

### 10.3 Manual Testing Scenarios
1. Create clip from movie
2. Generate share link with password
3. Access clip via public link
4. Test expiration handling
5. Verify quota limits
6. Test concurrent clip creation
7. Cleanup of expired shares

---

## 11. Future Enhancements

### 11.1 Potential Features
- Social media integration (direct posting)
- Collaborative playlists of clips
- Clip commenting system
- Watermarking support
- Multiple quality options per clip
- Gif generation from clips
- Subtitle inclusion in clips
- Audio-only clip extraction
- Batch clip creation
- Clip collections/playlists

### 11.2 Performance Optimizations
- Queue-based transcoding for large clips
- Thumbnail caching
- CDN integration for share links
- Progressive web app for mobile viewing

---

## 14. UI Integration Feasibility & Alternative Approaches

### 14.1 Current State of Jellyfin Client UI Modification

**The Challenge:**
Jellyfin plugins are server-side C# components that cannot directly modify client UI elements. Each Jellyfin client (Web, Android, Android TV, iOS, Desktop) is a separate codebase with different technology stacks, making unified UI modifications extremely difficult.

**Current Limitations:**
- **No official plugin API** for adding UI buttons/controls to native clients
- **Server plugins cannot inject UI elements** into Android/iOS/TV apps
- **Web client modifications** require JavaScript injection workarounds
- **Each client would need separate implementation** (no cross-platform solution)

### 14.2 Web Client UI Integration - FEASIBLE ✓

**Approach: JavaScript Injection Plugin**

Your desired "clip button" in the web player IS achievable using JavaScript injection plugins like:
- [Jellyfin-JavaScript-Injector](https://github.com/n00bcodr/Jellyfin-JavaScript-Injector)
- [Jellyfin-Enhanced](https://github.com/n00bcodr/Jellyfin-Enhanced)
- [KefinTweaks](https://github.com/ranaldsgift/KefinTweaks)

**Implementation Strategy:**

1. **Backend (Server Plugin):**
   - Create REST API endpoints for clip/bookmark creation
   - Handle FFmpeg processing, storage, share link generation
   - Serve custom profile page via plugin

2. **Frontend (JavaScript Injection):**
   - Inject buttons into video player controls (bookmark + clip)
   - Add "My Clips" tab to user profile/menu
   - Hook into Jellyfin's video player API
   - Display modals for clip creation and management

#### In-Player Controls

**Two Button Approach:**

```
┌─────────────────────────────────────────────────┐
│  Video Player                                    │
│                                                  │
│  ▶ ❚❚  ⏮  ⏭  [🔖 Bookmark] [✂️ Create Clip]   │
│  ━━━━━━━━━━━━━━●━━━━━━━━━  1:23:45 / 2:15:30   │
│  🔊 ⚙️ CC 📺                                     │
└─────────────────────────────────────────────────┘
```

**Button Behaviors:**

1. **🔖 Bookmark Button** (Quick action)
   - Single click → instantly saves current timestamp
   - Shows brief toast: "Bookmark saved at 1:23:45"
   - Optional: Hold for 2s to add quick note

2. **✂️ Create Clip Button** (Advanced)
   - Opens modal with controls:
     - Start time (pre-filled with current timestamp)
     - Duration slider (5s to 5min)
     - Title input
     - Create button

**Example JavaScript for Player Buttons:**

```javascript
// Injected via JavaScript Injector plugin
(function() {
    'use strict';
    
    function addClipButtons() {
        const videoOsd = document.querySelector('.videoOsdBottom');
        if (!videoOsd || document.querySelector('.bookmark-btn')) return;
        
        const btnGroup = videoOsd.querySelector('.btnVideoOsdSettings').parentElement;
        
        // Bookmark button (instant save)
        const bookmarkBtn = createButton({
            icon: 'bookmark_border',
            title: 'Bookmark this moment',
            className: 'bookmark-btn',
            onClick: createQuickBookmark
        });
        
        // Clip button (advanced modal)
        const clipBtn = createButton({
            icon: 'content_cut',
            title: 'Create clip',
            className: 'clip-btn',
            onClick: showClipDialog
        });
        
        btnGroup.appendChild(bookmarkBtn);
        btnGroup.appendChild(clipBtn);
    }
    
    function createQuickBookmark() {
        const currentTime = getCurrentPlayerTime();
        const mediaId = getCurrentMediaId();
        const mediaTitle = getCurrentMediaTitle();
        
        fetch('/ClipShare/Bookmark', {
            method: 'POST',
            headers: { 
                'Content-Type': 'application/json',
                'X-Emby-Token': ApiClient.accessToken()
            },
            body: JSON.stringify({
                mediaItemId: mediaId,
                timestamp: formatTime(currentTime),
                title: `${mediaTitle} @ ${formatTime(currentTime)}`
            })
        })
        .then(res => res.json())
        .then(data => {
            showToast(`✓ Bookmark saved at ${formatTime(currentTime)}`);
        });
    }
    
    function showClipDialog() {
        const currentTime = getCurrentPlayerTime();
        const modal = createClipModal({
            startTime: currentTime,
            defaultDuration: 30,
            onSubmit: createClip
        });
        document.body.appendChild(modal);
    }
    
    function createClipModal({ startTime, defaultDuration, onSubmit }) {
        const modal = document.createElement('div');
        modal.className = 'clip-modal-overlay';
        modal.innerHTML = `
            <div class="clip-modal">
                <h2>Create Clip</h2>
                <div class="form-group">
                    <label>Start Time</label>
                    <input type="text" id="clip-start" value="${formatTime(startTime)}">
                </div>
                <div class="form-group">
                    <label>Duration: <span id="duration-value">${defaultDuration}s</span></label>
                    <input type="range" id="clip-duration" min="5" max="300" value="${defaultDuration}">
                </div>
                <div class="form-group">
                    <label>Title (optional)</label>
                    <input type="text" id="clip-title" placeholder="Epic scene">
                </div>
                <div class="button-group">
                    <button class="btn-cancel">Cancel</button>
                    <button class="btn-create">Create Clip</button>
                </div>
            </div>
        `;
        
        // Event listeners...
        modal.querySelector('.btn-create').onclick = () => {
            onSubmit({
                startTime: modal.querySelector('#clip-start').value,
                duration: parseInt(modal.querySelector('#clip-duration').value),
                title: modal.querySelector('#clip-title').value
            });
            modal.remove();
        };
        
        return modal;
    }
    
    // Initialize
    document.addEventListener('viewshow', addClipButtons);
    setInterval(addClipButtons, 2000); // Fallback
})();
```

#### User Profile Integration

**Add "My Clips" Section to User Menu:**

```
┌─────────────────────────────────┐
│  User Menu                      │
├─────────────────────────────────┤
│  Home                           │
│  Favorites                      │
│  My Clips & Bookmarks    ← NEW  │
│  Settings                       │
│  Sign Out                       │
└─────────────────────────────────┘
```

**Profile Page Layout:**

```
╔═══════════════════════════════════════════════════════╗
║  My Clips & Bookmarks                                 ║
╠═══════════════════════════════════════════════════════╣
║                                                       ║
║  [All] [Bookmarks] [Clips] | Sort: Recent ▼         ║
║  ─────────────────────────────────────────────────   ║
║                                                       ║
║  ┌─────────────────────────────────────┐            ║
║  │ 📺 The Matrix (1999)                │            ║
║  │ ────────────────────────────────────│            ║
║  │ 🔖 Red pill scene                   │            ║
║  │    Timestamp: 0:15:30               │            ║
║  │    Saved: 2 days ago                │            ║
║  │    [▶ Play] [✂️ Make Clip] [🗑️]    │            ║
║  └─────────────────────────────────────┘            ║
║                                                       ║
║  ┌─────────────────────────────────────┐            ║
║  │ 📺 Inception (2010)        [75s]    │            ║
║  │ ────────────────────────────────────│            ║
║  │ ✂️ Hallway fight scene              │            ║
║  │    1:23:45 - 1:25:00               │            ║
║  │    Saved: 1 week ago                │            ║
║  │    [▶ Play] [🔗 Share] [⬇️] [🗑️]   │            ║
║  └─────────────────────────────────────┘            ║
║                                                       ║
║  Storage used: 245 MB / 5 GB            [Load More] ║
╚═══════════════════════════════════════════════════════╝
```

**Features in Profile Page:**

1. **Filter/Sort Options:**
   - Filter by type: All / Bookmarks / Clips
   - Sort by: Recent, Title, Media, Duration
   - Search by title or media name

2. **Bookmark Actions:**
   - ▶ Play - Jump to timestamp in source media
   - ✂️ Make Clip - Convert to full clip with duration selection
   - 🗑️ Delete

3. **Clip Actions:**
   - ▶ Play - Watch the extracted clip
   - 🔗 Share - Generate shareable link (with options)
   - ⬇️ Download - Download clip file
   - 🗑️ Delete

4. **Bulk Actions:**
   - Select multiple → Delete
   - Select multiple → Create collection

**Implementation via Custom Plugin Page:**

```csharp
// In Plugin.cs - register custom page
public class Plugin : BasePlugin<PluginConfiguration>, IHasWebPages
{
    public IEnumerable<PluginPageInfo> GetPages()
    {
        return new[]
        {
            new PluginPageInfo
            {
                Name = "My Clips",
                EmbeddedResourcePath = GetType().Namespace + ".Pages.MyClips.html"
            }
        };
    }
}
```

**JavaScript to inject menu link:**

```javascript
// Add to user menu
function addClipsMenuItem() {
    const userMenu = document.querySelector('.mainDrawer-scrollContainer');
    if (!userMenu) return;
    
    const clipsLink = document.createElement('a');
    clipsLink.className = 'navMenuOption';
    clipsLink.href = '#/configurationpage?name=My%20Clips';
    clipsLink.innerHTML = `
        <span class="navMenuOptionText">My Clips & Bookmarks</span>
    `;
    
    // Insert after Favorites
    const favoritesLink = Array.from(userMenu.querySelectorAll('a'))
        .find(a => a.textContent.includes('Favorites'));
    if (favoritesLink) {
        favoritesLink.parentNode.insertBefore(clipsLink, favoritesLink.nextSibling);
    }
}
```

**Web Sharing Options:**
- ✓ Copy to clipboard
- ✓ Native Web Share API (on mobile browsers)
- ✓ Email link
- ✓ QR code generation (using libraries like `qrcode.js`)
- ✓ Generate temporary share link with expiration

### 14.3 Android/iOS Mobile Apps - LIMITED ✗

**Reality Check:**
Native mobile apps (Jellyfin for Android, Jellyfin for iOS) **cannot** be modified by server plugins. 

**Workarounds:**

1. **If using Web View**: Some mobile apps use the web client in a WebView - your JavaScript injection would work there
2. **External workflow**: Users long-press → share current timestamp → open separate clip creation web app
3. **Modify the app directly**: Fork the app and add the feature (not a plugin solution)

**Alternative: Separate Companion App**
- Build a lightweight Android/iOS app that connects to your Jellyfin server
- Displays currently playing media
- Creates clips via your plugin's API
- Similar to how existing tools like [jelly-clipper](https://github.com/arnolicious/jelly-clipper) work

### 14.4 Android TV - LIMITED ✗

**The Problem:**
Android TV client is a native app with remote control navigation - cannot be modified by server plugins.

**Realistic Solutions:**

1. **Post-Playback Workflow:**
   - Add menu option in media details screen (requires app modification)
   - OR: Create clips via web interface, send link to TV via QR code displayed on screen

2. **QR Code Display API:**
   ```csharp
   [HttpGet("Share/{shareToken}/qr")]
   public IActionResult GetQRCode(string shareToken)
   {
       var qrCodeImage = GenerateQRCode($"https://yourserver.com/clipshare/{shareToken}");
       return File(qrCodeImage, "image/png");
   }
   ```

3. **Email Integration:**
   - Plugin sends email with share link
   - User configures email in plugin settings
   - Automatically emails clip links when created

### 14.5 Recommended Hybrid Approach

**Phase 1: Server Plugin + Web UI (Fully Achievable)**
1. Build server plugin with all backend logic (clip creation, sharing, API)
2. Use JavaScript Injector to add clip button to web player
3. Implement clipboard copy, web share, QR code, and email sharing

**Phase 2: Standalone Web App (High Compatibility)**
1. Create separate web interface at `/ClipShare/app`
2. Works on any device with browser
3. Can be added to home screen on mobile (PWA)
4. Players on TV can scan QR code to access

**Phase 3: Consider Client Forks (Advanced)**
1. Fork Android/iOS/AndroidTV apps to add native integration
2. Submit PRs to official repos (if feature is desired by community)

### 14.6 Existing Similar Projects

Projects that have tackled similar challenges:

- **[jelly-clipper](https://github.com/arnolicious/jelly-clipper)** - Separate web app for creating clips
- **[Cliparr](https://github.com/johnnei/cliparr)** - Standalone clip creator
- **[mediaserver-clipper](https://github.com/paveyry/mediaserver-clipper)** - Generic media clipper

These are standalone apps, NOT plugins, because direct UI integration isn't possible through the plugin system.

### 14.7 Feasibility Summary

| Platform | In-Player Button | Share via Clipboard | Share via QR | Share via Email | Feasibility |
|----------|-----------------|---------------------|--------------|----------------|-------------|
| **Web (Desktop/Mobile)** | ✓ Yes (JS injection) | ✓ Yes | ✓ Yes | ✓ Yes | **HIGH** |
| **Android App** | ✗ Not via plugin | ~ WebView only | ✓ Via API | ✓ Via API | **LOW** |
| **iOS App** | ✗ Not via plugin | ~ WebView only | ✓ Via API | ✓ Via API | **LOW** |
| **Android TV** | ✗ Not via plugin | ✗ No clipboard | ✓ Display QR | ✓ Via API | **LOW** |
| **Desktop App** | ~ If using web view | ~ Depends on impl | ✓ Via API | ✓ Via API | **MEDIUM** |

**Conclusion:**
Your vision is **fully achievable for web clients** (70-80% of users). For native apps, a hybrid approach with a companion web app or PWA is the most practical solution.

---

### 12.1 User Documentation
- Installation guide
- Quick start tutorial
- Configuration options explanation
- Sharing workflow guide
- Troubleshooting common issues

### 12.2 Developer Documentation
- API endpoint reference
- Database schema documentation
- Architecture diagrams
- Contributing guidelines
- Code style guide

---

## 13. Licensing

This plugin template follows GPL-3.0 licensing as required by Jellyfin plugin framework:

- Plugin source code: GPL-3.0 or compatible permissive license
- Compiled binary: GPL-3.0 (due to linking against Jellyfin binaries)
- All plugins distributed to the public must be open source
- Proprietary plugins are not permitted for public distribution

---

## Appendix A: Useful Jellyfin Interfaces

For reference during development:

- **ILibraryManager** - Access media libraries and items
- **IUserManager** - User authentication and management
- **IMediaEncoder** - FFmpeg transcoding operations
- **IFileSystem** - Cross-platform file system operations
- **IServerConfigurationManager** - Access server configuration
- **ITaskManager** - Schedule background tasks
- **ILoggerFactory** - Logging infrastructure

---

## Appendix B: Development Environment Setup

1. Install .NET 9.0 SDK
2. Clone plugin template: `git clone https://github.com/jellyfin/jellyfin-plugin-template`
3. Create new plugin from template
4. Configure debugging (see Jellyfin plugin documentation)
5. Build and deploy to local Jellyfin instance

**Recommended IDE:**
- Visual Studio 2022+ (Windows)
- Visual Studio Code with C# extension (Cross-platform)
- JetBrains Rider (Cross-platform)

---

**Document Version:** 1.0  
**Last Updated:** May 2026  
**Target Jellyfin Version:** 10.11.x