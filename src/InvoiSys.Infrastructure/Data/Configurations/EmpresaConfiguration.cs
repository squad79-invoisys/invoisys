using InvoiSys.Domain.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace InvoiSys.Infrastructure.Data.Configurations;

public sealed class EmpresaConfiguration : IEntityTypeConfiguration<Empresa>
{
    public void Configure(EntityTypeBuilder<Empresa> builder)
    {
        builder.ToTable("empresas");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Nome)
            .HasMaxLength(Empresa.TamanhoMaximoNome)
            .IsRequired();

        builder.Property(x => x.Documento)
            .HasMaxLength(Empresa.TamanhoDocumento);

        builder.HasIndex(x => x.Documento)
            .IsUnique();

        // Também vale para bancos criados do zero (migrations ou EnsureCreated):
        // dados antigos e o administrador inicial pertencem a esta empresa.
        builder.HasData(new
        {
            Id = Empresa.PadraoId,
            Nome = Empresa.NomePadrao,
            Documento = (string?)null,
            Ativa = true,
            CriadoEm = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero)
        });
    }
}
