using InvoiSys.Application.Common.Exceptions;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Descobre o formato pelo conteúdo e entrega os registros ao caso de uso, que
/// não precisa saber de qual formato vieram.
/// </summary>
public static class LeitorFontesArquivo
{
    public static IReadOnlyList<RegistroFonteArquivo> Ler(string texto) =>
        DetectarFormato(texto) switch
        {
            FormatoArquivoFontes.Json => FontesJsonArquivoReader.Ler(texto),
            FormatoArquivoFontes.Xml => FontesXmlArquivoReader.Ler(texto),
            _ => FontesCsvArquivoReader.Ler(texto)
        };

    /// <summary>
    /// O formato vem do conteúdo, não da extensão: o arquivo chega por upload e
    /// o nome não é confiável.
    /// </summary>
    public static FormatoArquivoFontes DetectarFormato(string texto)
    {
        var primeiro = texto.SkipWhile(char.IsWhiteSpace).FirstOrDefault();

        return primeiro switch
        {
            '{' or '[' => FormatoArquivoFontes.Json,
            '<' => FormatoArquivoFontes.Xml,
            '\0' => throw new BusinessException("O arquivo está vazio."),
            _ => FormatoArquivoFontes.Csv
        };
    }
}
