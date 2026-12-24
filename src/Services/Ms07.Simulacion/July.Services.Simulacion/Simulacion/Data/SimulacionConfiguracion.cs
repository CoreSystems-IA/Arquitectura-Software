using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Simulaciones.Data;

/// <summary>
/// Tabla <c>simulacion</c> de DAT-02 en Oracle, sin claves foráneas a otros esquemas, más <c>LINEA_CODIGO</c> y
/// <c>LINEA_VERSION</c>.
/// </summary>
public sealed class SimulacionConfiguracion : IEntityTypeConfiguration<Models.Simulacion>
{
    public void Configure(EntityTypeBuilder<Models.Simulacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var origenes = string.Join(", ", Enum.GetValues<OrigenSimulacion>().Select(o => $"''{ValorCls.De(o)}''"));
        builder.ToTable("SIMULACION", t =>
        {
            t.HasCheckConstraint("CK_SIMULACION_ORIGEN", $"ORIGEN IN ({origenes})");
            t.HasCheckConstraint("CK_SIMULACION_MONTO", "MONTO > 0");
            t.HasCheckConstraint("CK_SIMULACION_PLAZO", "PLAZO > 0");
            t.HasCheckConstraint("CK_SIMULACION_TASA", "TASA >= 0 AND TASA < 1");
            t.HasCheckConstraint("CK_SIMULACION_CUOTA", "CUOTA_MENSUAL > 0");
            t.HasCheckConstraint("CK_SIMULACION_INTERESES", "INTERESES >= 0");
            t.HasCheckConstraint("CK_SIMULACION_SEGUROS", "SEGUROS >= 0");
            t.HasCheckConstraint("CK_SIMULACION_CARGOS", "CARGOS >= 0");
            t.HasCheckConstraint("CK_SIMULACION_TOTAL", "TOTAL_PAGAR = MONTO + INTERESES + SEGUROS + CARGOS");
        });

        builder.HasKey(s => s.IdSimulacion);
        builder.Property(s => s.IdSimulacion).HasColumnName("ID_SIMULACION").ValueGeneratedNever();
        builder.Property(s => s.IdSolicitud).HasColumnName("ID_SOLICITUD");
        builder.Property(s => s.IdLineaVersion).HasColumnName("ID_LINEA_VERSION");
        builder.Property(s => s.LineaCodigo).HasColumnName("LINEA_CODIGO").HasMaxLength(Models.Simulacion.LargoLinea);
        builder
            .Property(s => s.LineaVersion)
            .HasColumnName("LINEA_VERSION")
            .HasMaxLength(Models.Simulacion.LargoVersion);
        builder
            .Property(s => s.Origen)
            .HasColumnName("ORIGEN")
            .HasConversion(o => ValorCls.De(o), t => ValorCls.A<OrigenSimulacion>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(s => s.Monto).HasColumnName("MONTO").HasPrecision(14, 2);
        builder.Property(s => s.Plazo).HasColumnName("PLAZO").HasColumnType("NUMBER(5)");
        builder.Property(s => s.Tasa).HasColumnName("TASA").HasPrecision(7, 4);
        builder.Property(s => s.CuotaMensual).HasColumnName("CUOTA_MENSUAL").HasPrecision(14, 2);
        builder.Property(s => s.Intereses).HasColumnName("INTERESES").HasPrecision(14, 2);
        builder.Property(s => s.Seguros).HasColumnName("SEGUROS").HasPrecision(14, 2);
        builder.Property(s => s.Cargos).HasColumnName("CARGOS").HasPrecision(14, 2);
        builder.Property(s => s.TotalPagar).HasColumnName("TOTAL_PAGAR").HasPrecision(14, 2);
        builder.Property(s => s.CalculadaEn).HasColumnName("CALCULADA_EN");

        builder.HasIndex(s => s.IdSolicitud).HasDatabaseName("IX_SIMULACION_SOLICITUD");
    }
}
