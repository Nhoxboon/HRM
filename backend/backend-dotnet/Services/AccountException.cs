namespace backend_dotnet.Services;

public enum AccountError { Validation, Unauthorized, NotFound }

public sealed class AccountException(AccountError error, string message) : Exception(message)
{
    public AccountError Error { get; } = error;
}
