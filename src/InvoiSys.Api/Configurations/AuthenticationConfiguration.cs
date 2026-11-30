using System.Security.Claims;
using System.Text;
using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Infrastructure.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;

namespace InvoiSys.Api.Configurations;

public static class AuthenticationConfiguration
{
    public static IServiceCollection AddAuthenticationConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var jwt = configuration
            .GetSection(JwtOptions.SectionName)
            .Get<JwtOptions>()
            ?? throw new InvalidOperationException(
                "A configuração JWT não foi encontrada.");

        if (string.IsNullOrWhiteSpace(jwt.Key) || jwt.Key.Length < 64)
        {
            throw new InvalidOperationException(
                "Jwt:Key deve possuir no mínimo 64 caracteres.");
        }

        services
            .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwt.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwt.Audience,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(
                        Encoding.UTF8.GetBytes(jwt.Key)),
                    ClockSkew = TimeSpan.FromSeconds(30),
                    NameClaimType = ClaimTypes.Name,
                    RoleClaimType = ClaimTypes.Role
                };

                options.Events = new JwtBearerEvents
                {
                    // "Bearer isk_..." é chave de API (clientes MCP), não JWT:
                    // o JWT não tenta validar e deixa para o esquema ApiKey.
                    OnMessageReceived = context =>
                    {
                        var authorization = context.Request.Headers.Authorization.ToString();
                        if (authorization.StartsWith(
                                "Bearer " + ApiKeyAuthenticationHandler.PrefixoChave,
                                StringComparison.OrdinalIgnoreCase))
                        {
                            context.NoResult();
                        }

                        return Task.CompletedTask;
                    },
                    OnTokenValidated = async context =>
                    {
                        var userIdValue =
                            context.Principal?.FindFirstValue(
                                ClaimTypes.NameIdentifier);
                        var sessionIdValue =
                            context.Principal?.FindFirstValue("sid");

                        if (!Guid.TryParse(userIdValue, out var userId) ||
                            !Guid.TryParse(sessionIdValue, out var sessionId))
                        {
                            context.Fail("Token sem identificação de sessão.");
                            return;
                        }

                        var validator = context.HttpContext.RequestServices
                            .GetRequiredService<IAuthenticationSessionValidator>();

                        var valid = await validator.SessaoValidaAsync(
                            userId,
                            sessionId,
                            context.HttpContext.RequestAborted);

                        if (!valid)
                            context.Fail("Sessão revogada ou inválida.");
                    }
                };
            })
            .AddScheme<AuthenticationSchemeOptions, ApiKeyAuthenticationHandler>(
                PoliticasApiPublica.Esquema,
                configureOptions: null);

        // As policies da API pública aceitam só a chave de API: um JWT de
        // usuário não dá acesso a /api/v1 nem ao MCP, e a chave não dá acesso
        // às rotas internas (que usam o esquema padrão, JWT).
        services.AddAuthorizationBuilder()
            .AddPolicy(PoliticasApiPublica.Leitura, policy => policy
                .AddAuthenticationSchemes(PoliticasApiPublica.Esquema)
                .RequireAuthenticatedUser()
                .RequireClaim(InvoiSysClaims.ApiKeyId)
                .RequireClaim(InvoiSysClaims.EmpresaId)
                .RequireClaim(InvoiSysClaims.Scope, InvoiSysClaims.EscopoLeitura))
            .AddPolicy(PoliticasApiPublica.Escrita, policy => policy
                .AddAuthenticationSchemes(PoliticasApiPublica.Esquema)
                .RequireAuthenticatedUser()
                .RequireClaim(InvoiSysClaims.ApiKeyId)
                .RequireClaim(InvoiSysClaims.EmpresaId)
                .RequireClaim(InvoiSysClaims.Scope, InvoiSysClaims.EscopoEscrita));

        return services;
    }
}
