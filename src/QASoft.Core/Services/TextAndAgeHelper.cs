using System.Globalization;
using System.Text.RegularExpressions;

namespace QASoft.Core.Services;

public static partial class TextAndAgeHelper
{
    [GeneratedRegex(@"\s+")]
    private static partial Regex MultiSpaceRegex();

    /// <summary>
    /// Chuẩn hóa họ và tên bệnh nhân (loại bỏ khoảng trắng thừa, viết hoa chữ cái đầu mỗi từ tiếng Việt).
    /// </summary>
    public static string NormalizePersonName(string? rawName)
    {
        if (string.IsNullOrWhiteSpace(rawName))
        {
            return string.Empty;
        }

        var collapsed = MultiSpaceRegex().Replace(rawName.Trim(), " ");
        var viCulture = CultureInfo.GetCultureInfo("vi-VN");
        return viCulture.TextInfo.ToTitleCase(collapsed.ToLower(viCulture));
    }

    /// <summary>
    /// Tính tuổi hiển thị chuẩn y khoa lên phiếu kết quả siêu âm.
    /// Hỗ trợ cả ngày/tháng/năm sinh đầy đủ (tính tháng cho trẻ &lt; 24 tháng) hoặc chỉ nhập năm sinh.
    /// </summary>
    public static string FormatClinicalAge(DateTime? birthDate, int birthYear, DateTime? referenceDate = null)
    {
        var refDate = (referenceDate ?? DateTime.Today).Date;

        if (birthDate.HasValue && birthDate.Value.Date <= refDate)
        {
            var dob = birthDate.Value.Date;
            var totalMonths = (refDate.Year - dob.Year) * 12 + (refDate.Month - dob.Month);
            if (refDate.Day < dob.Day)
            {
                totalMonths--;
            }

            if (totalMonths < 1)
            {
                var days = Math.Max(1, (refDate - dob).Days);
                return $"{days} ngày tuổi ({dob:dd/MM/yyyy})";
            }

            if (totalMonths < 24)
            {
                return $"{totalMonths} tháng tuổi ({dob:dd/MM/yyyy})";
            }

            var years = totalMonths / 12;
            return $"{years} tuổi ({dob:dd/MM/yyyy})";
        }

        if (birthYear > 1900 && birthYear <= refDate.Year)
        {
            var age = Math.Max(0, refDate.Year - birthYear);
            return age == 0 ? $"< 1 tuổi ({birthYear})" : $"{age} tuổi ({birthYear})";
        }

        return "Chưa rõ";
    }
}
