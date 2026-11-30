using InvoiSys.Application.Common.Arquivos;

namespace InvoiSys.Application.Fontes.ExportarFontes;

public interface IExportarFontesUseCase
{
    Task<ArquivoExportado> ExecutarAsync(
        ExportarFontesRequest request,
        CancellationToken cancellationToken);
}
