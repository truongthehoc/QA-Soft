using Microsoft.Reporting.NETCore;
using QASoft.Core.Models;

namespace QASoft.Core.Services;

/// <summary>
/// Động cơ xử lý Báo cáo đôi (.rdl / RDLC) chuẩn hóa tham số động từ MySQL (Text) + Local Storage (Hình ảnh).
/// Cho phép phòng khám chỉnh sửa trực tiếp tệp .rdl trong thư mục \Reports\ mà không cần biên dịch lại ứng dụng.
/// </summary>
public sealed class RdlReportRenderer
{
    public static Dictionary<string, string> BuildParameterDictionary(
        ClinicInfo clinic,
        Patient patient,
        UltrasoundVisit visit,
        IReadOnlyList<VisitImageItem> images)
    {
        ArgumentNullException.ThrowIfNull(clinic);
        ArgumentNullException.ThrowIfNull(patient);
        ArgumentNullException.ThrowIfNull(visit);

        var ordered = (images ?? Array.Empty<VisitImageItem>())
            .OrderBy(i => i.SortOrder)
            .Take(4)
            .ToList();

        string GetImageUri(int zeroBasedIndex)
        {
            if (zeroBasedIndex >= ordered.Count)
            {
                return string.Empty;
            }

            var path = ordered[zeroBasedIndex].SourceOrLocalPath;
            if (string.IsNullOrWhiteSpace(path) || !File.Exists(path))
            {
                return string.Empty;
            }

            return new Uri(Path.GetFullPath(path)).AbsoluteUri;
        }

        string GetImageCaption(int zeroBasedIndex)
        {
            if (zeroBasedIndex >= ordered.Count)
            {
                return string.Empty;
            }

            return ordered[zeroBasedIndex].Caption ?? string.Empty;
        }

        var logoUri = !string.IsNullOrWhiteSpace(clinic.LogoFilePath) && File.Exists(clinic.LogoFilePath)
            ? new Uri(Path.GetFullPath(clinic.LogoFilePath)).AbsoluteUri
            : string.Empty;

        var doctorDisplay = string.IsNullOrWhiteSpace(visit.DoctorName) ? clinic.DoctorName : visit.DoctorName;
        var ageDisplay = TextAndAgeHelper.FormatClinicalAge(patient.BirthDate, patient.BirthYear, visit.VisitDate);

        return new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["ClinicName"] = clinic.ClinicName ?? string.Empty,
            ["ClinicAddress"] = clinic.Address ?? string.Empty,
            ["ClinicPhone"] = clinic.Phone ?? string.Empty,
            ["ClinicLogoUri"] = logoUri,
            ["PatientCode"] = patient.PatientCode ?? string.Empty,
            ["PatientName"] = (patient.FullName ?? string.Empty).ToUpperInvariant(),
            ["PatientAge"] = ageDisplay,
            ["PatientGender"] = patient.Gender ?? string.Empty,
            ["PatientPhone"] = patient.Phone ?? string.Empty,
            ["PatientAddress"] = patient.Address ?? string.Empty,
            ["VisitCode"] = visit.VisitCode ?? string.Empty,
            ["VisitDateText"] = $"Ngày {visit.VisitDate:dd} tháng {visit.VisitDate:MM} năm {visit.VisitDate:yyyy} ({visit.VisitDate:HH:mm})",
            ["ServiceName"] = (visit.ServiceName ?? string.Empty).ToUpperInvariant(),
            ["ClinicalDiagnosis"] = visit.ClinicalDiagnosis ?? string.Empty,
            ["FindingsContent"] = visit.FindingsContent ?? string.Empty,
            ["ConclusionContent"] = visit.ConclusionContent ?? string.Empty,
            ["RecommendationContent"] = visit.RecommendationContent ?? string.Empty,
            ["DoctorName"] = doctorDisplay ?? string.Empty,
            ["Image1Uri"] = GetImageUri(0),
            ["Image1Caption"] = GetImageCaption(0),
            ["Image2Uri"] = GetImageUri(1),
            ["Image2Caption"] = GetImageCaption(1),
            ["Image3Uri"] = GetImageUri(2),
            ["Image3Caption"] = GetImageCaption(2),
            ["Image4Uri"] = GetImageUri(3),
            ["Image4Caption"] = GetImageCaption(3)
        };
    }

    public static string ResolveRdlFilePath(string reportsFolder, string? requestedRdlFile)
    {
        var fileName = string.IsNullOrWhiteSpace(requestedRdlFile)
            ? "SieuAmDoi_2Anh.rdl"
            : requestedRdlFile.Trim();

        if (Path.IsPathRooted(fileName) && File.Exists(fileName))
        {
            return fileName;
        }

        var candidate = Path.Combine(reportsFolder, fileName);
        if (File.Exists(candidate))
        {
            return candidate;
        }

        var fallbackDir = Path.Combine(AppContext.BaseDirectory, "Reports", fileName);
        if (File.Exists(fallbackDir))
        {
            return fallbackDir;
        }

        throw new FileNotFoundException($"Không tìm thấy tệp mẫu báo cáo (.rdl): {candidate}", candidate);
    }

    public static void ConfigureLocalReport(
        LocalReport report,
        string rdlFilePath,
        ClinicInfo clinic,
        Patient patient,
        UltrasoundVisit visit,
        IReadOnlyList<VisitImageItem> images)
    {
        ArgumentNullException.ThrowIfNull(report);

        if (!File.Exists(rdlFilePath))
        {
            throw new FileNotFoundException($"Không tìm thấy tệp mẫu báo cáo: {rdlFilePath}", rdlFilePath);
        }

        report.DataSources.Clear();
        report.EnableExternalImages = true;
        using var rdlStream = File.OpenRead(rdlFilePath);
        report.LoadReportDefinition(rdlStream);

        var paramDict = BuildParameterDictionary(clinic, patient, visit, images);

        // Chỉ truyền những tham số có khai báo trong tệp .rdl để phòng khám tự do thêm/bớt tham số khi tùy chỉnh .rdl
        var definedParams = report.GetParameters()
            .Select(p => p.Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var rdlParameters = new List<ReportParameter>();
        foreach (var kvp in paramDict)
        {
            if (definedParams.Count == 0 || definedParams.Contains(kvp.Key))
            {
                rdlParameters.Add(new ReportParameter(kvp.Key, kvp.Value));
            }
        }

        if (rdlParameters.Count > 0)
        {
            report.SetParameters(rdlParameters);
        }
    }

    /// <summary>
    /// Kết xuất trực tiếp tệp mẫu .rdl ra mảng byte định dạng PDF để lưu trữ tại Local hoặc gửi cho bệnh nhân.
    /// </summary>
    public byte[] RenderToPdfBytes(
        string rdlFilePath,
        ClinicInfo clinic,
        Patient patient,
        UltrasoundVisit visit,
        IReadOnlyList<VisitImageItem> images)
    {
        using var localReport = new LocalReport();
        ConfigureLocalReport(localReport, rdlFilePath, clinic, patient, visit, images);
        return localReport.Render("PDF");
    }
}
