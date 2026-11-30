namespace InvoiSys.Application.Common.Arquivos;

/// <summary>Arquivo pronto para download, com o nome e o tipo que o navegador recebe.</summary>
public sealed record ArquivoExportado(
    byte[] Conteudo,
    string NomeArquivo,
    string ContentType);
