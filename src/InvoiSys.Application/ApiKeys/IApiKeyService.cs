namespace InvoiSys.Application.ApiKeys;

/// <summary>
/// Gerencia as chaves de API da empresa do usuário autenticado e valida as
/// chaves recebidas pela API pública e pelo MCP.
/// </summary>
public interface IApiKeyService
{
    /// <summary>
    /// Cria uma chave para a empresa do usuário autenticado. O texto da chave só
    /// é devolvido aqui; depois disso fica guardado apenas o hash.
    /// </summary>
    Task<ApiKeyCriadaResponse> CriarAsync(
        CriarApiKeyRequest request,
        CancellationToken cancellationToken);

    /// <summary>Lista as chaves da empresa do usuário autenticado, sem o segredo.</summary>
    Task<IReadOnlyList<ApiKeyResponse>> ListarAsync(CancellationToken cancellationToken);

    /// <summary>Revoga uma chave da empresa do usuário autenticado.</summary>
    Task<ApiKeyResponse> RevogarAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>
    /// Valida a chave em texto recebida numa requisição. Roda sem empresa no
    /// contexto. Devolve nulo quando a chave não existe, foi revogada, expirou
    /// ou a empresa está inativa.
    /// </summary>
    Task<ApiKeyValidada?> ValidarAsync(string chave, CancellationToken cancellationToken);
}
