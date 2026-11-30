using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using System.Xml;
using System.Xml.Linq;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>Serializa as fontes no formato pedido. O resultado é relido pelo importador.</summary>
public static class EscritorFontesArquivo
{
    private const char SeparadorCsv = ';';

    private static readonly JsonSerializerOptions OpcoesJson = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,

        // Mantém a acentuação legível no arquivo, sem abrir mão do escape de
        // caracteres sensíveis em HTML.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };

    public static string ContentTypeDe(FormatoArquivoFontes formato) => formato switch
    {
        FormatoArquivoFontes.Json => "application/json",
        FormatoArquivoFontes.Xml => "application/xml",
        _ => "text/csv"
    };

    public static string ExtensaoDe(FormatoArquivoFontes formato) => formato switch
    {
        FormatoArquivoFontes.Json => "json",
        FormatoArquivoFontes.Xml => "xml",
        _ => "csv"
    };

    public static byte[] Escrever(
        IReadOnlyList<FonteExportada> fontes,
        FormatoArquivoFontes formato) => formato switch
        {
            FormatoArquivoFontes.Json => SemBom(EscreverJson(fontes)),
            FormatoArquivoFontes.Xml => SemBom(EscreverXml(fontes)),

            // BOM só no CSV, para o Excel reconhecer a acentuação ao abrir.
            _ => ComBom(EscreverCsv(fontes))
        };

    private static string EscreverJson(IReadOnlyList<FonteExportada> fontes) =>
        JsonSerializer.Serialize(new { fontes }, OpcoesJson);

    private static string EscreverXml(IReadOnlyList<FonteExportada> fontes)
    {
        var documento = new XDocument(
            new XDeclaration("1.0", "utf-8", null),
            new XElement(
                CamposFonteArquivo.Raiz,
                fontes.Select(fonte => new XElement(
                    CamposFonteArquivo.ItemXml,
                    new XElement(CamposFonteArquivo.Nome, fonte.Nome),
                    new XElement(CamposFonteArquivo.Url, fonte.Url),
                    new XElement(CamposFonteArquivo.Tipo, fonte.Tipo),
                    new XElement(
                        CamposFonteArquivo.PeriodicidadeLonga,
                        fonte.PeriodicidadeMinutos.ToString(CultureInfo.InvariantCulture)),
                    new XElement(CamposFonteArquivo.Contexto, fonte.Contexto),
                    new XElement(
                        CamposFonteArquivo.SeletorConteudo,
                        fonte.SeletorConteudo ?? string.Empty)))));

        var texto = new StringBuilder();
        var configuracao = new XmlWriterSettings
        {
            Indent = true,
            Encoding = new UTF8Encoding(false),
            OmitXmlDeclaration = false
        };

        using (var escritor = XmlWriter.Create(texto, configuracao))
            documento.Save(escritor);

        return texto.ToString();
    }

    private static string EscreverCsv(IReadOnlyList<FonteExportada> fontes)
    {
        var csv = new StringBuilder();
        csv.AppendLine(string.Join(
            SeparadorCsv,
            CamposFonteArquivo.Nome,
            CamposFonteArquivo.Url,
            CamposFonteArquivo.Tipo,
            CamposFonteArquivo.Periodicidade,
            CamposFonteArquivo.Contexto,
            CamposFonteArquivo.SeletorConteudo));

        foreach (var fonte in fontes)
            csv.AppendLine(string.Join(
                SeparadorCsv,
                Escapar(fonte.Nome),
                Escapar(fonte.Url),
                Escapar(fonte.Tipo),
                fonte.PeriodicidadeMinutos.ToString(CultureInfo.InvariantCulture),
                Escapar(fonte.Contexto),
                Escapar(fonte.SeletorConteudo ?? string.Empty)));

        return csv.ToString();
    }

    private static string Escapar(string valor)
    {
        valor = FormulaCsv.Neutralizar(valor);

        if (valor.IndexOfAny([SeparadorCsv, '"', '\n', '\r']) < 0)
            return valor;

        return $"\"{valor.Replace("\"", "\"\"")}\"";
    }

    private static byte[] SemBom(string texto) => Encoding.UTF8.GetBytes(texto);

    private static byte[] ComBom(string texto) =>
        [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(texto)];
}
