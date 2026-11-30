using FluentValidation;
using InvoiSys.Application.Autenticacao.Login;
using InvoiSys.Application.Autenticacao.Logout;
using InvoiSys.Application.Autenticacao.Refresh;
using InvoiSys.Application.Coletas.ConsultarColeta;
using InvoiSys.Application.Coletas.ExecutarColeta;
using InvoiSys.Application.Coletas.ExecutarColetaManual;
using InvoiSys.Application.Coletas.ListarColetas;
using InvoiSys.Application.Common.Auditoria;
using InvoiSys.Application.Coletas.ObterResumo;
using InvoiSys.Application.Dashboard.ObterResumo;
using InvoiSys.Application.Documentos.Anexos;
using InvoiSys.Application.Documentos.ConsultarDocumento;
using InvoiSys.Application.Documentos.ListarDocumentos;
using InvoiSys.Application.Documentos.ObterResumo;
using InvoiSys.Application.Empresas.AlterarStatusEmpresa;
using InvoiSys.Application.Empresas.CriarEmpresa;
using InvoiSys.Application.Empresas.ListarEmpresas;
using InvoiSys.Application.Fontes.AlterarAgendamentoFonte;
using InvoiSys.Application.Fontes.AlterarStatusFonte;
using InvoiSys.Application.Fontes.AtualizarFonte;
using InvoiSys.Application.Fontes.ConsultarFonte;
using InvoiSys.Application.Fontes.CriarFonte;
using InvoiSys.Application.Fontes.ImportarFontes;
using InvoiSys.Application.Fontes.ListarFontes;
using InvoiSys.Application.Historico.ExportarHistorico;
using InvoiSys.Application.Historico.ListarHistorico;
using InvoiSys.Application.Fontes.ObterResumo;
using InvoiSys.Application.Usuarios.AlterarPropriaSenha;
using InvoiSys.Application.Usuarios.AlterarStatusUsuario;
using InvoiSys.Application.Usuarios.CriarUsuario;
using InvoiSys.Application.Usuarios.ListarUsuarios;
using InvoiSys.Application.Usuarios.RedefinirSenha;
using Microsoft.Extensions.DependencyInjection;
using InvoiSys.Application.Coletas;

namespace InvoiSys.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining(typeof(DependencyInjection));

        services.AddScoped<IAuditoriaService, AuditoriaService>();

        services.AddScoped<ICriarFonteUseCase, CriarFonteUseCase>();
        services.AddScoped<IImportarFontesUseCase, ImportarFontesUseCase>();
        services.AddScoped<IConsultarFonteUseCase, ConsultarFonteUseCase>();
        services.AddScoped<IListarFontesUseCase, ListarFontesUseCase>();
        services.AddScoped<IObterResumoFontesUseCase, ObterResumoFontesUseCase>();
        services.AddScoped<IAtualizarFonteUseCase, AtualizarFonteUseCase>();
        services.AddScoped<IAlterarStatusFonteUseCase, AlterarStatusFonteUseCase>();
        services.AddScoped<IAlterarAgendamentoFonteUseCase, AlterarAgendamentoFonteUseCase>();

        services.AddScoped<IExecutarColetaManualUseCase, ExecutarColetaManualUseCase>();
        services.AddSingleton<ColetaMetrics>();
        services.AddScoped<IColetaExecutor, ColetaExecutor>();
        services.AddScoped<IConsultarColetaUseCase, ConsultarColetaUseCase>();
        services.AddScoped<IListarColetasUseCase, ListarColetasUseCase>();
        services.AddScoped<IObterResumoColetasUseCase, ObterResumoColetasUseCase>();

        services.AddScoped<IConsultarDocumentoUseCase, ConsultarDocumentoUseCase>();
        services.AddScoped<IListarDocumentosUseCase, ListarDocumentosUseCase>();
        services.AddScoped<IObterResumoDocumentosUseCase, ObterResumoDocumentosUseCase>();
        services.AddScoped<AnexoCatalogo>();
        services.AddScoped<ArquivadorAnexos>();
        services.AddScoped<IListarAnexosDocumentoUseCase, ListarAnexosDocumentoUseCase>();
        services.AddScoped<IBaixarAnexoDocumentoUseCase, BaixarAnexoDocumentoUseCase>();

        services.AddScoped<IObterResumoDashboardUseCase, ObterResumoDashboardUseCase>();

        services.AddScoped<IListarHistoricoUseCase, ListarHistoricoUseCase>();
        services.AddScoped<IExportarHistoricoUseCase, ExportarHistoricoUseCase>();

        services.AddScoped<ILoginUseCase, LoginUseCase>();
        services.AddScoped<IRefreshTokenUseCase, RefreshTokenUseCase>();
        services.AddScoped<ILogoutUseCase, LogoutUseCase>();

        services.AddScoped<ICriarUsuarioUseCase, CriarUsuarioUseCase>();
        services.AddScoped<IListarUsuariosUseCase, ListarUsuariosUseCase>();
        services.AddScoped<IAlterarStatusUsuarioUseCase, AlterarStatusUsuarioUseCase>();
        services.AddScoped<IRedefinirSenhaUseCase, RedefinirSenhaUseCase>();
        services.AddScoped<IAlterarPropriaSenhaUseCase, AlterarPropriaSenhaUseCase>();

        services.AddScoped<ICriarEmpresaUseCase, CriarEmpresaUseCase>();
        services.AddScoped<IListarEmpresasUseCase, ListarEmpresasUseCase>();
        services.AddScoped<IAlterarStatusEmpresaUseCase, AlterarStatusEmpresaUseCase>();

        return services;
    }
}
