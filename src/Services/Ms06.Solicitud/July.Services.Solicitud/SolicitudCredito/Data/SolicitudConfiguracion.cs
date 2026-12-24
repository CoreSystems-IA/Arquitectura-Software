using July.Services.Shared.Enumeraciones;
using July.Services.Solicitudes.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Solicitudes.Data;

/// <summary>
/// Tabla <c>solicitud_credito</c> de DAT-02 en Oracle, sin claves foráneas a otros esquemas, más
/// <c>ID_PROSPECTO</c> y <c>LINEA_CODIGO</c>.
/// </summary>
public sealed class SolicitudConfiguracion : IEntityTypeConfiguration<SolicitudCredito>
{
    public void Configure(EntityTypeBuilder<SolicitudCredito> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoSolicitud>().Select(e => $"''{ValorCls.De(e)}''"));
        builder.ToTable("SOLICITUD_CREDITO", t =>
        {
            t.HasCheckConstraint("CK_SOLICITUD_ESTADO", $"ESTADO IN ({estados})");
            t.HasCheckConstraint("CK_SOLICITUD_MONTO", "MONTO > 0");
            t.HasCheckConstraint("CK_SOLICITUD_PLAZO", "PLAZO > 0");
            t.HasCheckConstraint("CK_SOLICITUD_INGRESOS_VALOR", "INGRESOS_MENSUALES >= 0");
            t.HasCheckConstraint(
                "CK_SOLICITUD_INGRESOS",
                "(INGRESOS_MENSUALES IS NULL AND INGRESOS_ORIGEN IS NULL) "
                    + "OR (INGRESOS_MENSUALES IS NOT NULL AND INGRESOS_ORIGEN IS NOT NULL)"
            );
            t.HasCheckConstraint(
                "CK_SOLICITUD_ACTIVIDAD",
                "(ACTIVIDAD_ECONOMICA IS NULL AND ACTIVIDAD_ORIGEN IS NULL) "
                    + "OR (ACTIVIDAD_ECONOMICA IS NOT NULL AND ACTIVIDAD_ORIGEN IS NOT NULL)"
            );
            t.HasCheckConstraint(
                "CK_SOLICITUD_COMPLETA",
                "ESTADO = ''EN_CAPTURA'' OR (MONTO IS NOT NULL AND PLAZO IS NOT NULL AND DESTINO IS NOT NULL "
                    + "AND INGRESOS_MENSUALES IS NOT NULL AND ACTIVIDAD_ECONOMICA IS NOT NULL)"
            );
        });

        builder.HasKey(s => s.IdSolicitud);
        builder.Property(s => s.IdSolicitud).HasColumnName("ID_SOLICITUD").ValueGeneratedNever();
        builder.Property(s => s.IdLead).HasColumnName("ID_LEAD");
        builder.Property(s => s.IdProspecto).HasColumnName("ID_PROSPECTO");

        // Todo lo que cambia es token de concurrencia: nadie escribe sobre lo que no leyó.
        builder
            .Property(s => s.LineaCodigo)
            .HasColumnName("LINEA_CODIGO")
            .HasMaxLength(SolicitudCredito.LargoLinea)
            .IsConcurrencyToken();
        builder.Property(s => s.Monto).HasColumnName("MONTO").HasPrecision(14, 2).IsConcurrencyToken();
        builder.Property(s => s.Plazo).HasColumnName("PLAZO").HasColumnType("NUMBER(5)").IsConcurrencyToken();
        builder
            .Property(s => s.Destino)
            .HasColumnName("DESTINO")
            .HasMaxLength(SolicitudCredito.LargoDestino)
            .IsConcurrencyToken();
        builder
            .Property(s => s.IngresosMensuales)
            .HasColumnName("INGRESOS_MENSUALES")
            .HasPrecision(14, 2)
            .IsConcurrencyToken();
        builder
            .Property(s => s.IngresosOrigen)
            .HasColumnName("INGRESOS_ORIGEN")
            .HasConversion(o => ValorCls.De(o!.Value), t => ValorCls.A<OrigenDato>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder
            .Property(s => s.ActividadEconomica)
            .HasColumnName("ACTIVIDAD_ECONOMICA")
            .HasMaxLength(SolicitudCredito.LargoActividad)
            .IsConcurrencyToken();
        builder
            .Property(s => s.ActividadOrigen)
            .HasColumnName("ACTIVIDAD_ORIGEN")
            .HasConversion(o => ValorCls.De(o!.Value), t => ValorCls.A<OrigenDato>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder
            .Property(s => s.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoSolicitud>(t))
            .HasMaxLength(20)
            .IsUnicode(false)
            .IsConcurrencyToken();
        builder.Property(s => s.CreadaEn).HasColumnName("CREADA_EN");
        builder.Property(s => s.IdSimulacionElegida).HasColumnName("ID_SIMULACION_ELEGIDA").IsConcurrencyToken();

        builder.HasIndex(s => s.IdLead).IsUnique().HasDatabaseName("UQ_SOLICITUD_LEAD");
    }
}
