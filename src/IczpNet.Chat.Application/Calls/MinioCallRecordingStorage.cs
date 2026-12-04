using Microsoft.Extensions.Options;
using Minio;
using Minio.DataModel.Args;
using Minio.Exceptions;
using System;
using System.Threading;
using System.Threading.Tasks;
using Volo.Abp.DependencyInjection;

namespace IczpNet.Chat.Calls;

[ExposeServices(typeof(ICallRecordingStorage))]
public class MinioCallRecordingStorage(IOptionsMonitor<CallRecordingOptions> options) : ICallRecordingStorage, ITransientDependency
{
    public async Task<CallRecordingObject> StatAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var configuration = options.CurrentValue;
        using var client = CreateClient(configuration, configuration.StorageEndpoint);
        try
        {
            var result = await client.StatObjectAsync(new StatObjectArgs().WithBucket(bucket).WithObject(objectKey), cancellationToken);
            return new(result.Size, result.ContentType);
        }
        catch (ObjectNotFoundException)
        {
            return null;
        }
    }

    public async Task<string> SignAsync(string bucket, string objectKey, int expiresSeconds, CancellationToken cancellationToken)
    {
        var configuration = options.CurrentValue;
        using var client = CreateClient(configuration, configuration.PlaybackEndpoint);
        return await client.PresignedGetObjectAsync(new PresignedGetObjectArgs().WithBucket(bucket)
            .WithObject(objectKey).WithExpiry(expiresSeconds)).WaitAsync(cancellationToken);
    }

    public async Task DeleteAsync(string bucket, string objectKey, CancellationToken cancellationToken)
    {
        var configuration = options.CurrentValue;
        using var client = CreateClient(configuration, configuration.StorageEndpoint);
        await client.RemoveObjectAsync(new RemoveObjectArgs().WithBucket(bucket).WithObject(objectKey), cancellationToken);
    }

    private static IMinioClient CreateClient(CallRecordingOptions configuration, string endpoint)
    {
        if (!Uri.TryCreate(endpoint, UriKind.Absolute, out var url) || url.Scheme is not ("http" or "https")
            || url.AbsolutePath != "/" || url.UserInfo.Length != 0 || url.Query.Length != 0 || url.Fragment.Length != 0
            || string.IsNullOrWhiteSpace(configuration.StorageAccessKey) || string.IsNullOrWhiteSpace(configuration.StorageSecretKey))
            throw new InvalidOperationException("Call recording storage configuration is invalid.");

        return new MinioClient().WithEndpoint(url.Authority).WithSSL(url.Scheme == "https")
            .WithRegion(configuration.StorageRegion)
            .WithCredentials(configuration.StorageAccessKey, configuration.StorageSecretKey).Build();
    }
}
