using InvoiSys.Domain.Entities;

namespace InvoiSys.Application.Fontes.Arquivo;

/// <summary>
/// Uma fonte no arquivo exportado. Só os dados do cadastro: nada de identificador,
/// datas ou contadores, para que o arquivo possa ser importado em outro ambiente
/// sem edição.
/// </summary>
public sealed record FonteExportada(
    string Nome,
    string Url,
    string Tipo,
    int PeriodicidadeMinutos,
    string Contexto,
    string? SeletorConteudo)
{
    public static FonteExportada FromEntity(Fonte fonte) =>
        new(
            fonte.Nome,
            fonte.Url,
            fonte.Tipo.ToString(),
            fonte.PeriodicidadeMinutos,
            fonte.Contexto,
            string.IsNullOrWhiteSpace(fonte.SeletorConteudo) ? null : fonte.SeletorConteudo);
}
