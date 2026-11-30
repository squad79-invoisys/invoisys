using FluentValidation;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Autenticacao.Login;

public sealed class LoginUseCase(
    IValidator<LoginRequest> validator,
    IAuthenticationService authenticationService,
    IAuditoriaService auditoriaService,
    IUnitOfWork unitOfWork) : ILoginUseCase
{
    public async Task<AuthUseCaseResult> ExecutarAsync(
        LoginRequest request,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        AuthenticationResult resultado;

        try
        {
            resultado = await authenticationService.LoginAsync(
                request.Email,
                request.Senha,
                cancellationToken);
        }
        catch (UnauthorizedException)
        {
            // Se o e-mail é de um usuário conhecido, a tentativa fica no histórico
            // da empresa dele (o administrador dela precisa vê-la). Sem usuário
            // não há empresa confiável: cai na empresa padrão, a da plataforma.
            var email = request.Email.Trim();
            var empresaId = await authenticationService.ObterEmpresaIdPorEmailAsync(
                email, cancellationToken) ?? Empresa.PadraoId;
            await auditoriaService.RegistrarAsync(
                TipoEventoAuditoria.Autenticacao,
                "Tentativa de login recusada",
                email,
                null,
                empresaId,
                null,
                email,
                cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);
            throw;
        }

        await auditoriaService.RegistrarAsync(
            TipoEventoAuditoria.Autenticacao,
            "Login realizado",
            resultado.Usuario.Email,
            resultado.Usuario.Id,
            resultado.Usuario.EmpresaId,
            resultado.Usuario.Id,
            resultado.Usuario.Email,
            cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        return new AuthUseCaseResult(
            new LoginResponse(
                resultado.AccessToken,
                resultado.AccessTokenExpiraEm,
                resultado.Usuario.Id,
                resultado.Usuario.Nome,
                resultado.Usuario.Email,
                resultado.Usuario.Perfis),
            resultado.RefreshToken,
            resultado.RefreshTokenExpiraEm);
    }
}
