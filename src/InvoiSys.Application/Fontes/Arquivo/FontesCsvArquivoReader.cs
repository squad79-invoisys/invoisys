using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Fontes.ImportarFontes;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Converte o CSV lido por <see cref="FontesCsvReader"/> em registros de fonte,
/// mapeando as colunas pelo cabeçalho. Colunas desconhecidas são ignoradas.
/// </summary>
internal static class FontesCsvArquivoReader
{
    private static readonly string[] ColunasObrigatorias =
        [CamposFonteArquivo.Nome, CamposFonteArquivo.Url, CamposFonteArquivo.Tipo,
         CamposFonteArquivo.Periodicidade];

    public static IReadOnlyList<RegistroFonteArquivo> Ler(string texto)
    {
        var conteudo = FontesCsvReader.Ler(texto);
        var indices = MapearColunas(conteudo.Cabecalho);
        var totalColunas = conteudo.Cabecalho.Count;

        return conteudo.Registros
            .Select(registro => Converter(registro, indices, totalColunas))
            .ToList();
    }

    private static RegistroFonteArquivo Converter(
        RegistroCsv registro,
        Dictionary<string, int> indices,
        int totalColunas)
    {
        if (registro.Campos.Count != totalColunas)
            return RegistroFonteArquivo.ComErro(
                registro.Linha,
                $"A linha tem {registro.Campos.Count} colunas, mas o cabeçalho tem {totalColunas}.");

        return new RegistroFonteArquivo(
            registro.Linha,
            Campo(registro, indices, CamposFonteArquivo.Nome),
            Campo(registro, indices, CamposFonteArquivo.Url),
            Campo(registro, indices, CamposFonteArquivo.Tipo),
            Campo(registro, indices, CamposFonteArquivo.Periodicidade),
            Campo(registro, indices, CamposFonteArquivo.Contexto),
            Campo(registro, indices, CamposFonteArquivo.SeletorConteudo));
    }

    private static string Campo(
        RegistroCsv registro,
        Dictionary<string, int> indices,
        string coluna) =>
        indices.TryGetValue(coluna, out var indice)
            ? FormulaCsv.Restaurar(registro.Campos[indice])
            : string.Empty;

    private static Dictionary<string, int> MapearColunas(IReadOnlyList<string> cabecalho)
    {
        var indices = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        for (var i = 0; i < cabecalho.Count; i++)
        {
            // A periodicidade aceita o nome curto e o longo; guarda sempre sob o curto.
            var coluna = CamposFonteArquivo.EhPeriodicidade(cabecalho[i])
                ? CamposFonteArquivo.Periodicidade
                : cabecalho[i];

            if (!Conhecida(coluna))
                continue;

            if (!indices.TryAdd(coluna, i))
                throw new BusinessException(
                    $"A coluna '{coluna.ToLowerInvariant()}' aparece mais de uma vez no cabeçalho.");
        }

        var ausentes = ColunasObrigatorias.Where(c => !indices.ContainsKey(c)).ToList();
        if (ausentes.Count > 0)
            throw new BusinessException(
                $"Colunas obrigatórias ausentes: {string.Join(", ", ausentes)}.");

        return indices;
    }

    private static bool Conhecida(string coluna) =>
        ColunasObrigatorias.Contains(coluna, StringComparer.OrdinalIgnoreCase) ||
        string.Equals(coluna, CamposFonteArquivo.Contexto, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(coluna, CamposFonteArquivo.SeletorConteudo, StringComparison.OrdinalIgnoreCase);
}
