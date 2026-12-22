using System.Text.Encodings.Web;
using System.Text.Json;
using NetSwitch.Core;
using NetSwitch.Core.Errors;
using NetSwitch.Core.Interfaces;
using NetSwitch.Core.Logging;
using NetSwitch.Core.Models;

namespace NetSwitch.Templates;

/// <summary>
/// Loads/saves templates.json. Rule: never lose the user's templates.
/// - Save writes a .tmp file first, then replaces the real file; the previous version is kept as templates.bak.json.
/// - A corrupt file is kept as templates.corrupt-*.json and the backup is restored.
/// </summary>
public sealed class TemplateRepository : ITemplateRepository
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        // People may edit this file by hand, so be tolerant when reading and keep it readable when writing.
        AllowTrailingCommas = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    private readonly string _filePath;
    private readonly string _backupPath;
    private readonly IAppLogger _logger;

    public TemplateRepository(string filePath, IAppLogger logger)
    {
        _filePath = filePath;
        _backupPath = Path.ChangeExtension(filePath, ".bak.json");
        _logger = logger;
    }

    public async Task<Result<IReadOnlyList<NetworkTemplate>>> LoadAsync(CancellationToken ct = default)
    {
        if (!File.Exists(_filePath) && !File.Exists(_backupPath))
        {
            _logger.Info(LogTags.Templates, "No templates.json yet, creating sample templates");
            IReadOnlyList<NetworkTemplate> samples = SampleTemplates.Create();
            await SaveAsync(samples, ct).ConfigureAwait(false); // a failure is logged; the samples are still usable
            return Result<IReadOnlyList<NetworkTemplate>>.Success(samples);
        }

        Result<IReadOnlyList<NetworkTemplate>> main = File.Exists(_filePath)
            ? await ReadAsync(_filePath, ct).ConfigureAwait(false)
            : Result<IReadOnlyList<NetworkTemplate>>.Failure(ErrorCodes.Tpl.FileCorrupt, "templates.json hilang.");

        // Only a corrupt/missing file is replaced by the backup. "Newer version" or "locked" must not be overwritten.
        return main.Ok || main.Error!.Code != ErrorCodes.Tpl.FileCorrupt
            ? main
            : await RestoreBackupAsync(main, ct).ConfigureAwait(false);
    }

    public Task<Result<bool>> SaveAsync(IEnumerable<NetworkTemplate> templates, CancellationToken ct = default) =>
        WriteAsync(_filePath, templates, keepBackup: true, ct);

    public Task<Result<bool>> ExportAsync(string path, IEnumerable<NetworkTemplate> templates, CancellationToken ct = default) =>
        WriteAsync(path, templates, keepBackup: false, ct);

    public Task<Result<IReadOnlyList<NetworkTemplate>>> ImportAsync(string path, CancellationToken ct = default) =>
        ReadAsync(path, ct);

    private async Task<Result<IReadOnlyList<NetworkTemplate>>> RestoreBackupAsync(
        Result<IReadOnlyList<NetworkTemplate>> original, CancellationToken ct)
    {
        if (!File.Exists(_backupPath))
        {
            return original;
        }

        Result<IReadOnlyList<NetworkTemplate>> backup = await ReadAsync(_backupPath, ct).ConfigureAwait(false);
        if (!backup.Ok)
        {
            return original;
        }

        try
        {
            if (File.Exists(_filePath))
            {
                string corruptPath = Path.ChangeExtension(_filePath, $".corrupt-{DateTime.Now:yyyyMMdd-HHmmss}.json");
                File.Move(_filePath, corruptPath, overwrite: true);
                _logger.Warn(LogTags.Templates, $"Corrupt file kept as '{corruptPath}'");
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error(LogTags.Templates, $"Corrupt file could not be moved: {ex.Message}");
            return original;
        }

        _logger.Warn(LogTags.Templates, $"Restored {backup.Value!.Count} template(s) from templates.bak.json");
        await SaveAsync(backup.Value, ct).ConfigureAwait(false);
        return backup;
    }

    private async Task<Result<IReadOnlyList<NetworkTemplate>>> ReadAsync(string path, CancellationToken ct)
    {
        string name = Path.GetFileName(path);
        try
        {
            string json = await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
            TemplateFile? file = JsonSerializer.Deserialize<TemplateFile>(json, JsonOptions);
            if (file?.Templates is null)
            {
                return Fail(ErrorCodes.Tpl.FileCorrupt, $"File {name} rusak: daftar template tidak ada.", null);
            }

            // Schema version 1 is the first one, so there is nothing to migrate yet.
            // When version 2 comes: convert older files here, before they are returned.
            if (file.SchemaVersion > CurrentSchemaVersion)
            {
                return Fail(ErrorCodes.Tpl.NewerVersion,
                    $"File {name} dibuat oleh NetSwitch versi lebih baru (schema {file.SchemaVersion}). Perbarui aplikasi.", null);
            }

            List<NetworkTemplate> templates = Clean(file.Templates);
            _logger.Info(LogTags.Templates, $"Loaded {templates.Count} template(s) from {name}");
            return Result<IReadOnlyList<NetworkTemplate>>.Success(templates);
        }
        catch (JsonException ex)
        {
            return Fail(ErrorCodes.Tpl.FileCorrupt, $"File {name} rusak (baris {ex.LineNumber + 1}).", ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return Fail(ErrorCodes.Tpl.ReadFailed, $"File {name} tidak bisa dibuka: {ex.Message}", ex.Message);
        }
    }

    private async Task<Result<bool>> WriteAsync(string path, IEnumerable<NetworkTemplate> templates, bool keepBackup, CancellationToken ct)
    {
        string tempPath = path + ".tmp";
        try
        {
            var file = new TemplateFile { SchemaVersion = CurrentSchemaVersion, Templates = templates.ToList() };
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            await File.WriteAllTextAsync(tempPath, JsonSerializer.Serialize(file, JsonOptions), ct).ConfigureAwait(false);

            if (keepBackup && File.Exists(path))
            {
                File.Copy(path, _backupPath, overwrite: true);
            }
            File.Move(tempPath, path, overwrite: true);

            _logger.Info(LogTags.Templates, $"Saved {file.Templates.Count} template(s) to {Path.GetFileName(path)}");
            return Result<bool>.Success(true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error(LogTags.Templates, $"[{ErrorCodes.Tpl.SaveFailed}] {path}: {ex.Message}");
            return Result<bool>.Failure(ErrorCodes.Tpl.SaveFailed, $"Template gagal disimpan: {ex.Message}", ex.ToString());
        }
    }

    /// <summary>Repairs what hand-editing can break: null texts/lists, missing or duplicate ids. Sorted for display.</summary>
    private static List<NetworkTemplate> Clean(IEnumerable<NetworkTemplate?> templates)
    {
        var usedIds = new HashSet<Guid> { Guid.Empty };
        return templates
            .OfType<NetworkTemplate>() // drops null entries
            .Select(t => t with
            {
                Id = usedIds.Add(t.Id) ? t.Id : Guid.NewGuid(),
                Name = t.Name ?? "",
                PingTargets = t.PingTargets?.Where(p => p is not null).ToList() ?? [],
            })
            .OrderBy(t => t.SortOrder) // stable: equal numbers keep the file order
            .ToList();
    }

    private Result<IReadOnlyList<NetworkTemplate>> Fail(string code, string message, string? detail)
    {
        _logger.Error(LogTags.Templates, $"[{code}] {message} {detail}");
        return Result<IReadOnlyList<NetworkTemplate>>.Failure(code, message, detail);
    }

    // Shape of templates.json.
    private sealed class TemplateFile
    {
        public int SchemaVersion { get; set; } = CurrentSchemaVersion;
        public List<NetworkTemplate>? Templates { get; set; }
    }
}
