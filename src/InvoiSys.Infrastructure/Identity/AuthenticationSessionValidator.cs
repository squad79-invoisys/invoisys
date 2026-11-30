using InvoiSys.Application.Common.Authentication;
using InvoiSys.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.Infrastructure.Identity;

internal sealed class AuthenticationSessionValidator(
    ApplicationDbContext dbContext) : IAuthenticationSessionValidator
{
    // Roda durante a validação do JWT, antes de o principal (e a empresa) entrar
    // no HttpContext. A busca é pelo par usuário + sessão do próprio token.
    public Task<bool> SessaoValidaAsync(
        Guid usuarioId,
        Guid sessaoId,
        CancellationToken cancellationToken) =>
        dbContext.RefreshTokens
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .AsNoTracking()
            .AnyAsync(
                token =>
                    token.UserId == usuarioId &&
                    token.SessionId == sessaoId &&
                    token.RevogadoEm == null &&
                    token.ExpiraEm > DateTimeOffset.UtcNow &&
                    token.Usuario.Ativo &&
                    dbContext.Empresas.Any(empresa =>
                        empresa.Id == token.Usuario.EmpresaId && empresa.Ativa),
                cancellationToken);
}
