using System.ComponentModel;
using InvoiSys.Application.Fontes.AlterarStatusFonte;
using InvoiSys.Application.Fontes.ConsultarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ListarFontes;
using InvoiSys.Domain.Enums;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol.Server;

namespace InvoiSys.Api.Mcp.Tools;

[McpServerToolType]
public sealed class FontesTools(
    IListarFontesUseCase listarFontesUseCase,
    IConsultarFonteUseCase consultarFonteUseCase,
    ICriarFonteUseCase criarFonteUseCase,
    IAlterarStatusFonteUseCase alterarStatusFonteUseCase,
    IHttpContextAccessor httpContextAccessor)
{
    [McpServerTool(Name = "listar_fontes", ReadOnly = true)]
    [Description("Lista as fontes de informação da empresa, de forma paginada, com filtros opcionais.")]
    public Task<string> ListarFontes(
        [Description("Tipo da fonte: Rss, Atom, WebHtml ou Pdf.")] string? tipo = null,
        [Description("Status da fonte (ex.: Ativa, Inativa).")] string? status = null,
        [Description("Contexto da fonte.")] string? contexto = null,
        [Description("Texto para buscar no nome ou na URL.")] string? busca = null,
        [Description("Número da página, a partir de 1.")] int pagina = 1,
        [Description("Itens por página.")] int tamanhoPagina = 20,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() => listarFontesUseCase.Execute(
            new ListarFontesRequest(
                pagina,
                tamanhoPagina,
                McpFerramenta.ParseEnum<TipoFonte>(tipo, nameof(tipo)),
                McpFerramenta.ParseEnum<StatusFonte>(status, nameof(status)),
                contexto,
                busca),
            cancellationToken));

    [McpServerTool(Name = "consultar_fonte", ReadOnly = true)]
    [Description("Consulta uma fonte pelo id.")]
    public Task<string> ConsultarFonte(
        [Description("Identificador (GUID) da fonte.")] Guid id,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() => consultarFonteUseCase.Execute(id, cancellationToken));

    [McpServerTool(Name = "criar_fonte", Destructive = false)]
    [Description("Cadastra uma nova fonte de informação para as coletas. Exige API Key com escopo de escrita.")]
    public Task<string> CriarFonte(
        [Description("Nome da fonte.")] string nome,
        [Description("URL da fonte.")] string url,
        [Description("Tipo da fonte: Rss, Atom, WebHtml ou Pdf.")] string tipo,
        [Description("Periodicidade da coleta automática, em minutos.")] int periodicidadeMinutos,
        [Description("Contexto da fonte (ex.: Fiscal).")] string contexto,
        [Description("Seletor CSS do conteúdo (opcional, para fontes WebHtml).")] string? seletorConteudo = null,
        CancellationToken cancellationToken = default)
    {
        McpFerramenta.ExigirEscrita(httpContextAccessor.HttpContext?.User);

        return McpFerramenta.ExecutarAsync(() => criarFonteUseCase.ExecutarAsync(
            new CriarFonteRequest(
                nome,
                url,
                McpFerramenta.ParseEnum<TipoFonte>(tipo, nameof(tipo))
                    ?? throw new ModelContextProtocol.McpException("Informe o tipo da fonte."),
                periodicidadeMinutos,
                contexto,
                seletorConteudo),
            cancellationToken));
    }

    [McpServerTool(Name = "alterar_status_fonte", Destructive = false, Idempotent = true)]
    [Description("Ativa ou desativa uma fonte. Exige API Key com escopo de escrita.")]
    public Task<string> AlterarStatusFonte(
        [Description("Identificador (GUID) da fonte.")] Guid id,
        [Description("true para ativar, false para desativar.")] bool ativa,
        CancellationToken cancellationToken = default)
    {
        McpFerramenta.ExigirEscrita(httpContextAccessor.HttpContext?.User);

        return McpFerramenta.ExecutarAsync(async () =>
        {
            await alterarStatusFonteUseCase.Execute(id, ativa, cancellationToken);
            return new { id, ativa, mensagem = ativa ? "Fonte ativada com sucesso." : "Fonte desativada com sucesso." };
        });
    }
}
