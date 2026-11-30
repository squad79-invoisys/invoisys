namespace InvoiSys.Application.ApiKeys;

/// <summary>
/// Resultado de uma validação bem-sucedida. Vira as claims do principal da
/// requisição autenticada por chave.
/// </summary>
/// <param name="CriadaPorUsuarioId">Usuário que criou a chave; as ações feitas com ela são atribuídas a ele.</param>
public sealed record ApiKeyValidada(
    Guid Id,
    Guid EmpresaId,
    string Nome,
    IReadOnlyList<string> Escopos,
    Guid CriadaPorUsuarioId);
