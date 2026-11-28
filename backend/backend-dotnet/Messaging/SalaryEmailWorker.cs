using backend_dotnet.Data;
using backend_dotnet.Entities;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MimeKit;

namespace backend_dotnet.Messaging;

public sealed class SalaryMailOptions
{
    public bool Enabled { get; init; }
    public string Host { get; init; } = "";
    public int Port { get; init; } = 587;
    public SecureSocketOptions Security { get; init; } = SecureSocketOptions.StartTls;
    public string FromAddress { get; init; } = "";
    public string FromName { get; init; } = "HRM-AI";
    public string? Username { get; init; }
    public string? Password { get; init; }

    public bool IsValid() => !Enabled || (!string.IsNullOrWhiteSpace(Host) && Port is > 0 and <= 65535 &&
        MailboxAddress.TryParse(FromAddress, out _) &&
        string.IsNullOrWhiteSpace(Username) == string.IsNullOrWhiteSpace(Password) &&
        (Security is SecureSocketOptions.StartTls or SecureSocketOptions.SslOnConnect ||
            (Security == SecureSocketOptions.None && Host is "localhost" or "127.0.0.1" or "::1" &&
                string.IsNullOrWhiteSpace(Username))));
}

public sealed class SalaryEmailWorker(IServiceScopeFactory scopes, IOptions<SalaryMailOptions> options, TimeProvider time,
    ILogger<SalaryEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (await ProcessOneAsync(stoppingToken)) continue;
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception error)
            {
                logger.LogWarning("Lỗi đọc hàng đợi email lương ({FailureType}). Sẽ thử lại.", error.GetType().Name);
            }
            await Task.Delay(TimeSpan.FromSeconds(2), stoppingToken);
        }
    }

    private async Task<bool> ProcessOneAsync(CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        var now = time.GetUtcNow();
        // Mỗi worker khóa một thư. Các instance khác tiếp tục với thư kế tiếp.
        var ready = await db.SalaryEmailOutbox.FromSqlInterpolated($"""
            SELECT * FROM hrm.salary_email_outbox
            WHERE "SentAt" IS NULL AND "FailedAt" IS NULL AND "NextAttemptAt" <= {now}
            ORDER BY "NextAttemptAt", "Id" LIMIT 1 FOR UPDATE SKIP LOCKED
            """).ToListAsync(token);
        if (ready.Count == 0) return false;
        var email = ready[0];
        email.Attempts++;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            await SendAsync(email, options.Value, timeout.Token);
            email.SentAt = time.GetUtcNow();
            email.Recipient = email.Subject = email.Body = "";
        }
        catch (Exception error) when (!token.IsCancellationRequested &&
            error is IOException or CommandException or ProtocolException or MailKit.Security.AuthenticationException or
                System.Net.Sockets.SocketException or System.Security.Authentication.AuthenticationException or
                OperationCanceledException or ArgumentException or NotSupportedException)
        {
            var failedAt = time.GetUtcNow();
            if (email.Attempts >= 5) email.FailedAt = failedAt;
            else email.NextAttemptAt = failedAt.AddSeconds(15 * (1 << (email.Attempts - 1)));
            logger.LogWarning("Không gửi được email lương {OutboxId}, lần {Attempt} ({FailureType}).",
                email.Id, email.Attempts, error.GetType().Name);
        }

        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }

    private static async Task SendAsync(SalaryEmailOutbox email, SalaryMailOptions options, CancellationToken token)
    {
        using var message = new MimeMessage
        {
            Subject = email.Subject,
            MessageId = $"{email.Id:N}@hrm-ai",
            Body = new TextPart("plain") { Text = email.Body }
        };
        message.From.Add(new MailboxAddress(options.FromName, MailboxAddress.Parse(options.FromAddress).Address));
        message.To.Add(MailboxAddress.Parse(email.Recipient));

        using var client = new SmtpClient();
        await client.ConnectAsync(options.Host, options.Port, options.Security, token);
        if (!string.IsNullOrWhiteSpace(options.Username))
            await client.AuthenticateAsync(options.Username, options.Password!, token);
        // DATA được SMTP chấp nhận là mốc giao thư của worker. Dispose sẽ đóng kết nối khi rời scope.
        await client.SendAsync(message, token);
    }
}
