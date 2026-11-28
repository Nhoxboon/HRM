namespace backend_dotnet.Services;

public sealed class DepartmentNotFoundException(Guid id, bool isParent = false)
    : Exception(isParent ? $"Không tìm thấy phòng ban cha: {id}" : $"Không tìm thấy phòng ban với ID: {id}");

public sealed class DepartmentValidationException(string message) : Exception(message);
