namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Nomes dos campos no arquivo de fontes, compartilhados pelos três formatos.
/// A periodicidade aceita dois nomes porque o CSV já existia com o nome curto.
/// </summary>
public static class CamposFonteArquivo
{
    public const string Nome = "nome";
    public const string Url = "url";
    public const string Tipo = "tipo";
    public const string Periodicidade = "periodicidade";
    public const string PeriodicidadeLonga = "periodicidadeMinutos";
    public const string Contexto = "contexto";
    public const string SeletorConteudo = "seletorConteudo";

    /// <summary>Raiz do XML e nome da propriedade que agrupa a lista no JSON.</summary>
    public const string Raiz = "fontes";

    /// <summary>Elemento de cada fonte no XML.</summary>
    public const string ItemXml = "fonte";

    public static bool EhPeriodicidade(string campo) =>
        string.Equals(campo, Periodicidade, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(campo, PeriodicidadeLonga, StringComparison.OrdinalIgnoreCase);
}
