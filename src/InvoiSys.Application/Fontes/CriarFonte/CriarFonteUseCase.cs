using FluentValidation;
using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Common.Fontes;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.Application.Fontes.CriarFonte;

public sealed class CriarFonteUseCase(
    IValidator<CriarFonteRequest> validator,
    ICurrentUser currentUser,
    IFonteUrlValidator fonteUrlValidator,
    IFonteRepository fonteRepository,
    IAuditoriaService auditoriaService,
    IUnitOfWork unitOfWork) : ICriarFonteUseCase
{
    public async Task<FonteResponse> ExecutarAsync(
        CriarFonteRequest request,
        CancellationToken cancellationToken)
    {
        await validator.ValidateAndThrowAsync(request, cancellationToken);

        if (currentUser.UsuarioId is not Guid usuarioId ||
            currentUser.EmpresaId is not Guid empresaId)
            throw new UnauthorizedException("Usuário não autenticado.");

        var urlNormalizada = request.Url.Trim();
        await fonteUrlValidator.ValidarAsync(
            urlNormalizada,
            request.Tipo,
            cancellationToken);

        var fonte = new Fonte(
            empresaId,
            request.Nome,
            urlNormalizada,
            request.Tipo,
            request.PeriodicidadeMinutos,
            usuarioId,
            request.Contexto,
            request.SeletorConteudo);

        await fonteRepository.AdicionarAsync(fonte, cancellationToken);
        await auditoriaService.RegistrarAsync(
            TipoEventoAuditoria.Fonte,
            "Fonte cadastrada",
            fonte.Nome,
            fonte.Id,
            cancellationToken);
        await unitOfWork.CommitAsync(cancellationToken);

        return FonteResponse.FromEntity(fonte);
    }
}
