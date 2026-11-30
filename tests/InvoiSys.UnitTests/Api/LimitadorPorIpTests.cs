using System.Net;
using FluentAssertions;
using InvoiSys.Api.Configurations;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace InvoiSys.UnitTests.Api;

public sealed class LimitadorPorIpTests
{
    [Theory]
    [InlineData("/api/v1/documentos", true)]
    [InlineData("/API/V1/fontes", true)]
    [InlineData("/mcp", true)]
    [InlineData("/mcp/sse", true)]
    [InlineData("/api/fontes", false)]
    [InlineData("/api/v10/x", false)]
    [InlineData("/mcpx", false)]
    [InlineData("/swagger/publica-v1/swagger.json", false)]
    public void EhRotaPublica_DeveCobrirSomenteApiPublicaEMcp(string caminho, bool esperado)
    {
        LimitadorPorIp.EhRotaPublica(new PathString(caminho)).Should().Be(esperado);
    }

    [Fact]
    public void ObterParticao_DeveSepararPorIp_ESemLimiteForaDaApiPublica()
    {
        var limite = new ApiPublicaOptions.RateLimitPorIpOptions();

        LimitadorPorIp.ObterParticao(Contexto("/api/v1/documentos", "10.0.0.1"), limite)
            .PartitionKey.Should().Be("ip:10.0.0.1");
        LimitadorPorIp.ObterParticao(Contexto("/mcp", "10.0.0.2"), limite)
            .PartitionKey.Should().Be("ip:10.0.0.2");
        LimitadorPorIp.ObterParticao(Contexto("/api/fontes", "10.0.0.1"), limite)
            .PartitionKey.Should().NotStartWith("ip:");
    }

    [Fact]
    public void Adquirir_DeveRecusarAposOLimite_SomenteNoIpEmExcesso()
    {
        using var limitador = Criar(permitLimit: 2);

        using (limitador.Adquirir(Contexto("/api/v1/documentos", "10.0.0.1")))
        using (limitador.Adquirir(Contexto("/mcp", "10.0.0.1")))
        {
        }

        limitador.Adquirir(Contexto("/api/v1/documentos", "10.0.0.1")).IsAcquired.Should().BeFalse();
        limitador.Adquirir(Contexto("/api/v1/documentos", "10.0.0.2")).IsAcquired.Should().BeTrue();
    }

    [Fact]
    public void Adquirir_NaoDeveLimitarRotasInternas()
    {
        using var limitador = Criar(permitLimit: 1);

        for (var i = 0; i < 5; i++)
            limitador.Adquirir(Contexto("/api/fontes", "10.0.0.1")).IsAcquired.Should().BeTrue();
    }

    private static LimitadorPorIp Criar(int permitLimit) =>
        new(Options.Create(new ApiPublicaOptions
        {
            RateLimitPorIp = new() { PermitLimit = permitLimit, WindowSeconds = 60 }
        }));

    private static DefaultHttpContext Contexto(string caminho, string ip)
    {
        var contexto = new DefaultHttpContext();
        contexto.Request.Path = caminho;
        contexto.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return contexto;
    }
}
