using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using ArkaPro.Sales.Application.Interfaces;
using ArkaPro.Sales.Infrastructure.Settings;
using Microsoft.Extensions.Options;

namespace ArkaPro.Sales.Infrastructure.Storage;

/// <summary>Fotos no Cloudflare R2 (API do S3).</summary>
public sealed class R2FileStorage : IFileStorage, IDisposable
{
    private readonly AmazonS3Client _client;
    private readonly StorageSettings _settings;

    public R2FileStorage(IOptions<StorageSettings> options)
    {
        _settings = options.Value;
        _client = new AmazonS3Client(new BasicAWSCredentials(_settings.AccessKey, _settings.SecretKey), new AmazonS3Config
        {
            ServiceURL                 = _settings.ServiceUrl,
            AuthenticationRegion       = _settings.Region,
            ForcePathStyle             = true,
            RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
            ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED,
        });
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        await _client.PutObjectAsync(new PutObjectRequest
        {
            BucketName                       = _settings.BucketName,
            Key                              = key,
            InputStream                      = content,
            ContentType                      = contentType,
            AutoCloseStream                  = false,
            DisablePayloadSigning            = true,
            DisableDefaultChecksumValidation = true,
            Headers                          = { CacheControl = "public, max-age=31536000, immutable" },
        }, ct);
    }

    public async Task<StoredFile?> OpenAsync(string key, CancellationToken ct = default)
    {
        try
        {
            var response = await _client.GetObjectAsync(_settings.BucketName, key, ct);
            return new StoredFile(response.ResponseStream, response.Headers.ContentType ?? "application/octet-stream", response.ContentLength);
        }
        catch (AmazonS3Exception ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound) { return null; }
    }

    public async Task DeleteAsync(string key, CancellationToken ct = default)
    {
        try { await _client.DeleteObjectAsync(_settings.BucketName, key, ct); }
        catch (AmazonS3Exception) { /* pode não existir */ }
    }

    public void Dispose() => _client.Dispose();
}

/// <summary>Sem R2 configurado: arquivos no disco (só desenvolvimento).</summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IOptions<StorageSettings> options)
    {
        _root = Path.GetFullPath(options.Value.LocalPath);
        Directory.CreateDirectory(_root);
    }

    public async Task SaveAsync(string key, Stream content, string contentType, CancellationToken ct = default)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        await using var file = File.Create(path);
        await content.CopyToAsync(file, ct);
    }

    public Task<StoredFile?> OpenAsync(string key, CancellationToken ct = default)
    {
        var path = PathOf(key);
        if (!File.Exists(path)) return Task.FromResult<StoredFile?>(null);
        var stream = File.OpenRead(path);
        return Task.FromResult<StoredFile?>(new StoredFile(stream, ContentType(path), stream.Length));
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var path = PathOf(key);
        if (File.Exists(path)) File.Delete(path);
        return Task.CompletedTask;
    }

    private string PathOf(string key)
    {
        var path = Path.GetFullPath(Path.Combine(_root, key));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new ArgumentException("Chave de arquivo inválida.", nameof(key));
        return path;
    }

    private static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".webp" => "image/webp",
        ".png"  => "image/png",
        ".jpg" or ".jpeg" => "image/jpeg",
        ".ico"  => "image/x-icon",
        _       => "application/octet-stream",
    };
}
