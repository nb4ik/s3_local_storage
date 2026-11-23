using System;
using System.Threading.Tasks;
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
        public S3_Client(){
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
        

        //метод для создания бакета (вызывать при старте приложения)
        public async Task EnsureBucketExistsAsync(string bucketName)
        {
            if (!await AmazonS3Util.DoesS3BucketExistV2Async(_s3Client, bucketName))
            {
                await _s3Client.PutBucketAsync(new PutBucketRequest
                {
                    BucketName = bucketName
                });
                Console.WriteLine($"Бакет '{bucketName}' создан.");
            }
        }

        public async Task UploadFileAsync(string bucketName, string localFilePath, string objectKey)
        {
            //маленькие файлы загрузит одним запросом, а большие разобьёт на части и загрузит многопоточно
            using var transferUtility = new TransferUtility(_s3Client);
            await transferUtility.UploadAsync(localFilePath, bucketName, objectKey);

            Console.WriteLine($"Файл '{objectKey}' успешно загружен в бакет '{bucketName}'");
        }

        public async Task CreateUser(string name, string password)
        {
            DataBase.AddUser(name, password);
        }
    }
}
