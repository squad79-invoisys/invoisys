namespace InvoiSys.Application.Fontes.ImportarFontes;

public sealed record ImportarFontesResponse(
    int TotalItens,
    int Cadastradas,
    IReadOnlyList<ItemRejeitado> Rejeitadas);

/// <param name="Posicao">
/// Onde o item está no arquivo: a linha, no CSV; a ordem na lista, no JSON e no XML.
/// </param>
public sealed record ItemRejeitado(int Posicao, string Motivo);
