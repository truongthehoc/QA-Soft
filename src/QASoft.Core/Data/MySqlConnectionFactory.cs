using Dapper;
using MySqlConnector;
using QASoft.Core.Models;
using QASoft.Core.Services;

namespace QASoft.Core.Data;

public interface IDbConnectionFactory
{
    MySqlConnection CreateConnection(bool includeDatabase = true);
    Task<(bool Success, string Message)> TestConnectionAsync(CancellationToken cancellationToken = default);
}

public sealed class MySqlConnectionFactory : IDbConnectionFactory
{
    private readonly MySqlConnectionSettings _settings;

    static MySqlConnectionFactory()
    {
        DefaultTypeMap.MatchNamesWithUnderscores = true;
    }

    public MySqlConnectionFactory(MySqlConnectionSettings settings)
    {
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));
    }

    public string BuildConnectionString(bool includeDatabase = true)
    {
        var sslMode = Enum.TryParse<MySqlSslMode>(_settings.SslMode, ignoreCase: true, out var parsedSsl)
            ? parsedSsl
            : MySqlSslMode.Preferred;

        var builder = new MySqlConnectionStringBuilder
        {
            Server = string.IsNullOrWhiteSpace(_settings.Host) ? "127.0.0.1" : _settings.Host.Trim(),
            Port = _settings.Port == 0 ? 3306u : _settings.Port,
            UserID = _settings.Username?.Trim() ?? "root",
            Password = LocalConfigManager.DecryptSecret(_settings.EncryptedPassword),
            CharacterSet = "utf8mb4",
            AllowUserVariables = true,
            ConnectionTimeout = (uint)Math.Clamp(_settings.ConnectionTimeoutSeconds, 3, 60),
            SslMode = sslMode
        };

        if (includeDatabase && !string.IsNullOrWhiteSpace(_settings.Database))
        {
            builder.Database = _settings.Database.Trim();
        }

        return builder.ConnectionString;
    }

    public MySqlConnection CreateConnection(bool includeDatabase = true)
    {
        return new MySqlConnection(BuildConnectionString(includeDatabase));
    }

    public async Task<(bool Success, string Message)> TestConnectionAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            await using var conn = CreateConnection(includeDatabase: true);
            await conn.OpenAsync(cancellationToken).ConfigureAwait(false);
            var serverVersion = conn.ServerVersion;
            return (true, $"Kết nối MySQL thành công (Server v{serverVersion}, DB: {_settings.Database}).");
        }
        catch (MySqlException ex) when (ex.ErrorCode == MySqlErrorCode.UnknownDatabase)
        {
            return (false, $"Máy chủ MySQL phản hồi tốt nhưng chưa tồn tại CSDL '{_settings.Database}'. Bạn có thể bấm 'Khởi tạo cấu trúc CSDL' để tạo tự động.");
        }
        catch (Exception ex)
        {
            return (false, $"Không thể kết nối MySQL: {ex.Message}");
        }
    }
}
