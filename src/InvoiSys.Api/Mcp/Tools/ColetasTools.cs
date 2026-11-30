using System.ComponentModel;
using InvoiSys.Application.Coletas.ConsultarColeta;
using InvoiSys.Application.Coletas.ExecutarColetaManual;
using InvoiSys.Application.Coletas.ListarColetas;
using InvoiSys.Application.Dashboard.ObterResumo;
using InvoiSys.Domain.Enums;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvoiSys.Api.Mcp.Tools;

[McpServerToolType]
public sealed class ColetasTools(
    IListarColetasUseCase listarColetasUseCase,
    IConsultarColetaUseCase consultarColetaUseCase,
    IExecutarColetaManualUseCase executarColetaManualUseCase,
    IObterResumoDashboardUseCase obterResumoDashboardUseCase,
    IHttpContextAccessor httpContextAccessor)
{
    [McpServerTool(Name = "listar_coletas", ReadOnly = true)]
    [Description("Lista o histórico de execuções de coleta da empresa, de forma paginada, com filtros opcionais.")]
    public Task<string> ListarColetas(
        [Description("Filtra pelas execuções de uma fonte (GUID).")] Guid? fonteId = null,
        [Description("Status da execução (ex.: Sucesso, Falha).")] string? status = null,
        [Description("Número da página, a partir de 1.")] int pagina = 1,
        [Description("Itens por página.")] int tamanhoPagina = 20,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() => listarColetasUseCase.Execute(
            new ListarColetasRequest(
                pagina,
                tamanhoPagina,
                fonteId,
                McpFerramenta.ParseEnum<StatusExecucaoColeta>(status, nameof(status))),
            cancellationToken));

    [McpServerTool(Name = "consultar_coleta", ReadOnly = true)]
    [Description("Consulta uma execução de coleta pelo id.")]
    public Task<string> ConsultarColeta(
        [Description("Identificador (GUID) da execução.")] Guid id,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() => consultarColetaUseCase.Execute(id, cancellationToken));

    [McpServerTool(Name = "resumo_plataforma", ReadOnly = true)]
    [Description("Resumo da operação: totais de fontes, coletas e documentos, além das execuções e documentos mais recentes.")]
    public Task<string> ResumoPlataforma(CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() => obterResumoDashboardUseCase.Execute(cancellationToken));

    [McpServerTool(Name = "executar_coleta", Destructive = false)]
    [Description("Executa imediatamente a coleta manual de uma fonte. Exige API Key com escopo de escrita.")]
    public Task<string> ExecutarColeta(
        [Description("Identificador (GUID) da fonte.")] Guid fonteId,
        CancellationToken cancellationToken = default)
    {
        McpFerramenta.ExigirEscrita(httpContextAccessor.HttpContext?.User);

        return McpFerramenta.ExecutarAsync(() =>
            executarColetaManualUseCase.ExecutarAsync(fonteId, cancellationToken));
    }
}
