using System.Text;
using System.Text.Json;
using QASoft.Core.Models;

namespace QASoft.Core.Services;

/// <summary>
/// Thực thi kiến trúc Lưu trữ kết hợp (Hybrid Storage) tại máy trạm:
/// - Tự động kiểm tra và khởi tạo cây thư mục gốc + thư mục con theo tham số (Auto-create directory).
/// - Sao lưu bộ hình ảnh siêu âm gốc (2-4 ảnh) và tệp PDF báo cáo của từng ca khám.
/// - Tự động ánh xạ lại đầy đủ hình ảnh sắc nét & tệp PDF khi bác sĩ xem lại lịch sử từ MySQL.
/// </summary>
public sealed class HybridStorageService
{
    private static readonly HashSet<string> SupportedImageExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".tif", ".tiff"
    };

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    /// <summary>
    /// Kiểm tra khi khởi chạy phần mềm hoặc trước khi lưu kết quả:
    /// Tự động tạo thư mục gốc RootPath và thư mục Reports nếu chưa tồn tại.
    /// </summary>
    public void EnsureWorkspaceDirectories(LocalStorageSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        if (!string.IsNullOrWhiteSpace(settings.ReportsFolderPath) && !Directory.Exists(settings.ReportsFolderPath))
        {
            Directory.CreateDirectory(settings.ReportsFolderPath);
        }

        if (settings.AutoCreateDirectory && !string.IsNullOrWhiteSpace(settings.RootPath))
        {
            var normalizedRoot = NormalizePlatformPath(settings.RootPath);
            if (!Directory.Exists(normalizedRoot))
            {
                Directory.CreateDirectory(normalizedRoot);
            }
        }
    }

    /// <summary>
    /// Xây dựng đường dẫn thư mục con tương đối từ quy tắc cấu hình.
    /// Hỗ trợ các biến: {Year}, {YYYY}, {YY}, {Month}, {MM}, {Day}, {DD}, {PatientCode}, {MaBenhNhan}, {VisitCode}, {MaPhieu}.
    /// </summary>
    public string BuildRelativeFolder(string? pattern, string patientCode, string visitCode, DateTime visitDate)
    {
        var effectivePattern = string.IsNullOrWhiteSpace(pattern)
            ? @"{Year}\{Month}\{Day}\{PatientCode}_{VisitCode}"
            : pattern.Trim();

        var safePatient = SanitizePathToken(patientCode, "BN");
        var safeVisit = SanitizePathToken(visitCode, "PK");

        var replaced = effectivePattern
            .Replace("{RootPath}", string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace("{Year}", visitDate.ToString("yyyy"), StringComparison.OrdinalIgnoreCase)
            .Replace("{YYYY}", visitDate.ToString("yyyy"), StringComparison.OrdinalIgnoreCase)
            .Replace("{YY}", visitDate.ToString("yy"), StringComparison.OrdinalIgnoreCase)
            .Replace("{Month}", visitDate.ToString("MM"), StringComparison.OrdinalIgnoreCase)
            .Replace("{MM}", visitDate.ToString("MM"), StringComparison.OrdinalIgnoreCase)
            .Replace("{Day}", visitDate.ToString("dd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{DD}", visitDate.ToString("dd"), StringComparison.OrdinalIgnoreCase)
            .Replace("{PatientCode}", safePatient, StringComparison.OrdinalIgnoreCase)
            .Replace("{MaBenhNhan}", safePatient, StringComparison.OrdinalIgnoreCase)
            .Replace("{VisitCode}", safeVisit, StringComparison.OrdinalIgnoreCase)
            .Replace("{MaPhieu}", safeVisit, StringComparison.OrdinalIgnoreCase);

        var segments = replaced
            .Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(s => SanitizePathToken(s, "_"))
            .ToArray();

        // Lưu chuẩn dấu '\' trên MySQL để đồng nhất với Windows, khi truy cập sẽ chuẩn hóa theo OS.
        return string.Join('\\', segments);
    }

    public string ResolveAbsoluteVisitFolder(string rootPath, string relativeFolder)
    {
        var cleanRoot = NormalizePlatformPath(rootPath);
        var segments = (relativeFolder ?? string.Empty)
            .Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return segments.Length == 0
            ? cleanRoot
            : Path.Combine(new[] { cleanRoot }.Concat(segments).ToArray());
    }

    /// <summary>
    /// Lưu bản sao cục bộ đầy đủ (ảnh siêu âm + PDF báo cáo + tệp metadata dự phòng) cho ca khám.
    /// Tự động khởi tạo đầy đủ cây thư mục nếu chưa tồn tại.
    /// </summary>
    public ResolvedLocalVisitAssets SaveVisitAssetsLocally(
        LocalStorageSettings settings,
        UltrasoundVisit visit,
        IReadOnlyList<VisitImageItem> sourceImages,
        byte[]? pdfReportBytes = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(visit);

        if (string.IsNullOrWhiteSpace(visit.LocalRelativeFolder))
        {
            visit.LocalRelativeFolder = BuildRelativeFolder(
                settings.SubfolderPattern,
                visit.PatientCode,
                visit.VisitCode,
                visit.VisitDate);
        }

        var targetFolder = ResolveAbsoluteVisitFolder(settings.RootPath, visit.LocalRelativeFolder);

        if (!Directory.Exists(targetFolder))
        {
            if (!settings.AutoCreateDirectory)
            {
                throw new DirectoryNotFoundException(
                    $"Thư mục lưu trữ chưa tồn tại và chế độ Tự động tạo thư mục đang tắt: {targetFolder}");
            }

            Directory.CreateDirectory(targetFolder);
        }

        var savedImages = new List<VisitImageItem>();
        var orderedInputs = (sourceImages ?? Array.Empty<VisitImageItem>())
            .OrderBy(i => i.SortOrder)
            .Take(4)
            .ToList();

        for (var idx = 0; idx < orderedInputs.Count; idx++)
        {
            var item = orderedInputs[idx];
            var sortOrder = idx + 1;
            var ext = Path.GetExtension(item.SourceOrLocalPath);
            if (string.IsNullOrWhiteSpace(ext) || !SupportedImageExtensions.Contains(ext))
            {
                ext = Path.GetExtension(item.FileName);
                if (string.IsNullOrWhiteSpace(ext))
                {
                    ext = ".jpg";
                }
            }

            var targetFileName = $"IMG_{sortOrder:D2}_{SanitizePathToken(visit.VisitCode, "SA")}{ext.ToLowerInvariant()}";
            var destFullPath = Path.Combine(targetFolder, targetFileName);

            if (!string.IsNullOrWhiteSpace(item.SourceOrLocalPath) && File.Exists(item.SourceOrLocalPath))
            {
                var srcFull = Path.GetFullPath(item.SourceOrLocalPath);
                var dstFull = Path.GetFullPath(destFullPath);
                if (!string.Equals(srcFull, dstFull, StringComparison.OrdinalIgnoreCase))
                {
                    File.Copy(srcFull, dstFull, overwrite: true);
                }
            }

            savedImages.Add(new VisitImageItem
            {
                VisitId = visit.Id,
                SortOrder = sortOrder,
                FileName = targetFileName,
                Caption = (item.Caption ?? string.Empty).Trim(),
                SourceOrLocalPath = destFullPath
            });
        }

        visit.Images = savedImages;
        visit.ImageCount = savedImages.Count;

        string? savedPdfPath = null;
        if (pdfReportBytes is { Length: > 0 })
        {
            var pdfFileName = $"{SanitizePathToken(visit.PatientCode, "BN")}_{SanitizePathToken(visit.VisitCode, "PK")}.pdf";
            savedPdfPath = Path.Combine(targetFolder, pdfFileName);
            File.WriteAllBytes(savedPdfPath, pdfReportBytes);
            visit.ExportedPdfFilename = pdfFileName;
        }

        // Lưu thêm 1 bản manifest JSON nhẹ tại Local để phòng khám dễ tra cứu dự phòng ngay cả khi mất mạng
        var localSnapshotPath = Path.Combine(targetFolder, "visit_record.json");
        var snapshotJson = JsonSerializer.Serialize(new
        {
            visit.VisitCode,
            visit.PatientCode,
            visit.PatientFullName,
            visit.ServiceName,
            visit.DoctorName,
            visit.VisitDate,
            visit.ClinicalDiagnosis,
            visit.FindingsContent,
            visit.ConclusionContent,
            visit.RecommendationContent,
            visit.ExportedPdfFilename,
            Images = savedImages.Select(i => new { i.SortOrder, i.FileName, i.Caption })
        }, JsonOptions);
        File.WriteAllText(localSnapshotPath, snapshotJson, Encoding.UTF8);

        return new ResolvedLocalVisitAssets
        {
            AbsoluteFolderPath = targetFolder,
            FolderExists = true,
            SavedPdfPath = savedPdfPath,
            Images = savedImages
        };
    }

    /// <summary>
    /// Ánh xạ thông minh từ dữ liệu phiếu khám trên MySQL sang cây thư mục Local để nạp lại đầy đủ hình ảnh & PDF.
    /// </summary>
    public ResolvedLocalVisitAssets ResolveHistoryAssets(LocalStorageSettings settings, UltrasoundVisit visit)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(visit);

        var relative = string.IsNullOrWhiteSpace(visit.LocalRelativeFolder)
            ? BuildRelativeFolder(settings.SubfolderPattern, visit.PatientCode, visit.VisitCode, visit.VisitDate)
            : visit.LocalRelativeFolder;

        var absFolder = ResolveAbsoluteVisitFolder(settings.RootPath, relative);
        var folderExists = Directory.Exists(absFolder);

        var resolvedImages = new List<VisitImageItem>();
        if (visit.Images is { Count: > 0 })
        {
            foreach (var meta in visit.Images.OrderBy(i => i.SortOrder))
            {
                var fullImgPath = Path.Combine(absFolder, meta.FileName);
                resolvedImages.Add(new VisitImageItem
                {
                    Id = meta.Id,
                    VisitId = meta.VisitId,
                    SortOrder = meta.SortOrder,
                    FileName = meta.FileName,
                    Caption = meta.Caption,
                    SourceOrLocalPath = fullImgPath
                });
            }
        }
        else if (folderExists)
        {
            // Dự phòng tự quét ảnh trong thư mục ca khám nếu bảng metadata chưa có dòng ảnh
            var files = Directory.GetFiles(absFolder)
                .Where(f => SupportedImageExtensions.Contains(Path.GetExtension(f)))
                .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                .Take(4)
                .ToList();

            for (var i = 0; i < files.Count; i++)
            {
                resolvedImages.Add(new VisitImageItem
                {
                    VisitId = visit.Id,
                    SortOrder = i + 1,
                    FileName = Path.GetFileName(files[i]),
                    Caption = $"Hình {i + 1}",
                    SourceOrLocalPath = files[i]
                });
            }
        }

        string? pdfPath = null;
        if (!string.IsNullOrWhiteSpace(visit.ExportedPdfFilename))
        {
            pdfPath = Path.Combine(absFolder, visit.ExportedPdfFilename);
        }
        else if (folderExists)
        {
            pdfPath = Directory.GetFiles(absFolder, "*.pdf").FirstOrDefault();
        }

        return new ResolvedLocalVisitAssets
        {
            AbsoluteFolderPath = absFolder,
            FolderExists = folderExists,
            SavedPdfPath = pdfPath,
            Images = resolvedImages
        };
    }

    private static string NormalizePlatformPath(string rawPath)
    {
        if (OperatingSystem.IsWindows())
        {
            return rawPath.Replace('/', '\\');
        }

        return rawPath.Replace('\\', '/');
    }

    private static string SanitizePathToken(string? input, string fallback)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return fallback;
        }

        var invalid = Path.GetInvalidFileNameChars().Concat(new[] { '\\', '/', ':' }).ToHashSet();
        var cleaned = new string(input.Trim().Select(ch => invalid.Contains(ch) ? '_' : ch).ToArray());
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}
