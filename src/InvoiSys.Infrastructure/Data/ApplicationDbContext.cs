using InvoiSys.Application.Common.Abstractions;
using InvoiSys.Domain.Entities;
using InvoiSys.Infrastructure.Data.Entities;
using InvoiSys.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace InvoiSys.Infrastructure.Data;

public sealed class ApplicationDbContext(
    DbContextOptions<ApplicationDbContext> options,
    ITenantContext tenant)
    : IdentityDbContext<ApplicationUser, IdentityRole<Guid>, Guid>(options)
{
    /// <summary>Nome do filtro global que isola os dados por empresa.</summary>
    public const string FiltroEmpresa = "Empresa";

    public DbSet<Empresa> Empresas => Set<Empresa>();
    public DbSet<Fonte> Fontes => Set<Fonte>();
    internal DbSet<FonteColetaLease> FontesColetaLease => Set<FonteColetaLease>();
    public DbSet<ExecucaoColeta> ExecucoesColeta => Set<ExecucaoColeta>();
    public DbSet<Documento> Documentos => Set<Documento>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<RegistroAuditoria> RegistrosAuditoria => Set<RegistroAuditoria>();
    public DbSet<AnexoArquivado> AnexosArquivados => Set<AnexoArquivado>();
    public DbSet<ApiKey> ApiKeys => Set<ApiKey>();

    // Lidos pelo EF a cada consulta (não ficam presos no modelo em cache).
    private bool ModoSistema => tenant.ModoSistema;
    private Guid EmpresaAtualId => tenant.EmpresaId ?? Guid.Empty;

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.ApplyConfigurationsFromAssembly(typeof(ApplicationDbContext).Assembly);

        builder.Entity<ApplicationUser>(usuario =>
        {
            usuario.ToTable("usuarios");
            usuario.HasOne<Empresa>()
                .WithMany()
                .HasForeignKey(x => x.EmpresaId)
                .OnDelete(DeleteBehavior.Restrict);
            usuario.HasIndex(x => x.EmpresaId);
        });
        builder.Entity<IdentityRole<Guid>>().ToTable("perfis");
        builder.Entity<IdentityUserRole<Guid>>().ToTable("usuarios_perfis");
        builder.Entity<IdentityUserClaim<Guid>>().ToTable("usuarios_claims");
        builder.Entity<IdentityUserLogin<Guid>>().ToTable("usuarios_logins");
        builder.Entity<IdentityRoleClaim<Guid>>().ToTable("perfis_claims");
        builder.Entity<IdentityUserToken<Guid>>().ToTable("usuarios_tokens");

        AplicarFiltroEmpresa<Fonte>(builder);
        AplicarFiltroEmpresa<ExecucaoColeta>(builder);
        AplicarFiltroEmpresa<Documento>(builder);
        AplicarFiltroEmpresa<RegistroAuditoria>(builder);
        AplicarFiltroEmpresa<ApiKey>(builder);
        AplicarFiltroEmpresa<ApplicationUser>(builder);
    }

    // Falha fechada: sem empresa no contexto compara com Guid.Empty e não retorna nada.
    private void AplicarFiltroEmpresa<TEntity>(ModelBuilder builder)
        where TEntity : class =>
        builder.Entity<TEntity>().HasQueryFilter(
            FiltroEmpresa,
            entidade => ModoSistema ||
                EF.Property<Guid>(entidade, nameof(Fonte.EmpresaId)) == EmpresaAtualId);
}
