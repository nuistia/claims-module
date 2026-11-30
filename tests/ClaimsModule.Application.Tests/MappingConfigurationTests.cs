using AutoMapper;
using Microsoft.Extensions.DependencyInjection;

namespace ClaimsModule.Application.Tests;

public class MappingConfigurationTests
{
    #region AssertConfigurationIsValid tests

    // Every DTO property is either mapped or explicitly ignored, so a renamed entity property fails here, not at run time.
    [Fact]
    public void AssertConfigurationIsValid_AllProfiles_HaveNoUnmappedMembers()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        using var provider = services.BuildServiceProvider();

        var mapper = provider.GetRequiredService<IMapper>();

        mapper.ConfigurationProvider.AssertConfigurationIsValid();
    }

    #endregion
}
