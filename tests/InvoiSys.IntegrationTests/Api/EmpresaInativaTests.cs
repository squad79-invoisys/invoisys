using System.Net;
using System.Text.Json;
using FluentAssertions;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Autenticacao.Login;
using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Domain.Enums;
using InvoiSys.IntegrationTests.Support;

namespace InvoiSys.IntegrationTests.Api;
[Collection(ApiCollection.Name)]
public sealed class EmpresaInativaTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EmpresaInativa_NaoDeveLogarNemUsarChaves_ENaoAfetaOutras()
    {
        // Empresa dedicada, para não afetar os demais testes.
        var (empresa, email) = await api.CriarEmpresaAsync("Empresa Inativa", Ct);
        var sessao = await api.LoginAsync(email, ApiFixture.SenhaPadrao, Ct);
        var admin = api.CriarClienteAutenticado(sessao.AccessToken);
        var chave = await api.CriarApiKeyAsync(admin, "inativa", [EscoposApiKey.Leitura], Ct);
        var cliente = api.CriarClienteApiKey(chave.Chave);

        using (var antes = await cliente.GetAsync("/api/v1/fontes", Ct))
            antes.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var desativar = await api.Admin.PatchAsync(
                   $"/api/empresas/{empresa.Id}/status", new { ativa = false }, Ct))
            desativar.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var depois = await cliente.GetAsync("/api/v1/fontes", Ct))
            depois.StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using (var login = await api.Anonimo.PostAsync(
                   "/api/auth/login", new LoginRequest(email, ApiFixture.SenhaPadrao), Ct))
            login.IsSuccessStatusCode.Should().BeFalse();

        // Outras empresas continuam funcionando.
        using (var outra = await api.CriarClienteApiKey(api.ChaveLeituraB.Chave).GetAsync("/api/v1/fontes", Ct))
            outra.StatusCode.Should().Be(HttpStatusCode.OK);

        // Reativação restaura o acesso.
        using (var ativar = await api.Admin.PatchAsync(
                   $"/api/empresas/{empresa.Id}/status", new { ativa = true }, Ct))
            ativar.StatusCode.Should().Be(HttpStatusCode.OK);

        using (var reativada = await cliente.GetAsync("/api/v1/fontes", Ct))
            reativada.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Empresas_DeveExigirAdministradorPlataforma()
    {
        using var response = await api.AdminB.GetAsync("/api/empresas", Ct);

        response.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
