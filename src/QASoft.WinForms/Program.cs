using System.Windows.Forms;
using QASoft.WinForms.Forms;
using QASoft.WinForms.Infrastructure;

namespace QASoft.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();

        var runtime = new AppRuntime();

        // 1. Tự động kiểm tra & khởi tạo thư mục Local gốc và thư mục \Reports\ khi khởi chạy (Mục 1.2)
        try
        {
            runtime.StorageService.EnsureWorkspaceDirectories(runtime.Config.Storage);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Chưa thể khởi tạo thư mục lưu trữ Local mặc định:\n{ex.Message}\nBạn có thể chọn lại ổ đĩa lưu trữ trong phần Cấu hình hệ thống.",
                "Kiểm tra thư mục lưu trữ Local",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }

        // 2. Nếu chạy lần đầu hoặc chưa kết nối được MySQL, mở màn hình Cấu hình hệ thống (Mục 4.2)
        var (dbConnected, dbMsg) = runtime.ConnectionFactory.TestConnectionAsync().GetAwaiter().GetResult();
        if (!runtime.ConfigManager.ConfigExists || !dbConnected)
        {
            MessageBox.Show(
                !runtime.ConfigManager.ConfigExists
                    ? "Chào mừng đến với QA-Soft Siêu âm v1.3!\nVui lòng thiết lập kết nối MySQL và thư mục lưu trữ hình ảnh Local cho lần chạy đầu tiên."
                    : $"Chưa thể kết nối tới máy chủ MySQL:\n{dbMsg}\n\nVui lòng kiểm tra cấu hình kết nối.",
                "Thiết lập cấu hình ban đầu",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information);

            using var settingsForm = new FrmSystemSettings(runtime);
            settingsForm.ShowDialog();
            (dbConnected, _) = runtime.ConnectionFactory.TestConnectionAsync().GetAwaiter().GetResult();
        }

        // Đồng bộ tham số phòng khám & quy tắc sinh mã bệnh nhân từ MySQL (nếu đã kết nối)
        if (dbConnected)
        {
            try
            {
                runtime.SystemParameters.LoadSharedParametersIntoConfigAsync(runtime.Config).GetAwaiter().GetResult();
                runtime.ConfigManager.Save(runtime.Config);
            }
            catch
            {
                // Ignore if tables not yet initialized
            }
        }

        // 3. Kiểm tra phiên bản bắt buộc cập nhật ngay khi khởi động (Force Auto-Update - Mục 4.1)
        var updateCheck = runtime.CheckForUpdatesAsync().GetAwaiter().GetResult();
        if (updateCheck.HasNewVersion && updateCheck.LatestManifest is not null)
        {
            using var updateForm = new FrmForceUpdate(runtime, updateCheck);
            var result = updateForm.ShowDialog();
            if (updateForm.UpdateTriggeredAndExiting)
            {
                return;
            }

            // Nếu bản cập nhật là Bắt buộc (IsMandatory) mà người dùng không nâng cấp -> chặn hoàn toàn không cho vào màn hình chính!
            if (updateCheck.IsMandatory && result != DialogResult.OK)
            {
                return;
            }
        }

        // 4. Mở màn hình làm việc chính của Bác sĩ Siêu âm
        Application.Run(new FrmMainWorkstation(runtime));
    }
}
