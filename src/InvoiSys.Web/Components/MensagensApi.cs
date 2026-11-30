using System.Text.Json;
using InvoiSys.Application.Common.Responses;

namespace InvoiSys.Web.Components;

/// <summary>Extrai a mensagem de recusa que a API devolve no corpo da resposta.</summary>
internal static class MensagensApi
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public static string? Extrair(Refit.ApiException exception)
    {
        if (string.IsNullOrWhiteSpace(exception.Content))
            return null;

        try
        {
            return JsonSerializer.Deserialize<ApiResponse<JsonElement>>(exception.Content, JsonOptions)?.Mensagem;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
