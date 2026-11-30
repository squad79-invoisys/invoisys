using InvoiSys.Application.Common.Arquivos;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Fontes.Arquivo;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Fontes.ExportarFontes;

public sealed class ExportarFontesUseCase(
    IFonteRepository fonteRepository) : IExportarFontesUseCase
{
    public const int LimiteRegistros = 10_000;

    public async Task<ArquivoExportado> ExecutarAsync(
        ExportarFontesRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.IsDefined(request.Formato))
            throw new BusinessException("Formato inválido. Use json, xml ou csv.");

        var fontes = await fonteRepository.ListarParaExportacaoAsync(
            request.Tipo,
            request.Status,
            request.Contexto,
            request.Busca,
            LimiteRegistros,
            cancellationToken);

        var conteudo = EscritorFontesArquivo.Escrever(
            fontes.Select(FonteExportada.FromEntity).ToList(),
            request.Formato);

        var nomeArquivo = string.Format(
            "fontes-{0:yyyyMMdd-HHmmss}.{1}",
            DateTimeOffset.UtcNow,
            EscritorFontesArquivo.ExtensaoDe(request.Formato));

        return new ArquivoExportado(
            conteudo,
            nomeArquivo,
            EscritorFontesArquivo.ContentTypeDe(request.Formato));
    }
}
