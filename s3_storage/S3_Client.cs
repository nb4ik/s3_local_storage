using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Amazon.S3.Util;

namespace s3_storage
{
    public class S3_Client
    {
        private readonly MinioSettings _settings;
        private readonly AmazonS3Client _s3Client;
        private readonly ILogger<S3_Client> _logger;

        public S3_Client(ILogger<S3_Client> logger)
        {
            _logger = logger;
            _settings = MinioSettings.Load();

            _s3Client = new AmazonS3Client(
                _settings.AccessKey,
                _settings.SecretKey,
                new AmazonS3Config
                {
                    ServiceURL = _settings.ServiceURL,
                    ForcePathStyle = _settings.ForcePathStyle,
                    UseHttp = _settings.UseHttp
                });
        }

        //вызывается один раз при старте приложения
        public async Task EnsureBucketExistsAsync()
        {
            string bucketName = _settings.DefaultBucket;

            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_s3Client, bucketName))
            {
                await _s3Client.PutBucketAsync(new PutBucketRequest { BucketName = bucketName });
                _logger.LogInformation("Бакет '{Bucket}' создан.", bucketName);
            }
        }

        // Загрузка из потока. Маленькие файлы уходят одним запросом,
        // большие TransferUtility сам разбивает на части.
        public async Task UploadAsync(string objectKey, Stream data, string? contentType, CancellationToken ct = default)
        {
            using var transferUtility = new TransferUtility(_s3Client);

            var request = new TransferUtilityUploadRequest
            {
                BucketName = _settings.DefaultBucket,
                Key = objectKey,
                InputStream = data,
                ContentType = string.IsNullOrWhiteSpace(contentType) ? "application/octet-stream" : contentType,
                AutoCloseStream = false
            };

            await transferUtility.UploadAsync(request, ct);
            _logger.LogInformation("Объект '{Key}' загружен в бакет '{Bucket}'.", objectKey, _settings.DefaultBucket);
        }

        public async Task<GetObjectResponse> GetAsync(string objectKey, CancellationToken ct = default)
    => await _s3Client.GetObjectAsync(_settings.DefaultBucket, objectKey, ct);

        public async Task DeleteAsync(string objectKey, CancellationToken ct = default)
        {
            await _s3Client.DeleteObjectAsync(_settings.DefaultBucket, objectKey, ct);
        }

        public async Task DeleteManyAsync(IEnumerable<string> objectKeys)
        {
            foreach (var chunk in objectKeys.Chunk(1000))
            {
                try
                {
                    await _s3Client.DeleteObjectsAsync(new DeleteObjectsRequest
                    {
                        BucketName = _settings.DefaultBucket,
                        Objects = chunk.Select(k => new KeyVersion { Key = k }).ToList(),
                        Quiet = true
                    });
                }
                catch (DeleteObjectsException ex)
                {
                    foreach (var error in ex.Response.DeleteErrors)
                        _logger.LogWarning("Не удалось удалить '{Key}': {Code} {Message}",
                            error.Key, error.Code, error.Message);
                }
            }
        }
    }
}