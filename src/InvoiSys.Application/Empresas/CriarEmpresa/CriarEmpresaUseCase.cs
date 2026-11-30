using FluentValidation;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Authentication;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Empresas.CriarEmpresa;

public sealed class CriarEmpresaUseCase(
    IValidator<CriarEmpresaRequest> validator,
    IEmpresaRepository empresaRepository,
    IUserManagementService userManagementService,
    IAuditoriaService auditoriaService,
    IUnitOfWork unitOfWork) : ICriarEmpresaUseCase
{
    /// <summary>Perfil do primeiro usuário da empresa.</summary>
    public const string PerfilAdministrador = "Administrador";

    public async Task<EmpresaCriadaResponse> ExecutarAsync(
        CriarEmpresaRequest request,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        var empresa = new Empresa(request.Nome, request.Documento);

        if (empresa.Documento is not null &&
            await empresaRepository.ExisteComDocumentoAsync(empresa.Documento, cancellationToken))
        {
            throw new ConflictException("Já existe uma empresa com este CNPJ.");
        }

        // Empresa e administrador nascem juntos: se o usuário falhar (e-mail
        // repetido, senha recusada), a empresa não fica sem administrador.
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await empresaRepository.AdicionarAsync(empresa, cancellationToken);
            await unitOfWork.CommitAsync(cancellationToken);

            var administrador = await userManagementService.CriarNaEmpresaAsync(
                empresa.Id,
                request.AdministradorNome,
                request.AdministradorEmail,
                request.AdministradorSenha,
                PerfilAdministrador,
                cancellationToken);

            // Na empresa de quem criou (histórico da plataforma) e na nova
            // empresa (para os administradores dela verem a origem do usuário).
            await auditoriaService.RegistrarAsync(
                TipoEventoAuditoria.Empresa,
                "Empresa criada",
                empresa.Nome,
                empresa.Id,
                cancellationToken);
            await auditoriaService.RegistrarAsync(
                TipoEventoAuditoria.Usuario,
                "Administrador da empresa criado",
                administrador.Email,
                administrador.Id,
                empresa.Id,
                cancellationToken);

            await unitOfWork.CommitAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);

            return new EmpresaCriadaResponse(
                EmpresaResponse.FromEntity(empresa),
                administrador);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}
