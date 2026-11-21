using System;

using Amazon.S3;
using Amazon.S3.Model;
using Amazon.S3.Transfer;
using Amazon.S3.Util;

namespace s3_storage
{
    public class S3_Client
    {
        public static void UploadTestFile()
        {
            var config = new AmazonS3Config
            {
                ServiceURL = "http://192.168.1.212:9000", // Адрес вашего MinIO
                ForcePathStyle = true,                // Обязательно для MinIO
                UseHttp = true                        // Если MinIO развернут без SSL (HTTPS)
            };

            // Клиент потокобезопасен. В реальном проекте регистрируйте его как Singleton в DI.
            using var s3Client = new AmazonS3Client("vfc2z6ZVufzF09FJPhlo", "jlKfbB9QqRIFBg1SiDay345ZPzO3N8Y5FHv8IT9p", config);

            var bucketName = "test-bucket-v1";
            var objectKey = "presentation\pres.pptx"; // Путь и имя файла внутри бакета
            var localFilePath = @"C:\Users\nb4ik\Desktop\pres.pptx";

            // 2. Проверяем и создаём бакет, если его ещё нет
            if (!await AmazonS3Util.DoesS3BucketExistV2Async(s3Client, bucketName))
            {
                await s3Client.PutBucketAsync(new PutBucketRequest
                {
                    BucketName = bucketName
                });
            }

            // 3. Загружаем файл с диска
            var putRequest = new PutObjectRequest
            {
                BucketName = bucketName,
                Key = objectKey,
                FilePath = localFilePath,
                ContentType = "application/pptx" // Указывайте правильный MIME-тип для корректного открытия в браузере
            };

            await s3Client.PutObjectAsync(putRequest);
            Console.WriteLine("Файл успешно загружен!");
        }

    }
}




//для многопоточной загрузки
//using var transferUtility = new TransferUtility(s3Client);
//await transferUtility.UploadAsync(localFilePath, bucketName, objectKey);

