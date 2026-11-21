using System.Text.Json;

namespace s3_storage;

public class MinioSettings
{
    public required string ServiceURL { get; set; }
    public required string AccessKey { get; set; }
    public required string SecretKey { get; set; }
    public bool ForcePathStyle { get; set; }
    public bool UseHttp { get; set; }
    public required string DefaultBucket { get; set; }

    public static MinioSettings Load(string filePath = "settings.json")
    {
        if (!File.Exists(filePath))
            throw new FileNotFoundException($"Файл настроек не найден: {filePath}");

        string jsonSettings = File.ReadAllText(filePath);

        var settings = JsonSerializer.Deserialize<MinioSettings>(jsonSettings)
                       ?? throw new InvalidOperationException("Файл настроек пуст или поврежден.");

        settings.Validate();
        return settings;
    }

    private void Validate()
    {
        if (string.IsNullOrWhiteSpace(ServiceURL))
            throw new InvalidOperationException("В настройках не указан ServiceURL.");

        if (string.IsNullOrWhiteSpace(AccessKey))
            throw new InvalidOperationException("В настройках не указан AccessKey.");

        if (string.IsNullOrWhiteSpace(SecretKey))
            throw new InvalidOperationException("В настройках не указан SecretKey.");

        if (string.IsNullOrWhiteSpace(DefaultBucket))
            throw new InvalidOperationException("В настройках не указан DefaultBucket.");
    }
}
