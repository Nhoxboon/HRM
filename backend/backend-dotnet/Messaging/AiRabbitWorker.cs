using System.Text.Json;
using backend_dotnet.Contracts;
using backend_dotnet.Data;
using backend_dotnet.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using RabbitMQ.Client.Events;

namespace backend_dotnet.Messaging;

public sealed class AiRabbitOptions
{
    public bool Enabled { get; init; }
    public string Uri { get; init; } = "";

    public bool IsValid() => !Enabled || System.Uri.TryCreate(Uri, UriKind.Absolute, out var address) &&
        address.Scheme is "amqp" or "amqps" && !string.IsNullOrWhiteSpace(address.Host);
}

public sealed class AiRabbitWorker(IServiceScopeFactory scopeFactory, IOptions<AiRabbitOptions> options,
    ILogger<AiRabbitWorker> logger, TimeProvider clock) : BackgroundService
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private const string Face = "face.embedding";
    private const string Attendance = "attendance.result";
    private const string Approval = "face.approval";

    protected override Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled) return Task.CompletedTask;
        return Task.WhenAll(RunWithReconnectAsync(ConsumeAsync, stoppingToken),
            RunWithReconnectAsync(PublishAsync, stoppingToken));
    }

    private async Task RunWithReconnectAsync(Func<IConnection, CancellationToken, Task> run, CancellationToken token)
    {
        var factory = new ConnectionFactory
        {
            Uri = new Uri(options.Value.Uri),
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5)
        };
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var connection = await factory.CreateConnectionAsync(token);
                await run(connection, token);
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
            catch (Exception error)
            {
                logger.LogWarning("Kết nối hoặc xử lý RabbitMQ thất bại ({ErrorType}). Sẽ thử lại.", error.GetType().Name);
            }
            if (!token.IsCancellationRequested) await Task.Delay(TimeSpan.FromSeconds(3), token);
        }
    }

    private async Task ConsumeAsync(IConnection connection, CancellationToken token)
    {
        await using var channel = await connection.CreateChannelAsync(cancellationToken: token);
        await DeclareAsync(channel, Face, token);
        await DeclareAsync(channel, Attendance, token);
        await channel.BasicQosAsync(prefetchSize: 0, prefetchCount: 1, global: false, cancellationToken: token);
        await SubscribeAsync(channel, Face, token);
        await SubscribeAsync(channel, Attendance, token);
        while (channel.IsOpen) await Task.Delay(TimeSpan.FromSeconds(1), token);
    }

    private Task<string> SubscribeAsync(IChannel channel, string route, CancellationToken token)
    {
        var consumer = new AsyncEventingBasicConsumer(channel);
        consumer.ReceivedAsync += (_, delivery) => HandleAsync(channel, route, delivery, token);
        return channel.BasicConsumeAsync(route + ".queue", autoAck: false, consumer, token);
    }

    private async Task HandleAsync(IChannel channel, string route, BasicDeliverEventArgs delivery, CancellationToken token)
    {
        try
        {
            if (delivery.Body.Length is 0 or > 16384) throw new InvalidAiEventException("Kích thước bản tin không hợp lệ.");
            await using var scope = scopeFactory.CreateAsyncScope();
            if (route == Face)
            {
                var message = JsonSerializer.Deserialize<FaceRegistrationEvent>(delivery.Body.Span, Json)
                    ?? throw new InvalidAiEventException("Thiếu dữ liệu đăng ký.");
                await scope.ServiceProvider.GetRequiredService<FaceRegistrationService>().ReceiveRegistrationAsync(message, token);
            }
            else
            {
                var message = JsonSerializer.Deserialize<AiAttendanceEvent>(delivery.Body.Span, Json)
                    ?? throw new InvalidAiEventException("Thiếu dữ liệu chấm công.");
                await scope.ServiceProvider.GetRequiredService<WorkScheduleService>()
                    .RecordAiAttendanceAsync(message, delivery.BasicProperties.MessageId, token);
            }
        }
        catch (Exception error) when (error is JsonException or InvalidAiEventException)
        {
            logger.LogWarning("Bỏ bản tin sai hợp đồng trên {Queue} ({ErrorType}).", route, error.GetType().Name);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: false, token);
            return;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }
        catch (Exception error)
        {
            logger.LogWarning("Chưa ghi được bản tin trên {Queue} ({ErrorType}). Sẽ đọc lại.", route, error.GetType().Name);
            await Task.Delay(TimeSpan.FromSeconds(2), token);
            await channel.BasicNackAsync(delivery.DeliveryTag, multiple: false, requeue: true, token);
            return;
        }
        // ACK sau khi service trả về, tức là giao dịch đã commit hoặc bản tin đã có trong inbox.
        await channel.BasicAckAsync(delivery.DeliveryTag, multiple: false, token);
    }

    private async Task PublishAsync(IConnection connection, CancellationToken token)
    {
        var confirmations = new CreateChannelOptions(publisherConfirmationsEnabled: true,
            publisherConfirmationTrackingEnabled: true);
        await using var channel = await connection.CreateChannelAsync(confirmations, token);
        await DeclareAsync(channel, Approval, token);
        while (channel.IsOpen)
        {
            if (!await PublishNextAsync(channel, token)) await Task.Delay(TimeSpan.FromSeconds(1), token);
        }
    }

    private async Task<bool> PublishNextAsync(IChannel channel, CancellationToken token)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<HrmDbContext>();
        await using var transaction = await db.Database.BeginTransactionAsync(token);
        // Khóa dòng cũ nhất để nhiều instance không gửi đảo thứ tự duyệt và bỏ duyệt.
        var pending = await db.FaceApprovalOutbox.FromSqlRaw("""
            SELECT * FROM hrm.face_approval_outbox
            WHERE "PublishedAt" IS NULL ORDER BY "Id" LIMIT 1 FOR UPDATE
            """).ToListAsync(token);
        var item = pending.SingleOrDefault();
        if (item is null) return false;
        var aiId = await db.FaceRegistrations.Where(face => face.Id == item.FaceRegistrationId)
            .Select(face => face.AiEmbeddingId).SingleAsync(token)
            ?? throw new InvalidOperationException("Bản tin duyệt cần ID embedding của AI.");
        var body = JsonSerializer.SerializeToUtf8Bytes(new FaceApprovalEvent(aiId, item.FaceRegistrationId,
            item.IsActive, item.ApprovedBy), Json);
        var properties = new BasicProperties
        {
            DeliveryMode = DeliveryModes.Persistent,
            ContentType = "application/json",
            MessageId = $"face-approval-{item.Id}"
        };
        await channel.BasicPublishAsync(Approval + ".exchange", Approval + ".key", mandatory: true, properties, body, token);
        item.PublishedAt = VietnamTime.ToStorageTime(clock.GetUtcNow());
        await db.SaveChangesAsync(token);
        await transaction.CommitAsync(token);
        return true;
    }

    private static async Task DeclareAsync(IChannel channel, string route, CancellationToken token)
    {
        await channel.ExchangeDeclareAsync(route + ".exchange", ExchangeType.Topic, durable: true, cancellationToken: token);
        await channel.QueueDeclareAsync(route + ".queue", durable: true, exclusive: false, autoDelete: false,
            cancellationToken: token);
        await channel.QueueBindAsync(route + ".queue", route + ".exchange", route + ".key", cancellationToken: token);
    }
}
