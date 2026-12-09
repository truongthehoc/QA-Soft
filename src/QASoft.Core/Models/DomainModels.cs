namespace QASoft.Core.Models;

public static class CodeDateFormats
{
    public const string None = "NONE";
    public const string YY = "YY";
    public const string YYMM = "YYMM";
    public const string YYMMDD = "YYMMDD";
}

public static class CodeResetPolicies
{
    public const string Never = "NEVER";
    public const string Daily = "DAILY";
    public const string Monthly = "MONTHLY";
    public const string Yearly = "YEARLY";
}

public sealed class PatientCodeRule
{
    public string Prefix { get; set; } = "SA";
    public string DateFormat { get; set; } = CodeDateFormats.YYMM;
    public string Separator { get; set; } = "-";
    public int SequenceLength { get; set; } = 4;
    public string ResetPolicy { get; set; } = CodeResetPolicies.Monthly;
}

public sealed class ClinicInfo
{
    public string ClinicName { get; set; } = "PHÒNG KHÁM CHẨN ĐOÁN HÌNH ẢNH - SIÊU ÂM";
    public string DoctorName { get; set; } = "BS.CKI. Nguyễn Văn Minh";
    public string Address { get; set; } = "125 Nguyễn Chí Thanh, Đống Đa, Hà Nội";
    public string Phone { get; set; } = "0901 234 567";
    public string LogoFilePath { get; set; } = string.Empty;
}

public sealed class MySqlConnectionSettings
{
    public string Host { get; set; } = "127.0.0.1";
    public uint Port { get; set; } = 3306;
    public string Database { get; set; } = "qasoft_ultrasound";
    public string Username { get; set; } = "root";
    public string EncryptedPassword { get; set; } = string.Empty;
    public int ConnectionTimeoutSeconds { get; set; } = 8;
    public string SslMode { get; set; } = "Preferred";
}

public sealed class LocalStorageSettings
{
    public string RootPath { get; set; } = @"D:\SieuAm_Data";
    public string SubfolderPattern { get; set; } = @"{Year}\{Month}\{Day}\{PatientCode}_{VisitCode}";
    public bool AutoCreateDirectory { get; set; } = true;
    public bool AutoExportPdfOnSave { get; set; } = true;
    public string ReportsFolderPath { get; set; } = string.Empty;
    public string DefaultCaptureSourceFolder { get; set; } = string.Empty;
}

public sealed class UpdateSettings
{
    public bool CheckFromMySql { get; set; } = true;
    public string ManifestUrl { get; set; } = string.Empty;
    public int PeriodicCheckIntervalMinutes { get; set; } = 30;
}

public sealed class LocalAppConfig
{
    public MySqlConnectionSettings MySql { get; set; } = new();
    public LocalStorageSettings Storage { get; set; } = new();
    public UpdateSettings Update { get; set; } = new();
    public ClinicInfo Clinic { get; set; } = new();
    public PatientCodeRule PatientCode { get; set; } = new();
}

public sealed class Patient
{
    public ulong Id { get; set; }
    public string PatientCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public DateTime? BirthDate { get; set; }
    public int BirthYear { get; set; }
    public string Gender { get; set; } = "Nữ";
    public string Phone { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string MedicalNotes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.Now;
    public DateTime UpdatedAt { get; set; } = DateTime.Now;
}

public sealed class UltrasoundService
{
    public uint Id { get; set; }
    public string ServiceCode { get; set; } = string.Empty;
    public string ServiceName { get; set; } = string.Empty;
    public decimal Price { get; set; }
    public bool ShowPrice { get; set; }
    public uint? DefaultTemplateId { get; set; }
    public string ReportRdlFile { get; set; } = "SieuAmDoi_2Anh.rdl";
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}

public sealed class DescriptionTemplate
{
    public uint Id { get; set; }
    public string TemplateCode { get; set; } = string.Empty;
    public string TemplateName { get; set; } = string.Empty;
    public string ShortcutKeyword { get; set; } = string.Empty;
    public uint? ServiceId { get; set; }
    public string? ServiceName { get; set; }
    public string GenderFilter { get; set; } = string.Empty;
    public string FindingsContent { get; set; } = string.Empty;
    public string ConclusionContent { get; set; } = string.Empty;
    public string RecommendationContent { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
}

public sealed class VisitImageItem
{
    public ulong Id { get; set; }
    public ulong VisitId { get; set; }
    public int SortOrder { get; set; } = 1;
    public string FileName { get; set; } = string.Empty;
    public string Caption { get; set; } = string.Empty;
    public string SourceOrLocalPath { get; set; } = string.Empty;
    public bool ExistsLocally => !string.IsNullOrWhiteSpace(SourceOrLocalPath) && File.Exists(SourceOrLocalPath);
}

public sealed class UltrasoundVisit
{
    public ulong Id { get; set; }
    public string VisitCode { get; set; } = string.Empty;
    public ulong PatientId { get; set; }
    public uint ServiceId { get; set; }
    public string ServiceName { get; set; } = string.Empty;
    public string PatientCode { get; set; } = string.Empty;
    public string PatientFullName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string ClinicalDiagnosis { get; set; } = string.Empty;
    public string FindingsContent { get; set; } = string.Empty;
    public string ConclusionContent { get; set; } = string.Empty;
    public string RecommendationContent { get; set; } = string.Empty;
    public string ReportRdlFile { get; set; } = "SieuAmDoi_2Anh.rdl";
    public string LocalRelativeFolder { get; set; } = string.Empty;
    public string ExportedPdfFilename { get; set; } = string.Empty;
    public int ImageCount { get; set; }
    public decimal ServicePrice { get; set; }
    public DateTime VisitDate { get; set; } = DateTime.Now;
    public string Status { get; set; } = "COMPLETED";
    public List<VisitImageItem> Images { get; set; } = new();
}

public sealed class ResolvedLocalVisitAssets
{
    public string AbsoluteFolderPath { get; set; } = string.Empty;
    public bool FolderExists { get; set; }
    public string? SavedPdfPath { get; set; }
    public bool SavedPdfExists => !string.IsNullOrWhiteSpace(SavedPdfPath) && File.Exists(SavedPdfPath);
    public List<VisitImageItem> Images { get; set; } = new();
}

public sealed class AppVersionManifest
{
    public string VersionNumber { get; set; } = "1.3.0";
    public bool IsMandatory { get; set; } = true;
    public string MinSupportedVersion { get; set; } = "1.3.0";
    public string DownloadUrl { get; set; } = string.Empty;
    public string Sha256Checksum { get; set; } = string.Empty;
    public string ReleaseNotes { get; set; } = string.Empty;
    public DateTime PublishedAt { get; set; } = DateTime.Now;
}

public sealed class UpdateCheckResult
{
    public bool HasNewVersion { get; set; }
    public bool IsMandatory { get; set; }
    public string CurrentVersion { get; set; } = "1.3.0";
    public AppVersionManifest? LatestManifest { get; set; }
    public string? ErrorMessage { get; set; }
}
