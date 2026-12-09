using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using QASoft.Core.Models;

namespace QASoft.Core.Services;

/// <summary>
/// Quản lý tệp cấu hình cục bộ (appsettings.local.json) độc lập với thư mục tệp nhị phân để
/// bảo toàn cấu hình MySQL, đường dẫn lưu trữ Local và mẫu .rdl khi chạy Auto-Updater.
/// Mật khẩu MySQL được mã hóa AES-256 trước khi ghi xuống đĩa.
/// </summary>
public sealed class LocalConfigManager
{
    private static readonly byte[] AppEntropyKey = SHA256.HashData(
        Encoding.UTF8.GetBytes("QASoft.Ultrasound.HybridStorage.v1.3::LocalSecretSalt"));

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public string ConfigFilePath { get; }

    public LocalConfigManager(string? customConfigFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customConfigFilePath))
        {
            ConfigFilePath = customConfigFilePath;
        }
        else
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (string.IsNullOrWhiteSpace(appData))
            {
                appData = AppContext.BaseDirectory;
            }
            ConfigFilePath = Path.Combine(appData, "QASoft", "appsettings.local.json");
        }
    }

    public bool ConfigExists => File.Exists(ConfigFilePath);

    public LocalAppConfig Load()
    {
        if (!File.Exists(ConfigFilePath))
        {
            var defaults = CreateDefaultConfig();
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(ConfigFilePath, Encoding.UTF8);
            var cfg = JsonSerializer.Deserialize<LocalAppConfig>(json, JsonOptions) ?? CreateDefaultConfig();
            EnsureDefaultPaths(cfg);
            return cfg;
        }
        catch
        {
            return CreateDefaultConfig();
        }
    }

    public void Save(LocalAppConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        EnsureDefaultPaths(config);

        var dir = Path.GetDirectoryName(ConfigFilePath);
        if (!string.IsNullOrWhiteSpace(dir) && !Directory.Exists(dir))
        {
            Directory.CreateDirectory(dir);
        }

        var json = JsonSerializer.Serialize(config, JsonOptions);
        File.WriteAllText(ConfigFilePath, json, Encoding.UTF8);
    }

    public static LocalAppConfig CreateDefaultConfig()
    {
        var cfg = new LocalAppConfig();
        EnsureDefaultPaths(cfg);
        return cfg;
    }

    private static void EnsureDefaultPaths(LocalAppConfig cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg.Storage.ReportsFolderPath))
        {
            cfg.Storage.ReportsFolderPath = Path.Combine(AppContext.BaseDirectory, "Reports");
        }

        if (string.IsNullOrWhiteSpace(cfg.Storage.RootPath))
        {
            cfg.Storage.RootPath = OperatingSystem.IsWindows()
                ? @"D:\SieuAm_Data"
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "SieuAm_Data");
        }

        if (string.IsNullOrWhiteSpace(cfg.Storage.SubfolderPattern))
        {
            cfg.Storage.SubfolderPattern = @"{Year}\{Month}\{Day}\{PatientCode}_{VisitCode}";
        }
    }

    public static string EncryptSecret(string? plainText)
    {
        if (string.IsNullOrEmpty(plainText))
        {
            return string.Empty;
        }

        using var aes = Aes.Create();
        aes.Key = AppEntropyKey;
        aes.GenerateIV();

        var plainBytes = Encoding.UTF8.GetBytes(plainText);
        using var encryptor = aes.CreateEncryptor();
        var cipherBytes = encryptor.TransformFinalBlock(plainBytes, 0, plainBytes.Length);

        var combined = new byte[aes.IV.Length + cipherBytes.Length];
        Buffer.BlockCopy(aes.IV, 0, combined, 0, aes.IV.Length);
        Buffer.BlockCopy(cipherBytes, 0, combined, aes.IV.Length, cipherBytes.Length);
        return "ENC1:" + Convert.ToBase64String(combined);
    }

    public static string DecryptSecret(string? storedValue)
    {
        if (string.IsNullOrEmpty(storedValue))
        {
            return string.Empty;
        }

        if (!storedValue.StartsWith("ENC1:", StringComparison.Ordinal))
        {
            return storedValue;
        }

        try
        {
            var raw = Convert.FromBase64String(storedValue["ENC1:".Length..]);
            using var aes = Aes.Create();
            aes.Key = AppEntropyKey;
            if (raw.Length <= aes.BlockSize / 8)
            {
                return string.Empty;
            }

            var ivLength = aes.BlockSize / 8;
            var iv = raw[..ivLength];
            var cipher = raw[ivLength..];
            aes.IV = iv;

            using var decryptor = aes.CreateDecryptor();
            var plainBytes = decryptor.TransformFinalBlock(cipher, 0, cipher.Length);
            return Encoding.UTF8.GetString(plainBytes);
        }
        catch
        {
            return string.Empty;
        }
    }
}
