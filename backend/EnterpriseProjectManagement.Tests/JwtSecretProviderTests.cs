using EnterpriseProjectManagement.Infrastructure.Authentication;
using Microsoft.Extensions.Configuration;

namespace EnterpriseProjectManagement.Tests;

public class JwtSecretProviderTests
{
    private static IConfiguration CreateConfiguration(string? secret) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [JwtSecretProvider.ConfigurationKey] = secret })
            .Build();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void MissingSecret_StopsStartupOutsideDevelopment(string? secret)
    {
        Assert.Throws<InvalidOperationException>(() =>
            JwtSecretProvider.EnsureConfigured(CreateConfiguration(secret), allowGeneratedSecret: false));
    }

    [Fact]
    public void MissingSecret_GeneratesADifferentKeyPerRunInDevelopment()
    {
        var first = CreateConfiguration("");
        var second = CreateConfiguration("");

        Assert.True(JwtSecretProvider.EnsureConfigured(first, allowGeneratedSecret: true));
        Assert.True(JwtSecretProvider.EnsureConfigured(second, allowGeneratedSecret: true));

        Assert.True(JwtSecretProvider.GetSigningKey(first).Length >= JwtSecretProvider.MinimumSecretBytes);
        Assert.NotEqual(JwtSecretProvider.GetSigningKey(first), JwtSecretProvider.GetSigningKey(second));
    }

    [Fact]
    public void ConfiguredSecret_IsKeptAndShortSecretIsRejected()
    {
        var secret = new string('k', JwtSecretProvider.MinimumSecretBytes);
        var configuration = CreateConfiguration(secret);

        Assert.False(JwtSecretProvider.EnsureConfigured(configuration, allowGeneratedSecret: false));
        Assert.Equal(secret, configuration[JwtSecretProvider.ConfigurationKey]);
        Assert.Throws<InvalidOperationException>(() =>
            JwtSecretProvider.EnsureConfigured(CreateConfiguration("ngan"), allowGeneratedSecret: true));
    }
}
