using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using QASoft.Core.Models;
using QASoft.Core.Services;
using QASoft.Updater;
using Xunit;

namespace QASoft.Tests;

public sealed class UltrasoundSystemTests
{
    [Fact]
    public void PatientCodeGenerator_GeneratesExpectedFormatsAndPeriodKeys()
    {
        var refDate = new DateTime(2026, 12, 9, 10, 30, 0);

        var monthlyRule = new PatientCodeRule
        {
            Prefix = "sa",
            DateFormat = CodeDateFormats.YYMM,
            Separator = "-",
            SequenceLength = 4,
            ResetPolicy = CodeResetPolicies.Monthly
        };

        Assert.Equal("202612", PatientCodeGenerator.BuildPeriodKey(monthlyRule, refDate));
        Assert.Equal("SA2612-0001", PatientCodeGenerator.FormatPatientCode(monthlyRule, 1, refDate));
        Assert.Equal("SA2612-0045", PatientCodeGenerator.FormatPatientCode(monthlyRule, 45, refDate));

        var dailyRule = new PatientCodeRule
        {
            Prefix = "BN",
            DateFormat = CodeDateFormats.YYMMDD,
            Separator = "",
            SequenceLength = 5,
            ResetPolicy = CodeResetPolicies.Daily
        };
        Assert.Equal("20261209", PatientCodeGenerator.BuildPeriodKey(dailyRule, refDate));
        Assert.Equal("BN26120900012", PatientCodeGenerator.FormatPatientCode(dailyRule, 12, refDate));

        var continuousRule = new PatientCodeRule
        {
            Prefix = "PK",
            DateFormat = CodeDateFormats.None,
            Separator = "-",
            SequenceLength = 6,
            ResetPolicy = CodeResetPolicies.Never
        };
        Assert.Equal("ALL", PatientCodeGenerator.BuildPeriodKey(continuousRule, refDate));
        Assert.Equal("PK-000128", PatientCodeGenerator.FormatPatientCode(continuousRule, 128, refDate));
    }

    [Fact]
    public void TextAndAgeHelper_NormalizesVietnameseNamesAndCalculatesClinicalAge()
    {
        Assert.Equal("Nguyễn Thị Hồng Nhung", TextAndAgeHelper.NormalizePersonName("  nguyễn   thị  HỒNG   nhung "));

        var refDate = new DateTime(2026, 12, 9);
        Assert.Equal("36 tuổi (1990)", TextAndAgeHelper.FormatClinicalAge(null, 1990, refDate));
        Assert.Equal("36 tuổi (15/05/1990)", TextAndAgeHelper.FormatClinicalAge(new DateTime(1990, 5, 15), 1990, refDate));
        Assert.Equal("10 tháng tuổi (01/02/2026)", TextAndAgeHelper.FormatClinicalAge(new DateTime(2026, 2, 1), 2026, refDate));
    }

    [Fact]
    public void HybridStorageService_AutoCreatesNestedFolders_SavesImagesAndPdf_AndResolvesHistory()
    {
        var tempRoot = Path.Combine(Path.GetTempPath(), "QASoft_TestStorage_" + Guid.NewGuid().ToString("N"));
        var captureDir = Path.Combine(Path.GetTempPath(), "QASoft_TestCapture_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(captureDir);

        try
        {
            var img1 = Path.Combine(captureDir, "capture_gan.png");
            var img2 = Path.Combine(captureDir, "capture_than.png");
            File.WriteAllBytes(img1, CreateMinimalValidPngBytes());
            File.WriteAllBytes(img2, CreateMinimalValidPngBytes());

            var storageSettings = new LocalStorageSettings
            {
                RootPath = tempRoot,
                SubfolderPattern = @"{YYYY}\{MM}\{MaBenhNhan}_{MaPhieu}",
                AutoCreateDirectory = true,
                AutoExportPdfOnSave = true
            };

            // RootPath chưa tồn tại trước khi lưu
            Assert.False(Directory.Exists(tempRoot));

            var svc = new HybridStorageService();
            var visit = new UltrasoundVisit
            {
                Id = 101,
                VisitCode = "PK261209-0001",
                PatientCode = "SA2612-0001",
                PatientFullName = "Nguyễn Văn An",
                ServiceName = "Siêu âm ổ bụng tổng quát",
                VisitDate = new DateTime(2026, 12, 9, 9, 15, 0),
                FindingsContent = "Gan đều, không sỏi mật.",
                ConclusionContent = "Siêu âm ổ bụng bình thường."
            };

            var sourceImages = new List<VisitImageItem>
            {
                new() { SortOrder = 1, FileName = "capture_gan.png", Caption = "Gan phải", SourceOrLocalPath = img1 },
                new() { SortOrder = 2, FileName = "capture_than.png", Caption = "Thận phải", SourceOrLocalPath = img2 }
            };

            var fakePdf = Encoding.ASCII.GetBytes("%PDF-1.4 mock report");
            var savedAssets = svc.SaveVisitAssetsLocally(storageSettings, visit, sourceImages, fakePdf);

            // Kiểm tra cây thư mục đã được tự động khởi tạo
            Assert.True(Directory.Exists(savedAssets.AbsoluteFolderPath));
            Assert.Equal(@"2026\12\SA2612-0001_PK261209-0001", visit.LocalRelativeFolder);
            Assert.Equal(2, savedAssets.Images.Count);
            Assert.All(savedAssets.Images, i => Assert.True(i.ExistsLocally));
            Assert.True(savedAssets.SavedPdfExists);

            // Giả lập tải lại lịch sử từ MySQL (chỉ có metadata tên tệp & đường dẫn tương đối)
            var visitFromMySql = new UltrasoundVisit
            {
                Id = 101,
                VisitCode = visit.VisitCode,
                PatientCode = visit.PatientCode,
                VisitDate = visit.VisitDate,
                LocalRelativeFolder = visit.LocalRelativeFolder,
                ExportedPdfFilename = visit.ExportedPdfFilename,
                ImageCount = 2,
                Images = savedAssets.Images.Select(i => new VisitImageItem
                {
                    SortOrder = i.SortOrder,
                    FileName = i.FileName,
                    Caption = i.Caption
                }).ToList()
            };

            var resolvedHistory = svc.ResolveHistoryAssets(storageSettings, visitFromMySql);
            Assert.True(resolvedHistory.FolderExists);
            Assert.True(resolvedHistory.SavedPdfExists);
            Assert.Equal(2, resolvedHistory.Images.Count);
            Assert.All(resolvedHistory.Images, i => Assert.True(i.ExistsLocally));
            Assert.Equal("Gan phải", resolvedHistory.Images[0].Caption);
        }
        finally
        {
            if (Directory.Exists(tempRoot)) Directory.Delete(tempRoot, recursive: true);
            if (Directory.Exists(captureDir)) Directory.Delete(captureDir, recursive: true);
        }
    }

    [Fact]
    public void LocalConfigManager_EncryptsMySqlPasswordOnDisk_AndRestoresCleanly()
    {
        var tempCfgFile = Path.Combine(Path.GetTempPath(), $"qasoft_cfg_{Guid.NewGuid():N}.json");
        try
        {
            var mgr = new LocalConfigManager(tempCfgFile);
            var cfg = LocalConfigManager.CreateDefaultConfig();
            cfg.MySql.Host = "vps.phongkham.vn";
            cfg.MySql.EncryptedPassword = LocalConfigManager.EncryptSecret("SuperSecret#2026!");
            mgr.Save(cfg);

            var rawJsonOnDisk = File.ReadAllText(tempCfgFile);
            Assert.DoesNotContain("SuperSecret#2026!", rawJsonOnDisk);
            Assert.Contains("ENC1:", rawJsonOnDisk);

            var loaded = mgr.Load();
            Assert.Equal("vps.phongkham.vn", loaded.MySql.Host);
            Assert.Equal("SuperSecret#2026!", LocalConfigManager.DecryptSecret(loaded.MySql.EncryptedPassword));
        }
        finally
        {
            if (File.Exists(tempCfgFile)) File.Delete(tempCfgFile);
        }
    }

    [Fact]
    public async Task ForceAutoUpdate_EvaluatesMandatoryVersions_VerifiesSha256_AndPreservesRdlAndConfig()
    {
        var manifest = new AppVersionManifest
        {
            VersionNumber = "1.4.0",
            IsMandatory = true,
            MinSupportedVersion = "1.4.0",
            ReleaseNotes = "Bắt buộc nâng cấp CSDL v1.4"
        };

        var check = VersionCheckerService.EvaluateManifest("1.3.0", manifest);
        Assert.True(check.HasNewVersion);
        Assert.True(check.IsMandatory);

        var upToDate = VersionCheckerService.EvaluateManifest("1.4.0", manifest);
        Assert.False(upToDate.HasNewVersion);

        // Tạo gói ZIP giả lập bản cập nhật mới và kiểm tra QASoft.Updater giữ nguyên mẫu .rdl + cấu hình
        var workDir = Path.Combine(Path.GetTempPath(), "QASoft_UpdaterTest_" + Guid.NewGuid().ToString("N"));
        var installDir = Path.Combine(workDir, "InstalledApp");
        Directory.CreateDirectory(Path.Combine(installDir, "Reports"));

        try
        {
            var customRdlPath = Path.Combine(installDir, "Reports", "SieuAmDoi_2Anh.rdl");
            var localConfigPath = Path.Combine(installDir, "appsettings.local.json");
            var oldBinaryPath = Path.Combine(installDir, "QASoft.Ultrasound.dll");

            await File.WriteAllTextAsync(customRdlPath, "<CustomClinicLogoLayout />");
            await File.WriteAllTextAsync(localConfigPath, "{\"host\":\"103.1.2.3\"}");
            await File.WriteAllTextAsync(oldBinaryPath, "OLD_BINARY_V1.3");

            var zipSourcePath = Path.Combine(workDir, "Package_v1.4.0.zip");
            using (var zip = ZipFile.Open(zipSourcePath, ZipArchiveMode.Create))
            {
                WriteZipEntry(zip, "QASoft.Ultrasound.dll", "NEW_BINARY_V1.4");
                WriteZipEntry(zip, "Reports/SieuAmDoi_2Anh.rdl", "<DefaultFactoryRdl />");
                WriteZipEntry(zip, "Reports/SieuAmTim_Moi.rdl", "<BrandNewRdl />");
                WriteZipEntry(zip, "appsettings.local.json", "{\"host\":\"127.0.0.1\"}");
            }

            var sha256Hex = Convert.ToHexString(SHA256.HashData(await File.ReadAllBytesAsync(zipSourcePath)));
            manifest.DownloadUrl = zipSourcePath;
            manifest.Sha256Checksum = sha256Hex;

            var checker = new VersionCheckerService();
            var downloadedZip = await checker.DownloadUpdatePackageAsync(manifest);
            Assert.True(File.Exists(downloadedZip));

            UpdatePackageApplier.ApplyZipPackage(downloadedZip, installDir);

            // Tệp chương trình chính được nâng cấp lên v1.4
            Assert.Equal("NEW_BINARY_V1.4", await File.ReadAllTextAsync(oldBinaryPath));
            // Cấu hình MySQL và mẫu .rdl đã tùy biến của phòng khám ĐƯỢC GIỮ NGUYÊN 100%!
            Assert.Equal("<CustomClinicLogoLayout />", await File.ReadAllTextAsync(customRdlPath));
            Assert.Equal("{\"host\":\"103.1.2.3\"}", await File.ReadAllTextAsync(localConfigPath));
            // Mẫu .rdl hoàn toàn mới được bổ sung bình thường
            Assert.True(File.Exists(Path.Combine(installDir, "Reports", "SieuAmTim_Moi.rdl")));
        }
        finally
        {
            if (Directory.Exists(workDir)) Directory.Delete(workDir, recursive: true);
        }
    }

    [Theory]
    [InlineData("SieuAmDoi_2Anh.rdl")]
    [InlineData("SieuAmDoi_4Anh.rdl")]
    public void RdlReportRenderer_RendersBothDualReportTemplatesToValidPdf(string rdlFileName)
    {
        var repoRoot = FindRepoRoot();
        var rdlPath = Path.Combine(repoRoot, "src", "QASoft.WinForms", "Reports", rdlFileName);
        Assert.True(File.Exists(rdlPath), $"Không tìm thấy file mẫu RDL tại {rdlPath}");

        var tempImgPath = Path.Combine(Path.GetTempPath(), $"ultrasound_sample_{Guid.NewGuid():N}.png");
        try
        {
            File.WriteAllBytes(tempImgPath, CreateMinimalValidPngBytes());

            var clinic = new ClinicInfo
            {
                ClinicName = "PHÒNG KHÁM SIÊU ÂM CHẤT LƯỢNG CAO AN TÂM",
                DoctorName = "BS.CKI. Trần Quốc Tuấn",
                Address = "125 Nguyễn Chí Thanh, Hà Nội",
                Phone = "0901 234 567"
            };

            var patient = new Patient
            {
                PatientCode = "SA2612-0001",
                FullName = "Nguyễn Thị Lan",
                BirthYear = 1988,
                Gender = "Nữ",
                Phone = "0988777666",
                Address = "Đống Đa, Hà Nội"
            };

            var visit = new UltrasoundVisit
            {
                VisitCode = "PK261209-0001",
                ServiceName = "SIÊU ÂM Ổ BỤNG TỔNG QUÁT",
                ClinicalDiagnosis = "Đau tức hạ sườn phải",
                FindingsContent = "- Gan kích thước bình thường, nhu mô đều.\n- Túi mật không sỏi.\n- Hai thận không ứ nước.",
                ConclusionContent = "Hình ảnh siêu âm ổ bụng hiện tại bình thường.",
                RecommendationContent = "Tái khám định kỳ 6 tháng.",
                VisitDate = new DateTime(2026, 12, 9, 10, 0, 0),
                ReportRdlFile = rdlFileName
            };

            var images = Enumerable.Range(1, 4).Select(idx => new VisitImageItem
            {
                SortOrder = idx,
                FileName = $"img_{idx}.png",
                Caption = $"Mặt cắt siêu âm {idx}",
                SourceOrLocalPath = tempImgPath
            }).ToList();

            using var localReport = new Microsoft.Reporting.NETCore.LocalReport();
            RdlReportRenderer.ConfigureLocalReport(localReport, rdlPath, clinic, patient, visit, images);

            var compiledParameters = localReport.GetParameters();
            var expectedParamCount = rdlFileName.Contains("4Anh", StringComparison.OrdinalIgnoreCase) ? 26 : 22;
            Assert.Equal(expectedParamCount, compiledParameters.Count);
            Assert.Equal("NGUYỄN THỊ LAN", compiledParameters["PatientName"].Values[0]);

            if (OperatingSystem.IsWindows())
            {
                var renderer = new RdlReportRenderer();
                var pdfBytes = renderer.RenderToPdfBytes(rdlPath, clinic, patient, visit, images);
                Assert.NotNull(pdfBytes);
                Assert.True(pdfBytes.Length > 1000, "Tệp PDF kết xuất phải có dung lượng hợp lệ.");
                Assert.Equal("%PDF-", Encoding.ASCII.GetString(pdfBytes, 0, 5));
            }
        }
        finally
        {
            if (File.Exists(tempImgPath)) File.Delete(tempImgPath);
        }
    }

    private static void WriteZipEntry(ZipArchive archive, string entryName, string content)
    {
        var entry = archive.CreateEntry(entryName);
        using var writer = new StreamWriter(entry.Open(), Encoding.UTF8);
        writer.Write(content);
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "QA-Soft.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new DirectoryNotFoundException("Không tìm thấy thư mục gốc QA-Soft.sln");
    }

    private static byte[] CreateMinimalValidPngBytes()
    {
        // 1x1 dark blue valid PNG image
        return Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPj/HwADBwIAMCbHYQAAAABJRU5ErkJggg==");
    }
}
