using FluentAssertions;
using InvoiSys.Api.Configurations;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace InvoiSys.UnitTests.Api;

public sealed class SwaggerConfigurationTests
{
    [Theory]
    [InlineData("Development", true)]
    [InlineData("Production", false)]
    [InlineData("Staging", false)]
    public void AddSwaggerConfiguration_DeveRegistrarDocumentoInternoSomenteEmDevelopment(
        string ambiente, bool interno)
    {
        var services = new ServiceCollection();
        services.AddSwaggerConfiguration(new FakeEnvironment(ambiente));
        using var provider = services.BuildServiceProvider();

        var documentos = provider.GetRequiredService<IOptions<SwaggerGenOptions>>()
            .Value.SwaggerGeneratorOptions.SwaggerDocs.Keys;

        documentos.Should().Contain(SwaggerConfiguration.DocumentoPublico);
        documentos.Contains(SwaggerConfiguration.DocumentoInterno).Should().Be(interno);
    }

    private sealed class FakeEnvironment(string nome) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nome;
        public string ApplicationName { get; set; } = "Teste";
        public string ContentRootPath { get; set; } = string.Empty;
        public Microsoft.Extensions.FileProviders.IFileProvider ContentRootFileProvider { get; set; } = null!;
    }
}
