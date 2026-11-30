namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Planilhas interpretam como fórmula o campo que começa com certos caracteres.
/// A exportação prefixa esses campos com apóstrofo e a importação o remove, de
/// modo que o arquivo volte igual ao que saiu.
/// </summary>
internal static class FormulaCsv
{
    private const char Marca = '\'';
    private const string Gatilhos = "=+-@\t\r";

    public static string Neutralizar(string valor) =>
        valor.Length > 0 && Gatilhos.Contains(valor[0])
            ? Marca + valor
            : valor;

    public static string Restaurar(string valor) =>
        valor.Length > 1 && valor[0] == Marca && Gatilhos.Contains(valor[1])
            ? valor[1..]
            : valor;
}
