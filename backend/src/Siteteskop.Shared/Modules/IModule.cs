using System.Reflection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Siteteskop.Shared.Modules;

/// <summary>
/// Bir uygulama modülü. Yeni modül eklemek = bu arayüzü uygulayan bir sınıf yazıp
/// Api projesindeki modül listesine eklemek.
/// </summary>
public interface IModule
{
    string Name { get; }

    /// <summary>EF Core entity konfigürasyonlarının taranacağı assembly.</summary>
    Assembly Assembly => GetType().Assembly;

    void AddServices(IServiceCollection services, IConfiguration configuration);

    void MapEndpoints(IEndpointRouteBuilder app);
}

/// <summary>Kayıtlı modüllerin listesi (DbContext model oluştururken kullanır).</summary>
public sealed class ModuleCatalog(IReadOnlyList<IModule> modules)
{
    public IReadOnlyList<IModule> Modules { get; } = modules;
}
