using QASoft.Core.Models;

namespace QASoft.Core.Services;

/// <summary>
/// Động cơ tự sinh Mã bệnh nhân (PatientCode) và Mã phiếu khám (VisitCode) theo bộ tham số cấu hình.
/// Hỗ trợ: Prefix, DateFormat (NONE/YY/YYMM/YYMMDD), Separator, SequenceLength (4..6), ResetPolicy (NEVER/DAILY/MONTHLY/YEARLY).
/// </summary>
public static class PatientCodeGenerator
{
    public static string BuildPeriodKey(PatientCodeRule rule, DateTime referenceTime)
    {
        ArgumentNullException.ThrowIfNull(rule);

        return rule.ResetPolicy.ToUpperInvariant() switch
        {
            CodeResetPolicies.Daily => referenceTime.ToString("yyyyMMdd"),
            CodeResetPolicies.Monthly => referenceTime.ToString("yyyyMM"),
            CodeResetPolicies.Yearly => referenceTime.ToString("yyyy"),
            _ => "ALL"
        };
    }

    public static string FormatPatientCode(PatientCodeRule rule, int sequenceNumber, DateTime referenceTime)
    {
        ArgumentNullException.ThrowIfNull(rule);

        if (sequenceNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(sequenceNumber), "Số thứ tự phải lớn hơn hoặc bằng 1.");
        }

        var prefix = (rule.Prefix ?? string.Empty).Trim().ToUpperInvariant();
        var dateSegment = (rule.DateFormat ?? CodeDateFormats.None).ToUpperInvariant() switch
        {
            CodeDateFormats.YY => referenceTime.ToString("yy"),
            CodeDateFormats.YYMM => referenceTime.ToString("yyMM"),
            CodeDateFormats.YYMMDD => referenceTime.ToString("yyMMdd"),
            _ => string.Empty
        };

        var digits = Math.Clamp(rule.SequenceLength, 3, 8);
        var numberPart = sequenceNumber.ToString().PadLeft(digits, '0');
        var head = prefix + dateSegment;
        var sep = string.IsNullOrEmpty(head) ? string.Empty : (rule.Separator ?? string.Empty);

        return $"{head}{sep}{numberPart}";
    }

    public static string PreviewSample(PatientCodeRule rule, int sampleSequence = 1, DateTime? referenceTime = null)
    {
        return FormatPatientCode(rule, Math.Max(1, sampleSequence), referenceTime ?? DateTime.Now);
    }

    public static string BuildVisitPeriodKey(DateTime referenceTime) => referenceTime.ToString("yyyyMMdd");

    public static string FormatVisitCode(int sequenceNumber, DateTime referenceTime)
    {
        var num = Math.Max(1, sequenceNumber).ToString().PadLeft(4, '0');
        return $"PK{referenceTime:yyMMdd}-{num}";
    }
}
