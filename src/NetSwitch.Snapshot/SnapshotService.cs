using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Snapshot;

/// <summary>
/// Stores the adapter configuration as snapshots\&lt;alias&gt;_&lt;timestamp&gt;.json before every apply.
/// The newest 20 per adapter are kept.
/// </summary>
public sealed class SnapshotService : ISnapshotService
{
    public const int KeepPerAdapter = 20;

    private const string TimestampFormat = "yyyyMMdd-HHmmss-fffffff";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }, // "Up" instead of 1
    };

    private readonly string _directory;
    private readonly IAppLogger _logger;

    public SnapshotService(string directory, IAppLogger logger)
    {
        _directory = directory;
        _logger = logger;
    }

    public async Task<Result<string>> SaveAsync(AdapterInfo current, CancellationToken ct = default)
    {
        string timestamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        string path = Path.Combine(_directory, FilePrefix(current.Alias) + timestamp + ".json");
        string tempPath = path + ".tmp";
        try
        {
            Directory.CreateDirectory(_directory);
            await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(current, JsonOptions), ct).ConfigureAwait(false);
            File.Move(tempPath, path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error(LogTags.Snapshot, $"[{ErrorCodes.Snap.SaveFailed}] {path}: {ex.Message}");
            return Result<string>.Failure(ErrorCodes.Snap.SaveFailed, $"Snapshot gagal disimpan: {ex.Message}", ex.ToString());
        }

        _logger.Info(LogTags.Snapshot, $"Saved '{current.Alias}' to {Path.GetFileName(path)}");
        DeleteOld(current.Alias);
        return Result<string>.Success(path);
    }

    public async Task<Result<AdapterInfo>> LoadLatestAsync(string alias, CancellationToken ct = default)
    {
        foreach (string path in FindFiles(alias))
        {
            try
            {
                string json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
                AdapterInfo? info = JsonSerializer.Deserialize<AdapterInfo>(json, JsonOptions);

                // File names are simplified, so "A/B" and "A_B" share a prefix: the content decides.
                if (info is not null && string.Equals(info.Alias, alias, StringComparison.OrdinalIgnoreCase))
                {
                    _logger.Info(LogTags.Snapshot, $"Loaded {Path.GetFileName(path)}");
                    return Result<AdapterInfo>.Success(info);
                }
            }
            catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
            {
                _logger.Warn(LogTags.Snapshot, $"{Path.GetFileName(path)} unreadable, trying an older one: {ex.Message}");
            }
        }

        return Result<AdapterInfo>.Failure(ErrorCodes.Snap.NotFound, $"Belum ada snapshot untuk adapter '{alias}'.");
    }

    private void DeleteOld(string alias)
    {
        foreach (string path in FindFiles(alias).Skip(KeepPerAdapter))
        {
            try
            {
                File.Delete(path);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn(LogTags.Snapshot, $"Old snapshot not deleted: {ex.Message}");
            }
        }
    }

    /// <summary>Snapshot files of this adapter, newest first. The timestamp sorts correctly as text.</summary>
    private List<string> FindFiles(string alias)
    {
        if (!Directory.Exists(_directory))
        {
            return [];
        }

        // Compare the length too: "Ethernet_" is also the start of "Ethernet_2_...".
        string prefix = FilePrefix(alias);
        int nameLength = prefix.Length + TimestampFormat.Length;
        return Directory.GetFiles(_directory, "*.json")
            .Where(path => Path.GetFileNameWithoutExtension(path) is var name
                && name.Length == nameLength
                && name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(path => Path.GetFileName(path)[prefix.Length..], StringComparer.Ordinal)
            .ToList();
    }

    private static string FilePrefix(string alias) =>
        string.Concat(alias.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c)) + "_";
}
