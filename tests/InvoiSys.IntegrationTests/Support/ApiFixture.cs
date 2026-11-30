using System.Net;
using Aspire.Hosting;
using Aspire.Hosting.Testing;
using FluentAssertions;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Autenticacao.Login;
using InvoiSys.Application.Coletas;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Dashboard.ObterResumo;
using InvoiSys.Application.Empresas;
using InvoiSys.Application.Empresas.CriarEmpresa;
using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Usuarios.CriarUsuario;
using InvoiSys.Domain.Enums;
using InvoiSys.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.IntegrationTests.Support;

public sealed class ApiFixture : IAsyncLifetime
{
    public const string AdminEmail = "admin@invoisys.test";
    public const string AdminSenha = "InvoiSys_Admin_123!";

    public const string SenhaPadrao = "InvoiSys_User_123!";

    private static readonly TimeSpan StartupTimeout = TimeSpan.FromMinutes(3);

    private DistributedApplication? _app;
    private FakeFeedServer? _feed;
    private HttpClient? _http;
    private string? _connectionString;

    public HttpClient Http =>
        _http ?? throw new InvalidOperationException("O ambiente não foi iniciado.");

    public FakeFeedServer Feed =>
        _feed ?? throw new InvalidOperationException("O ambiente não foi iniciado.");

    public ApiTestClient Anonimo { get; private set; } = null!;
    public ApiTestClient Admin { get; private set; } = null!;
    public ApiTestClient Operador { get; private set; } = null!;
    public ApiTestClient Consulta { get; private set; } = null!;

    public ApiTestClient AdminB { get; private set; } = null!;
    public Guid EmpresaBId { get; private set; }
    public string AdminBEmail { get; private set; } = null!;

    /// <summary>Chaves de API (texto completo) da empresa padrão (A) e da empresa B.</summary>
    public ApiKeyCriadaResponse ChaveLeituraA { get; private set; } = null!;
    public ApiKeyCriadaResponse ChaveEscritaA { get; private set; } = null!;
    public ApiKeyCriadaResponse ChaveLeituraB { get; private set; } = null!;
    public ApiKeyCriadaResponse ChaveEscritaB { get; private set; } = null!;

    public Guid AdminId { get; private set; }
    public Guid OperadorId { get; private set; }

    public async ValueTask InitializeAsync()
    {
        using var cts = new CancellationTokenSource(StartupTimeout);
        var cancellationToken = cts.Token;

        _feed = await FakeFeedServer.StartAsync(cancellationToken);

        var jwtKey = new string('x', 96);

        var builder = await DistributedApplicationTestingBuilder
            .CreateAsync<Projects.InvoiSys_AppHost>(
            [
                "Parameters:postgres-password=InvoiSys_Test_123!",
                $"Parameters:jwt-key={jwtKey}",
                $"Parameters:admin-email={AdminEmail}",
                $"Parameters:admin-password={AdminSenha}",
                "UsePersistentDatabase=false",
                "ColetaAutomatica:Enabled=false"
            ],
            cancellationToken);

        _app = await builder.BuildAsync(cancellationToken)
            .WaitAsync(StartupTimeout, cancellationToken);

        await _app.StartAsync(cancellationToken)
            .WaitAsync(StartupTimeout, cancellationToken);

        await _app.ResourceNotifications
            .WaitForResourceHealthyAsync("api", cancellationToken)
            .WaitAsync(StartupTimeout, cancellationToken);

        _connectionString = await _app.GetConnectionStringAsync(
            "invoisys", cancellationToken);

        using (var descoberta = _app.CreateHttpClient("api"))
        {
            var baseAddress = descoberta.BaseAddress ?? throw new InvalidOperationException(
                "Não foi possível descobrir o endereço da API.");

            var handler = new HttpClientHandler
            {
                UseCookies = false,
                ServerCertificateCustomValidationCallback =
                    HttpClientHandler.DangerousAcceptAnyServerCertificateValidator
            };

            _http = new HttpClient(handler)
            {
                BaseAddress = baseAddress,
                Timeout = TimeSpan.FromMinutes(2)
            };
        }

        Anonimo = new ApiTestClient(Http, null);

        var admin = await LoginAsync(AdminEmail, AdminSenha, cancellationToken);
        AdminId = admin.UsuarioId;
        Admin = CriarClienteAutenticado(admin.AccessToken);

        var operador = await CriarUsuarioAsync("Operador", cancellationToken);
        var sessaoOperador = await LoginAsync(operador.Email, SenhaPadrao, cancellationToken);
        OperadorId = sessaoOperador.UsuarioId;
        Operador = CriarClienteAutenticado(sessaoOperador.AccessToken);

        var consulta = await CriarUsuarioAsync("Consulta", cancellationToken);
        var sessaoConsulta = await LoginAsync(consulta.Email, SenhaPadrao, cancellationToken);
        Consulta = CriarClienteAutenticado(sessaoConsulta.AccessToken);

        // Empresa B: criada pelo administrador da plataforma (admin bootstrap).
        var empresaB = await CriarEmpresaAsync("Empresa B", cancellationToken);
        EmpresaBId = empresaB.Empresa.Id;
        AdminBEmail = empresaB.Email;
        var sessaoB = await LoginAsync(empresaB.Email, SenhaPadrao, cancellationToken);
        AdminB = CriarClienteAutenticado(sessaoB.AccessToken);

        ChaveLeituraA = await CriarApiKeyAsync(Admin, "leitura-a", [EscoposApiKey.Leitura], cancellationToken);
        ChaveEscritaA = await CriarApiKeyAsync(Admin, "escrita-a", [EscoposApiKey.Leitura, EscoposApiKey.Escrita], cancellationToken);
        ChaveLeituraB = await CriarApiKeyAsync(AdminB, "leitura-b", [EscoposApiKey.Leitura], cancellationToken);
        ChaveEscritaB = await CriarApiKeyAsync(AdminB, "escrita-b", [EscoposApiKey.Leitura, EscoposApiKey.Escrita], cancellationToken);
    }

    public ApiTestClient CriarClienteApiKey(string chave) =>
        new(Http, null, chave);

    public async Task<(EmpresaResponse Empresa, string Email)> CriarEmpresaAsync(
        string nome,
        CancellationToken cancellationToken)
    {
        var email = EmailUnico("admin.empresa");
        using var response = await Admin.PostAsync(
            "/api/empresas",
            new CriarEmpresaRequest(nome, null, $"Administrador {nome}", email, SenhaPadrao),
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        var criada = await response.LerDadosAsync<EmpresaCriadaResponse>(cancellationToken);
        return (criada.Empresa, email);
    }

    public async Task<ApiKeyCriadaResponse> CriarApiKeyAsync(
        ApiTestClient administrador,
        string nome,
        IReadOnlyList<string> escopos,
        CancellationToken cancellationToken)
    {
        using var response = await administrador.PostAsync(
            "/api/api-keys",
            new CriarApiKeyRequest($"{nome}-{NovoToken()}", escopos, null),
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        return await response.LerDadosAsync<ApiKeyCriadaResponse>(cancellationToken);
    }

    public async ValueTask DisposeAsync()
    {
        _http?.Dispose();

        if (_app is not null)
            await _app.DisposeAsync();

        if (_feed is not null)
            await _feed.DisposeAsync();
    }

    public ApiTestClient CriarClienteAutenticado(string accessToken) =>
        new(Http, accessToken);

    public ApplicationDbContext CreateDbContext()
    {
        var connectionString = _connectionString
            ?? throw new InvalidOperationException("O PostgreSQL de teste ainda não foi inicializado.");
        var options = new DbContextOptionsBuilder<ApplicationDbContext>()
            .UseNpgsql(connectionString)
            .Options;

        return new ApplicationDbContext(options, TenantSistema.Instancia);
    }

    public ApiTestClient ClientePorPerfil(string perfil) => perfil switch
    {
        "Administrador" => Admin,
        "Operador" => Operador,
        "Consulta" => Consulta,
        _ => throw new ArgumentOutOfRangeException(
            nameof(perfil),
            perfil,
            "Perfil desconhecido.")
    };

    public static string NovoToken() => Guid.NewGuid().ToString("N");

    public static string EmailUnico(string prefixo) =>
        $"{prefixo.ToLowerInvariant()}.{NovoToken()}@invoisys.test";

    public async Task<LoginResponse> LoginAsync(
        string email,
        string senha,
        CancellationToken cancellationToken)
    {
        using var response = await Anonimo.PostAsync(
            "/api/auth/login",
            new LoginRequest(email, senha),
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        return await response.LerDadosAsync<LoginResponse>(cancellationToken);
    }

    public async Task<UserSummary> CriarUsuarioAsync(
        string perfil,
        CancellationToken cancellationToken)
    {
        var request = new CriarUsuarioRequest(
            $"Usuário {perfil}",
            EmailUnico(perfil),
            SenhaPadrao,
            perfil);

        using var response = await Admin.PostAsync(
            "/api/usuarios",
            request,
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        return await response.LerDadosAsync<UserSummary>(cancellationToken);
    }

    public Task<FonteResponse> CriarFonteAsync(
        string token,
        TipoFonte tipo,
        CancellationToken cancellationToken)
    {
        var url = tipo == TipoFonte.Atom
            ? Feed.AtomUrl(token)
            : Feed.RssUrl(token);

        return CriarFonteComUrlAsync($"Fonte {token}", url, tipo, cancellationToken);
    }

    public async Task<FonteResponse> CriarFonteComUrlAsync(
        string nome,
        string url,
        TipoFonte tipo,
        CancellationToken cancellationToken)
    {
        using var response = await Admin.PostAsync(
            "/api/fontes",
            new CriarFonteRequest(nome, url, tipo, 60, "Outro"),
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        return await response.LerDadosAsync<FonteResponse>(cancellationToken);
    }

    public async Task DesativarFonteAsync(
        Guid fonteId,
        CancellationToken cancellationToken)
    {
        using var response = await Admin.PatchAsync(
            $"/api/fontes/{fonteId}/desativar",
            null,
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);
    }

    public async Task<ExecucaoColetaResponse> ExecutarColetaAsync(
        Guid fonteId,
        CancellationToken cancellationToken)
    {
        using var response = await Admin.PostAsync(
            $"/api/coletas/fontes/{fonteId}/executar",
            null,
            cancellationToken);

        await response.GarantirSucessoAsync(cancellationToken);

        return await response.LerDadosAsync<ExecucaoColetaResponse>(cancellationToken);
    }

    public async Task<ResumoDashboardResponse> ObterResumoAsync(
        CancellationToken cancellationToken)
    {
        using var response = await Admin.GetAsync(
            "/api/dashboard/resumo",
            cancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);

        return await response.LerDadosAsync<ResumoDashboardResponse>(cancellationToken);
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}
