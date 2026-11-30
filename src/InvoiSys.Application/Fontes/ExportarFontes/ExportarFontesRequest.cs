using InvoiSys.Application.Fontes.Arquivo;
using InvoiSys.Domain.Enums;

namespace InvoiSys.Application.Fontes.ExportarFontes;

/// <summary>
/// Filtros da exportação. São os mesmos da listagem, para que o arquivo traga
/// exatamente o que está na tela.
/// </summary>
public sealed record ExportarFontesRequest(
    FormatoArquivoFontes Formato = FormatoArquivoFontes.Json,
    TipoFonte? Tipo = null,
    StatusFonte? Status = null,
    string? Contexto = null,
    string? Busca = null);
