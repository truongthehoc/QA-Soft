using Dapper;
using MySqlConnector;
using QASoft.Core.Models;
using QASoft.Core.Services;

namespace QASoft.Core.Data;

public sealed class PatientRepository
{
    private readonly IDbConnectionFactory _db;

    public PatientRepository(IDbConnectionFactory db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<string> GenerateNextPatientCodeAsync(PatientCodeRule rule, DateTime? now = null)
    {
        var refTime = now ?? DateTime.Now;
        var periodKey = PatientCodeGenerator.BuildPeriodKey(rule, refTime);

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            INSERT INTO code_sequences (sequence_type, period_key, last_value)
            VALUES ('PATIENT', @PeriodKey, 1)
            ON DUPLICATE KEY UPDATE last_value = LAST_INSERT_ID(last_value + 1);
            SELECT LAST_INSERT_ID();
            """;

        var nextSeq = await conn.ExecuteScalarAsync<int>(sql, new { PeriodKey = periodKey }).ConfigureAwait(false);
        if (nextSeq <= 0)
        {
            nextSeq = 1;
        }

        return PatientCodeGenerator.FormatPatientCode(rule, nextSeq, refTime);
    }

    public async Task<List<Patient>> SearchAsync(string? keyword, int limit = 100)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(keyword))
        {
            const string recentSql = """
                SELECT id, patient_code, full_name, birth_date, birth_year, gender, phone, address, medical_notes, created_at, updated_at
                FROM patients
                ORDER BY updated_at DESC, id DESC
                LIMIT @Limit;
                """;
            var rows = await conn.QueryAsync<Patient>(recentSql, new { Limit = limit }).ConfigureAwait(false);
            return rows.ToList();
        }

        var kw = $"%{keyword.Trim()}%";
        const string searchSql = """
            SELECT id, patient_code, full_name, birth_date, birth_year, gender, phone, address, medical_notes, created_at, updated_at
            FROM patients
            WHERE patient_code LIKE @Kw
               OR full_name LIKE @Kw
               OR phone LIKE @Kw
            ORDER BY updated_at DESC, id DESC
            LIMIT @Limit;
            """;
        var found = await conn.QueryAsync<Patient>(searchSql, new { Kw = kw, Limit = limit }).ConfigureAwait(false);
        return found.ToList();
    }

    public async Task<Patient?> GetByIdAsync(ulong id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            SELECT id, patient_code, full_name, birth_date, birth_year, gender, phone, address, medical_notes, created_at, updated_at
            FROM patients
            WHERE id = @Id;
            """;
        return await conn.QueryFirstOrDefaultAsync<Patient>(sql, new { Id = id }).ConfigureAwait(false);
    }

    public async Task<Patient> SaveAsync(Patient patient, PatientCodeRule rule)
    {
        ArgumentNullException.ThrowIfNull(patient);
        patient.FullName = TextAndAgeHelper.NormalizePersonName(patient.FullName);

        if (patient.BirthDate.HasValue)
        {
            patient.BirthYear = patient.BirthDate.Value.Year;
        }
        else if (patient.BirthYear <= 1900)
        {
            patient.BirthYear = DateTime.Today.Year;
        }

        if (patient.Id == 0)
        {
            if (string.IsNullOrWhiteSpace(patient.PatientCode))
            {
                patient.PatientCode = await GenerateNextPatientCodeAsync(rule).ConfigureAwait(false);
            }

            await using var conn = _db.CreateConnection();
            await conn.OpenAsync().ConfigureAwait(false);

            const string insertSql = """
                INSERT INTO patients (patient_code, full_name, birth_date, birth_year, gender, phone, address, medical_notes)
                VALUES (@PatientCode, @FullName, @BirthDate, @BirthYear, @Gender, @Phone, @Address, @MedicalNotes);
                SELECT LAST_INSERT_ID();
                """;
            patient.Id = await conn.ExecuteScalarAsync<ulong>(insertSql, patient).ConfigureAwait(false);
        }
        else
        {
            await using var conn = _db.CreateConnection();
            await conn.OpenAsync().ConfigureAwait(false);

            const string updateSql = """
                UPDATE patients
                SET full_name = @FullName,
                    birth_date = @BirthDate,
                    birth_year = @BirthYear,
                    gender = @Gender,
                    phone = @Phone,
                    address = @Address,
                    medical_notes = @MedicalNotes
                WHERE id = @Id;
                """;
            await conn.ExecuteAsync(updateSql, patient).ConfigureAwait(false);
        }

        return patient;
    }

    public async Task DeleteAsync(ulong id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);
        await conn.ExecuteAsync("DELETE FROM patients WHERE id = @Id;", new { Id = id }).ConfigureAwait(false);
    }
}

public sealed class ServiceRepository
{
    private readonly IDbConnectionFactory _db;

    public ServiceRepository(IDbConnectionFactory db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<List<UltrasoundService>> GetAllAsync(bool activeOnly = false)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        var sql = activeOnly
            ? """
              SELECT id, service_code, service_name, price, show_price, default_template_id, report_rdl_file, is_active, sort_order
              FROM ultrasound_services
              WHERE is_active = 1
              ORDER BY sort_order ASC, service_name ASC;
              """
            : """
              SELECT id, service_code, service_name, price, show_price, default_template_id, report_rdl_file, is_active, sort_order
              FROM ultrasound_services
              ORDER BY sort_order ASC, service_name ASC;
              """;

        var rows = await conn.QueryAsync<UltrasoundService>(sql).ConfigureAwait(false);
        return rows.ToList();
    }

    public async Task<UltrasoundService> SaveAsync(UltrasoundService service)
    {
        ArgumentNullException.ThrowIfNull(service);
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        if (service.Id == 0)
        {
            const string insertSql = """
                INSERT INTO ultrasound_services
                  (service_code, service_name, price, show_price, default_template_id, report_rdl_file, is_active, sort_order)
                VALUES
                  (@ServiceCode, @ServiceName, @Price, @ShowPrice, @DefaultTemplateId, @ReportRdlFile, @IsActive, @SortOrder);
                SELECT LAST_INSERT_ID();
                """;
            service.Id = await conn.ExecuteScalarAsync<uint>(insertSql, service).ConfigureAwait(false);
        }
        else
        {
            const string updateSql = """
                UPDATE ultrasound_services
                SET service_code = @ServiceCode,
                    service_name = @ServiceName,
                    price = @Price,
                    show_price = @ShowPrice,
                    default_template_id = @DefaultTemplateId,
                    report_rdl_file = @ReportRdlFile,
                    is_active = @IsActive,
                    sort_order = @SortOrder
                WHERE id = @Id;
                """;
            await conn.ExecuteAsync(updateSql, service).ConfigureAwait(false);
        }

        return service;
    }

    public async Task DeleteAsync(uint id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);
        await conn.ExecuteAsync("DELETE FROM ultrasound_services WHERE id = @Id;", new { Id = id }).ConfigureAwait(false);
    }
}

public sealed class TemplateRepository
{
    private readonly IDbConnectionFactory _db;

    public TemplateRepository(IDbConnectionFactory db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<List<DescriptionTemplate>> SearchAsync(uint? serviceId = null, string? keyword = null, bool activeOnly = false)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        var sql = """
            SELECT t.id, t.template_code, t.template_name, t.shortcut_keyword, t.service_id,
                   s.service_name, t.gender_filter, t.findings_content, t.conclusion_content,
                   t.recommendation_content, t.is_active
            FROM description_templates t
            LEFT JOIN ultrasound_services s ON s.id = t.service_id
            WHERE (@ActiveOnly = 0 OR t.is_active = 1)
              AND (@ServiceId IS NULL OR t.service_id = @ServiceId OR t.service_id IS NULL)
              AND (@Kw IS NULL OR t.template_name LIKE @Kw OR t.template_code LIKE @Kw OR t.shortcut_keyword LIKE @Kw)
            ORDER BY t.template_name ASC;
            """;

        var kwParam = string.IsNullOrWhiteSpace(keyword) ? null : $"%{keyword.Trim()}%";
        var rows = await conn.QueryAsync<DescriptionTemplate>(sql, new
        {
            ActiveOnly = activeOnly ? 1 : 0,
            ServiceId = serviceId,
            Kw = kwParam
        }).ConfigureAwait(false);

        return rows.ToList();
    }

    public async Task<DescriptionTemplate?> GetByIdAsync(uint id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            SELECT id, template_code, template_name, shortcut_keyword, service_id, gender_filter,
                   findings_content, conclusion_content, recommendation_content, is_active
            FROM description_templates
            WHERE id = @Id;
            """;
        return await conn.QueryFirstOrDefaultAsync<DescriptionTemplate>(sql, new { Id = id }).ConfigureAwait(false);
    }

    public async Task<DescriptionTemplate> SaveAsync(DescriptionTemplate template)
    {
        ArgumentNullException.ThrowIfNull(template);
        if (string.IsNullOrWhiteSpace(template.TemplateCode))
        {
            template.TemplateCode = $"M-{DateTime.Now:yyMMddHHmmss}";
        }

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        if (template.Id == 0)
        {
            const string insertSql = """
                INSERT INTO description_templates
                  (template_code, template_name, shortcut_keyword, service_id, gender_filter,
                   findings_content, conclusion_content, recommendation_content, is_active)
                VALUES
                  (@TemplateCode, @TemplateName, @ShortcutKeyword, @ServiceId, @GenderFilter,
                   @FindingsContent, @ConclusionContent, @RecommendationContent, @IsActive);
                SELECT LAST_INSERT_ID();
                """;
            template.Id = await conn.ExecuteScalarAsync<uint>(insertSql, template).ConfigureAwait(false);
        }
        else
        {
            const string updateSql = """
                UPDATE description_templates
                SET template_code = @TemplateCode,
                    template_name = @TemplateName,
                    shortcut_keyword = @ShortcutKeyword,
                    service_id = @ServiceId,
                    gender_filter = @GenderFilter,
                    findings_content = @FindingsContent,
                    conclusion_content = @ConclusionContent,
                    recommendation_content = @RecommendationContent,
                    is_active = @IsActive
                WHERE id = @Id;
                """;
            await conn.ExecuteAsync(updateSql, template).ConfigureAwait(false);
        }

        return template;
    }

    public async Task<DescriptionTemplate> DuplicateAsync(uint sourceId)
    {
        var original = await GetByIdAsync(sourceId).ConfigureAwait(false)
            ?? throw new InvalidOperationException("Không tìm thấy mẫu mô tả gốc để nhân bản.");

        var clone = new DescriptionTemplate
        {
            TemplateCode = $"{original.TemplateCode}-COPY{DateTime.Now:mmss}",
            TemplateName = $"{original.TemplateName} (Bản sao)",
            ShortcutKeyword = original.ShortcutKeyword,
            ServiceId = original.ServiceId,
            GenderFilter = original.GenderFilter,
            FindingsContent = original.FindingsContent,
            ConclusionContent = original.ConclusionContent,
            RecommendationContent = original.RecommendationContent,
            IsActive = true
        };

        return await SaveAsync(clone).ConfigureAwait(false);
    }

    public async Task DeleteAsync(uint id)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);
        await conn.ExecuteAsync("DELETE FROM description_templates WHERE id = @Id;", new { Id = id }).ConfigureAwait(false);
    }
}

public sealed class VisitRepository
{
    private readonly IDbConnectionFactory _db;

    public VisitRepository(IDbConnectionFactory db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<string> GenerateNextVisitCodeAsync(DateTime? visitTime = null)
    {
        var refTime = visitTime ?? DateTime.Now;
        var periodKey = PatientCodeGenerator.BuildVisitPeriodKey(refTime);

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            INSERT INTO code_sequences (sequence_type, period_key, last_value)
            VALUES ('VISIT', @PeriodKey, 1)
            ON DUPLICATE KEY UPDATE last_value = LAST_INSERT_ID(last_value + 1);
            SELECT LAST_INSERT_ID();
            """;

        var seq = await conn.ExecuteScalarAsync<int>(sql, new { PeriodKey = periodKey }).ConfigureAwait(false);
        return PatientCodeGenerator.FormatVisitCode(Math.Max(1, seq), refTime);
    }

    /// <summary>
    /// Lưu thông tin phiếu khám & danh sách tên file ảnh tham chiếu lên MySQL (chỉ lưu Text, không lưu BLOB).
    /// </summary>
    public async Task<UltrasoundVisit> SaveVisitAsync(UltrasoundVisit visit)
    {
        ArgumentNullException.ThrowIfNull(visit);

        if (string.IsNullOrWhiteSpace(visit.VisitCode))
        {
            visit.VisitCode = await GenerateNextVisitCodeAsync(visit.VisitDate).ConfigureAwait(false);
        }

        visit.ImageCount = visit.Images?.Count ?? 0;

        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);
        await using var tx = await conn.BeginTransactionAsync().ConfigureAwait(false);

        try
        {
            if (visit.Id == 0)
            {
                const string insertVisitSql = """
                    INSERT INTO ultrasound_visits
                      (visit_code, patient_id, service_id, doctor_name, clinical_diagnosis,
                       findings_content, conclusion_content, recommendation_content, report_rdl_file,
                       local_relative_folder, exported_pdf_filename, image_count, service_price, visit_date, status)
                    VALUES
                      (@VisitCode, @PatientId, @ServiceId, @DoctorName, @ClinicalDiagnosis,
                       @FindingsContent, @ConclusionContent, @RecommendationContent, @ReportRdlFile,
                       @LocalRelativeFolder, @ExportedPdfFilename, @ImageCount, @ServicePrice, @VisitDate, @Status);
                    SELECT LAST_INSERT_ID();
                    """;
                visit.Id = await conn.ExecuteScalarAsync<ulong>(insertVisitSql, visit, tx).ConfigureAwait(false);
            }
            else
            {
                const string updateVisitSql = """
                    UPDATE ultrasound_visits
                    SET service_id = @ServiceId,
                        doctor_name = @DoctorName,
                        clinical_diagnosis = @ClinicalDiagnosis,
                        findings_content = @FindingsContent,
                        conclusion_content = @ConclusionContent,
                        recommendation_content = @RecommendationContent,
                        report_rdl_file = @ReportRdlFile,
                        local_relative_folder = @LocalRelativeFolder,
                        exported_pdf_filename = @ExportedPdfFilename,
                        image_count = @ImageCount,
                        service_price = @ServicePrice,
                        status = @Status
                    WHERE id = @Id;
                    """;
                await conn.ExecuteAsync(updateVisitSql, visit, tx).ConfigureAwait(false);
                await conn.ExecuteAsync("DELETE FROM ultrasound_visit_images WHERE visit_id = @VisitId;",
                    new { VisitId = visit.Id }, tx).ConfigureAwait(false);
            }

            if (visit.Images is { Count: > 0 })
            {
                const string insertImgSql = """
                    INSERT INTO ultrasound_visit_images (visit_id, sort_order, file_name, caption)
                    VALUES (@VisitId, @SortOrder, @FileName, @Caption);
                    """;

                foreach (var img in visit.Images.OrderBy(i => i.SortOrder))
                {
                    img.VisitId = visit.Id;
                    await conn.ExecuteAsync(insertImgSql, new
                    {
                        VisitId = visit.Id,
                        img.SortOrder,
                        img.FileName,
                        img.Caption
                    }, tx).ConfigureAwait(false);
                }
            }

            await tx.CommitAsync().ConfigureAwait(false);
            return visit;
        }
        catch
        {
            await tx.RollbackAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Lấy danh sách toàn bộ lịch sử siêu âm của một bệnh nhân theo thứ tự thời gian (mới nhất lên trên).
    /// </summary>
    public async Task<List<UltrasoundVisit>> GetHistoryByPatientIdAsync(ulong patientId)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            SELECT v.id, v.visit_code, v.patient_id, v.service_id, s.service_name,
                   p.patient_code, p.full_name AS patient_full_name,
                   v.doctor_name, v.clinical_diagnosis, v.findings_content, v.conclusion_content,
                   v.recommendation_content, v.report_rdl_file, v.local_relative_folder,
                   v.exported_pdf_filename, v.image_count, v.service_price, v.visit_date, v.status
            FROM ultrasound_visits v
            INNER JOIN patients p ON p.id = v.patient_id
            INNER JOIN ultrasound_services s ON s.id = v.service_id
            WHERE v.patient_id = @PatientId
            ORDER BY v.visit_date DESC, v.id DESC;
            """;

        var visits = (await conn.QueryAsync<UltrasoundVisit>(sql, new { PatientId = patientId }).ConfigureAwait(false)).ToList();
        if (visits.Count == 0)
        {
            return visits;
        }

        var visitIds = visits.Select(v => v.Id).ToArray();
        const string imgSql = """
            SELECT id, visit_id, sort_order, file_name, caption
            FROM ultrasound_visit_images
            WHERE visit_id IN @VisitIds
            ORDER BY sort_order ASC;
            """;
        var allImages = await conn.QueryAsync<VisitImageItem>(imgSql, new { VisitIds = visitIds }).ConfigureAwait(false);
        var grouped = allImages.GroupBy(i => i.VisitId).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var v in visits)
        {
            if (grouped.TryGetValue(v.Id, out var imgs))
            {
                v.Images = imgs;
            }
        }

        return visits;
    }
}

public sealed class SystemParameterRepository
{
    private readonly IDbConnectionFactory _db;

    public SystemParameterRepository(IDbConnectionFactory db)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
    }

    public async Task<AppVersionManifest?> GetLatestServerVersionAsync()
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        const string sql = """
            SELECT version_number, is_mandatory, min_supported_version, download_url,
                   sha256_checksum, release_notes, published_at
            FROM app_versions
            WHERE is_active = 1
            ORDER BY id DESC
            LIMIT 1;
            """;

        return await conn.QueryFirstOrDefaultAsync<AppVersionManifest>(sql).ConfigureAwait(false);
    }

    public async Task SaveSharedParametersAsync(ClinicInfo clinic, PatientCodeRule codeRule)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        var pairs = new Dictionary<string, string>
        {
            ["CLINIC_NAME"] = clinic.ClinicName ?? string.Empty,
            ["CLINIC_DOCTOR"] = clinic.DoctorName ?? string.Empty,
            ["CLINIC_ADDRESS"] = clinic.Address ?? string.Empty,
            ["CLINIC_PHONE"] = clinic.Phone ?? string.Empty,
            ["PATIENT_CODE_PREFIX"] = codeRule.Prefix ?? "SA",
            ["PATIENT_CODE_DATE_FORMAT"] = codeRule.DateFormat ?? CodeDateFormats.YYMM,
            ["PATIENT_CODE_SEPARATOR"] = codeRule.Separator ?? "-",
            ["PATIENT_CODE_SEQ_LENGTH"] = codeRule.SequenceLength.ToString(),
            ["PATIENT_CODE_RESET_POLICY"] = codeRule.ResetPolicy ?? CodeResetPolicies.Monthly
        };

        const string sql = """
            INSERT INTO system_parameters (param_key, param_value)
            VALUES (@Key, @Val)
            ON DUPLICATE KEY UPDATE param_value = VALUES(param_value);
            """;

        foreach (var kv in pairs)
        {
            await conn.ExecuteAsync(sql, new { Key = kv.Key, Val = kv.Value }).ConfigureAwait(false);
        }
    }

    public async Task LoadSharedParametersIntoConfigAsync(LocalAppConfig config)
    {
        await using var conn = _db.CreateConnection();
        await conn.OpenAsync().ConfigureAwait(false);

        var rows = await conn.QueryAsync<(string ParamKey, string? ParamValue)>(
            "SELECT param_key, param_value FROM system_parameters;").ConfigureAwait(false);

        var dict = rows.ToDictionary(r => r.ParamKey, r => r.ParamValue ?? string.Empty, StringComparer.OrdinalIgnoreCase);

        if (dict.TryGetValue("CLINIC_NAME", out var name) && !string.IsNullOrWhiteSpace(name))
            config.Clinic.ClinicName = name;
        if (dict.TryGetValue("CLINIC_DOCTOR", out var doc) && !string.IsNullOrWhiteSpace(doc))
            config.Clinic.DoctorName = doc;
        if (dict.TryGetValue("CLINIC_ADDRESS", out var addr) && !string.IsNullOrWhiteSpace(addr))
            config.Clinic.Address = addr;
        if (dict.TryGetValue("CLINIC_PHONE", out var phone) && !string.IsNullOrWhiteSpace(phone))
            config.Clinic.Phone = phone;

        if (dict.TryGetValue("PATIENT_CODE_PREFIX", out var pfx))
            config.PatientCode.Prefix = pfx;
        if (dict.TryGetValue("PATIENT_CODE_DATE_FORMAT", out var df) && !string.IsNullOrWhiteSpace(df))
            config.PatientCode.DateFormat = df;
        if (dict.TryGetValue("PATIENT_CODE_SEPARATOR", out var sep))
            config.PatientCode.Separator = sep;
        if (dict.TryGetValue("PATIENT_CODE_SEQ_LENGTH", out var lenStr) && int.TryParse(lenStr, out var len))
            config.PatientCode.SequenceLength = Math.Clamp(len, 3, 8);
        if (dict.TryGetValue("PATIENT_CODE_RESET_POLICY", out var rst) && !string.IsNullOrWhiteSpace(rst))
            config.PatientCode.ResetPolicy = rst;
    }
}
