using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.Json;
using FluentAssertions;
using InvoiSys.Api.Security;
using InvoiSys.Application.ApiKeys;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace InvoiSys.UnitTests.Api;

public sealed class ApiKeyAuthenticationHandlerTests
{
    private const string ChaveValida = "isk_abcd1234_AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    private static readonly ApiKeyValidada Validada = new(
        Guid.NewGuid(),
        Guid.NewGuid(),
        "ERP Financeiro",
        [EscoposApiKey.Leitura, EscoposApiKey.Escrita],
        Guid.NewGuid());

    [Fact]
    public async Task AuthenticateAsync_DeveRetornarNoResult_QuandoNaoHouverChave()
    {
        var servico = new ApiKeyServiceStub();

        var resultado = await AutenticarAsync(servico, new DefaultHttpContext());

        resultado.None.Should().BeTrue();
        servico.ChavesRecebidas.Should().BeEmpty();
    }

    [Fact]
    public async Task AuthenticateAsync_DeveRetornarNoResult_QuandoBearerForJwt()
    {
        var servico = new ApiKeyServiceStub();
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers.Authorization = "Bearer eyJhbGciOiJIUzI1NiJ9.e30.assinatura";

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.None.Should().BeTrue();
        servico.ChavesRecebidas.Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("chave-sem-prefixo")]
    [InlineData("Bearer isk_abcd")]
    public async Task AuthenticateAsync_DeveFalhar_QuandoHeaderXApiKeyForInvalido(string valor)
    {
        var servico = new ApiKeyServiceStub();
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers[ApiKeyAuthenticationHandler.HeaderApiKey] = valor;

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.Succeeded.Should().BeFalse();
        resultado.Failure.Should().NotBeNull();
        servico.ChavesRecebidas.Should().BeEmpty();
    }

    [Fact]
    public async Task AuthenticateAsync_DeveFalhar_QuandoHouverMaisDeUmHeaderXApiKey()
    {
        var servico = new ApiKeyServiceStub { Resultado = Validada };
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers[ApiKeyAuthenticationHandler.HeaderApiKey] =
            new Microsoft.Extensions.Primitives.StringValues([ChaveValida, ChaveValida]);

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.Failure.Should().NotBeNull();
        servico.ChavesRecebidas.Should().BeEmpty();
    }

    [Fact]
    public async Task AuthenticateAsync_DeveFalhar_QuandoServicoRecusarAChave()
    {
        var servico = new ApiKeyServiceStub { Resultado = null };
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers[ApiKeyAuthenticationHandler.HeaderApiKey] = ChaveValida;

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.Failure.Should().NotBeNull();
        resultado.Failure!.Message.Should().NotContain(ChaveValida);
        servico.ChavesRecebidas.Should().Equal(ChaveValida);
    }

    [Fact]
    public async Task AuthenticateAsync_DeveAutenticarPeloHeaderXApiKey_ComAsClaimsDaChave()
    {
        var servico = new ApiKeyServiceStub { Resultado = Validada };
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers[ApiKeyAuthenticationHandler.HeaderApiKey] = ChaveValida;

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.Succeeded.Should().BeTrue();
        resultado.Ticket!.AuthenticationScheme.Should().Be(PoliticasApiPublica.Esquema);
        var principal = resultado.Principal!;
        principal.Identity!.IsAuthenticated.Should().BeTrue();
        principal.Identity.AuthenticationType.Should().Be(PoliticasApiPublica.Esquema);
        principal.Identity.Name.Should().Be("ERP Financeiro");
        principal.FindFirstValue(ClaimTypes.NameIdentifier)
            .Should().Be(Validada.CriadaPorUsuarioId.ToString());
        principal.FindFirstValue(ClaimTypes.Email).Should().Be("API: ERP Financeiro");
        principal.FindFirstValue(InvoiSysClaims.EmpresaId).Should().Be(Validada.EmpresaId.ToString());
        principal.FindFirstValue(InvoiSysClaims.ApiKeyId).Should().Be(Validada.Id.ToString());
        principal.FindAll(InvoiSysClaims.Scope).Select(claim => claim.Value)
            .Should().BeEquivalentTo([InvoiSysClaims.EscopoLeitura, InvoiSysClaims.EscopoEscrita]);
        principal.FindAll(ClaimTypes.Role).Should().BeEmpty();
        servico.ChavesRecebidas.Should().Equal(ChaveValida);
    }

    [Theory]
    [InlineData("Bearer ")]
    [InlineData("bearer ")]
    public async Task AuthenticateAsync_DeveAutenticarPeloBearer(string esquema)
    {
        var servico = new ApiKeyServiceStub { Resultado = Validada };
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers.Authorization = esquema + ChaveValida;

        var resultado = await AutenticarAsync(servico, contexto);

        resultado.Succeeded.Should().BeTrue();
        servico.ChavesRecebidas.Should().Equal(ChaveValida);
    }

    [Fact]
    public async Task AuthenticateAsync_DevePermitirQueOTenantContextLeiaAEmpresaDaChave()
    {
        var servico = new ApiKeyServiceStub { Resultado = Validada };
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers[ApiKeyAuthenticationHandler.HeaderApiKey] = ChaveValida;

        var resultado = await AutenticarAsync(servico, contexto);
        contexto.User = resultado.Principal!;

        var acessor = new HttpContextAccessor { HttpContext = contexto };
        new TenantContext(acessor).EmpresaId.Should().Be(Validada.EmpresaId);
        var usuario = new CurrentUser(acessor);
        usuario.EmpresaId.Should().Be(Validada.EmpresaId);
        usuario.UsuarioId.Should().Be(Validada.CriadaPorUsuarioId);
        usuario.Email.Should().Be("API: ERP Financeiro");
    }

    [Fact]
    public async Task ChallengeAsync_DeveResponder401ComEnvelopeDeErro()
    {
        var contexto = new DefaultHttpContext();
        contexto.Response.Body = new MemoryStream();
        var handler = await CriarHandlerAsync(new ApiKeyServiceStub(), contexto);

        await handler.ChallengeAsync(new AuthenticationProperties());

        contexto.Response.StatusCode.Should().Be(StatusCodes.Status401Unauthorized);
        contexto.Response.Headers.WWWAuthenticate.ToString().Should().Contain("X-Api-Key");
        (await LerCorpoAsync(contexto)).GetProperty("sucesso").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task ForbidAsync_DeveResponder403ComEnvelopeDeErro()
    {
        var contexto = new DefaultHttpContext();
        contexto.Response.Body = new MemoryStream();
        var handler = await CriarHandlerAsync(new ApiKeyServiceStub(), contexto);

        await handler.ForbidAsync(new AuthenticationProperties());

        contexto.Response.StatusCode.Should().Be(StatusCodes.Status403Forbidden);
        var corpo = await LerCorpoAsync(contexto);
        corpo.GetProperty("sucesso").GetBoolean().Should().BeFalse();
        corpo.GetProperty("mensagem").GetString().Should().Contain("escopo");
    }

    private static async Task<AuthenticateResult> AutenticarAsync(
        IApiKeyService servico,
        HttpContext contexto)
    {
        var handler = await CriarHandlerAsync(servico, contexto);
        return await handler.AuthenticateAsync();
    }

    private static async Task<ApiKeyAuthenticationHandler> CriarHandlerAsync(
        IApiKeyService servico,
        HttpContext contexto)
    {
        var handler = new ApiKeyAuthenticationHandler(
            new OptionsMonitorStub(),
            NullLoggerFactory.Instance,
            UrlEncoder.Default,
            servico);

        await handler.InitializeAsync(
            new AuthenticationScheme(
                PoliticasApiPublica.Esquema,
                null,
                typeof(ApiKeyAuthenticationHandler)),
            contexto);

        return handler;
    }

    private static async Task<JsonElement> LerCorpoAsync(HttpContext contexto)
    {
        contexto.Response.Body.Position = 0;
        using var documento = await JsonDocument.ParseAsync(
            contexto.Response.Body,
            cancellationToken: TestContext.Current.CancellationToken);
        return documento.RootElement.Clone();
    }

    private sealed class ApiKeyServiceStub : IApiKeyService
    {
        public ApiKeyValidada? Resultado { get; init; }
        public List<string> ChavesRecebidas { get; } = [];

        public Task<ApiKeyValidada?> ValidarAsync(string chave, CancellationToken cancellationToken)
        {
            ChavesRecebidas.Add(chave);
            return Task.FromResult(Resultado);
        }

        public Task<ApiKeyCriadaResponse> CriarAsync(
            CriarApiKeyRequest request,
            CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<ApiKeyResponse>> ListarAsync(CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<ApiKeyResponse> RevogarAsync(Guid id, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class OptionsMonitorStub : IOptionsMonitor<AuthenticationSchemeOptions>
    {
        public AuthenticationSchemeOptions CurrentValue { get; } = new();

        public AuthenticationSchemeOptions Get(string? name) => CurrentValue;

        public IDisposable? OnChange(Action<AuthenticationSchemeOptions, string?> listener) => null;
    }
}
