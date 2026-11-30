using InvoiSys.Domain.Entities;
using InvoiSys.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InvoiSys.Infrastructure.Data.Configurations;

public sealed class ApiKeyConfiguration : IEntityTypeConfiguration<ApiKey>
{
    public void Configure(EntityTypeBuilder<ApiKey> builder)
    {
        builder.ToTable("api_keys");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Nome)
            .HasMaxLength(ApiKey.TamanhoMaximoNome)
            .IsRequired();

        builder.Property(x => x.Prefixo)
            .HasMaxLength(ApiKey.TamanhoPrefixo)
            .IsRequired();

        builder.Property(x => x.Hash)
            .HasMaxLength(ApiKey.TamanhoHash)
            .IsRequired();

        builder.Property(x => x.Escopos)
            .IsRequired();

        builder.HasOne<Empresa>()
            .WithMany()
            .HasForeignKey(x => x.EmpresaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<ApplicationUser>()
            .WithMany()
            .HasForeignKey(x => x.CriadaPorUsuarioId)
            .OnDelete(DeleteBehavior.Restrict);

        // A validação localiza a chave pelo prefixo antes de comparar o hash.
        builder.HasIndex(x => x.Prefixo)
            .IsUnique();

        builder.HasIndex(x => x.EmpresaId);
    }
}
