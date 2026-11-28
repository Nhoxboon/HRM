namespace backend_dotnet.Contracts;

// pageNumber bắt đầu từ 0 theo hợp đồng phân trang của React.
public sealed record PageResponse<T>(
    IReadOnlyList<T> Content,
    int PageNumber,
    int PageSize,
    long TotalElements,
    long TotalPages,
    bool First,
    bool Last,
    bool HasNext,
    bool HasPrevious);
