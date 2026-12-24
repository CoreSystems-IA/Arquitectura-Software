using July.Services.Canales.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Canales.Data;

/// <summary>Tabla <c>campana</c> de DAT-02 en Oracle, sin clave foránea a otro esquema.</summary>
public sealed class CampanaConfiguracion : IEntityTypeConfiguration<Campana>
{
    public void Configure(EntityTypeBuilder<Campana> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("CAMPANA", t =>
            t.HasCheckConstraint("CK_CAMPANA_FECHAS", "FIN IS NULL OR INICIO IS NULL OR FIN >= INICIO")
        );
        builder.HasKey(c => c.Codigo);
        builder.Property(c => c.Codigo).HasColumnName("CODIGO").HasMaxLength(Campana.LargoCodigo);
        builder.Property(c => c.Nombre).HasColumnName("NOMBRE").HasMaxLength(Campana.LargoNombre);
        // El proveedor de Oracle guardaría DateOnly como texto.
        builder
            .Property(c => c.Inicio)
            .HasColumnName("INICIO")
            .HasConversion(fecha => fecha!.Value.ToDateTime(TimeOnly.MinValue), valor => DateOnly.FromDateTime(valor))
            .HasColumnType("DATE");
        builder
            .Property(c => c.Fin)
            .HasColumnName("FIN")
            .HasConversion(fecha => fecha!.Value.ToDateTime(TimeOnly.MinValue), valor => DateOnly.FromDateTime(valor))
            .HasColumnType("DATE");
        builder.Property(c => c.Vigente).HasColumnName("VIGENTE");
        builder.Property(c => c.PublicadoPor).HasColumnName("PUBLICADO_POR");
    }
}
