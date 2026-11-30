using FluentValidation;
using InvoiSys.Application.Common.Validation;
using InvoiSys.Domain.Entities;

namespace InvoiSys.Application.Empresas.CriarEmpresa;

public sealed class CriarEmpresaValidator : AbstractValidator<CriarEmpresaRequest>
{
    public CriarEmpresaValidator()
    {
        RuleFor(x => x.Nome)
            .NotEmpty().WithMessage("O nome da empresa é obrigatório.")
            .MaximumLength(Empresa.TamanhoMaximoNome);

        RuleFor(x => x.Documento)
            .Must(documento => documento!.Count(char.IsAsciiDigit) == Empresa.TamanhoDocumento)
            .When(x => !string.IsNullOrWhiteSpace(x.Documento))
            .WithMessage("O CNPJ da empresa deve ter 14 dígitos.");

        RuleFor(x => x.AdministradorNome)
            .NotEmpty().WithMessage("O nome do administrador é obrigatório.")
            .MaximumLength(150);

        RuleFor(x => x.AdministradorEmail)
            .NotEmpty().WithMessage("O e-mail do administrador é obrigatório.")
            .EmailAddress()
            .MaximumLength(256);

        RuleFor(x => x.AdministradorSenha).SenhaForte();
    }
}
