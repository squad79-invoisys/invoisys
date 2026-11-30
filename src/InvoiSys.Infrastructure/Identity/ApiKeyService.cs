using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using InvoiSys.Application.ApiKeys;
using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Domain.Enums;
using InvoiSys.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace InvoiSys.Infrastructure.Identity;

/// <summary>
/// Gera, lista, revoga e valida chaves de API. A chave completa só existe em
/// memória na criação; o banco guarda o prefixo (para localizar) e o SHA-256
/// da chave inteira. Nenhum log ou auditoria recebe o segredo.
/// </summary>
public sealed class ApiKeyService(
    ApplicationDbContext dbContext,
    ICurrentUser currentUser,
    IAuditoriaService auditoriaService,
    TimeProvider timeProvider,
    ILogger<ApiKeyService> logger) : IApiKeyService
{
    /// <summary>Início de toda chave. Permite distinguir a chave de um JWT no header Authorization.</summary>
    public const string Marcador = "isk_";

    /// <summary>Bytes aleatórios do segredo (256 bits).</summary>
    public const int TamanhoSegredoBytes = 32;

    /// <summary>Tamanho do segredo em base64url sem padding.</summary>
    public const int TamanhoSegredo = 43;

    /// <summary>Tamanho total: <c>isk_</c> + prefixo + <c>_</c> + segredo.</summary>
    public const int TamanhoChave = 4 + ApiKey.TamanhoPrefixo + 1 + TamanhoSegredo;

    /// <summary>Intervalo mínimo entre duas gravações de <see cref="ApiKey.UltimoUsoEm"/>.</summary>
    public static readonly TimeSpan IntervaloRegistroUso = TimeSpan.FromMinutes(1);

    private const string AlfabetoPrefixo = "abcdefghijklmnopqrstuvwxyz0123456789";
    private const int TentativasPrefixoUnico = 5;

    public async Task<ApiKeyCriadaResponse> CriarAsync(
        CriarApiKeyRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);

        var empresaId = currentUser.EmpresaId
            ?? throw new UnauthorizedException("Usuário sem empresa associada.");
        var usuarioId = currentUser.UsuarioId
            ?? throw new UnauthorizedException("Usuário não autenticado.");

        var agora = timeProvider.GetUtcNow();
        var nome = ValidarNome(request.Nome);
        var escopos = NormalizarEscopos(request.Escopos);

        if (request.ExpiraEm is { } expiraEm && expiraEm <= agora)
            throw new BusinessException("A data de expiração deve estar no futuro.");

        var (chave, prefixo) = await GerarChaveUnicaAsync(cancellationToken);

        var apiKey = new ApiKey
        {
            Id = Guid.NewGuid(),
            EmpresaId = empresaId,
            Nome = nome,
            Prefixo = prefixo,
            Hash = CalcularHash(chave),
            Escopos = [.. escopos],
            CriadaEm = agora,
            CriadaPorUsuarioId = usuarioId,
            ExpiraEm = request.ExpiraEm?.ToUniversalTime()
        };

        dbContext.ApiKeys.Add(apiKey);
        await auditoriaService.RegistrarAsync(
            TipoEventoAuditoria.ApiKey,
            "Chave de API criada",
            DescreverObjeto(apiKey),
            apiKey.Id,
            empresaId,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Chave de API {ApiKeyId} ({Prefixo}) criada na empresa {EmpresaId}.",
            apiKey.Id, apiKey.Prefixo, empresaId);

        return new ApiKeyCriadaResponse(ParaResponse(apiKey), chave);
    }

    public async Task<IReadOnlyList<ApiKeyResponse>> ListarAsync(
        CancellationToken cancellationToken)
    {
        var empresaId = currentUser.EmpresaId
            ?? throw new UnauthorizedException("Usuário sem empresa associada.");

        // O filtro global já restringe à empresa; o Where explícito é defesa em profundidade.
        var chaves = await dbContext.ApiKeys
            .AsNoTracking()
            .Where(chave => chave.EmpresaId == empresaId)
            .OrderByDescending(chave => chave.CriadaEm)
            .ToListAsync(cancellationToken);

        return chaves.Select(ParaResponse).ToList();
    }

    public async Task<ApiKeyResponse> RevogarAsync(
        Guid id,
        CancellationToken cancellationToken)
    {
        var empresaId = currentUser.EmpresaId
            ?? throw new UnauthorizedException("Usuário sem empresa associada.");

        var apiKey = await dbContext.ApiKeys
            .FirstOrDefaultAsync(
                chave => chave.Id == id && chave.EmpresaId == empresaId,
                cancellationToken)
            ?? throw new NotFoundException("Chave de API não encontrada.");

        // Revogar de novo não muda nada nem gera outro registro de auditoria.
        if (apiKey.RevogadaEm is not null)
            return ParaResponse(apiKey);

        apiKey.RevogadaEm = timeProvider.GetUtcNow();

        await auditoriaService.RegistrarAsync(
            TipoEventoAuditoria.ApiKey,
            "Chave de API revogada",
            DescreverObjeto(apiKey),
            apiKey.Id,
            empresaId,
            cancellationToken);
        await dbContext.SaveChangesAsync(cancellationToken);

        logger.LogInformation(
            "Chave de API {ApiKeyId} ({Prefixo}) revogada na empresa {EmpresaId}.",
            apiKey.Id, apiKey.Prefixo, empresaId);

        return ParaResponse(apiKey);
    }

    public async Task<ApiKeyValidada?> ValidarAsync(
        string chave,
        CancellationToken cancellationToken)
    {
        if (!TentarExtrairPrefixo(chave, out var prefixo))
            return null;

        // Roda durante a autenticação, antes de existir empresa no contexto:
        // a busca ignora o filtro e localiza a chave só pelo prefixo.
        var encontrada = await dbContext.ApiKeys
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .AsNoTracking()
            .Where(item => item.Prefixo == prefixo)
            .Select(item => new
            {
                ApiKey = item,
                EmpresaAtiva = dbContext.Empresas
                    .Where(empresa => empresa.Id == item.EmpresaId)
                    .Select(empresa => empresa.Ativa)
                    .FirstOrDefault(),
                CriadorAtivo = dbContext.Users
                    .IgnoreQueryFilters(new[] { ApplicationDbContext.FiltroEmpresa })
                    .Where(usuario => usuario.Id == item.CriadaPorUsuarioId)
                    .Select(usuario => usuario.Ativo)
                    .FirstOrDefault()
            })
            .FirstOrDefaultAsync(cancellationToken);

        // O hash é comparado mesmo sem chave encontrada, para que o tempo de
        // resposta não revele se o prefixo existe.
        var hashConfere = HashConfere(chave, encontrada?.ApiKey.Hash);
        if (encontrada is null || !hashConfere)
            return null;

        var apiKey = encontrada.ApiKey;
        var agora = timeProvider.GetUtcNow();

        if (!PodeAutenticar(apiKey, encontrada.EmpresaAtiva, encontrada.CriadorAtivo, agora))
        {
            logger.LogInformation(
                "Chave de API {ApiKeyId} ({Prefixo}) recusada: revogada, expirada, empresa inativa ou criador inativo.",
                apiKey.Id, apiKey.Prefixo);
            return null;
        }

        if (DeveRegistrarUso(apiKey.UltimoUsoEm, agora))
            await RegistrarUsoAsync(apiKey.Id, agora, cancellationToken);

        return new ApiKeyValidada(
            apiKey.Id,
            apiKey.EmpresaId,
            apiKey.Nome,
            apiKey.Escopos.ToList(),
            apiKey.CriadaPorUsuarioId);
    }

    /// <summary>Gera uma chave nova no formato <c>isk_&lt;prefixo&gt;_&lt;segredo&gt;</c>.</summary>
    public static (string Chave, string Prefixo) GerarChave()
    {
        var prefixo = RandomNumberGenerator.GetString(AlfabetoPrefixo, ApiKey.TamanhoPrefixo);
        var segredo = Base64Url.EncodeToString(
            RandomNumberGenerator.GetBytes(TamanhoSegredoBytes));

        return ($"{Marcador}{prefixo}_{segredo}", prefixo);
    }

    /// <summary>
    /// Confere o formato da chave e devolve o prefixo. Não acessa o banco e
    /// recusa qualquer coisa fora do formato antes de uma consulta.
    /// </summary>
    public static bool TentarExtrairPrefixo(string? chave, out string prefixo)
    {
        prefixo = string.Empty;

        if (chave is null ||
            chave.Length != TamanhoChave ||
            !chave.StartsWith(Marcador, StringComparison.Ordinal) ||
            chave[Marcador.Length + ApiKey.TamanhoPrefixo] != '_')
        {
            return false;
        }

        var partePrefixo = chave.AsSpan(Marcador.Length, ApiKey.TamanhoPrefixo);
        foreach (var caractere in partePrefixo)
        {
            if (!AlfabetoPrefixo.Contains(caractere))
                return false;
        }

        var segredo = chave.AsSpan(Marcador.Length + ApiKey.TamanhoPrefixo + 1);
        if (!Base64Url.IsValid(segredo, out var tamanhoDecodificado) ||
            tamanhoDecodificado != TamanhoSegredoBytes)
        {
            return false;
        }

        prefixo = partePrefixo.ToString();
        return true;
    }

    /// <summary>SHA-256 em hexadecimal da chave completa (mesmo padrão do refresh token).</summary>
    public static string CalcularHash(string chave) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(chave)));

    /// <summary>
    /// Compara o hash da chave recebida com o guardado em tempo constante
    /// (<see cref="CryptographicOperations.FixedTimeEquals(ReadOnlySpan{byte}, ReadOnlySpan{byte})"/>). Sem hash guardado,
    /// compara com um valor fixo para gastar o mesmo tempo e devolve falso.
    /// </summary>
    public static bool HashConfere(string chave, string? hashArmazenado)
    {
        var recebido = SHA256.HashData(Encoding.UTF8.GetBytes(chave));

        Span<byte> esperado = stackalloc byte[SHA256.HashSizeInBytes];
        var hashValido = hashArmazenado is { Length: ApiKey.TamanhoHash } &&
            Convert.FromHexString(hashArmazenado, esperado, out _, out var escritos) ==
                System.Buffers.OperationStatus.Done &&
            escritos == SHA256.HashSizeInBytes;

        if (!hashValido)
            esperado.Clear();

        var iguais = CryptographicOperations.FixedTimeEquals(recebido, esperado);
        return hashValido && iguais;
    }

    /// <summary>
    /// Regras de uso: não revogada, dentro da validade, com a empresa ativa e
    /// com o usuário criador ainda ativo (desativar o usuário derruba as chaves dele).
    /// </summary>
    public static bool PodeAutenticar(ApiKey apiKey, bool empresaAtiva, bool criadorAtivo, DateTimeOffset agora)
    {
        ArgumentNullException.ThrowIfNull(apiKey);

        return apiKey.RevogadaEm is null &&
            (apiKey.ExpiraEm is null || apiKey.ExpiraEm > agora) &&
            empresaAtiva &&
            criadorAtivo;
    }

    /// <summary>Evita uma escrita por requisição: grava o uso no máximo uma vez por minuto.</summary>
    public static bool DeveRegistrarUso(DateTimeOffset? ultimoUsoEm, DateTimeOffset agora) =>
        ultimoUsoEm is null || agora - ultimoUsoEm.Value >= IntervaloRegistroUso;

    private async Task RegistrarUsoAsync(
        Guid apiKeyId,
        DateTimeOffset agora,
        CancellationToken cancellationToken)
    {
        var limite = agora - IntervaloRegistroUso;

        try
        {
            // A condição repetida no UPDATE impede que requisições simultâneas
            // gravem várias vezes dentro do mesmo minuto.
            await dbContext.ApiKeys
                .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
                .Where(item =>
                    item.Id == apiKeyId &&
                    (item.UltimoUsoEm == null || item.UltimoUsoEm <= limite))
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(item => item.UltimoUsoEm, agora),
                    cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Registrar o uso é informativo; uma falha aqui não derruba a requisição.
            logger.LogWarning(
                exception,
                "Não foi possível registrar o uso da chave de API {ApiKeyId}.",
                apiKeyId);
        }
    }

    private async Task<(string Chave, string Prefixo)> GerarChaveUnicaAsync(
        CancellationToken cancellationToken)
    {
        // 36^8 combinações tornam colisão rara, mas o índice é único: confere antes.
        for (var tentativa = 0; tentativa < TentativasPrefixoUnico; tentativa++)
        {
            var gerada = GerarChave();
            var emUso = await dbContext.ApiKeys
                .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
                .AnyAsync(item => item.Prefixo == gerada.Prefixo, cancellationToken);

            if (!emUso)
                return gerada;
        }

        throw new InvalidOperationException("Não foi possível gerar um prefixo único para a chave de API.");
    }

    private static string ValidarNome(string? nome)
    {
        if (string.IsNullOrWhiteSpace(nome))
            throw new BusinessException("O nome da chave é obrigatório.");

        var normalizado = nome.Trim();
        if (normalizado.Length > ApiKey.TamanhoMaximoNome)
        {
            throw new BusinessException(
                $"O nome da chave deve ter no máximo {ApiKey.TamanhoMaximoNome} caracteres.");
        }

        return normalizado;
    }

    /// <summary>
    /// Aceita só escopos conhecidos, sempre inclui leitura e devolve na ordem
    /// de <see cref="EscoposApiKey.Todos"/>.
    /// </summary>
    public static IReadOnlyList<string> NormalizarEscopos(IEnumerable<string>? escopos)
    {
        var informados = (escopos ?? [])
            .Select(escopo => escopo?.Trim() ?? string.Empty)
            .ToList();

        var invalidos = informados
            .Where(escopo => !EscoposApiKey.Todos.Contains(escopo, StringComparer.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (invalidos.Count > 0)
        {
            throw new BusinessException(
                $"Escopo inválido: {string.Join(", ", invalidos)}. " +
                $"Use: {string.Join(", ", EscoposApiKey.Todos)}.");
        }

        return EscoposApiKey.Todos
            .Where(escopo =>
                escopo == EscoposApiKey.Leitura ||
                informados.Contains(escopo, StringComparer.OrdinalIgnoreCase))
            .ToList();
    }

    private static string DescreverObjeto(ApiKey apiKey) =>
        $"{apiKey.Nome} ({Marcador}{apiKey.Prefixo})";

    private static ApiKeyResponse ParaResponse(ApiKey apiKey) =>
        new(
            apiKey.Id,
            apiKey.Nome,
            apiKey.Prefixo,
            apiKey.Escopos.ToList(),
            apiKey.CriadaEm,
            apiKey.CriadaPorUsuarioId,
            apiKey.ExpiraEm,
            apiKey.RevogadaEm,
            apiKey.UltimoUsoEm);
}
