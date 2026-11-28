namespace backend_dotnet.Contracts;

public record SearchPageRequest
{
    public Guid? Id { get; init; }
    public int? PageIndex { get; init; }
    public int? PageSize { get; init; }
    public string? Keyword { get; init; }
    public bool? Voided { get; init; }
    public DateTimeOffset? FromDate { get; init; }
    public DateTimeOffset? ToDate { get; init; }
    public string? SortBy { get; init; }
    public string? SortDirection { get; init; }
    public bool? OrderBy { get; init; }
}
