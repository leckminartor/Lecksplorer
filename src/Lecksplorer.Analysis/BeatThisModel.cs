using System.Collections.Concurrent;
using System.Net.Http;
using System.Security.Cryptography;

namespace Lecksplorer.Analysis;

/// <summary>
/// Locates the Beat This! ONNX model files. The files ship next to the app in
/// a "models" folder. If they are missing or damaged, they are downloaded on
/// first use from https://huggingface.co/ossia-music/beat-this-onnx (MIT license).
/// </summary>
public static class BeatThisModel
{
    public const string LogMelFile = "logmel.onnx";
    public const string NetworkFile = "beat_this_final0.onnx";

    private static readonly (string Name, string Sha256, long Bytes)[] Files =
    {
        (LogMelFile, "e81a3d5994942dbe6017cad26f7d2fcedcae6cecd8cddcd1c315c85ee8bc8474", 4_468_053),
        (NetworkFile, "965eb62562029092f13a49651f1de5b02a19076cf07bd257fcae82edf2def66f", 83_162_700)
    };

    private const string BaseUrl = "https://huggingface.co/ossia-music/beat-this-onnx/resolve/main/";
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(10) };
    private static readonly ConcurrentDictionary<string, string> Resolved = new();
    private static bool _verified;

    /// <summary>Download cache for machines where the app folder has no model files.</summary>
    public static string Folder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Lecksplorer", "Models");

    /// <summary>Model folder shipped next to the application files.</summary>
    public static string ShippedFolder => Path.Combine(AppContext.BaseDirectory, "models");

    public static string LogMelPath => Resolve(LogMelFile);
    public static string NetworkPath => Resolve(NetworkFile);

    /// <summary>True when both model files exist in the app folder or the cache. Does not check their contents.</summary>
    public static bool IsInstalled => Files.All(f =>
        File.Exists(Path.Combine(ShippedFolder, f.Name)) || File.Exists(Path.Combine(Folder, f.Name)));

    /// <summary>
    /// Makes sure both model files exist and are intact. Uses the shipped files
    /// first, then the cache, and downloads only what is missing.
    /// </summary>
    public static async Task EnsureAsync(CancellationToken ct)
    {
        if (_verified && IsInstalled) return;
        await Gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (_verified && IsInstalled) return;
            foreach (var file in Files)
            {
                var shipped = Path.Combine(ShippedFolder, file.Name);
                if (IsIntact(shipped, file))
                {
                    Resolved[file.Name] = shipped;
                    continue;
                }
                var cached = Path.Combine(Folder, file.Name);
                if (IsIntact(cached, file))
                {
                    Resolved[file.Name] = cached;
                    continue;
                }
                await DownloadAsync(file, cached, ct).ConfigureAwait(false);
                Resolved[file.Name] = cached;
            }
            _verified = true;
        }
        finally
        {
            Gate.Release();
        }
    }

    private static string Resolve(string name)
    {
        if (Resolved.TryGetValue(name, out var path) && File.Exists(path)) return path;
        var shipped = Path.Combine(ShippedFolder, name);
        return File.Exists(shipped) ? shipped : Path.Combine(Folder, name);
    }

    private static bool IsIntact(string path, (string Name, string Sha256, long Bytes) file) =>
        File.Exists(path) && new FileInfo(path).Length == file.Bytes && HashOf(path) == file.Sha256;

    private static async Task DownloadAsync((string Name, string Sha256, long Bytes) file, string path, CancellationToken ct)
    {
        var temp = path + ".part";
        try
        {
            Directory.CreateDirectory(Folder);
            using (var response = await Http.GetAsync(BaseUrl + file.Name, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
                await using var target = File.Create(temp);
                await source.CopyToAsync(target, ct).ConfigureAwait(false);
            }
            if (new FileInfo(temp).Length != file.Bytes || HashOf(temp) != file.Sha256)
                throw new InvalidDataException($"The downloaded model file {file.Name} is not valid.");
            File.Move(temp, path, overwrite: true);
        }
        finally
        {
            try { if (File.Exists(temp)) File.Delete(temp); } catch { }
        }
    }

    private static string HashOf(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
