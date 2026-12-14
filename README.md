# 📦 S3 / MinIO Storage Client (.NET / C#)

Лёгкий и потокобезопасный клиент на **C# (.NET)** для работы с S3-совместимыми хранилищами (**MinIO**, AWS S3) на базе официального `AWSSDK.S3`. 

Проект поддерживает автоматическую проверку/создание бакетов и многопоточную загрузку больших файлов.

---

## ✨ Возможности

* **Единый потокобезопасный клиент (`Singleton`)** — переиспользование пула HTTP-соединений без утечки сокетов (*Socket Exhaustion*) и поддержка одновременной работы множества пользователей.
* **Внешняя конфигурация (`appsettings.json`)** — изменение адреса сервера, ключей доступа и бакета без пересборки приложения.
* **Умная загрузка (`TransferUtility`)** — автоматическое переключение на многопоточную загрузку по частям (*Multipart Upload*) для крупных файлов.
* **Управление бакетами** — проверка существования и автоматическое создание бакета перед загрузкой.

---

## 🛠 Требования и установка

* **.NET 10.0**
* Развёрнутый сервер **MinIO** (или любое S3-совместимое хранилище)

### Установка зависимостей (NuGet)

```bash
dotnet add package AWSSDK.S3
dotnet add package Microsoft.Extensions.Configuration.Json
dotnet add package Microsoft.Extensions.Configuration.Binder
```

---

## ⚙️ Настройка (`appsettings.json`)

Измените файл `appsettings.json` в корне проекта:

```json
{
  "MinioSettings": {
    "ServiceURL": "http://192.168.1.212:9000",
    "AccessKey": "YOUR_ACCESS_KEY",
    "SecretKey": "YOUR_SECRET_KEY",
    "ForcePathStyle": true,
    "UseHttp": true,
    "DefaultBucket": "test-bucket-v1"
  }
}
```

### Описание параметров

| Параметр | Тип | Описание |
| :--- | :--- | :--- |
| `ServiceURL` | `string` | URL API-порта вашего MinIO (обычно порт `9000`, не порт веб-консоли `9001`). |
| `AccessKey` | `string` | Идентификатор ключа доступа (логин / Service Account). |
| `SecretKey` | `string` | Секретный ключ доступа. |
| `ForcePathStyle` | `bool` | Обязательно `true` для корректной работы с MinIO. |
| `UseHttp` | `bool` | Установите `true`, если MinIO работает по `http://` без SSL-сертификата. |
| `DefaultBucket` | `string` | Имя бакета по умолчанию (только строчные латинские буквы, цифры и дефисы). |
---

## 🚀 Быстрый старт

### Пример использования в коде (`Program.cs`)

```csharp
using s3_storage;

// 1. Проверяем наличие бакета (создастся автоматически, если его нет)
await S3_Client.EnsureBucketExistsAsync();

// 2. Загружаем файл в хранилище
string localFilePath = @"C:\Users\User\Desktop\pres.pptx";
string objectKey = "presentation/file.txt"; // Используйте прямой слэш '/' для папок

await S3_Client.UploadFileAsync(localFilePath, objectKey);
```

### Изоляция файлов пользователей (рекомендуемая схема)

Для разделения файлов разных пользователей используйте префиксы (папки) внутри общего бакета:

```csharp
string userId = "user_42";
string fileName = "report.pdf";

// Файл сохранится в isolated-папку конкретного пользователя
await S3_Client.UploadFileAsync(localFilePath, $"users/{userId}/{fileName}");
```

---

## 📁 Структура проекта

```text
s3_storage/
├── S3_Client.cs          # Основной класс для работы с S3 / MinIO
├── MinioSettings.cs      # Модель конфигурации
├── Program.cs            # Точка входа и пример вызова
├── appsettings.json      # Файл настроек подключения (не коммитить с реальными ключами!)
└── README.md             # Документация проекта
```
