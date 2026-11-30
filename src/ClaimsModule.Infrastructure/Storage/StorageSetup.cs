using ClaimsModule.Application.Abstractions.Storage;
using ClaimsModule.Infrastructure.Storage.Enums;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Infrastructure.Storage;

/// <summary>Registers the <see cref="IStorageService"/> that the <c>StorageProvider</c> setting names (spec 13, BR-D-03).</summary>
internal static class StorageSetup
{
    public static IServiceCollection AddDocumentStorage(this IServiceCollection services, IConfiguration configuration)
    {
        var provider = configuration.GetValue(StorageSettings.ProviderKey, StorageProvider.LocalFileSystem);

        switch (provider)
        {
            case StorageProvider.AzureBlob:
                services.AddOptions<AzureBlobStorageOptions>()
                    .Bind(configuration.GetSection(AzureBlobStorageOptions.SectionName))
                    .ValidateDataAnnotations()
                    .ValidateOnStart();
                services.AddSingleton<IStorageService, AzureBlobStorageService>();
                break;

            case StorageProvider.LocalFileSystem:
                services.AddOptions<LocalFileStorageOptions>()
                    .Bind(configuration.GetSection(LocalFileStorageOptions.SectionName))
                    .ValidateDataAnnotations()
                    .ValidateOnStart();
                services.AddDataProtection();
                services.AddSingleton<LocalFileSystemStorageService>();
                services.AddSingleton<IStorageService>(sp => sp.GetRequiredService<LocalFileSystemStorageService>());
                break;

            default:
                throw new InvalidOperationException(
                    $"'{StorageSettings.ProviderKey}' must be {StorageProvider.AzureBlob} or {StorageProvider.LocalFileSystem}.");
        }

        return services;
    }
}
