using System.Xml;
using System.Xml.Linq;
using InvoiSys.Application.Common.Exceptions;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Lê fontes de um XML no formato gerado pela exportação: um elemento "fontes"
/// com um "fonte" por item.
/// </summary>
internal static class FontesXmlArquivoReader
{
    public static IReadOnlyList<RegistroFonteArquivo> Ler(string texto)
    {
        var documento = Carregar(texto);
        var raiz = documento.Root
            ?? throw new BusinessException("O arquivo XML está vazio.");

        var itens = raiz.Elements()
            .Where(elemento => string.Equals(
                elemento.Name.LocalName,
                CamposFonteArquivo.ItemXml,
                StringComparison.OrdinalIgnoreCase))
            .ToList();

        if (itens.Count == 0 && raiz.Elements().Any())
            throw new BusinessException(
                $"O XML deve ter um elemento <{CamposFonteArquivo.ItemXml}> por fonte.");

        return itens
            .Select((item, indice) => Converter(item, indice + 1))
            .ToList();
    }

    private static XDocument Carregar(string texto)
    {
        // DTD proibida e resolvedor nulo: um arquivo enviado pelo usuário não pode
        // declarar entidades nem alcançar recursos externos (XXE).
        var configuracao = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            IgnoreWhitespace = true,
            IgnoreComments = true,
            IgnoreProcessingInstructions = true
        };

        try
        {
            using var leitorTexto = new StringReader(texto);
            using var leitor = XmlReader.Create(leitorTexto, configuracao);
            return XDocument.Load(leitor);
        }
        catch (XmlException excecao)
        {
            throw new BusinessException($"O arquivo XML é inválido: {excecao.Message}");
        }
    }

    private static RegistroFonteArquivo Converter(XElement item, int posicao) =>
        new(
            posicao,
            Texto(item, CamposFonteArquivo.Nome),
            Texto(item, CamposFonteArquivo.Url),
            Texto(item, CamposFonteArquivo.Tipo),
            Periodicidade(item),
            Texto(item, CamposFonteArquivo.Contexto),
            Texto(item, CamposFonteArquivo.SeletorConteudo));

    private static string Periodicidade(XElement item)
    {
        var valor = Texto(item, CamposFonteArquivo.PeriodicidadeLonga);
        return valor.Length > 0 ? valor : Texto(item, CamposFonteArquivo.Periodicidade);
    }

    /// <summary>Aceita o valor como elemento filho ou como atributo do item.</summary>
    private static string Texto(XElement item, string campo)
    {
        var filho = item.Elements().FirstOrDefault(elemento => string.Equals(
            elemento.Name.LocalName, campo, StringComparison.OrdinalIgnoreCase));

        if (filho is not null)
            return filho.Value;

        var atributo = item.Attributes().FirstOrDefault(a => string.Equals(
            a.Name.LocalName, campo, StringComparison.OrdinalIgnoreCase));

        return atributo?.Value ?? string.Empty;
    }
}
