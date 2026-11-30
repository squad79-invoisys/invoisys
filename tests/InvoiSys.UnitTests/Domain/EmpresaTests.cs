using FluentAssertions;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Exceptions;

namespace InvoiSys.UnitTests.Domain;

public sealed class EmpresaTests
{
    [Fact]
    public void CriarEmpresa_DeveIniciarAtivaENormalizarCnpj()
    {
        var empresa = new Empresa("  Contabilidade Alfa  ", "12.345.678/0001-90");

        empresa.Id.Should().NotBe(Guid.Empty);
        empresa.Nome.Should().Be("Contabilidade Alfa");
        empresa.Documento.Should().Be("12345678000190");
        empresa.Ativa.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CriarEmpresa_DeveRejeitarNomeVazio(string nome)
    {
        var act = () => new Empresa(nome);

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void CriarEmpresa_DeveRejeitarCnpjComQuantidadeErradaDeDigitos()
    {
        var act = () => new Empresa("Alfa", "123");

        act.Should().Throw<DomainException>();
    }

    [Fact]
    public void Desativar_EAtivar_DevemAlterarStatus()
    {
        var empresa = new Empresa("Alfa");

        empresa.Desativar();
        empresa.Ativa.Should().BeFalse();

        empresa.Ativar();
        empresa.Ativa.Should().BeTrue();
    }

    [Fact]
    public void Entidades_DevemExigirEmpresa()
    {
        var act = () => new Fonte(Guid.Empty, "Portal", "https://exemplo.com",
            InvoiSys.Domain.Enums.TipoFonte.Rss, 30, Guid.NewGuid(), "Outro");

        act.Should().Throw<DomainException>()
            .WithMessage("A empresa da fonte é obrigatória.");
    }
}
