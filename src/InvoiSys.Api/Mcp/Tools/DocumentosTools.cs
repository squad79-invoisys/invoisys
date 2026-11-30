using System.ComponentModel;
using InvoiSys.Application.Documentos;
using InvoiSys.Application.Documentos.Anexos;
using InvoiSys.Application.Documentos.ConsultarDocumento;
using InvoiSys.Application.Documentos.ListarDocumentos;
using ModelContextProtocol;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace InvoiSys.Api.Mcp.Tools;

[McpServerToolType]
public sealed class DocumentosTools(
    IListarDocumentosUseCase listarDocumentosUseCase,
    IConsultarDocumentoUseCase consultarDocumentoUseCase,
    IListarAnexosDocumentoUseCase listarAnexosDocumentoUseCase,
    IBaixarAnexoDocumentoUseCase baixarAnexoDocumentoUseCase)
{
    public const int LimiteConteudoTextual = 20_000;
    public const int LimiteAnexoEmbutido = 5 * 1024 * 1024;

    [McpServerTool(Name = "listar_documentos", ReadOnly = true)]
    [Description("Lista os documentos coletados da empresa, de forma paginada, com filtros opcionais. O conteúdo textual de cada item é truncado; use consultar_documento para ver um documento específico.")]
    public Task<string> ListarDocumentos(
        [Description("Texto para buscar no título ou na origem.")] string? busca = null,
        [Description("Tipo do documento, como informado pela fonte.")] string? tipo = null,
        [Description("Contexto da fonte (ex.: Fiscal, Tributário).")] string? contexto = null,
        [Description("Data de coleta inicial (ISO 8601).")] DateTimeOffset? dataInicio = null,
        [Description("Data de coleta final (ISO 8601).")] DateTimeOffset? dataFim = null,
        [Description("Número da página, a partir de 1.")] int pagina = 1,
        [Description("Itens por página.")] int tamanhoPagina = 20,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(async () =>
        {
            var resposta = await listarDocumentosUseCase.Execute(
                new ListarDocumentosRequest(pagina, tamanhoPagina, contexto, busca, tipo, dataInicio, dataFim),
                cancellationToken);

            // Evita respostas gigantes: a listagem leva só um trecho do conteúdo.
            return resposta with
            {
                Itens = resposta.Itens
                    .Select(documento => Truncar(documento).Documento)
                    .ToList()
            };
        });

    [McpServerTool(Name = "consultar_documento", ReadOnly = true)]
    [Description("Consulta um documento pelo id. O conteúdo textual é truncado em cerca de 20 mil caracteres; a flag conteudoTruncado indica quando isso ocorreu.")]
    public Task<string> ConsultarDocumento(
        [Description("Identificador (GUID) do documento.")] Guid id,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(async () =>
            Truncar(await consultarDocumentoUseCase.Execute(id, cancellationToken)));

    [McpServerTool(Name = "listar_anexos_documento", ReadOnly = true)]
    [Description("Lista os anexos (PDF, planilhas, imagens) de um documento. O id de cada anexo é usado em baixar_anexo.")]
    public Task<string> ListarAnexosDocumento(
        [Description("Identificador (GUID) do documento.")] Guid documentoId,
        CancellationToken cancellationToken = default) =>
        McpFerramenta.ExecutarAsync(() =>
            listarAnexosDocumentoUseCase.Execute(documentoId, cancellationToken));

    [McpServerTool(Name = "baixar_anexo", ReadOnly = true)]
    [Description("Baixa um anexo do documento. Até 5 MB, devolve o arquivo embutido (base64 com o tipo MIME); acima disso, devolve a URL relativa da API pública para o download.")]
    public async Task<CallToolResult> BaixarAnexo(
        [Description("Identificador (GUID) do documento.")] Guid documentoId,
        [Description("Id do anexo, obtido em listar_anexos_documento.")] string anexoId,
        CancellationToken cancellationToken = default)
    {
        var url = $"/api/v1/documentos/{documentoId}/anexos/{anexoId}/arquivo";

        try
        {
            await using var arquivo = await baixarAnexoDocumentoUseCase.Execute(
                documentoId, anexoId, cancellationToken);

            if (arquivo.Tamanho is > LimiteAnexoEmbutido)
                return Texto(TextoGrande(url, arquivo.NomeArquivo));

            var bytes = await LerLimitadoAsync(arquivo.Conteudo, cancellationToken);
            if (bytes is null)
                return Texto(TextoGrande(url, arquivo.NomeArquivo));

            return new CallToolResult
            {
                Content =
                [
                    new EmbeddedResourceBlock
                    {
                        Resource = BlobResourceContents.FromBytes(
                            bytes,
                            $"invoisys://documentos/{documentoId}/anexos/{anexoId}",
                            arquivo.TipoConteudo)
                    }
                ]
            };
        }
        catch (Exception exception) when (McpFerramenta.Traduzir(exception) is { } mcp)
        {
            throw mcp;
        }
    }

    private static string TextoGrande(string url, string nomeArquivo) =>
        $"O arquivo '{nomeArquivo}' excede 5 MB e não foi embutido. " +
        $"Baixe-o pela API pública (GET, com a mesma API Key): {url}";

    private static CallToolResult Texto(string texto) =>
        new() { Content = [new TextContentBlock { Text = texto }] };

    /// <summary>Lê até o limite; devolve nulo se o fluxo passar dele.</summary>
    private static async Task<byte[]?> LerLimitadoAsync(Stream fluxo, CancellationToken cancellationToken)
    {
        using var memoria = new MemoryStream();
        var buffer = new byte[81920];
        int lidos;
        while ((lidos = await fluxo.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (memoria.Length + lidos > LimiteAnexoEmbutido)
                return null;

            memoria.Write(buffer, 0, lidos);
        }

        return memoria.ToArray();
    }

    public static DocumentoConsultado Truncar(DocumentoResponse documento)
    {
        var conteudo = documento.ConteudoTextual;
        if (conteudo is null || conteudo.Length <= LimiteConteudoTextual)
            return new DocumentoConsultado(documento, false);

        return new DocumentoConsultado(
            documento with { ConteudoTextual = conteudo[..LimiteConteudoTextual] },
            true);
    }
}

/// <summary>Documento com o conteúdo possivelmente truncado e a flag correspondente.</summary>
public sealed record DocumentoConsultado(DocumentoResponse Documento, bool ConteudoTruncado);
