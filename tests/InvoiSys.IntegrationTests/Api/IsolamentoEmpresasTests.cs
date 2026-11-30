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
public sealed class IsolamentoEmpresasTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string Corpo(JsonElement e) => e.GetRawText();

    private async Task<FonteResponse> CriarFonteAAsync()
    {
        var token = ApiFixture.NovoToken();
        return await api.CriarFonteAsync(token, TipoFonte.Rss, Ct);
    }

    [Fact]
    public async Task Fontes_NaoDevemAparecerParaOutraEmpresa_NaApiInterna()
    {
        var fonte = await CriarFonteAAsync();

        using var listaB = await api.AdminB.GetAsync(
            $"/api/fontes?busca={Uri.EscapeDataString(fonte.Nome)}&tamanhoPagina=100", Ct);
        listaB.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listaB.Content.ReadAsStringAsync(Ct)).Should().NotContain(fonte.Id.ToString());

        using var listaTodasB = await api.AdminB.GetAsync("/api/fontes?tamanhoPagina=100", Ct);
        (await listaTodasB.Content.ReadAsStringAsync(Ct)).Should().NotContain(fonte.Id.ToString());

        using var listaA = await api.Admin.GetAsync(
            $"/api/fontes?busca={Uri.EscapeDataString(fonte.Nome)}", Ct);
        (await listaA.Content.ReadAsStringAsync(Ct)).Should().Contain(fonte.Id.ToString());

        using var consultaB = await api.AdminB.GetAsync($"/api/fontes/{fonte.Id}", Ct);
        consultaB.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Fontes_NaoDevemSerAlteradasPorOutraEmpresa()
    {
        var fonte = await CriarFonteAAsync();

        using var put = await api.AdminB.PutAsync(
            $"/api/fontes/{fonte.Id}",
            new AtualizarFonteRequest("Invasor", fonte.Url, fonte.Tipo, 30, "Outro"),
            Ct);
        put.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var patch = await api.AdminB.PatchAsync($"/api/fontes/{fonte.Id}/desativar", null, Ct);
        patch.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var exec = await api.AdminB.PostAsync($"/api/coletas/fontes/{fonte.Id}/executar", null, Ct);
        exec.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var consultaA = await api.Admin.GetAsync($"/api/fontes/{fonte.Id}", Ct);
        var atual = await consultaA.LerDadosAsync<FonteResponse>(Ct);
        atual.Nome.Should().Be(fonte.Nome);
        atual.Status.Should().Be(StatusFonte.Ativa);
    }

    [Fact]
    public async Task Fontes_NaoDevemAparecerParaOutraEmpresa_NaApiPublica()
    {
        var fonte = await CriarFonteAAsync();
        var clienteB = api.CriarClienteApiKey(api.ChaveLeituraB.Chave);
        var clienteA = api.CriarClienteApiKey(api.ChaveLeituraA.Chave);

        using var listaB = await clienteB.GetAsync("/api/v1/fontes?tamanhoPagina=100", Ct);
        listaB.StatusCode.Should().Be(HttpStatusCode.OK);
        (await listaB.Content.ReadAsStringAsync(Ct)).Should().NotContain(fonte.Id.ToString());

        using var consultaB = await clienteB.GetAsync($"/api/v1/fontes/{fonte.Id}", Ct);
        consultaB.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var consultaA = await clienteA.GetAsync($"/api/v1/fontes/{fonte.Id}", Ct);
        consultaA.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Fontes_NaoDevemSerAlteradasPorOutraEmpresa_NaApiPublica()
    {
        var fonte = await CriarFonteAAsync();
        var escritaB = api.CriarClienteApiKey(api.ChaveEscritaB.Chave);

        using var put = await escritaB.PutAsync(
            $"/api/v1/fontes/{fonte.Id}",
            new AtualizarFonteRequest("Invasor", fonte.Url, fonte.Tipo, 30, "Outro"),
            Ct);
        put.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var patch = await escritaB.PatchAsync(
            $"/api/v1/fontes/{fonte.Id}/status", new { ativa = false }, Ct);
        patch.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task FonteCriadaPorB_DevePertencerSomenteAB()
    {
        var token = ApiFixture.NovoToken();
        var escritaB = api.CriarClienteApiKey(api.ChaveEscritaB.Chave);

        using var criada = await escritaB.PostAsync(
            "/api/v1/fontes",
            new CriarFonteRequest($"Fonte B {token}", api.Feed.RssUrl(token), TipoFonte.Rss, 60, "Outro"),
            Ct);
        criada.StatusCode.Should().Be(HttpStatusCode.Created);
        var fonte = await criada.LerDadosAsync<FonteResponse>(Ct);

        using var daA = await api.Admin.GetAsync($"/api/fontes/{fonte.Id}", Ct);
        daA.StatusCode.Should().Be(HttpStatusCode.NotFound);

        using var daB = await api.AdminB.GetAsync($"/api/fontes/{fonte.Id}", Ct);
        daB.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Usuarios_DeUmaEmpresa_NaoDevemAparecerParaOutra()
    {
        using var listaA = await api.Admin.GetAsync("/api/usuarios?tamanhoPagina=100", Ct);
        var corpoA = await listaA.Content.ReadAsStringAsync(Ct);
        listaA.StatusCode.Should().Be(HttpStatusCode.OK, corpoA);
        corpoA.Should().NotContain(api.AdminBEmail);
        corpoA.Should().Contain(ApiFixture.AdminEmail);

        using var listaB = await api.AdminB.GetAsync("/api/usuarios?tamanhoPagina=100", Ct);
        var corpoB = await listaB.Content.ReadAsStringAsync(Ct);
        listaB.StatusCode.Should().Be(HttpStatusCode.OK, corpoB);
        corpoB.Should().Contain(api.AdminBEmail);
        corpoB.Should().NotContain(ApiFixture.AdminEmail);
        corpoB.Should().NotContain(api.OperadorId.ToString());

        using var consultaCruzada = await api.AdminB.PatchAsync(
            $"/api/usuarios/{api.OperadorId}/status", new { ativo = false }, Ct);
        consultaCruzada.StatusCode.Should().BeOneOf(HttpStatusCode.NotFound, HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Historico_DeveSerIsoladoPorEmpresa()
    {
        // Gera eventos próprios em B e A.
        await api.LoginAsync(api.AdminBEmail, ApiFixture.SenhaPadrao, Ct);
        await api.LoginAsync(ApiFixture.AdminEmail, ApiFixture.AdminSenha, Ct);

        using var historicoA = await api.Admin.GetAsync("/api/historico?tamanhoPagina=100", Ct);
        var corpoA = await historicoA.Content.ReadAsStringAsync(Ct);
        historicoA.StatusCode.Should().Be(HttpStatusCode.OK, corpoA);
        corpoA.Should().NotContain(api.AdminBEmail);

        using var historicoB = await api.AdminB.GetAsync("/api/historico?tamanhoPagina=100", Ct);
        var corpoB = await historicoB.Content.ReadAsStringAsync(Ct);
        historicoB.StatusCode.Should().Be(HttpStatusCode.OK, corpoB);
        corpoB.Should().Contain(api.AdminBEmail);

        // O administrador da plataforma aparece em B só como responsável pela criação da empresa;
        // os eventos de A (logins do admin padrão, usuários e fontes de A) não vazam.
        using var json = JsonDocument.Parse(corpoB);
        var objetos = json.RootElement.GetProperty("dados").GetProperty("eventos").GetProperty("itens")
            .EnumerateArray().Select(e => e.GetProperty("objeto").GetString()).ToList();
        objetos.Should().NotContain(ApiFixture.AdminEmail);
        corpoB.Should().NotContain(api.OperadorId.ToString());
    }
}
