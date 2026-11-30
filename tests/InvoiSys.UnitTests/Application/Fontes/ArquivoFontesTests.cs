using System.Text;
using FluentAssertions;
using InvoiSys.Application.Common.Exceptions;
using InvoiSys.Application.Fontes.Arquivo;

namespace InvoiSys.UnitTests.Application.Fontes;

public sealed class ArquivoFontesTests
{
    private static readonly FonteExportada Portal = new(
        "Portal da SEFAZ", "https://sefaz.exemplo.gov.br/feed.xml",
        "Rss", 60, "Legislação", null);

    private static readonly FonteExportada Manual = new(
        "Manual do contribuinte", "https://exemplo.gov.br/moc",
        "WebHtml", 1440, "MOC", "main article");

    [Theory]
    [InlineData(FormatoArquivoFontes.Json)]
    [InlineData(FormatoArquivoFontes.Xml)]
    [InlineData(FormatoArquivoFontes.Csv)]
    public void Exportar_E_Reimportar_DeveDevolverOMesmoCadastro(FormatoArquivoFontes formato)
    {
        var registros = Reler([Portal, Manual], formato);

        registros.Should().HaveCount(2);
        registros.Should().AllSatisfy(registro => registro.ErroLeitura.Should().BeNull());

        registros[0].Nome.Should().Be(Portal.Nome);
        registros[0].Url.Should().Be(Portal.Url);
        registros[0].Tipo.Should().Be(Portal.Tipo);
        registros[0].Periodicidade.Should().Be("60");
        registros[0].Contexto.Should().Be(Portal.Contexto);
        registros[0].SeletorConteudo.Should().BeNullOrEmpty();

        registros[1].SeletorConteudo.Should().Be(Manual.SeletorConteudo);
        registros[1].Periodicidade.Should().Be("1440");
    }

    [Theory]
    [InlineData(FormatoArquivoFontes.Json)]
    [InlineData(FormatoArquivoFontes.Xml)]
    [InlineData(FormatoArquivoFontes.Csv)]
    public void Exportar_DevePreservarAcentuacaoEOsCaracteresEspeciais(FormatoArquivoFontes formato)
    {
        var dificil = new FonteExportada(
            "Ação; \"aspas\" & <tag>", "https://exemplo.gov.br/a?b=1&c=2",
            "Atom", 30, "Fiscalização", null);

        var registros = Reler([dificil], formato);

        registros.Should().ContainSingle();
        registros[0].Nome.Should().Be(dificil.Nome);
        registros[0].Url.Should().Be(dificil.Url);
        registros[0].Contexto.Should().Be(dificil.Contexto);
    }

    [Fact]
    public void ExportarCsv_DeveNeutralizarFormula_SemPerderONomeNaVolta()
    {
        var suspeita = new FonteExportada(
            "=HYPERLINK(\"http://malicioso\")", "https://exemplo.gov.br/f",
            "Rss", 30, "Outro", null);

        var csv = Texto([suspeita], FormatoArquivoFontes.Csv);
        csv.Should().Contain("'=HYPERLINK", "a planilha não pode avaliar o campo como fórmula");

        var registros = LeitorFontesArquivo.Ler(csv);
        registros.Should().ContainSingle()
            .Which.Nome.Should().Be(suspeita.Nome, "a importação desfaz a proteção");
    }

    [Theory]
    [InlineData("{\"fontes\":[]}", FormatoArquivoFontes.Json)]
    [InlineData("[]", FormatoArquivoFontes.Json)]
    [InlineData("  \n <fontes />", FormatoArquivoFontes.Xml)]
    [InlineData("nome,url,tipo,periodicidade", FormatoArquivoFontes.Csv)]
    public void DetectarFormato_DeveUsarOConteudoENaoAExtensao(
        string texto, FormatoArquivoFontes esperado) =>
        LeitorFontesArquivo.DetectarFormato(texto).Should().Be(esperado);

    [Fact]
    public void Ler_DeveAceitarPeriodicidadeComoNumeroOuTextoNoJson()
    {
        const string json = """
            [
              { "nome": "A", "url": "https://a.gov.br", "tipo": "Rss", "periodicidadeMinutos": 60 },
              { "nome": "B", "url": "https://b.gov.br", "tipo": "Rss", "periodicidade": "90" }
            ]
            """;

        var registros = LeitorFontesArquivo.Ler(json);

        registros[0].Periodicidade.Should().Be("60");
        registros[1].Periodicidade.Should().Be("90");
    }

    [Fact]
    public void Ler_DeveAceitarCampoEmQualquerCaixaNoJson()
    {
        const string json = """
            [{ "Nome": "A", "URL": "https://a.gov.br", "Tipo": "Rss", "PeriodicidadeMinutos": 60 }]
            """;

        var registro = LeitorFontesArquivo.Ler(json).Should().ContainSingle().Subject;

        registro.Nome.Should().Be("A");
        registro.Url.Should().Be("https://a.gov.br");
    }

    [Fact]
    public void Ler_DeveRecusarSoOItemQueNaoEhObjeto_NoJson()
    {
        const string json = """
            [
              { "nome": "A", "url": "https://a.gov.br", "tipo": "Rss", "periodicidadeMinutos": 60 },
              "isto não é uma fonte"
            ]
            """;

        var registros = LeitorFontesArquivo.Ler(json);

        registros[0].ErroLeitura.Should().BeNull();
        registros[1].ErroLeitura.Should().Be("O item não é um objeto JSON.");
        registros[1].Posicao.Should().Be(2);
    }

    [Fact]
    public void Ler_DeveRecusarJsonMalformado()
    {
        var act = () => LeitorFontesArquivo.Ler("{ \"fontes\": [ { \"nome\": ");

        act.Should().Throw<BusinessException>()
            .WithMessage("O arquivo JSON é inválido:*");
    }

    [Fact]
    public void Ler_DeveRecusarJsonSemListaDeFontes()
    {
        var act = () => LeitorFontesArquivo.Ler("{ \"outra\": 1 }");

        act.Should().Throw<BusinessException>()
            .WithMessage("*lista de fontes na raiz ou na propriedade*");
    }

    [Fact]
    public void Ler_DeveRecusarXmlMalformado()
    {
        var act = () => LeitorFontesArquivo.Ler("<fontes><fonte></fontes>");

        act.Should().Throw<BusinessException>()
            .WithMessage("O arquivo XML é inválido:*");
    }

    [Fact]
    public void Ler_DeveRecusarXmlComEntidadeExterna()
    {
        // XXE: sem DTD proibida, a entidade leria um arquivo do servidor.
        const string xml = """
            <?xml version="1.0"?>
            <!DOCTYPE fontes [ <!ENTITY vazamento SYSTEM "file:///etc/passwd"> ]>
            <fontes><fonte><nome>&vazamento;</nome></fonte></fontes>
            """;

        var act = () => LeitorFontesArquivo.Ler(xml);

        act.Should().Throw<BusinessException>()
            .WithMessage("O arquivo XML é inválido:*");
    }

    [Fact]
    public void Ler_DeveAceitarCamposComoAtributoNoXml()
    {
        const string xml = """
            <fontes>
              <fonte nome="A" url="https://a.gov.br" tipo="Rss" periodicidadeMinutos="60" />
            </fontes>
            """;

        var registro = LeitorFontesArquivo.Ler(xml).Should().ContainSingle().Subject;

        registro.Nome.Should().Be("A");
        registro.Periodicidade.Should().Be("60");
    }

    [Fact]
    public void Ler_DeveRecusarXmlComElementoDiferenteDeFonte()
    {
        var act = () => LeitorFontesArquivo.Ler("<fontes><item><nome>A</nome></item></fontes>");

        act.Should().Throw<BusinessException>()
            .WithMessage("*<fonte>*");
    }

    [Fact]
    public void Ler_DeveNumerarOsItensAPartirDeUm_NoJsonENoXml()
    {
        const string json = """
            [{ "nome": "A" }, { "nome": "B" }, { "nome": "C" }]
            """;

        LeitorFontesArquivo.Ler(json).Select(r => r.Posicao).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void ExtensaoEContentType_DevemAcompanharOFormato()
    {
        EscritorFontesArquivo.ExtensaoDe(FormatoArquivoFontes.Json).Should().Be("json");
        EscritorFontesArquivo.ExtensaoDe(FormatoArquivoFontes.Xml).Should().Be("xml");
        EscritorFontesArquivo.ExtensaoDe(FormatoArquivoFontes.Csv).Should().Be("csv");

        EscritorFontesArquivo.ContentTypeDe(FormatoArquivoFontes.Json).Should().Be("application/json");
        EscritorFontesArquivo.ContentTypeDe(FormatoArquivoFontes.Xml).Should().Be("application/xml");
        EscritorFontesArquivo.ContentTypeDe(FormatoArquivoFontes.Csv).Should().Be("text/csv");
    }

    [Fact]
    public void ExportarCsv_DeveTerBom_EOsDemaisNao()
    {
        var bom = Encoding.UTF8.GetPreamble();

        EscritorFontesArquivo.Escrever([Portal], FormatoArquivoFontes.Csv)
            .Take(bom.Length).Should().Equal(bom, "o Excel precisa do BOM para a acentuação");

        EscritorFontesArquivo.Escrever([Portal], FormatoArquivoFontes.Json)
            .Take(bom.Length).Should().NotEqual(bom);
        EscritorFontesArquivo.Escrever([Portal], FormatoArquivoFontes.Xml)
            .Take(bom.Length).Should().NotEqual(bom);
    }

    private static string Texto(
        IReadOnlyList<FonteExportada> fontes,
        FormatoArquivoFontes formato) =>
        new UTF8Encoding(false).GetString(
            EscritorFontesArquivo.Escrever(fontes, formato)).TrimStart('﻿');

    private static IReadOnlyList<RegistroFonteArquivo> Reler(
        IReadOnlyList<FonteExportada> fontes,
        FormatoArquivoFontes formato) =>
        LeitorFontesArquivo.Ler(Texto(fontes, formato));
}
