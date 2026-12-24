using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Conversaciones.Data;

/// <summary>Tablas <c>plantilla_mensaje</c> y <c>plantilla_opcion</c> de DAT-02.</summary>
public sealed class PlantillaMensajeConfiguracion : IEntityTypeConfiguration<PlantillaMensaje>
{
    public void Configure(EntityTypeBuilder<PlantillaMensaje> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("PLANTILLA_MENSAJE", t =>
        {
            t.HasCheckConstraint("CK_PLANTILLA_TIPO", $"TIPO IN ({Sql.Lista<TipoPlantilla>()})");
            t.HasCheckConstraint(
                "CK_PLANTILLA_PROVEEDOR",
                "TIPO NOT IN (''RETOMA'', ''RECORDATORIO'', ''REACTIVACION'') OR PLANTILLA_PROVEEDOR IS NOT NULL"
            );
        });
        builder.HasKey(p => p.IdPlantilla);
        builder.Property(p => p.IdPlantilla).HasColumnName("ID_PLANTILLA").ValueGeneratedNever();
        builder
            .Property(p => p.Tipo)
            .HasColumnName("TIPO")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<TipoPlantilla>(v))
            .HasMaxLength(20)
            .IsUnicode(false);
        // DAT-02 usa '' cuando no hay clave; para Oracle eso es nulo.
        builder.Property(p => p.Clave).HasColumnName("CLAVE").HasMaxLength(PlantillaMensaje.LargoClave);
        builder.Property(p => p.Version).HasColumnName("VERSION").HasMaxLength(PlantillaMensaje.LargoVersion);
        builder.Property(p => p.Vigente).HasColumnName("VIGENTE");
        builder.Property(p => p.PublicadoPor).HasColumnName("PUBLICADO_POR");
        builder.Property(p => p.PublicadoEn).HasColumnName("PUBLICADO_EN");
        builder.Property(p => p.Texto).HasColumnName("TEXTO").HasColumnType("NCLOB");
        builder
            .Property(p => p.PlantillaProveedor)
            .HasColumnName("PLANTILLA_PROVEEDOR")
            .HasMaxLength(PlantillaMensaje.LargoProveedor);
        builder.OwnsMany(
            p => p.Opciones,
            o =>
            {
                o.ToTable("PLANTILLA_OPCION", t => t.HasCheckConstraint("CK_PLANTILLA_OPCION_ORDEN", "ORDEN > 0"));
                o.WithOwner().HasForeignKey("ID_PLANTILLA");
                o.Property(x => x.Orden).HasColumnName("ORDEN").ValueGeneratedNever();
                o.Property(x => x.Texto).HasColumnName("TEXTO").HasMaxLength(PlantillaMensaje.LargoOpcion);
                o.HasKey("ID_PLANTILLA", nameof(OpcionPlantilla.Orden));
            }
        );
        builder
            .HasIndex(p => new
            {
                p.Tipo,
                p.Clave,
                p.Version,
            })
            .IsUnique()
            .HasDatabaseName("UQ_PLANTILLA_VERSION");
    }
}
