using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Storage;

namespace backend_dotnet.Services;

// DTO: tránh vòng lặp Person -> Certificate -> Person và tạo URL tạm khi trả metadata tệp.
public sealed class PersonnelMapper(FileLinks links)
{
    public PersonDto Person(Person person, bool includeCertificates = false) =>
        MapPerson<PersonDto>(person, includeCertificates);

    public StaffDto Staff(Staff item, bool detail = false) => MapPerson<StaffDto>(item.Person, detail) with
    {
        PersonId = item.Id,
        StaffCode = item.StaffCode,
        RecruitmentDate = item.RecruitmentDate,
        StartDate = item.StartDate,
        ApprenticeDays = item.ApprenticeDays,
        EmployeeStatus = item.EmployeeStatus,
        StaffPhase = item.StaffPhase,
        RequireAttendance = item.RequireAttendance,
        AllowExternalIpTimekeeping = item.AllowExternalIpTimekeeping,
        SalaryTemplate = item.SalaryTemplate is { Voided: false } template ? new(template.Id, template.Name) : null,
        Voided = item.Voided || item.Person.Voided,
        CreatedAt = item.CreatedAt,
        UpdatedAt = item.UpdatedAt,
        CreatedBy = item.CreatedBy,
        UpdatedBy = item.UpdatedBy,
        Positions = detail ? item.Positions.Where(position => !position.Voided)
            .OrderBy(position => position.Name).ThenBy(position => position.Id)
            .Select(position => new PositionSummaryDto(position.Id, position.Code, position.Name,
                position.Description, position.IsMain)).ToArray() : null,
        Agreements = detail ? item.Agreements.Where(agreement => !agreement.Voided)
            .OrderByDescending(agreement => agreement.StartDate).ThenBy(agreement => agreement.Id)
            .Select(Agreement).ToArray() : null
    };

    public static PositionStaffDto StaffSummary(Staff item) => new(item.Id, item.StaffCode, item.Person.DisplayName);

    public static LabourAgreementDto Agreement(StaffLabourAgreement item) => new(item.Id, item.StaffId,
        StaffSummary(item.Staff), item.LabourAgreementNumber, item.ContractType, item.StartDate, item.EndDate,
        item.DurationMonths, item.WorkingHour, item.WorkingHourWeekMin, item.Salary, item.SignedDate,
        item.AgreementStatus, item.Voided, item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };

    public CandidateDto Candidate(Candidate item) => MapCandidate<CandidateDto>(item, item.Id, includeRecruitmentDetails: true) with
    {
        CandidateStatus = item.CandidateStatus,
        InterviewDate = item.InterviewDate,
        OnboardDate = item.OnboardDate,
        IntroducerId = item.IntroducerId,
        Introducer = item.Introducer is { } staff ? StaffSummary(staff) : null,
        StaffId = item.StaffId,
        Score = item.Score
    };

    public CandidateApplicationDto Application(Candidate item) =>
        MapCandidate<CandidateApplicationDto>(item, item.PublicAccessId!.Value, includeRecruitmentDetails: false);

    private T MapCandidate<T>(Candidate item, Guid responseId, bool includeRecruitmentDetails)
        where T : CandidateApplicationDto, new() =>
        MapPerson<T>(item.Person, includeCertificates: false) with
        {
            Id = responseId,
            Avatar = null,
            CandidateCode = item.CandidateCode,
            PositionId = item.PositionId,
            Position = new(item.PositionId, item.Position.Name),
            RecruitmentRequestId = item.RecruitmentRequestId,
            RecruitmentRequest = item.RecruitmentRequest is { } request
                ? new(request.Id, request.Name, includeRecruitmentDetails ? request.Description : null,
                    includeRecruitmentDetails ? request.Request : null) : null,
            SubmissionDate = item.SubmissionDate,
            PossibleWorkingDate = item.PossibleWorkingDate,
            DesiredPay = item.DesiredPay,
            WorkExperience = item.WorkExperience,
            CvFile = item.CvFile is { Voided: false, CvAccessId: Guid cvId } cv ? new(cvId, cv.Name, cv.ContentType) : null,
            Voided = item.Voided || item.Person.Voided,
            CreatedAt = item.CreatedAt,
            UpdatedAt = item.UpdatedAt,
            CreatedBy = includeRecruitmentDetails ? item.CreatedBy : null,
            UpdatedBy = includeRecruitmentDetails ? item.UpdatedBy : null
        };

    private T MapPerson<T>(Person person, bool includeCertificates) where T : PersonDto, new() => new()
    {
        Id = person.Id,
        FirstName = person.FirstName,
        LastName = person.LastName,
        DisplayName = person.DisplayName,
        BirthDate = person.BirthDate,
        BirthPlace = person.BirthPlace,
        Gender = person.Gender,
        PhoneNumber = person.PhoneNumber,
        IdNumber = person.IdNumber,
        IdNumberIssueBy = person.IdNumberIssueBy,
        IdNumberIssueDate = person.IdNumberIssueDate,
        Email = person.Email,
        MaritalStatus = person.MaritalStatus,
        TaxCode = person.TaxCode,
        EducationLevel = person.EducationLevel,
        Height = person.Height,
        Weight = person.Weight,
        Voided = person.Voided,
        CreatedAt = person.CreatedAt,
        UpdatedAt = person.UpdatedAt,
        CreatedBy = person.CreatedBy,
        UpdatedBy = person.UpdatedBy,
        Avatar = person.Avatar is { Voided: false } file ? links.Map(file) : null,
        Certificates = includeCertificates
            ? person.Certificates.Where(item => !item.Voided).OrderBy(item => item.Name)
                .Select(item => Certificate(item, includePerson: false)).ToArray()
            : null
    };

    public CertificateDto Certificate(Certificate item, bool includePerson = true) => new(item.Id,
        item.Code, item.Name, item.Description, item.PersonId,
        includePerson ? new PersonSummaryDto(item.Person.Id, item.Person.DisplayName) : null,
        item.CertificateFile is { Voided: false } file ? links.Map(file) : null,
        item.Voided, item.CreatedAt, item.UpdatedAt)
    { CreatedBy = item.CreatedBy, UpdatedBy = item.UpdatedBy };
}
