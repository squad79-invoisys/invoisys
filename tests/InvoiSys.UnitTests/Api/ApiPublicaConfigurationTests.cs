using System.Net;
using System.Security.Claims;
using FluentAssertions;
using InvoiSys.Api.Configurations;
using InvoiSys.Api.Security;
using Microsoft.AspNetCore.Http;

namespace InvoiSys.UnitTests.Api;

public sealed class ApiPublicaConfigurationTests
{
    [Fact]
    public void ObterParticao_DeveSepararPorChaveDeApi()
    {
        var chaveA = Guid.NewGuid();
        var chaveB = Guid.NewGuid();

        var particaoA = ApiPublicaConfiguration.ObterParticao(ContextoComChave(chaveA, "10.0.0.1"));
        var particaoA2 = ApiPublicaConfiguration.ObterParticao(ContextoComChave(chaveA, "10.0.0.2"));
        var particaoB = ApiPublicaConfiguration.ObterParticao(ContextoComChave(chaveB, "10.0.0.1"));

        particaoA.Should().Be($"chave:{chaveA}").And.Be(particaoA2);
        particaoB.Should().NotBe(particaoA);
    }

    [Fact]
    public void ObterParticao_DeveUsarIp_QuandoNaoHouverChave()
    {
        var contexto = new DefaultHttpContext();
        contexto.Connection.RemoteIpAddress = IPAddress.Parse("10.0.0.9");

        ApiPublicaConfiguration.ObterParticao(contexto).Should().Be("ip:10.0.0.9");
    }

    private static DefaultHttpContext ContextoComChave(Guid apiKeyId, string ip)
    {
        var contexto = new DefaultHttpContext
        {
            User = new ClaimsPrincipal(new ClaimsIdentity(
                [new Claim(InvoiSysClaims.ApiKeyId, apiKeyId.ToString())],
                PoliticasApiPublica.Esquema))
        };
        contexto.Connection.RemoteIpAddress = IPAddress.Parse(ip);
        return contexto;
    }
}
