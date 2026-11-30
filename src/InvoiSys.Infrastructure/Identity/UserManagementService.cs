using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Infrastructure.Data;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.Infrastructure.Identity;

internal sealed class UserManagementService(
    UserManager<ApplicationUser> userManager,
    ApplicationDbContext dbContext,
    ITenantContext tenant,
    ICurrentUser currentUser) : IUserManagementService
{
    public Task<UserSummary> CriarAsync(
        string nome,
        string email,
        string senha,
        string perfil,
        CancellationToken cancellationToken)
    {
        var empresaId = tenant.EmpresaId
            ?? throw new UnauthorizedException("Usuário sem empresa associada.");

        return CriarNaEmpresaAsync(empresaId, nome, email, senha, perfil, cancellationToken);
    }

    public async Task<UserSummary> CriarNaEmpresaAsync(
        Guid empresaId,
        string nome,
        string email,
        string senha,
        string perfil,
        CancellationToken cancellationToken)
    {
        if (empresaId == Guid.Empty)
            throw new BusinessException("A empresa do usuário é obrigatória.");

        // O e-mail é o login e vale para a plataforma inteira; o filtro de
        // empresa esconderia um usuário de outra empresa com o mesmo e-mail.
        var emailNormalizado = userManager.NormalizeEmail(email.Trim());
        var existente = await dbContext.Users
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .AnyAsync(
                usuario => usuario.NormalizedEmail == emailNormalizado,
                cancellationToken);
        if (existente)
            throw new ConflictException("Já existe um usuário com este e-mail.");

        var perfilNormalizado = RoleNames.DeEmpresa.FirstOrDefault(
            item => string.Equals(
                item,
                perfil,
                StringComparison.OrdinalIgnoreCase));

        if (perfilNormalizado is null)
            throw new BusinessException("Perfil inválido.");

        var usuario = new ApplicationUser
        {
            Id = Guid.NewGuid(),
            Nome = nome.Trim(),
            UserName = email.Trim(),
            Email = email.Trim(),
            EmailConfirmed = true,
            Ativo = true,
            EmpresaId = empresaId
        };

        var result = await userManager.CreateAsync(usuario, senha);

        if (!result.Succeeded)
            throw new BusinessException(JuntarErros(result));

        var roleResult = await userManager.AddToRoleAsync(
            usuario,
            perfilNormalizado);

        if (!roleResult.Succeeded)
            throw new BusinessException(JuntarErros(roleResult));

        return new UserSummary(
            usuario.Id,
            usuario.Nome,
            usuario.Email ?? string.Empty,
            usuario.Ativo,
            [perfilNormalizado]);
    }

    public async Task<IReadOnlyList<UserSummary>> ListarAsync(
        CancellationToken cancellationToken)
    {
        var usuarios = await userManager.Users
            .AsNoTracking()
            .OrderBy(usuario => usuario.Nome)
            .ToListAsync(cancellationToken);

        var response = new List<UserSummary>(usuarios.Count);

        foreach (var usuario in usuarios)
        {
            var perfis = await userManager.GetRolesAsync(usuario);
            response.Add(new UserSummary(
                usuario.Id,
                usuario.Nome,
                usuario.Email ?? string.Empty,
                usuario.Ativo,
                perfis.ToList()));
        }

        return response;
    }

    public async Task<UserSummary> DefinirStatusAsync(
        Guid usuarioId,
        bool ativo,
        CancellationToken cancellationToken)
    {
        var usuario = await ObterUsuarioGerenciavelAsync(usuarioId, cancellationToken);

        usuario.Ativo = ativo;

        var result = await userManager.UpdateAsync(usuario);

        if (!result.Succeeded)
            throw new BusinessException(JuntarErros(result));

        if (!ativo)
            await RevogarSessoesAsync(usuario.Id, cancellationToken);

        return await CriarResumoAsync(usuario);
    }

    public async Task<UserSummary> RedefinirSenhaAsync(
        Guid usuarioId,
        string novaSenha,
        CancellationToken cancellationToken)
    {
        var usuario = await ObterUsuarioGerenciavelAsync(usuarioId, cancellationToken);

        var token = await userManager.GeneratePasswordResetTokenAsync(usuario);
        var result = await userManager.ResetPasswordAsync(
            usuario,
            token,
            novaSenha);

        if (!result.Succeeded)
            throw new BusinessException(JuntarErros(result));

        await RevogarSessoesAsync(usuario.Id, cancellationToken);

        return await CriarResumoAsync(usuario);
    }

    public async Task<UserSummary> AlterarPropriaSenhaAsync(
        Guid usuarioId,
        string senhaAtual,
        string novaSenha,
        Guid? sessaoAtualId,
        CancellationToken cancellationToken)
    {
        var usuario = await userManager.FindByIdAsync(usuarioId.ToString())
            ?? throw new NotFoundException("Usuário não encontrado.");

        var result = await userManager.ChangePasswordAsync(
            usuario,
            senhaAtual,
            novaSenha);

        if (!result.Succeeded)
        {
            if (result.Errors.Any(error => error.Code == nameof(IdentityErrorDescriber.PasswordMismatch)))
                throw new BusinessException("A senha atual está incorreta.");

            throw new BusinessException(JuntarErros(result));
        }

        await RevogarSessoesAsync(usuario.Id, cancellationToken, manterSessaoId: sessaoAtualId);

        return await CriarResumoAsync(usuario);
    }

    public async Task RevogarSessoesDaEmpresaAsync(
        Guid empresaId,
        CancellationToken cancellationToken)
    {
        // O administrador da plataforma está em outra empresa: o filtro
        // global esconderia os tokens dos usuários da empresa desativada.
        var agora = DateTimeOffset.UtcNow;
        await dbContext.RefreshTokens
            .IgnoreQueryFilters([ApplicationDbContext.FiltroEmpresa])
            .Where(token =>
                token.RevogadoEm == null &&
                token.Usuario.EmpresaId == empresaId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(token => token.RevogadoEm, agora),
                cancellationToken);
    }

    /// <summary>
    /// Usuário que o administrador autenticado pode alterar: da mesma empresa
    /// (o filtro já garante; a checagem explícita é defesa em profundidade) e
    /// sem o papel AdministradorPlataforma, a não ser que quem altera também o
    /// tenha. Sem isso, um Administrador da empresa padrão poderia trocar a
    /// senha do administrador da plataforma e assumir a conta.
    /// </summary>
    private async Task<ApplicationUser> ObterUsuarioGerenciavelAsync(
        Guid usuarioId,
        CancellationToken cancellationToken)
    {
        var usuario = await dbContext.Users
            .FirstOrDefaultAsync(item => item.Id == usuarioId, cancellationToken);

        if (usuario is null ||
            (!tenant.ModoSistema && usuario.EmpresaId != tenant.EmpresaId))
        {
            throw new NotFoundException("Usuário não encontrado.");
        }

        if (await userManager.IsInRoleAsync(usuario, RoleNames.AdministradorPlataforma) &&
            !await AtorEhAdministradorPlataformaAsync(cancellationToken))
        {
            throw new BusinessException(
                "Somente um administrador da plataforma pode alterar este usuário.");
        }

        return usuario;
    }

    private async Task<bool> AtorEhAdministradorPlataformaAsync(
        CancellationToken cancellationToken)
    {
        if (currentUser.UsuarioId is not { } atorId)
            return false;

        var ator = await dbContext.Users
            .FirstOrDefaultAsync(item => item.Id == atorId, cancellationToken);

        return ator is not null &&
            await userManager.IsInRoleAsync(ator, RoleNames.AdministradorPlataforma);
    }

    private async Task<UserSummary> CriarResumoAsync(ApplicationUser usuario)
    {
        var perfis = await userManager.GetRolesAsync(usuario);

        return new UserSummary(
            usuario.Id,
            usuario.Nome,
            usuario.Email ?? string.Empty,
            usuario.Ativo,
            perfis.ToList());
    }

    private async Task RevogarSessoesAsync(
        Guid usuarioId,
        CancellationToken cancellationToken,
        Guid? manterSessaoId = null)
    {
        var sessoes = await dbContext.RefreshTokens
            .Where(token =>
                token.UserId == usuarioId &&
                token.RevogadoEm == null &&
                token.SessionId != manterSessaoId)
            .ToListAsync(cancellationToken);

        foreach (var sessao in sessoes)
            sessao.RevogadoEm = DateTimeOffset.UtcNow;

        await dbContext.SaveChangesAsync(cancellationToken);
    }

    private static string JuntarErros(IdentityResult result) =>
        string.Join(
            " ",
            result.Errors.Select(error => error.Description));
}
