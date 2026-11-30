namespace InvoiSys.Application.Common.Authentication;

public interface IUserManagementService
{
    /// <summary>Cria o usuário na mesma empresa de quem está autenticado.</summary>
    Task<UserSummary> CriarAsync(
        string nome,
        string email,
        string senha,
        string perfil,
        CancellationToken cancellationToken);

    /// <summary>
    /// Cria o usuário numa empresa informada explicitamente. Usado pelo
    /// administrador da plataforma ao criar o primeiro administrador de uma empresa.
    /// </summary>
    Task<UserSummary> CriarNaEmpresaAsync(
        Guid empresaId,
        string nome,
        string email,
        string senha,
        string perfil,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<UserSummary>> ListarAsync(
        CancellationToken cancellationToken);

    Task<UserSummary> DefinirStatusAsync(
        Guid usuarioId,
        bool ativo,
        CancellationToken cancellationToken);

    Task<UserSummary> RedefinirSenhaAsync(
        Guid usuarioId,
        string novaSenha,
        CancellationToken cancellationToken);

    /// <summary>
    /// Revoga todas as sessões (refresh tokens) dos usuários da empresa informada,
    /// mesmo que o chamador pertença a outra empresa. Usado ao desativar uma empresa.
    /// </summary>
    Task RevogarSessoesDaEmpresaAsync(
        Guid empresaId,
        CancellationToken cancellationToken);

    // Exige a senha atual e encerra as outras sessões do usuário, mantendo a atual.
    Task<UserSummary> AlterarPropriaSenhaAsync(
        Guid usuarioId,
        string senhaAtual,
        string novaSenha,
        Guid? sessaoAtualId,
        CancellationToken cancellationToken);
}
