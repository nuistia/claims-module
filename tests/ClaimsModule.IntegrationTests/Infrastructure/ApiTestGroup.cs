namespace ClaimsModule.IntegrationTests.Infrastructure;

/// <summary>Every test class in this collection shares one <see cref="ClaimsApiFactory"/>, so one container.</summary>
[CollectionDefinition(Name)]
public sealed class ApiTestGroup : ICollectionFixture<ClaimsApiFactory>
{
    public const string Name = "API";
}
