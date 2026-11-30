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
public sealed class SwaggerPublicoTests(ApiFixture api)
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SwaggerPublico_DeveSerAcessivelSemAutenticacao_ESomenteListarApiPublica()
    {
        using var response = await api.Anonimo.GetAsync("/swagger/publica-v1/swagger.json", Ct);
        var corpo = await response.Content.ReadAsStringAsync(Ct);

        response.StatusCode.Should().Be(HttpStatusCode.OK, corpo);
        corpo.Should().Contain("/api/v1/documentos");
        corpo.Should().NotContain("\"/api/fontes");
        corpo.Should().NotContain("/api/usuarios");
        corpo.Should().NotContain("/api/empresas");
        corpo.Should().NotContain("/api/api-keys");
    }
}
