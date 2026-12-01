using CodoMetis.TypeKit.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Conventions.Infrastructure;
using Microsoft.EntityFrameworkCore.Query;
using Microsoft.EntityFrameworkCore.Storage;

// Beside EF Core's own AddEntityFrameworkNpgsql and AddEntityFrameworkSqlite.
namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers CodoMetis.TypeKit in EF Core's internal service provider.</summary>
public static class TypeKitServiceCollectionExtensions
{
    /// <summary>
    /// Adds the services <c>UseTypeKit()</c> adds, for an application that builds EF Core's internal
    /// service provider itself (<c>UseInternalServiceProvider</c>). Everyone else calls
    /// <c>UseTypeKit()</c>.
    /// </summary>
    /// <param name="serviceCollection">EF Core's internal services, not the application's.</param>
    /// <returns>The same collection.</returns>
    public static IServiceCollection AddEntityFrameworkTypeKit(this IServiceCollection serviceCollection)
    {
        ArgumentNullException.ThrowIfNull(serviceCollection);

        // Plugins and interceptors, which EF collects from every registration: nothing of EF's or of
        // another library's is replaced, and an application's own interceptors still run.
        new EntityFrameworkRelationalServicesBuilder(serviceCollection)
            .TryAdd<IRelationalTypeMappingSourcePlugin, ValueObjectTypeMappingSourcePlugin>()
            .TryAdd<IMemberTranslatorPlugin, ValueObjectMemberTranslatorPlugin>()
            .TryAdd<IMethodCallTranslatorPlugin, ValueObjectMethodCallTranslatorPlugin>()
            .TryAdd<IConventionSetPlugin, TypeKitConventionSetPlugin>()
            .TryAdd<IInterceptor, HandWrittenOrderingInterceptor>()
            .TryAdd<IInterceptor, ValueThroughInterfaceInterceptor>()
            .TryAdd<IInterceptor, ValueObjectArithmeticInterceptor>();

#if NET11_0_OR_GREATER
        // EF Core 11 translates Contains over a json column to JSON_CONTAINS; EF Core 10, over OPENJSON, as memory answers.
        new EntityFrameworkRelationalServicesBuilder(serviceCollection).TryAdd<IInterceptor, JsonCollectionContainsInterceptor>();
#endif

        return serviceCollection;
    }
}
