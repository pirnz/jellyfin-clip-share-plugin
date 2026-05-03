using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Jellyfin.Plugin.ClipShare.Models;
using Microsoft.Data.Sqlite;

namespace Jellyfin.Plugin.ClipShare.Data;

public class ClipRepository
{
    private readonly string _connectionString;
    private readonly string _dbPath;

    public ClipRepository(string dataPath)
    {
        _dbPath = Path.Combine(dataPath, "plugins", "configurations", "Jellyfin.Plugin.ClipShare.db");
        var directory = Path.GetDirectoryName(_dbPath);
        if (!Directory.Exists(directory))
        {
            Directory.CreateDirectory(directory);
        }

        _connectionString = $"Data Source={_dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();

        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS Clips (
                Id TEXT PRIMARY KEY,
                MediaItemId TEXT NOT NULL,
                UserId TEXT NOT NULL,
                Title TEXT NOT NULL,
                Description TEXT,
                StartTime TEXT NOT NULL,
                EndTime TEXT NOT NULL,
                CreatedAt TEXT NOT NULL,
                FilePath TEXT,
                FileSize INTEGER DEFAULT 0,
                IsProcessed INTEGER DEFAULT 0,
                ThumbnailPath TEXT,
                Type INTEGER DEFAULT 1,
                UNIQUE(Id)
            );

            CREATE TABLE IF NOT EXISTS ShareLinks (
                Id TEXT PRIMARY KEY,
                ClipId TEXT NOT NULL,
                Token TEXT NOT NULL UNIQUE,
                CreatedAt TEXT NOT NULL,
                ExpiresAt TEXT,
                MaxViews INTEGER,
                ViewCount INTEGER DEFAULT 0,
                PasswordHash TEXT,
                IsActive INTEGER DEFAULT 1,
                AllowedIPs TEXT,
                FOREIGN KEY(ClipId) REFERENCES Clips(Id),
                UNIQUE(Id)
            );

            CREATE INDEX IF NOT EXISTS idx_Clips_UserId ON Clips(UserId);
            CREATE INDEX IF NOT EXISTS idx_Clips_MediaItemId ON Clips(MediaItemId);
            CREATE INDEX IF NOT EXISTS idx_Clips_CreatedAt ON Clips(CreatedAt);
            CREATE INDEX IF NOT EXISTS idx_ShareLinks_ClipId ON ShareLinks(ClipId);
            CREATE INDEX IF NOT EXISTS idx_ShareLinks_Token ON ShareLinks(Token);
        ";

        command.ExecuteNonQuery();
    }

    public async Task<Clip?> GetClipAsync(Guid id)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Clips WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id.ToString());

        using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return MapClip(reader);
        }

        return null;
    }

    public async Task<List<Clip>> GetClipsByUserAsync(Guid userId, int skip = 0, int limit = 50)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            SELECT * FROM Clips
            WHERE UserId = @userId
            ORDER BY CreatedAt DESC
            LIMIT @limit OFFSET @skip";
        command.Parameters.AddWithValue("@userId", userId.ToString());
        command.Parameters.AddWithValue("@limit", limit);
        command.Parameters.AddWithValue("@skip", skip);

        var clips = new List<Clip>();
        using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            clips.Add(MapClip(reader));
        }

        return clips;
    }

    public async Task<int> GetClipCountByUserAsync(Guid userId)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM Clips WHERE UserId = @userId";
        command.Parameters.AddWithValue("@userId", userId.ToString());

        var result = await command.ExecuteScalarAsync();
        return (int)((long?)result ?? 0L);
    }

    public async Task<Clip?> InsertClipAsync(Clip clip)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO Clips (Id, MediaItemId, UserId, Title, Description, StartTime, EndTime, CreatedAt, FilePath, FileSize, IsProcessed, ThumbnailPath, Type)
            VALUES (@id, @mediaItemId, @userId, @title, @description, @startTime, @endTime, @createdAt, @filePath, @fileSize, @isProcessed, @thumbnailPath, @type)";

        command.Parameters.AddWithValue("@id", clip.Id.ToString());
        command.Parameters.AddWithValue("@mediaItemId", clip.MediaItemId.ToString());
        command.Parameters.AddWithValue("@userId", clip.UserId.ToString());
        command.Parameters.AddWithValue("@title", clip.Title ?? string.Empty);
        command.Parameters.AddWithValue("@description", clip.Description ?? string.Empty);
        command.Parameters.AddWithValue("@startTime", clip.StartTime.ToString());
        command.Parameters.AddWithValue("@endTime", clip.EndTime.ToString());
        command.Parameters.AddWithValue("@createdAt", clip.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("@filePath", clip.FilePath ?? string.Empty);
        command.Parameters.AddWithValue("@fileSize", clip.FileSize);
        command.Parameters.AddWithValue("@isProcessed", clip.IsProcessed ? 1 : 0);
        command.Parameters.AddWithValue("@thumbnailPath", clip.ThumbnailPath ?? string.Empty);
        command.Parameters.AddWithValue("@type", (int)clip.Type);

        await command.ExecuteNonQueryAsync();
        return await GetClipAsync(clip.Id);
    }

    public async Task<bool> DeleteClipAsync(Guid id)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "DELETE FROM Clips WHERE Id = @id";
        command.Parameters.AddWithValue("@id", id.ToString());

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<ShareLink?> GetShareLinkAsync(string token)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM ShareLinks WHERE Token = @token";
        command.Parameters.AddWithValue("@token", token);

        using var reader = await command.ExecuteReaderAsync();
        if (await reader.ReadAsync())
        {
            return MapShareLink(reader);
        }

        return null;
    }

    public async Task<ShareLink?> InsertShareLinkAsync(ShareLink shareLink)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO ShareLinks (Id, ClipId, Token, CreatedAt, ExpiresAt, MaxViews, ViewCount, PasswordHash, IsActive, AllowedIPs)
            VALUES (@id, @clipId, @token, @createdAt, @expiresAt, @maxViews, @viewCount, @passwordHash, @isActive, @allowedIPs)";

        command.Parameters.AddWithValue("@id", shareLink.Id.ToString());
        command.Parameters.AddWithValue("@clipId", shareLink.ClipId.ToString());
        command.Parameters.AddWithValue("@token", shareLink.Token);
        command.Parameters.AddWithValue("@createdAt", shareLink.CreatedAt.ToString("O"));
        command.Parameters.AddWithValue("@expiresAt", (object?)shareLink.ExpiresAt?.ToString("O") ?? DBNull.Value);
        command.Parameters.AddWithValue("@maxViews", (object?)shareLink.MaxViews ?? DBNull.Value);
        command.Parameters.AddWithValue("@viewCount", shareLink.ViewCount);
        command.Parameters.AddWithValue("@passwordHash", shareLink.PasswordHash ?? string.Empty);
        command.Parameters.AddWithValue("@isActive", shareLink.IsActive ? 1 : 0);
        command.Parameters.AddWithValue("@allowedIPs", string.Join(",", shareLink.AllowedIPs));

        await command.ExecuteNonQueryAsync();
        return await GetShareLinkAsync(shareLink.Token);
    }

    public async Task<bool> IncrementShareLinkViewCountAsync(string token)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ShareLinks SET ViewCount = ViewCount + 1 WHERE Token = @token";
        command.Parameters.AddWithValue("@token", token);

        return await command.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> RevokeShareLinkAsync(string token)
    {
        using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync();

        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE ShareLinks SET IsActive = 0 WHERE Token = @token";
        command.Parameters.AddWithValue("@token", token);

        return await command.ExecuteNonQueryAsync() > 0;
    }

    private static Clip MapClip(SqliteDataReader reader)
    {
        return new Clip
        {
            Id = Guid.Parse(reader["Id"].ToString() ?? Guid.NewGuid().ToString()),
            MediaItemId = Guid.Parse(reader["MediaItemId"].ToString() ?? Guid.Empty.ToString()),
            UserId = Guid.Parse(reader["UserId"].ToString() ?? Guid.Empty.ToString()),
            Title = reader["Title"].ToString() ?? string.Empty,
            Description = reader["Description"].ToString() ?? string.Empty,
            StartTime = TimeSpan.Parse(reader["StartTime"].ToString() ?? "0"),
            EndTime = TimeSpan.Parse(reader["EndTime"].ToString() ?? "0"),
            CreatedAt = DateTime.Parse(reader["CreatedAt"].ToString() ?? DateTime.UtcNow.ToString("O")),
            FilePath = reader["FilePath"].ToString() ?? string.Empty,
            FileSize = long.Parse(reader["FileSize"].ToString() ?? "0"),
            IsProcessed = int.Parse(reader["IsProcessed"].ToString() ?? "0") == 1,
            ThumbnailPath = reader["ThumbnailPath"] as string,
            Type = (ClipType)(int.Parse(reader["Type"].ToString() ?? "1"))
        };
    }

    private static ShareLink MapShareLink(SqliteDataReader reader)
    {
        var allowedIpsStr = reader["AllowedIPs"].ToString() ?? string.Empty;
        var allowedIps = string.IsNullOrEmpty(allowedIpsStr)
            ? new List<string>()
            : allowedIpsStr.Split(',').ToList();

        var expiresAtValue = reader["ExpiresAt"];
        DateTime? expiresAt = null;
        if (expiresAtValue != DBNull.Value)
        {
            var expiresAtStr = expiresAtValue.ToString();
            if (!string.IsNullOrEmpty(expiresAtStr))
            {
                expiresAt = DateTime.Parse(expiresAtStr);
            }
        }

        var maxViewsValue = reader["MaxViews"];
        int? maxViews = null;
        if (maxViewsValue != DBNull.Value && maxViewsValue is long longVal)
        {
            maxViews = (int)longVal;
        }

        return new ShareLink
        {
            Id = Guid.Parse(reader["Id"].ToString() ?? Guid.NewGuid().ToString()),
            ClipId = Guid.Parse(reader["ClipId"].ToString() ?? Guid.Empty.ToString()),
            Token = reader["Token"].ToString() ?? string.Empty,
            CreatedAt = DateTime.Parse(reader["CreatedAt"].ToString() ?? DateTime.UtcNow.ToString("O")),
            ExpiresAt = expiresAt,
            MaxViews = maxViews,
            ViewCount = int.Parse(reader["ViewCount"].ToString() ?? "0"),
            PasswordHash = reader["PasswordHash"] as string,
            IsActive = int.Parse(reader["IsActive"].ToString() ?? "1") == 1,
            AllowedIPs = allowedIps
        };
    }
}
