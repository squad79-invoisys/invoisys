namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Uma fonte lida de um arquivo, ainda sem conversão de tipos. Os campos ficam
/// como texto para que um valor inválido recuse só aquele item, e não o arquivo
/// inteiro.
/// </summary>
/// <param name="Posicao">
/// Onde o item está no arquivo: a linha, no CSV; a ordem na lista, no JSON e no XML.
/// </param>
/// <param name="ErroLeitura">
/// Preenchido quando o próprio item está malformado. Nesse caso os demais campos
/// não são usados.
/// </param>
public sealed record RegistroFonteArquivo(
    int Posicao,
    string Nome = "",
    string Url = "",
    string Tipo = "",
    string Periodicidade = "",
    string Contexto = "",
    string? SeletorConteudo = null,
    string? ErroLeitura = null)
{
    public static RegistroFonteArquivo ComErro(int posicao, string erro) =>
        new(posicao, ErroLeitura: erro);
}
