using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.Infrastructure.Identity;

// Login, refresh e logout rodam antes de existir empresa no contexto, então
// as consultas de usuário daqui ignoram o filtro de empresa de propósito.
// O e-mail é único na plataforma inteira, e o token emitido carrega a
// empresa do próprio usuário.
internal sealed class AuthenticationService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    IJwtTokenService jwtTokenService) : IAuthenticationService
{
    private const string MensagemCredenciaisInvalidas =
        "E-mail ou senha inválidos.";

    private const string MensagemEmpresaInativa =
        "A empresa desta conta está inativa. Procure o administrador da plataforma.";

    private const string MensagemContaBloqueada =
        "Conta bloqueada temporariamente por excesso de tentativas. " +
        "Tente novamente mais tarde.";

    public async Task<Guid?> ObterEmpresaIdPorEmailAsync(
        string email,
        CancellationToken cancellationToken)
    {
        var emailNormalizado = userManager.NormalizeEmail(email.Trim());

        return await dbContext.Users
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .AsNoTracking()
            .Where(usuario => usuario.NormalizedEmail == emailNormalizado)
            .Select(usuario => (Guid?)usuario.EmpresaId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<AuthenticationResult> LoginAsync(
        string email,
        string senha,
        CancellationToken cancellationToken)
    {
        var emailNormalizado = userManager.NormalizeEmail(email);
        var usuario = await dbContext.Users
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .FirstOrDefaultAsync(
                item => item.NormalizedEmail == emailNormalizado,
                cancellationToken);

        if (usuario is null || !usuario.Ativo)
            throw new UnauthorizedException(MensagemCredenciaisInvalidas);

        if (await userManager.IsLockedOutAsync(usuario))
            throw new UnauthorizedException(MensagemContaBloqueada);

        if (!await userManager.CheckPasswordAsync(usuario, senha))
        {
            await userManager.AccessFailedAsync(usuario);

            if (await userManager.IsLockedOutAsync(usuario))
                throw new UnauthorizedException(MensagemContaBloqueada);

            throw new UnauthorizedException(MensagemCredenciaisInvalidas);
        }

        await userManager.ResetAccessFailedCountAsync(usuario);

        // Checado só depois da senha, para não revelar a quem não tem a
        // senha que o e-mail existe e de qual situação é a empresa.
        if (!await EmpresaAtivaAsync(usuario.EmpresaId, cancellationToken))
            throw new UnauthorizedException(MensagemEmpresaInativa);

        var perfis = await userManager.GetRolesAsync(usuario);
        var sessaoId = Guid.NewGuid();

        var (accessToken, accessExpiraEm) =
            jwtTokenService.CriarAccessToken(usuario, perfis, sessaoId);

        var (refreshToken, refreshHash, refreshExpiraEm) =
            jwtTokenService.CriarRefreshToken();

        dbContext.RefreshTokens.Add(new RefreshToken
        {
            SessionId = sessaoId,
            UserId = usuario.Id,
            TokenHash = refreshHash,
            ExpiraEm = refreshExpiraEm
        });

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthenticationResult(
            accessToken,
            accessExpiraEm,
            refreshToken,
            refreshExpiraEm,
            new AuthenticatedUser(
                usuario.Id,
                usuario.Nome,
                usuario.Email ?? string.Empty,
                perfis.ToList(),
                usuario.EmpresaId));
    }

    public async Task<AuthenticationResult> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            throw new UnauthorizedException("Refresh token inválido.");

        var hash = JwtTokenService.GerarHash(refreshToken);

        var sessao = await dbContext.RefreshTokens
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .Include(token => token.Usuario)
            .FirstOrDefaultAsync(
                token => token.TokenHash == hash,
                cancellationToken);

        if (sessao is null ||
            sessao.RevogadoEm is not null ||
            sessao.ExpiraEm <= DateTimeOffset.UtcNow ||
            !sessao.Usuario.Ativo ||
            !await EmpresaAtivaAsync(sessao.Usuario.EmpresaId, cancellationToken))
        {
            throw new UnauthorizedException("Sessão inválida ou expirada.");
        }

        var perfis = await userManager.GetRolesAsync(sessao.Usuario);

        var (novoAccessToken, accessExpiraEm) =
            jwtTokenService.CriarAccessToken(
                sessao.Usuario,
                perfis,
                sessao.SessionId);

        var (novoRefreshToken, novoHash, refreshExpiraEm) =
            jwtTokenService.CriarRefreshToken();

        sessao.TokenHash = novoHash;
        sessao.ExpiraEm = refreshExpiraEm;

        await dbContext.SaveChangesAsync(cancellationToken);

        return new AuthenticationResult(
            novoAccessToken,
            accessExpiraEm,
            novoRefreshToken,
            refreshExpiraEm,
            new AuthenticatedUser(
                sessao.Usuario.Id,
                sessao.Usuario.Nome,
                sessao.Usuario.Email ?? string.Empty,
                perfis.ToList(),
                sessao.Usuario.EmpresaId));
    }

    public async Task<SessaoEncerrada?> LogoutAsync(
        string refreshToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return null;

        var hash = JwtTokenService.GerarHash(refreshToken);

        var sessao = await dbContext.RefreshTokens
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .Include(token => token.Usuario)
            .FirstOrDefaultAsync(
                token => token.TokenHash == hash,
                cancellationToken);

        if (sessao is null || sessao.RevogadoEm is not null)
            return null;

        sessao.RevogadoEm = DateTimeOffset.UtcNow;
        await dbContext.SaveChangesAsync(cancellationToken);

        return new SessaoEncerrada(
            sessao.UserId,
            sessao.Usuario.Email ?? string.Empty,
            sessao.Usuario.EmpresaId);
    }

    private Task<bool> EmpresaAtivaAsync(
        Guid empresaId,
        CancellationToken cancellationToken) =>
        dbContext.Empresas
            .AsNoTracking()
            .AnyAsync(
                empresa => empresa.Id == empresaId && empresa.Ativa,
                cancellationToken);
}
