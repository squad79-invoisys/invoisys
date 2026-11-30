using System.Net;
using System.Text.Json;
using FluentAssertions;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Domain.Enums;
using InvoiSys.IntegrationTests.Support;

namespace InvoiSys.IntegrationTests.Api;

[Collection(ApiCollection.Name)]
public sealed class ApiKeyEndpointsTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private CriarFonteRequest NovaFonte()
    {
        var token = ApiFixture.NovoToken();
        return new CriarFonteRequest($"Fonte pública {token}", api.Feed.RssUrl(token), TipoFonte.Rss, 60, "Outro");
    }

    [Theory]
    [InlineData("GET", "/api/v1/fontes")]
    [InlineData("GET", "/api/v1/documentos")]
    [InlineData("GET", "/api/v1/coletas")]
    [InlineData("POST", "/api/v1/fontes")]
    public async Task ApiPublica_DeveRetornar401_SemChave(string metodo, string caminho)
    {
        using var response = await api.Anonimo.SendAsync(new HttpMethod(metodo), caminho, null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("isk_invalida")]
    [InlineData("isk_aaaaaaaa_bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb")]
    [InlineData("nao-e-uma-chave")]
    public async Task ApiPublica_DeveRetornar401_ComChaveInvalidaOuMalformada(string chave)
    {
        var cliente = api.CriarClienteApiKey(chave);

        using var response = await cliente.GetAsync("/api/v1/fontes", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ApiPublica_DeveRetornar401_ComChaveRevogada()
    {
        var chave = await api.CriarApiKeyAsync(api.Admin, "revogada", [EscoposApiKey.Leitura], Ct);
        var cliente = api.CriarClienteApiKey(chave.Chave);

        using var antes = await cliente.GetAsync("/api/v1/fontes", Ct);
        antes.StatusCode.Should().Be(HttpStatusCode.OK);

        using var revogacao = await api.Admin.SendAsync(
            HttpMethod.Delete, $"/api/api-keys/{chave.ApiKey.Id}", null, Ct);
        revogacao.StatusCode.Should().Be(HttpStatusCode.OK);

        using var depois = await cliente.GetAsync("/api/v1/fontes", Ct);
        depois.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task ApiPublica_NaoDeveRevogarChaveDeOutraEmpresa()
    {
        var chave = await api.CriarApiKeyAsync(api.Admin, "alheia", [EscoposApiKey.Leitura], Ct);

        using var revogacao = await api.AdminB.SendAsync(
            HttpMethod.Delete, $"/api/api-keys/{chave.ApiKey.Id}", null, Ct);
        revogacao.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var uso = await api.CriarClienteApiKey(chave.Chave).GetAsync("/api/v1/fontes", Ct);
        uso.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ApiPublica_DeveAceitarChaveViaBearer()
    {
        var cliente = api.CriarClienteAutenticado(api.ChaveLeituraA.Chave);

        using var response = await cliente.GetAsync("/api/v1/fontes", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task ApiPublica_DeveRetornar403_ChaveSoLeituraEmEscrita()
    {
        var cliente = api.CriarClienteApiKey(api.ChaveLeituraA.Chave);

        using var response = await cliente.PostAsync("/api/v1/fontes", NovaFonte(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ApiPublica_DeveRetornar201_ChaveComEscrita()
    {
        var cliente = api.CriarClienteApiKey(api.ChaveEscritaA.Chave);

        using var response = await cliente.PostAsync("/api/v1/fontes", NovaFonte(), Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Created);
    }

    [Fact]
    public async Task ApiPublica_NaoDeveAceitarJwtDeUsuario()
    {
        using var response = await api.Admin.GetAsync("/api/v1/fontes", Ct);

        response.StatusCode.Should().BeOneOf(HttpStatusCode.Unauthorized, HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("/api/fontes")]
    [InlineData("/api/usuarios")]
    [InlineData("/api/api-keys")]
    [InlineData("/api/empresas")]
    public async Task RotaInterna_DeveRetornar401_ComApiKey(string caminho)
    {
        var cliente = api.CriarClienteApiKey(api.ChaveEscritaA.Chave);

        using var response = await cliente.GetAsync(caminho, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RotasDeAdministracaoDeChaves_NaoDevemSerAcessiveisPorNaoAdministrador()
    {
        using var response = await api.Operador.GetAsync("/api/api-keys", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ApiPublica_DeveRetornar429ComRetryAfter_AoExcederLimiteDaChave()
    {
        var chave = await api.CriarApiKeyAsync(api.Admin, "ratelimit", [EscoposApiKey.Leitura], Ct);
        var cliente = api.CriarClienteApiKey(chave.Chave);

        // PermitLimit padrão = 120 por janela de 60s; 130 requisições em paralelo.
        var respostas = await Task.WhenAll(Enumerable.Range(0, 130).Select(async _ =>
        {
            using var response = await cliente.GetAsync("/api/v1/fontes", Ct);
            return (
                response.StatusCode,
                RetryAfter: response.Headers.TryGetValues("Retry-After", out var valores)
                    ? valores.FirstOrDefault()
                    : null);
        }));

        respostas.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(120);
        var limitadas = respostas.Where(r => r.StatusCode == HttpStatusCode.TooManyRequests).ToList();
        limitadas.Should().HaveCount(10);
        limitadas.Should().OnlyContain(r => r.RetryAfter != null && int.Parse(r.RetryAfter) > 0);

        // Outra chave não é afetada.
        using var outra = await api.CriarClienteApiKey(api.ChaveLeituraA.Chave).GetAsync("/api/v1/fontes", Ct);
        outra.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
