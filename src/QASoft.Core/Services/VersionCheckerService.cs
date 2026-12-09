using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using QASoft.Core.Models;

namespace QASoft.Core.Services;

/// <summary>
/// Kiểm tra phiên bản khi khởi động và định kỳ trong quá trình chạy (Force Auto-Update).
/// Hỗ trợ kiểm tra từ bảng app_versions trên MySQL và/hoặc tệp manifest version.json trên Hosting/Local.
/// </summary>
public sealed class VersionCheckerService
{
    private static readonly HttpClient SharedHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(25)
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static string GetCurrentClientVersion()
    {
        var ver = Assembly.GetEntryAssembly()?.GetName().Version
                  ?? typeof(VersionCheckerService).Assembly.GetName().Version;
        return ver is null ? "1.3.0" : $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
    }

    public static Version ParseNormalizedVersion(string? versionText)
    {
        if (string.IsNullOrWhiteSpace(versionText))
        {
            return new Version(0, 0, 0);
        }

        var cleaned = versionText.Trim().TrimStart('v', 'V');
        var dashIdx = cleaned.IndexOf('-');
        if (dashIdx > 0)
        {
            cleaned = cleaned[..dashIdx];
        }

        if (Version.TryParse(cleaned, out var parsed))
        {
            return new Version(
                Math.Max(0, parsed.Major),
                Math.Max(0, parsed.Minor),
                Math.Max(0, parsed.Build < 0 ? 0 : parsed.Build),
                Math.Max(0, parsed.Revision < 0 ? 0 : parsed.Revision));
        }

        return new Version(0, 0, 0);
    }

    public static int CompareVersions(string? left, string? right)
    {
        return ParseNormalizedVersion(left).CompareTo(ParseNormalizedVersion(right));
    }

    public static UpdateCheckResult EvaluateManifest(string currentVersion, AppVersionManifest? manifest)
    {
        if (manifest is null || string.IsNullOrWhiteSpace(manifest.VersionNumber))
        {
            return new UpdateCheckResult
            {
                CurrentVersion = currentVersion,
                HasNewVersion = false,
                IsMandatory = false
            };
        }

        var isNewer = CompareVersions(manifest.VersionNumber, currentVersion) > 0;
        var belowMinSupported = !string.IsNullOrWhiteSpace(manifest.MinSupportedVersion)
                                && CompareVersions(currentVersion, manifest.MinSupportedVersion) < 0;

        return new UpdateCheckResult
        {
            CurrentVersion = currentVersion,
            HasNewVersion = isNewer,
            IsMandatory = isNewer && (manifest.IsMandatory || belowMinSupported),
            LatestManifest = manifest
        };
    }

    public async Task<AppVersionManifest?> FetchManifestFromUrlOrFileAsync(
        string manifestUrlOrPath,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(manifestUrlOrPath))
        {
            return null;
        }

        string json;
        if (Uri.TryCreate(manifestUrlOrPath, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            json = await SharedHttp.GetStringAsync(uri, cancellationToken).ConfigureAwait(false);
        }
        else if (File.Exists(manifestUrlOrPath))
        {
            json = await File.ReadAllTextAsync(manifestUrlOrPath, cancellationToken).ConfigureAwait(false);
        }
        else
        {
            return null;
        }

        return JsonSerializer.Deserialize<AppVersionManifest>(json, JsonOptions);
    }

    public async Task<string> DownloadUpdatePackageAsync(
        AppVersionManifest manifest,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        if (string.IsNullOrWhiteSpace(manifest.DownloadUrl))
        {
            throw new InvalidOperationException("Đường dẫn tải gói cập nhật (DownloadUrl) chưa được khai báo trên Server.");
        }

        var tempDir = Path.Combine(Path.GetTempPath(), "QASoft_Updates");
        Directory.CreateDirectory(tempDir);
        var zipPath = Path.Combine(tempDir, $"QASoft_Update_{manifest.VersionNumber}.zip");

        if (Uri.TryCreate(manifest.DownloadUrl, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
        {
            using var response = await SharedHttp.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();

            var totalBytes = response.Content.Headers.ContentLength ?? -1L;
            await using var netStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using var fileStream = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true);

            var buffer = new byte[81920];
            long totalRead = 0;
            int read;
            while ((read = await netStream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
            {
                await fileStream.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                totalRead += read;
                if (totalBytes > 0)
                {
                    progress?.Report(Math.Round((double)totalRead / totalBytes * 100.0, 1));
                }
            }
        }
        else if (File.Exists(manifest.DownloadUrl))
        {
            File.Copy(manifest.DownloadUrl, zipPath, overwrite: true);
            progress?.Report(100.0);
        }
        else
        {
            throw new FileNotFoundException($"Không tìm thấy gói cập nhật tại: {manifest.DownloadUrl}");
        }

        if (!string.IsNullOrWhiteSpace(manifest.Sha256Checksum))
        {
            await using var verifyStream = File.OpenRead(zipPath);
            var hashBytes = await SHA256.HashDataAsync(verifyStream, cancellationToken).ConfigureAwait(false);
            var actualHex = Convert.ToHexString(hashBytes);
            if (!string.Equals(actualHex, manifest.Sha256Checksum.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(zipPath);
                throw new InvalidDataException("Mã kiểm tra SHA-256 của gói cập nhật không khớp. Gói tải về có thể bị lỗi.");
            }
        }

        progress?.Report(100.0);
        return zipPath;
    }
}
