using System.Diagnostics;

namespace QASoft.Updater;

public static class Program
{
    public static int Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        Console.WriteLine("==========================================================");
        Console.WriteLine("   QA-SOFT ULTRASOUND AUTO-UPDATER (v1.3)");
        Console.WriteLine("==========================================================");

        var options = ParseArgs(args);
        if (!options.TryGetValue("--zip", out var zipPath) || string.IsNullOrWhiteSpace(zipPath)
            || !options.TryGetValue("--target", out var targetDir) || string.IsNullOrWhiteSpace(targetDir))
        {
            Console.Error.WriteLine("Cách dùng: QASoft.Updater --zip <đường_dẫn_zip> --target <thư_mục_cài_đặt> [--pid <id>] [--exe <tên_exe>]");
            return 1;
        }

        if (options.TryGetValue("--pid", out var pidStr) && int.TryParse(pidStr, out var pid) && pid > 0)
        {
            WaitForMainProcessToExit(pid);
        }

        try
        {
            Console.WriteLine($"Đang giải nén gói cập nhật vào: {targetDir}");
            var count = UpdatePackageApplier.ApplyZipPackage(zipPath, targetDir, Console.WriteLine);
            Console.WriteLine($"Hoàn tất cập nhật {count} tệp chương trình (đã bảo toàn cấu hình MySQL & mẫu .rdl).");

            if (options.TryGetValue("--exe", out var exeName) && !string.IsNullOrWhiteSpace(exeName))
            {
                var fullExePath = Path.IsPathRooted(exeName) ? exeName : Path.Combine(targetDir, exeName);
                if (File.Exists(fullExePath))
                {
                    Console.WriteLine($"Đang khởi động lại phần mềm: {fullExePath}");
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = fullExePath,
                        WorkingDirectory = targetDir,
                        UseShellExecute = true
                    });
                }
            }

            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"[LỖI CẬP NHẬT]: {ex.Message}");
            return 2;
        }
    }

    private static void WaitForMainProcessToExit(int pid)
    {
        try
        {
            using var proc = Process.GetProcessById(pid);
            Console.WriteLine($"Đang chờ ứng dụng chính (PID {pid}) đóng hoàn toàn...");
            if (!proc.WaitForExit(15000))
            {
                proc.Kill();
                proc.WaitForExit(5000);
            }
        }
        catch (ArgumentException)
        {
            // Process already exited
        }
        catch
        {
            Thread.Sleep(1500);
        }
    }

    private static Dictionary<string, string> ParseArgs(string[] args)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < args.Length - 1; i++)
        {
            if (args[i].StartsWith("--", StringComparison.Ordinal))
            {
                result[args[i]] = args[i + 1];
                i++;
            }
        }
        return result;
    }
}
