using System.Data;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using backend_dotnet.Repositories;
using backend_dotnet.Security;

namespace backend_dotnet.Services;

// Service Core: chứng chỉ thuộc một Person và có thể tham chiếu metadata của một tệp.
public sealed class CertificateService(CertificateRepository repository, HrmUnitOfWork unitOfWork, PersonnelMapper mapper)
{
    public Task<PageResponse<CertificateDto>> SearchAsync(CertificateSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => repository.SearchAsync(request, access, item => mapper.Certificate(item), cancellationToken);

    public async Task<IReadOnlyList<CertificateDto>> ExportAsync(CertificateSearchRequest request, PersonnelAccess access,
        CancellationToken cancellationToken) => (await repository.SearchAllAsync(request, access, cancellationToken))
        .Select(item => mapper.Certificate(item)).ToArray();

    public async Task<IReadOnlyList<CertificateDto>> GetAllAsync(PersonnelAccess access, CancellationToken cancellationToken) =>
        (await repository.ListActiveAsync(access, cancellationToken)).Select(item => mapper.Certificate(item)).ToArray();

    public async Task<CertificateDto> GetAsync(Guid id, PersonnelAccess access, CancellationToken cancellationToken) =>
        mapper.Certificate(await repository.FindReadableAsync(access, id, cancellationToken)
        ?? throw MissingCertificate());

    public async Task<CertificateDto> SaveAsync(Guid? id, SaveCertificateRequest request, CancellationToken cancellationToken)
    {
        await using var transaction = await unitOfWork.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);
        var personId = request.Person?.Id ?? request.PersonId;
        if (!personId.HasValue || personId == Guid.Empty) throw new PersonnelValidationException("Cần chọn người sở hữu chứng chỉ.");
        var person = await repository.FindActivePersonAsync(personId, cancellationToken)
            ?? throw new CatalogNotFoundException("Không tìm thấy người sở hữu chứng chỉ.");
        var certificate = id is Guid certificateId
            ? await repository.FindForUpdateAsync(certificateId, cancellationToken)
                ?? throw MissingCertificate()
            : new Certificate();

        // Form React hiện không gửi fileId khi sửa. Giữ tệp đã gắn trong trường hợp đó.
        if ((request.CertificateFile?.Id ?? request.FileId) is Guid fileId)
        {
            certificate.CertificateFile = await repository.FindActiveFileAsync(fileId, cancellationToken)
                ?? throw new CatalogNotFoundException("Không tìm thấy tệp chứng chỉ.");
            certificate.FileId = fileId;
        }
        certificate.Person = person;
        certificate.PersonId = person.Id;
        certificate.Name = request.Name.Trim();
        certificate.Description = request.Description;
        certificate.UpdatedAt = DateTimeOffset.UtcNow;
        if (!string.IsNullOrWhiteSpace(request.Code)) certificate.Code = request.Code.Trim();
        if (!id.HasValue)
        {
            if (certificate.Code.Length == 0) certificate.Code = $"CERT-{certificate.Id:N}";
            repository.Add(certificate);
        }
        await unitOfWork.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return mapper.Certificate(certificate);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var item = await repository.FindForDeleteAsync(id, cancellationToken) ?? throw MissingCertificate();
        if (item.Voided) return;
        item.Voided = true;
        item.UpdatedAt = DateTimeOffset.UtcNow;
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static CatalogNotFoundException MissingCertificate() => new("Không tìm thấy chứng chỉ.");
}
