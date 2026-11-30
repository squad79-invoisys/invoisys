using InvoiSys.Application.Fontes;
using InvoiSys.Application.Fontes.Arquivo;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ImportarFontes;
using InvoiSys.Application.Fontes.ObterResumo;
using InvoiSys.Domain.Enums;
using Refit;
using Responses = InvoiSys.Application.Common.Responses;

namespace InvoiSys.Web.Clients;

public interface IFontesClient
{
    [Get("/api/fontes/resumo")]
    Task<Responses.ApiResponse<ResumoFontesResponse>> ObterResumoAsync(
        CancellationToken cancellationToken = default);

    [Get("/api/fontes")]
    Task<Responses.ApiResponse<Responses.PagedResponse<FonteResponse>>> ListarAsync(
        [Query] int pagina = 1,
        [Query] int tamanhoPagina = 50,
        [Query] string? contexto = null,
        CancellationToken cancellationToken = default);

    [Post("/api/fontes")]
    Task<Responses.ApiResponse<FonteResponse>> CriarAsync(
        [Body] CriarFonteRequest request,
        CancellationToken cancellationToken = default);

    [Put("/api/fontes/{id}")]
    Task<Responses.ApiResponse<FonteResponse>> AtualizarAsync(
        Guid id,
        [Body] AtualizarFonteRequest request,
        CancellationToken cancellationToken = default);

    [Patch("/api/fontes/{id}/ativar")]
    Task<Responses.ApiResponse<object>> AtivarAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    [Patch("/api/fontes/{id}/desativar")]
    Task<Responses.ApiResponse<object>> DesativarAsync(
        Guid id,
        CancellationToken cancellationToken = default);

    [Get("/api/fontes/exportar")]
    Task<HttpResponseMessage> ExportarAsync(
        [Query] FormatoArquivoFontes formato,
        [Query] TipoFonte? tipo = null,
        [Query] StatusFonte? status = null,
        [Query] string? contexto = null,
        [Query] string? busca = null,
        CancellationToken cancellationToken = default);

    [Multipart]
    [Post("/api/fontes/importar")]
    Task<Responses.ApiResponse<ImportarFontesResponse>> ImportarAsync(
        [AliasAs("arquivo")] StreamPart arquivo,
        CancellationToken cancellationToken = default);
}
