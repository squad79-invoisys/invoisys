using System.Text.Json;
using InvoiSys.Application.Common.Exceptions;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Lê fontes de um JSON. Aceita tanto um vetor na raiz quanto um objeto com a
/// propriedade "fontes", que é o formato gerado pela exportação.
/// </summary>
internal static class FontesJsonArquivoReader
{
    public static IReadOnlyList<RegistroFonteArquivo> Ler(string texto)
    {
        JsonDocument documento;
        try
        {
            documento = JsonDocument.Parse(texto);
        }
        catch (JsonException excecao)
        {
            throw new BusinessException($"O arquivo JSON é inválido: {excecao.Message}");
        }

        using (documento)
        {
            var itens = LocalizarLista(documento.RootElement);

            return itens
                .Select((item, indice) => Converter(item, indice + 1))
                .ToList();
        }
    }

    private static JsonElement.ArrayEnumerator LocalizarLista(JsonElement raiz)
    {
        if (raiz.ValueKind == JsonValueKind.Array)
            return raiz.EnumerateArray();

        if (raiz.ValueKind == JsonValueKind.Object &&
            TentarObter(raiz, CamposFonteArquivo.Raiz, out var lista) &&
            lista.ValueKind == JsonValueKind.Array)
            return lista.EnumerateArray();

        throw new BusinessException(
            "O JSON deve ter uma lista de fontes na raiz ou na propriedade \"fontes\".");
    }

    private static RegistroFonteArquivo Converter(JsonElement item, int posicao)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return RegistroFonteArquivo.ComErro(posicao, "O item não é um objeto JSON.");

        return new RegistroFonteArquivo(
            posicao,
            Texto(item, CamposFonteArquivo.Nome),
            Texto(item, CamposFonteArquivo.Url),
            Texto(item, CamposFonteArquivo.Tipo),
            Periodicidade(item),
            Texto(item, CamposFonteArquivo.Contexto),
            Texto(item, CamposFonteArquivo.SeletorConteudo));
    }

    private static string Periodicidade(JsonElement item)
    {
        var valor = Texto(item, CamposFonteArquivo.PeriodicidadeLonga);
        return valor.Length > 0 ? valor : Texto(item, CamposFonteArquivo.Periodicidade);
    }

    /// <summary>
    /// Devolve o valor como texto. Número vira o texto do número, para que a
    /// periodicidade possa vir das duas formas no arquivo.
    /// </summary>
    private static string Texto(JsonElement item, string propriedade)
    {
        if (!TentarObter(item, propriedade, out var valor))
            return string.Empty;

        return valor.ValueKind switch
        {
            JsonValueKind.String => valor.GetString() ?? string.Empty,
            JsonValueKind.Number => valor.GetRawText(),
            JsonValueKind.True or JsonValueKind.False => valor.GetRawText(),
            _ => string.Empty
        };
    }

    private static bool TentarObter(JsonElement objeto, string propriedade, out JsonElement valor)
    {
        if (objeto.TryGetProperty(propriedade, out valor))
            return true;

        foreach (var item in objeto.EnumerateObject())
        {
            if (!string.Equals(item.Name, propriedade, StringComparison.OrdinalIgnoreCase))
                continue;

            valor = item.Value;
            return true;
        }

        valor = default;
        return false;
    }
}
