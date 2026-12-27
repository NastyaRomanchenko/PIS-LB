namespace PisPortal.Models;

public class Application
{
    public int Id { get; set; }
    public Guid SubmissionKey { get; set; }
    public int UserId { get; set; }
    public User Applicant { get; set; } = null!;
    public int OrganizationId { get; set; }
    public Organization Organization { get; set; } = null!;
    public ServiceType AppType { get; set; }
    public ApplicationStatus CurrentStatus { get; private set; } = ApplicationStatus.Submitted;
    public DateTime CreatedAt { get; set; }
    public DateOnly? EntryDate { get; set; }
    public EntryPurpose? EntryPurpose { get; set; }
    public int? StayDurationDays { get; set; }
    public DateOnly? WorkAuthorizationApplicationDate { get; set; }
    public string? PlaceOfStay { get; set; }
    public bool? HasExistingPolicy { get; set; }
    public DateTime? PlannedWorkStartAt { get; set; }
    public List<StatusHistoryEntry> History { get; } = [];
    public List<Document> Documents { get; } = [];
    public List<RequestForDocs> Requests { get; } = [];
    public MedicalResult? MedicalResult { get; private set; }
    public InsurancePolicy? InsurancePolicy { get; private set; }

    public bool BelongsTo(int userId) => UserId == userId;

    public void RequestCorrection(RequestForDocs request)
    {
        RequireSubmitted();
        Requests.Add(request);
        CurrentStatus = ApplicationStatus.NeedsCorrection;
    }

    public void ApplyCorrection(RequestForDocs request)
    {
        if (CurrentStatus != ApplicationStatus.NeedsCorrection || request.IsResolved || request.ApplicationId != Id)
            throw new InvalidOperationException("Нет открытого запроса на доработку.");
        request.Resolve();
        CurrentStatus = ApplicationStatus.Submitted;
    }

    public void PublishMedicalResult(MedicalResult result)
    {
        RequireSubmitted();
        if (AppType != ServiceType.Medical)
            throw new InvalidOperationException("Заключение доступно только для медицинской заявки.");
        MedicalResult = result;
        CurrentStatus = ApplicationStatus.Completed;
    }

    public void IssuePolicy(InsurancePolicy policy)
    {
        RequireSubmitted();
        if (AppType != ServiceType.Insurance)
            throw new InvalidOperationException("Полис доступен только для страховой заявки.");
        InsurancePolicy = policy;
        CurrentStatus = ApplicationStatus.Completed;
    }

    private void RequireSubmitted()
    {
        if (CurrentStatus != ApplicationStatus.Submitted)
            throw new InvalidOperationException("Заявление уже обработано.");
    }
}

public class StatusHistoryEntry
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int? ChangedByUserId { get; set; }
    public required string InitiatorType { get; set; }
    public ApplicationStatus Status { get; set; }
    public DateTime ChangedAt { get; set; }
    public required string Comment { get; set; }
}

public class RequestForDocs
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int EmployeeId { get; set; }
    public required string Reason { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? RequiredDocType { get; set; }
    public bool IsResolved { get; private set; }
    public void Resolve() => IsResolved = true;
}

public class Document
{
    public int Id { get; set; }
    public int ApplicationId { get; set; }
    public int UploadedBy { get; set; }
    public int? RequestId { get; set; }
    public required string FileName { get; set; }
    public required string DocType { get; set; }
    public DateTime UploadedAt { get; set; }
    public string FileUrl => $"sqlite:Contents/{Id}";
    public string FileFormat => Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant();
}

public class DocumentContent
{
    public int DocumentId { get; set; }
    public required byte[] Bytes { get; set; }
}
