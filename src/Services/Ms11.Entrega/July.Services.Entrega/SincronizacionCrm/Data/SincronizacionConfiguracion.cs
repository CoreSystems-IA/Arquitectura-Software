using July.Services.Entrega.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Entrega.Data;

/// <summary>Tabla <c>SINCRONIZACION_CRM</c>: la bandeja de salida y el mapeo <c>idCRM</c>.</summary>
public sealed class SincronizacionConfiguracion : IEntityTypeConfiguration<SincronizacionCrm>
{
    public void Configure(EntityTypeBuilder<SincronizacionCrm> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // shortcut: el proveedor de Oracle no escapa el CHECK en EXECUTE IMMEDIATE; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoSincronizacion>().Select(e => $"''{ValorCls.De(e)}''"));
        builder.ToTable("SINCRONIZACION_CRM", t =>
            t.HasCheckConstraint("CK_SINCRONIZACION_ESTADO", $"ESTADO IN ({estados})")
        );

        builder.HasKey(s => s.IdLead);
        builder.Property(s => s.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder.Property(s => s.Revision).HasColumnName("REVISION").IsConcurrencyToken();
        builder.Property(s => s.Version).HasColumnName("VERSION_DATOS");
        builder
            .Property(s => s.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoSincronizacion>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(s => s.Huella).HasColumnName("HUELLA").HasColumnType("RAW(32)");
        builder.Property(s => s.IdCrm).HasColumnName("ID_CRM").HasMaxLength(64).IsUnicode(false);
        builder.Property(s => s.IdCrmCompartido).HasColumnName("ID_CRM_COMPARTIDO").HasMaxLength(64).IsUnicode(false);
        builder.Property(s => s.Intentos).HasColumnName("INTENTOS");
        builder.Property(s => s.ProximoIntento).HasColumnName("PROXIMO_INTENTO");
        builder.Property(s => s.EnVueloHasta).HasColumnName("EN_VUELO_HASTA");
        builder.Property(s => s.SincronizadoEn).HasColumnName("SINCRONIZADO_EN");
        builder.Property(s => s.ActualizadoEn).HasColumnName("ACTUALIZADO_EN");
        builder.Property(s => s.CierreAvisadoEn).HasColumnName("CIERRE_AVISADO_EN");

        builder.HasIndex(s => s.IdCrm).IsUnique().HasDatabaseName("UQ_SINCRONIZACION_ID_CRM").HasFilter(null);
        builder.HasIndex(s => new { s.Estado, s.ProximoIntento }).HasDatabaseName("IX_SINCRONIZACION_PENDIENTE");
    }
}
