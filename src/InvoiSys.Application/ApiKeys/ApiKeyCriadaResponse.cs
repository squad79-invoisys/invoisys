namespace InvoiSys.Application.ApiKeys;

/// <summary>Resposta da criação de uma chave.</summary>
/// <param name="Chave">Chave completa em texto. Aparece só nesta resposta e não pode ser recuperada depois.</param>
public sealed record ApiKeyCriadaResponse(
    ApiKeyResponse ApiKey,
    string Chave);
