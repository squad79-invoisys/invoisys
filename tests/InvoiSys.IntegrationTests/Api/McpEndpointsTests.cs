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
public sealed class McpEndpointsTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static bool EhErro(JsonElement resposta) =>
        resposta.GetProperty("result").TryGetProperty("isError", out var erro) && erro.GetBoolean();

    private McpTestClient Mcp(string? chave) => new(api.Http, chave);

    [Fact]
    public async Task Mcp_DeveRetornar401_SemChave()
    {
        using var response = await Mcp(null).RequisitarAsync("tools/list", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Mcp_DeveRetornar401_ComChaveInvalida()
    {
        using var response = await Mcp("isk_invalida").RequisitarAsync("tools/list", null, Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Mcp_DeveInicializarEListarFerramentas()
    {
        var mcp = Mcp(api.ChaveLeituraA.Chave);

        var init = await mcp.InicializarAsync(Ct);
        init.GetProperty("result").GetProperty("serverInfo").GetProperty("name").GetString()
            .Should().Be("invoisys");

        var lista = await mcp.RequisitarJsonAsync("tools/list", null, Ct);
        var nomes = lista.GetProperty("result").GetProperty("tools").EnumerateArray()
            .Select(t => t.GetProperty("name").GetString()).ToList();
        nomes.Should().Contain(["listar_fontes", "criar_fonte"]);
    }

    [Fact]
    public async Task Mcp_ListarFontes_DeveRetornarFontesDaEmpresaDaChave()
    {
        var fonte = await api.CriarFonteAsync(ApiFixture.NovoToken(), TipoFonte.Rss, Ct);
        var mcp = Mcp(api.ChaveLeituraA.Chave);

        var resposta = await mcp.ChamarFerramentaAsync("listar_fontes", new { tamanhoPagina = 100 }, Ct);

        EhErro(resposta).Should().BeFalse();
        McpTestClient.TextoDoResultado(resposta).Should().Contain(fonte.Id.ToString());
    }

    [Fact]
    public async Task Mcp_ListarFontes_NaoDeveRetornarFontesDeOutraEmpresa()
    {
        var fonte = await api.CriarFonteAsync(ApiFixture.NovoToken(), TipoFonte.Rss, Ct);
        var mcp = Mcp(api.ChaveLeituraB.Chave);

        var resposta = await mcp.ChamarFerramentaAsync("listar_fontes", new { tamanhoPagina = 100 }, Ct);

        McpTestClient.TextoDoResultado(resposta).Should().NotContain(fonte.Id.ToString());

        var consulta = await mcp.ChamarFerramentaAsync("consultar_fonte", new { id = fonte.Id }, Ct);
        EhErro(consulta).Should().BeTrue();
    }

    [Fact]
    public async Task Mcp_CriarFonte_DeveRetornarIsError_ComChaveSoLeitura()
    {
        var token = ApiFixture.NovoToken();
        var mcp = Mcp(api.ChaveLeituraA.Chave);

        var resposta = await mcp.ChamarFerramentaAsync(
            "criar_fonte",
            new
            {
                nome = $"Fonte MCP {token}",
                url = api.Feed.RssUrl(token),
                tipo = "Rss",
                periodicidadeMinutos = 60,
                contexto = "Outro"
            },
            Ct);

        EhErro(resposta).Should().BeTrue();
        McpTestClient.TextoDoResultado(resposta).Should().Contain("escrita");
    }

    [Fact]
    public async Task Mcp_CriarFonte_DeveFuncionar_ComChaveDeEscrita()
    {
        var token = ApiFixture.NovoToken();
        var mcp = Mcp(api.ChaveEscritaA.Chave);

        var resposta = await mcp.ChamarFerramentaAsync(
            "criar_fonte",
            new
            {
                nome = $"Fonte MCP {token}",
                url = api.Feed.RssUrl(token),
                tipo = "Rss",
                periodicidadeMinutos = 60,
                contexto = "Outro"
            },
            Ct);

        EhErro(resposta).Should().BeFalse(resposta.GetRawText());
        McpTestClient.TextoDoResultado(resposta).Should().Contain(token);
    }

    [Fact]
    public async Task Mcp_NaoDeveExporCorsComCredenciais()
    {
        using var response = await Mcp(api.ChaveLeituraA.Chave)
            .RequisitarAsync("tools/list", null, Ct, origin: "https://exemplo.invalid");

        response.Headers.Contains("Access-Control-Allow-Credentials").Should().BeFalse();
    }
}
