using System.Security.Cryptography;
using backend_dotnet.Contracts;
using backend_dotnet.Entities;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.Extensions.Options;

namespace backend_dotnet.Storage;

public sealed class FileLinkSettings
{
    public string PublicApiBaseUrl { get; init; } = "http://localhost:9000/api/v1/hr";
}

// URL có thời hạn cho thẻ img và liên kết trình duyệt. Bucket MinIO vẫn ở chế độ riêng tư.
public sealed class FileLinks(IDataProtectionProvider protection, IOptions<FileLinkSettings> options)
{
    private readonly ITimeLimitedDataProtector tickets = protection.CreateProtector("HrmAi.FileView.v1").ToTimeLimitedDataProtector();
    private readonly ITimeLimitedDataProtector faceTickets = protection.CreateProtector("HrmAi.FaceImage.v1").ToTimeLimitedDataProtector();

    public FileDescriptionDto Map(StoredFile file) => new(file.Id, file.Name, file.ContentType, file.ContentSize,
        file.Extension, file.ObjectKey, Create(file.Id), file.CreatedAt, file.UpdatedAt)
    { CreatedBy = file.CreatedBy, UpdatedBy = file.UpdatedBy };

    public string Create(Guid id)
    {
        var ticket = tickets.Protect(id.ToString("D"), TimeSpan.FromMinutes(30));
        return $"{options.Value.PublicApiBaseUrl.TrimEnd('/')}/file-descriptions/{id:D}/view?ticket={Uri.EscapeDataString(ticket)}";
    }

    public string CreateFaceImage(Guid id)
    {
        var ticket = faceTickets.Protect(id.ToString("D"), TimeSpan.FromMinutes(5));
        return $"{options.Value.PublicApiBaseUrl.TrimEnd('/')}/face-embeddings/{id:D}/image?ticket={Uri.EscapeDataString(ticket)}";
    }

    public bool CanView(Guid id, string? ticket) => CanRead(tickets, id, ticket);
    public bool CanViewFaceImage(Guid id, string? ticket) => CanRead(faceTickets, id, ticket);

    private static bool CanRead(ITimeLimitedDataProtector protector, Guid id, string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 512) return false;
        try { return string.Equals(protector.Unprotect(ticket), id.ToString("D"), StringComparison.Ordinal); }
        catch (Exception error) when (error is CryptographicException or FormatException) { return false; }
    }
}
