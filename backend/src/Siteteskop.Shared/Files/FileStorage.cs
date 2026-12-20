using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Siteteskop.Shared.Files;

/// <summary>
/// Yüklenen dosyaların (ör. duyuru ekleri) saklandığı yer. Dosyaya ait bilgi (ad, tür, boyut, site) veritabanında,
/// içerik burada tutulur; anahtar yalnızca sunucu tarafında üretilir (kullanıcı girdisi yol olarak kullanılmaz).
/// </summary>
public interface IFileStorage
{
    /// <summary>İçeriği kaydeder ve sonradan okumak için anahtarını döner.</summary>
    Task<string> SaveAsync(Guid siteId, Stream content, CancellationToken ct = default);

    /// <summary>Kayıtlı dosyayı okur; yoksa null.</summary>
    Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default);

    Task DeleteAsync(string key, CancellationToken ct = default);
}

/// <summary>Dosyaları yerel diskte (<c>Storage:LocalPath</c>, varsayılan <c>data/files</c>) site klasörlerinde tutar.</summary>
public sealed class LocalFileStorage : IFileStorage
{
    private readonly string _root;

    public LocalFileStorage(IConfiguration config, IHostEnvironment env)
    {
        var path = config["Storage:LocalPath"];
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(path) ? Path.Combine(env.ContentRootPath, "data", "files") : path);
        Directory.CreateDirectory(_root);
    }

    public async Task<string> SaveAsync(Guid siteId, Stream content, CancellationToken ct = default)
    {
        var key = $"{siteId:N}/{Guid.CreateVersion7():N}";
        var full = Resolve(key);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        await using var file = new FileStream(full, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);
        await content.CopyToAsync(file, ct);
        return key;
    }

    public Task<Stream?> OpenReadAsync(string key, CancellationToken ct = default)
    {
        var full = Resolve(key);
        Stream? s = File.Exists(full) ? new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true) : null;
        return Task.FromResult(s);
    }

    public Task DeleteAsync(string key, CancellationToken ct = default)
    {
        var full = Resolve(key);
        if (File.Exists(full)) File.Delete(full);
        return Task.CompletedTask;
    }

    private string Resolve(string key)
    {
        var full = Path.GetFullPath(Path.Combine(_root, key));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("Geçersiz dosya anahtarı.");
        return full;
    }
}

public static class FileStorageExtensions
{
    public static IServiceCollection AddFileStorage(this IServiceCollection services) =>
        services.AddSingleton<IFileStorage, LocalFileStorage>();
}
