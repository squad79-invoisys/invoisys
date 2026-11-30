using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace InvoiSys.IntegrationTests.Support;

/// <summary>Cliente JSON-RPC mínimo para o endpoint /mcp (resposta JSON ou SSE).</summary>
public sealed class McpTestClient(HttpClient http, string? chave)
{
    private int _id;

    public async Task<HttpResponseMessage> EnviarAsync(
        object mensagem,
        CancellationToken cancellationToken,
        string? origin = null)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(mensagem),
                Encoding.UTF8,
                "application/json")
        };

        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("text/event-stream"));

        if (!string.IsNullOrEmpty(chave))
            request.Headers.Add("X-Api-Key", chave);

        if (origin is not null)
            request.Headers.Add("Origin", origin);

        return await http.SendAsync(request, cancellationToken);
    }

    public Task<HttpResponseMessage> RequisitarAsync(
        string metodo,
        object? parametros,
        CancellationToken cancellationToken,
        string? origin = null) =>
        EnviarAsync(
            new
            {
                jsonrpc = "2.0",
                id = Interlocked.Increment(ref _id),
                method = metodo,
                @params = parametros ?? new { }
            },
            cancellationToken,
            origin);

    public async Task<JsonElement> RequisitarJsonAsync(
        string metodo,
        object? parametros,
        CancellationToken cancellationToken)
    {
        using var response = await RequisitarAsync(metodo, parametros, cancellationToken);
        await response.GarantirSucessoAsync(cancellationToken);

        return await LerJsonRpcAsync(response, cancellationToken);
    }

    public Task<JsonElement> InicializarAsync(CancellationToken cancellationToken) =>
        RequisitarJsonAsync(
            "initialize",
            new
            {
                protocolVersion = "2025-06-18",
                capabilities = new { },
                clientInfo = new { name = "invoisys-tests", version = "1.0" }
            },
            cancellationToken);

    public Task<JsonElement> ChamarFerramentaAsync(
        string nome,
        object argumentos,
        CancellationToken cancellationToken) =>
        RequisitarJsonAsync(
            "tools/call",
            new { name = nome, arguments = argumentos },
            cancellationToken);

    /// <summary>Lê a mensagem JSON-RPC, seja application/json ou SSE (linhas data:).</summary>
    public static async Task<JsonElement> LerJsonRpcAsync(
        HttpResponseMessage response,
        CancellationToken cancellationToken)
    {
        var corpo = await response.Content.ReadAsStringAsync(cancellationToken);
        var json = response.Content.Headers.ContentType?.MediaType == "text/event-stream"
            ? string.Join(
                "\n",
                corpo.Split('\n')
                    .Select(linha => linha.TrimEnd('\r'))
                    .Where(linha => linha.StartsWith("data:", StringComparison.Ordinal))
                    .Select(linha => linha["data:".Length..].Trim())
                    .Where(linha => linha.Length > 0))
            : corpo;

        using var documento = JsonDocument.Parse(json);
        return documento.RootElement.Clone();
    }

    /// <summary>Texto do primeiro item de conteúdo de um resultado tools/call.</summary>
    public static string TextoDoResultado(JsonElement mensagem) =>
        mensagem.GetProperty("result").GetProperty("content")[0]
            .GetProperty("text").GetString() ?? string.Empty;
}
