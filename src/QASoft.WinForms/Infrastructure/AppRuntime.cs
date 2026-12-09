using QASoft.Core.Data;
using QASoft.Core.Models;
using QASoft.Core.Services;

namespace QASoft.WinForms.Infrastructure;

/// <summary>
/// Quản lý vòng đời cấu hình và các dịch vụ kết nối MySQL / Hybrid Storage của máy trạm.
/// </summary>
public sealed class AppRuntime
{
    public LocalConfigManager ConfigManager { get; }
    public LocalAppConfig Config { get; private set; }
    public HybridStorageService StorageService { get; } = new();
    public VersionCheckerService VersionChecker { get; } = new();
    public RdlReportRenderer ReportRenderer { get; } = new();

    public MySqlConnectionFactory ConnectionFactory { get; private set; } = null!;
    public PatientRepository Patients { get; private set; } = null!;
    public ServiceRepository Services { get; private set; } = null!;
    public TemplateRepository Templates { get; private set; } = null!;
    public VisitRepository Visits { get; private set; } = null!;
    public SystemParameterRepository SystemParameters { get; private set; } = null!;

    public AppRuntime(string? customConfigPath = null)
    {
        ConfigManager = new LocalConfigManager(customConfigPath);
        Config = ConfigManager.Load();
        RebuildRepositories();
    }

    public void ReloadAndSaveConfig(LocalAppConfig updatedConfig)
    {
        Config = updatedConfig ?? throw new ArgumentNullException(nameof(updatedConfig));
        ConfigManager.Save(Config);
        StorageService.EnsureWorkspaceDirectories(Config.Storage);
        RebuildRepositories();
    }

    public void RebuildRepositories()
    {
        ConnectionFactory = new MySqlConnectionFactory(Config.MySql);
        Patients = new PatientRepository(ConnectionFactory);
        Services = new ServiceRepository(ConnectionFactory);
        Templates = new TemplateRepository(ConnectionFactory);
        Visits = new VisitRepository(ConnectionFactory);
        SystemParameters = new SystemParameterRepository(ConnectionFactory);
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken = default)
    {
        var currentVer = VersionCheckerService.GetCurrentClientVersion();
        AppVersionManifest? manifest = null;

        try
        {
            if (Config.Update.CheckFromMySql)
            {
                manifest = await SystemParameters.GetLatestServerVersionAsync().ConfigureAwait(false);
            }
        }
        catch
        {
            // Bỏ qua lỗi đọc bảng app_versions nếu chưa khởi tạo và thử tiếp qua ManifestUrl
        }

        if (!string.IsNullOrWhiteSpace(Config.Update.ManifestUrl))
        {
            try
            {
                var urlManifest = await VersionChecker
                    .FetchManifestFromUrlOrFileAsync(Config.Update.ManifestUrl, cancellationToken)
                    .ConfigureAwait(false);

                if (urlManifest is not null &&
                    (manifest is null || VersionCheckerService.CompareVersions(urlManifest.VersionNumber, manifest.VersionNumber) > 0))
                {
                    manifest = urlManifest;
                }
            }
            catch (Exception ex)
            {
                return new UpdateCheckResult
                {
                    CurrentVersion = currentVer,
                    HasNewVersion = false,
                    ErrorMessage = ex.Message
                };
            }
        }

        return VersionCheckerService.EvaluateManifest(currentVer, manifest);
    }
}
