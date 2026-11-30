using System.Security.Claims;
using FluentAssertions;
using FluentValidation;
using FluentValidation.Results;
using InvoiSys.Api.Mcp;
using InvoiSys.Api.Mcp.Tools;
using InvoiSys.Api.Security;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Coletas.ConsultarColeta;
using InvoiSys.Application.Coletas.ExecutarColetaManual;
using InvoiSys.Application.Coletas.ListarColetas;
using InvoiSys.Application.Dashboard.ObterResumo;
using InvoiSys.Application.Fontes.AlterarStatusFonte;
using InvoiSys.Application.Fontes.ConsultarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ListarFontes;
using InvoiSys.Domain.Exceptions;
using Microsoft.AspNetCore.Http;
using ModelContextProtocol;

namespace InvoiSys.UnitTests.Api.Mcp;

public sealed class McpFerramentaTests
{
    [Fact]
    public async Task Escrita_DeveFalharComMcpException_QuandoChaveSoTemLeitura()
    {
        var tools = CriarFontesTools(Usuario(InvoiSysClaims.EscopoLeitura));

        var criar = () => tools.CriarFonte("Fonte", "https://exemplo.com/rss", "Rss", 60, "Fiscal");
        var alterar = () => tools.AlterarStatusFonte(Guid.NewGuid(), true);
        var coletar = () => CriarColetasTools(Usuario(InvoiSysClaims.EscopoLeitura))
            .ExecutarColeta(Guid.NewGuid());

        (await criar.Should().ThrowAsync<McpException>()).Which.Message.Should().Contain("escrita");
        (await alterar.Should().ThrowAsync<McpException>()).Which.Message.Should().Contain("escrita");
        (await coletar.Should().ThrowAsync<McpException>()).Which.Message.Should().Contain("escrita");
    }

    [Fact]
    public async Task Escrita_DeveFalhar_QuandoNaoHaUsuarioNoContexto()
    {
        var tools = CriarFontesTools(null);

        var acao = () => tools.AlterarStatusFonte(Guid.NewGuid(), false);

        await acao.Should().ThrowAsync<McpException>();
    }

    [Fact]
    public void ExigirEscrita_NaoDeveLancar_QuandoChaveTemEscopoEscrita()
    {
        var acao = () => McpFerramenta.ExigirEscrita(
            Usuario(InvoiSysClaims.EscopoLeitura, InvoiSysClaims.EscopoEscrita));

        acao.Should().NotThrow();
    }

    [Fact]
    public void Traduzir_DeveUsarMensagemAmigavel_ParaExcecoesConhecidas()
    {
        McpFerramenta.Traduzir(new NotFoundException("Fonte não encontrada."))!
            .Message.Should().Be("Fonte não encontrada.");
        McpFerramenta.Traduzir(new BusinessException("URL inválida."))!
            .Message.Should().Be("URL inválida.");
        McpFerramenta.Traduzir(new ConflictException("Fonte já existe."))!
            .Message.Should().Be("Fonte já existe.");
        McpFerramenta.Traduzir(new DomainException("Regra violada."))!
            .Message.Should().Be("Regra violada.");

        var validacao = new ValidationException(
        [
            new ValidationFailure("Nome", "Nome é obrigatório."),
            new ValidationFailure("Url", "URL inválida."),
            new ValidationFailure("Url", "URL inválida.")
        ]);
        McpFerramenta.Traduzir(validacao)!.Message.Should().Be("Nome é obrigatório. URL inválida.");
    }

    [Fact]
    public void Traduzir_DeveRetornarNulo_ParaExcecaoDesconhecida()
    {
        McpFerramenta.Traduzir(new InvalidOperationException("segredo interno")).Should().BeNull();
    }

    [Fact]
    public async Task ExecutarAsync_DeveConverterExcecaoDeNegocioEmMcpException()
    {
        var acao = () => McpFerramenta.ExecutarAsync<object>(
            () => throw new NotFoundException("Documento não encontrado."));

        (await acao.Should().ThrowAsync<McpException>())
            .Which.Message.Should().Be("Documento não encontrado.");
    }

    [Fact]
    public async Task ExecutarAsync_NaoDeveTraduzirExcecaoDesconhecida()
    {
        var acao = () => McpFerramenta.ExecutarAsync<object>(
            () => throw new InvalidOperationException("falha"));

        await acao.Should().ThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public void ParseEnum_DeveRejeitarValorInvalidoListandoOsAceitos()
    {
        var acao = () => McpFerramenta.ParseEnum<InvoiSys.Domain.Enums.TipoFonte>("Xml", "tipo");

        acao.Should().Throw<McpException>().Which.Message.Should().Contain("Rss");
    }

    [Fact]
    public void Truncar_DeveCortarConteudoELevantarFlag()
    {
        var documento = new InvoiSys.Application.Documentos.DocumentoResponse(
            Guid.NewGuid(), Guid.NewGuid(), "t", "u", "tipo", "o", "c", null,
            DateTimeOffset.UtcNow, new string('a', DocumentosTools.LimiteConteudoTextual + 10), null, "h");

        var resultado = DocumentosTools.Truncar(documento);

        resultado.ConteudoTruncado.Should().BeTrue();
        resultado.Documento.ConteudoTextual!.Length.Should().Be(DocumentosTools.LimiteConteudoTextual);
    }

    private static ClaimsPrincipal Usuario(params string[] escopos) =>
        new(new ClaimsIdentity(
            escopos.Select(escopo => new Claim(InvoiSysClaims.Scope, escopo)),
            "ApiKey"));

    private static IHttpContextAccessor Accessor(ClaimsPrincipal? usuario) =>
        new HttpContextAccessor
        {
            HttpContext = usuario is null ? null : new DefaultHttpContext { User = usuario }
        };

    private static FontesTools CriarFontesTools(ClaimsPrincipal? usuario) =>
        new(
            null!,
            null!,
            null!,
            null!,
            Accessor(usuario));

    private static ColetasTools CriarColetasTools(ClaimsPrincipal? usuario) =>
        new(
            null!,
            null!,
            null!,
            null!,
            Accessor(usuario));
}
