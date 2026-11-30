using Microsoft.AspNetCore.Builder;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace InvoiSys.Api.Configurations;

public static class SwaggerConfiguration
{
    public const string DocumentoPublico = "publica-v1";
    public const string DocumentoInterno = "interna";
    public const string GrupoPublico = "publica";

    private const string EsquemaApiKey = "ApiKey";
    private const string EsquemaBearer = "Bearer";

    /// <summary>
    /// Registra o documento público em todos os ambientes. O documento interno
    /// só existe em Development: fora dele <c>/swagger/interna/swagger.json</c>
    /// responde 404, sem expor o mapa das rotas administrativas.
    /// </summary>
    public static IServiceCollection AddSwaggerConfiguration(
        this IServiceCollection services,
        IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);

        var desenvolvimento = environment.IsDevelopment();

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.EnableAnnotations();

            options.SwaggerDoc(DocumentoPublico, new OpenApiInfo
            {
                Title = "InvoiSys API Pública",
                Version = "v1",
                Description = DescricaoApiPublica
            });

            if (desenvolvimento)
            {
                options.SwaggerDoc(DocumentoInterno, new OpenApiInfo
                {
                    Title = "InvoiSys API",
                    Version = "v1",
                    Description = "API interna da plataforma de descoberta, coleta e centralização de informações."
                });
            }

            options.DocInclusionPredicate((documento, api) =>
            {
                var publica = string.Equals(
                    api.GroupName, GrupoPublico, StringComparison.OrdinalIgnoreCase);

                return documento == DocumentoPublico ? publica : !publica;
            });

            options.AddSecurityDefinition(EsquemaBearer, new OpenApiSecurityScheme
            {
                Name = "Authorization",
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                In = ParameterLocation.Header,
                Description = "Informe o access token JWT."
            });

            options.AddSecurityDefinition(EsquemaApiKey, new OpenApiSecurityScheme
            {
                Name = "X-Api-Key",
                Type = SecuritySchemeType.ApiKey,
                In = ParameterLocation.Header,
                Description = "Chave de API no formato `isk_...`. Também é aceita em `Authorization: Bearer isk_...`."
            });

            options.DocumentFilter<EsquemaPorDocumentoFilter>();
        });

        return services;
    }

    /// <summary>
    /// Publica o Swagger UI em <c>/swagger</c>. Em Development mostra os dois documentos;
    /// nos demais ambientes só a API pública, e apenas se
    /// <c>ApiPublica:DocumentacaoHabilitada</c> estiver ligado (padrão: true).
    /// </summary>
    public static WebApplication UseSwaggerConfiguration(this WebApplication app)
    {
        var desenvolvimento = app.Environment.IsDevelopment();
        var habilitada = app.Configuration.GetValue("ApiPublica:DocumentacaoHabilitada", true);

        if (!desenvolvimento && !habilitada)
        {
            return app;
        }

        app.UseSwagger();
        app.UseSwaggerUI(options =>
        {
            options.RoutePrefix = "swagger";
            options.DocumentTitle = "InvoiSys API";
            options.SwaggerEndpoint($"/swagger/{DocumentoPublico}/swagger.json", "API Pública v1");

            if (desenvolvimento)
            {
                options.SwaggerEndpoint($"/swagger/{DocumentoInterno}/swagger.json", "API Interna v1");
            }
        });

        return app;
    }

    /// <summary>
    /// Cada documento mostra só o esquema de segurança que ele usa:
    /// API Key na pública, Bearer JWT na interna.
    /// </summary>
    private sealed class EsquemaPorDocumentoFilter : IDocumentFilter
    {
        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            var publica = context.DocumentName == DocumentoPublico;
            var usado = publica ? EsquemaApiKey : EsquemaBearer;
            var descartado = publica ? EsquemaBearer : EsquemaApiKey;

            swaggerDoc.Components?.SecuritySchemes?.Remove(descartado);

            swaggerDoc.Security ??= [];
            swaggerDoc.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(usado, swaggerDoc)] = []
            });
        }
    }

    private const string DescricaoApiPublica = """
        API pública do InvoiSys para consultar documentos, fontes e coletas da sua empresa
        e, com o escopo de escrita, cadastrar fontes e disparar coletas.

        ## Como obter a chave

        Um usuário **Administrador** da empresa gera a chave em **Configurações > Chaves de API**.
        O valor completo (`isk_...`) é mostrado **uma única vez**, na criação. Guarde-o em local seguro.

        ## Autenticação

        Envie a chave em todas as requisições, em um dos formatos:

        - `X-Api-Key: isk_...`
        - `Authorization: Bearer isk_...`

        ## Escopos

        - `leitura`: todos os endpoints `GET`.
        - `escrita`: criar e alterar fontes e disparar coletas (inclui o que a leitura permite).

        Sem o escopo necessário a resposta é `403`. Chave inválida, revogada ou expirada responde `401`.

        ## Limite de requisições

        **120 requisições por minuto por chave.** Ao exceder, a API responde `429 Too Many Requests`
        com o cabeçalho `Retry-After`.

        ## Formato das respostas

        Todas as respostas seguem o envelope `ApiResponse<T>` (`sucesso`, `mensagem`, `dados`).

        ## Isolamento por empresa

        A chave pertence a uma empresa e só enxerga os dados dela. Um identificador de outra empresa
        responde `404`, como se não existisse.

        ## MCP

        O mesmo conjunto de dados está disponível como servidor MCP (Streamable HTTP) em `/mcp`,
        com a mesma chave. Exemplo no Claude Code:

        ```
        claude mcp add --transport http invoisys https://apiinvoisys.rg3code.tech/mcp --header "Authorization: Bearer isk_..."
        ```
        """;
}
