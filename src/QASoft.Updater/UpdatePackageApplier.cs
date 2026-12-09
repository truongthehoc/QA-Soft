using System.IO.Compression;

namespace QASoft.Updater;

/// <summary>
/// Giải nén và cập nhật tệp chương trình mới từ gói ZIP vào thư mục cài đặt,
/// đảm bảo GIỮ NGUYÊN toàn bộ cấu hình kết nối MySQL, tệp mẫu báo cáo (.rdl) đã tùy biến của phòng khám
/// và thư mục dữ liệu hình ảnh Local.
/// </summary>
public static class UpdatePackageApplier
{
    private static readonly HashSet<string> ProtectedConfigFileNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "appsettings.local.json",
        "clinic_config.json"
    };

    private static readonly HashSet<string> SelfUpdaterFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "QASoft.Updater.exe",
        "QASoft.Updater.dll",
        "QASoft.Updater.pdb",
        "QASoft.Updater.deps.json",
        "QASoft.Updater.runtimeconfig.json"
    };

    public static int ApplyZipPackage(string zipFilePath, string targetInstallDir, Action<string>? logger = null)
    {
        if (!File.Exists(zipFilePath))
        {
            throw new FileNotFoundException("Không tìm thấy gói cập nhật ZIP.", zipFilePath);
        }

        Directory.CreateDirectory(targetInstallDir);
        var updatedCount = 0;

        using var archive = ZipFile.OpenRead(zipFilePath);
        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name))
            {
                // Directory entry
                continue;
            }

            var normalizedEntry = entry.FullName.Replace('\\', '/').TrimStart('/');

            // Bảo vệ tệp cấu hình cục bộ
            if (ProtectedConfigFileNames.Contains(entry.Name)
                || normalizedEntry.StartsWith("Config/", StringComparison.OrdinalIgnoreCase))
            {
                var existingCfgPath = Path.Combine(targetInstallDir, normalizedEntry.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(existingCfgPath))
                {
                    logger?.Invoke($"[Giữ nguyên cấu hình] {normalizedEntry}");
                    continue;
                }
            }

            // Bảo vệ các tệp mẫu .rdl mà phòng khám đã chỉnh sửa trong thư mục Reports/
            if (entry.Name.EndsWith(".rdl", StringComparison.OrdinalIgnoreCase))
            {
                var rdlDestPath = Path.Combine(targetInstallDir, normalizedEntry.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(rdlDestPath))
                {
                    var backupNewTemplate = rdlDestPath + ".update_sample";
                    ExtractWithRetry(entry, backupNewTemplate);
                    logger?.Invoke($"[Giữ nguyên mẫu .rdl phòng khám] {normalizedEntry} (mẫu mới lưu tại {Path.GetFileName(backupNewTemplate)})");
                    continue;
                }
            }

            // Tránh ghi đè chính tiến trình Updater đang chạy
            if (SelfUpdaterFiles.Contains(entry.Name))
            {
                continue;
            }

            var destinationPath = Path.Combine(targetInstallDir, normalizedEntry.Replace('/', Path.DirectorySeparatorChar));
            var parentDir = Path.GetDirectoryName(destinationPath);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            ExtractWithRetry(entry, destinationPath);
            updatedCount++;
            logger?.Invoke($"[Đã cập nhật] {normalizedEntry}");
        }

        return updatedCount;
    }

    private static void ExtractWithRetry(ZipArchiveEntry entry, string destinationPath, int maxAttempts = 8)
    {
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                entry.ExtractToFile(destinationPath, overwrite: true);
                return;
            }
            catch (IOException) when (attempt < maxAttempts)
            {
                Thread.Sleep(400 * attempt);
            }
        }
    }
}
