using System.Text;
using FluentAssertions;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Fontes.Arquivo;
using InvoiSys.Application.Fontes.ExportarFontes;
using InvoiSys.Domain.Entities;
using InvoiSys.Domain.Enums;
using InvoiSys.Domain.Repositories;

namespace InvoiSys.UnitTests.Application.Fontes;

public sealed class ExportarFontesUseCaseTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExecutarAsync_DeveRepassarOsFiltrosDaTelaParaORepositorio()
    {
        var repositorio = new FonteRepositoryStub();
        var useCase = new ExportarFontesUseCase(repositorio);

        await useCase.ExecutarAsync(
            new ExportarFontesRequest(
                FormatoArquivoFontes.Json,
                TipoFonte.WebHtml,
                StatusFonte.Ativa,
                "MOC",
                "sefaz"),
            Ct);

        repositorio.Tipo.Should().Be(TipoFonte.WebHtml);
        repositorio.Status.Should().Be(StatusFonte.Ativa);
        repositorio.Contexto.Should().Be("MOC");
        repositorio.Busca.Should().Be("sefaz");
        repositorio.Limite.Should().Be(ExportarFontesUseCase.LimiteRegistros);
    }

    [Theory]
    [InlineData(FormatoArquivoFontes.Json, "json", "application/json")]
    [InlineData(FormatoArquivoFontes.Xml, "xml", "application/xml")]
    [InlineData(FormatoArquivoFontes.Csv, "csv", "text/csv")]
    public async Task ExecutarAsync_DeveNomearOArquivoComOFormatoPedido(
        FormatoArquivoFontes formato, string extensao, string contentType)
    {
        var useCase = new ExportarFontesUseCase(new FonteRepositoryStub(UmaFonte()));

        var arquivo = await useCase.ExecutarAsync(new ExportarFontesRequest(formato), Ct);

        arquivo.NomeArquivo.Should().StartWith("fontes-").And.EndWith($".{extensao}");
        arquivo.ContentType.Should().Be(contentType);
        arquivo.Conteudo.Should().NotBeEmpty();
    }

    [Fact]
    public async Task ExecutarAsync_NaoDeveLevarIdNemDatasNemUsuario()
    {
        var fonte = UmaFonte();
        var useCase = new ExportarFontesUseCase(new FonteRepositoryStub(fonte));

        var arquivo = await useCase.ExecutarAsync(
            new ExportarFontesRequest(FormatoArquivoFontes.Json), Ct);

        var json = Encoding.UTF8.GetString(arquivo.Conteudo);

        json.Should().Contain(fonte.Nome).And.Contain(fonte.Url);
        json.Should().NotContain(fonte.Id.ToString());
        json.Should().NotContain(fonte.CriadoPorUsuarioId.ToString());
        json.Should().NotContain("criadoEm").And.NotContain("status");
    }

    [Fact]
    public async Task ExecutarAsync_DeveGerarArquivoVazioValido_QuandoNaoHaFontes()
    {
        var useCase = new ExportarFontesUseCase(new FonteRepositoryStub());

        var arquivo = await useCase.ExecutarAsync(
            new ExportarFontesRequest(FormatoArquivoFontes.Xml), Ct);

        var registros = LeitorFontesArquivo.Ler(
            Encoding.UTF8.GetString(arquivo.Conteudo).TrimStart('﻿'));

        registros.Should().BeEmpty();
    }

    [Fact]
    public async Task ExecutarAsync_DeveRecusarFormatoDesconhecido()
    {
        var useCase = new ExportarFontesUseCase(new FonteRepositoryStub());

        var act = () => useCase.ExecutarAsync(
            new ExportarFontesRequest((FormatoArquivoFontes)99), Ct);

        await act.Should().ThrowAsync<BusinessException>()
            .WithMessage("Formato inválido. Use json, xml ou csv.");
    }

    private static Fonte UmaFonte() =>
        new("Portal da SEFAZ", "https://sefaz.exemplo.gov.br/feed.xml",
            TipoFonte.Rss, 60, Guid.NewGuid(), "Legislação");

    private sealed class FonteRepositoryStub(params Fonte[] fontes) : IFonteRepository
    {
        public TipoFonte? Tipo { get; private set; }
        public StatusFonte? Status { get; private set; }
        public string? Contexto { get; private set; }
        public string? Busca { get; private set; }
        public int Limite { get; private set; }

        public Task<IReadOnlyList<Fonte>> ListarParaExportacaoAsync(
            TipoFonte? tipo, StatusFonte? status, string? contexto, string? busca,
            int limite, CancellationToken cancellationToken)
        {
            Tipo = tipo;
            Status = status;
            Contexto = contexto;
            Busca = busca;
            Limite = limite;
            return Task.FromResult<IReadOnlyList<Fonte>>(fontes);
        }

        public Task<IReadOnlyList<Guid>> ListarIdsAtivasVencidasAsync(
            DateTimeOffset agoraUtc, CancellationToken token) =>
            Task.FromResult<IReadOnlyList<Guid>>([]);
        public Task AdicionarAsync(Fonte fonte, CancellationToken token) => Task.CompletedTask;
        public Task<Fonte?> ObterPorIdAsync(Guid id, CancellationToken token) =>
            Task.FromResult<Fonte?>(null);
        public Task<(IReadOnlyList<Fonte> Itens, int Total)> ListarAsync(
            int pagina, int tamanhoPagina, TipoFonte? tipo, StatusFonte? status,
            string? contexto, string? busca, CancellationToken token) =>
            Task.FromResult<(IReadOnlyList<Fonte>, int)>(([], 0));
    }
}
