namespace backend_dotnet.Services;

public sealed class CatalogNotFoundException(string message) : Exception(message);
