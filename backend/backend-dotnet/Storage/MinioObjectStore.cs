using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;

namespace backend_dotnet.Storage;

public sealed class MinioSettings
{
    public string Endpoint { get; init; } = "http://127.0.0.1:9100";
    public string Bucket { get; init; } = "hrm-files";
    public string FaceBucket { get; init; } = "hrm-faces";
    public string AccessKey { get; init; } = "";
    public string SecretKey { get; init; } = "";
}

public sealed class ObjectStorageException(string message, Exception? cause = null) : Exception(message, cause);

// Adapter: chỉ lớp này biết MinIO SDK. Service nghiệp vụ truyền object key và stream.
public sealed class MinioObjectStore(IOptions<MinioSettings> options) : IDisposable
{
    private readonly MinioSettings settings = options.Value;
    private readonly Lazy<IMinioClient> client = new(() => CreateClient(options.Value));
    private readonly SemaphoreSlim bucketLock = new(1, 1);
    private bool bucketReady;

    public async Task PutAsync(string key, Stream content, long size, string contentType, CancellationToken cancellationToken)
    {
        try
        {
            await EnsureBucketAsync(cancellationToken);
            await client.Value.PutObjectAsync(new PutObjectArgs().WithBucket(settings.Bucket).WithObject(key)
                .WithStreamData(content).WithObjectSize(size).WithContentType(contentType), cancellationToken);
        }
        catch (Exception error) when (error is MinioException or HttpRequestException)
        {
            throw new ObjectStorageException("Không thể lưu tệp vào MinIO.", error);
        }
    }

    public Task CopyToAsync(string key, Stream output, CancellationToken cancellationToken) =>
        CopyFromBucketAsync(settings.Bucket, key, output, cancellationToken);

    public Task CopyFaceImageAsync(string key, Stream output, CancellationToken cancellationToken) =>
        CopyFromBucketAsync(settings.FaceBucket, key, output, cancellationToken);

    public async Task PrepareFaceBucketAsync(CancellationToken token)
    {
        try { await EnsureBucketExistsAsync(settings.FaceBucket, token); }
        catch (Exception error) when (error is MinioException or HttpRequestException)
        {
            throw new ObjectStorageException("Không thể chuẩn bị bucket ảnh khuôn mặt.", error);
        }
    }

    private async Task CopyFromBucketAsync(string bucket, string key, Stream output, CancellationToken cancellationToken)
    {
        try
        {
            await client.Value.GetObjectAsync(new GetObjectArgs().WithBucket(bucket).WithObject(key)
                .WithCallbackStream((stream, token) => stream.CopyToAsync(output, token)), cancellationToken);
        }
        catch (ObjectNotFoundException)
        {
            throw new Services.CatalogNotFoundException("Không tìm thấy nội dung tệp.");
        }
        catch (Exception error) when (error is MinioException or HttpRequestException)
        {
            throw new ObjectStorageException("Không thể đọc tệp từ MinIO.", error);
        }
    }

    public async Task RemoveAsync(string key, CancellationToken cancellationToken)
    {
        try
        {
            await client.Value.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(settings.Bucket).WithObject(key),
                cancellationToken);
        }
        catch (ObjectNotFoundException)
        {
            // DELETE có thể được thử lại khi object đã được xóa ở lần trước.
        }
        catch (Exception error) when (error is MinioException or HttpRequestException)
        {
            throw new ObjectStorageException("Không thể xóa tệp khỏi MinIO. Có thể thử lại.", error);
        }
    }

    private async Task EnsureBucketAsync(CancellationToken cancellationToken)
    {
        await bucketLock.WaitAsync(cancellationToken);
        try
        {
            if (bucketReady) return;
            await EnsureBucketExistsAsync(settings.Bucket, cancellationToken);
            bucketReady = true;
        }
        finally { bucketLock.Release(); }
    }

    private async Task EnsureBucketExistsAsync(string name, CancellationToken token)
    {
        var bucket = new BucketExistsArgs().WithBucket(name);
        if (await client.Value.BucketExistsAsync(bucket, token)) return;
        try { await client.Value.MakeBucketAsync(new MakeBucketArgs().WithBucket(name), token); }
        catch (MinioException)
        {
            if (!await client.Value.BucketExistsAsync(bucket, token)) throw;
        }
    }

    private static IMinioClient CreateClient(MinioSettings value)
    {
        if (string.IsNullOrWhiteSpace(value.AccessKey) || string.IsNullOrWhiteSpace(value.SecretKey) ||
            !Uri.TryCreate(value.Endpoint, UriKind.Absolute, out var endpoint) ||
            endpoint.Scheme is not ("http" or "https"))
        {
            throw new ObjectStorageException("Cần cấu hình endpoint và thông tin truy cập MinIO cho backend.");
        }

        return new MinioClient().WithEndpoint(endpoint.Authority).WithCredentials(value.AccessKey, value.SecretKey)
            .WithSSL(endpoint.Scheme == "https").Build();
    }

    public void Dispose()
    {
        if (client.IsValueCreated) client.Value.Dispose();
        bucketLock.Dispose();
    }
}
