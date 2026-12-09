using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Util;
using Microsoft.Extensions.Options;
using Shared.Interfaces.Services;

namespace Logic.Shared.Storage
{
    public sealed class S3FileStorage : IFileStorage, IDisposable
    {
        private readonly StorageSettings _settings;
        private readonly AmazonS3Client _client;
        private readonly Protocol _protocol;

        public S3FileStorage(IOptions<StorageSettings> settings)
        {
            _settings = settings.Value;

            var config = new AmazonS3Config
            {
                ForcePathStyle = _settings.ForcePathStyle,
                AuthenticationRegion = _settings.Region,
                // S3-kompatible Server unterstützen die neuen Default-Checksummen des SDK teils nicht.
                RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
            };

            if (!string.IsNullOrWhiteSpace(_settings.ServiceUrl))
            {
                config.ServiceURL = _settings.ServiceUrl;
            }
            else
            {
                config.RegionEndpoint = Amazon.RegionEndpoint.GetBySystemName(_settings.Region);
            }

            _protocol = _settings.ServiceUrl?.StartsWith("http://", StringComparison.OrdinalIgnoreCase) == true
                ? Protocol.HTTP
                : Protocol.HTTPS;

            _client = new AmazonS3Client(new BasicAWSCredentials(_settings.AccessKey, _settings.SecretKey), config);
        }

        public async Task EnsureContainerExistsAsync(CancellationToken ct = default)
        {
            if (!_settings.CreateBucketIfMissing)
            {
                return;
            }

            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_client, _settings.BucketName))
            {
                await _client.PutBucketAsync(new PutBucketRequest { BucketName = _settings.BucketName }, ct);
            }
        }

        public async Task UploadAsync(string key, Stream content, string contentType, CancellationToken ct = default)
        {
            await _client.PutObjectAsync(new PutObjectRequest
            {
                BucketName = _settings.BucketName,
                Key = key,
                InputStream = content,
                ContentType = contentType,
                AutoCloseStream = false,
                UseChunkEncoding = false
            }, ct);
        }

        public async Task DeleteAsync(string key, CancellationToken ct = default)
        {
            await _client.DeleteObjectAsync(new DeleteObjectRequest
            {
                BucketName = _settings.BucketName,
                Key = key
            }, ct);
        }

        public Task<string> GetReadUrlAsync(string key, TimeSpan validFor, CancellationToken ct = default)
            => _client.GetPreSignedURLAsync(new GetPreSignedUrlRequest
            {
                BucketName = _settings.BucketName,
                Key = key,
                Verb = HttpVerb.GET,
                Expires = DateTime.UtcNow.Add(validFor),
                Protocol = _protocol
            });

        public void Dispose() => _client.Dispose();
    }
}
