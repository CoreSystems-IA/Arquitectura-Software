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
        // Estas se añaden con ALTER TABLE, que no va en EXECUTE IMMEDIATE: comillas sencillas.
        var resultados = string.Join(
            ", ",
            Enum.GetValues<ResultadoPrecalificacion>().Select(r => $"'{ValorCls.De(r)}'")
        );
        builder.ToTable("SOLICITUD_CREDITO", t =>
        {
            t.HasCheckConstraint("CK_SOLICITUD_RESULTADO", $"RESULTADO IN ({resultados})");
            t.HasCheckConstraint("CK_SOLICITUD_CAPACIDAD", "CAPACIDAD_PAGO >= 0");
            t.HasCheckConstraint(
                "CK_SOLICITUD_PRECALIFICACION",
                "RESULTADO IS NULL OR (CAPACIDAD_PAGO IS NOT NULL AND ID_SIMULACION_ELEGIDA IS NOT NULL "
                    + "AND ID_REGLA_PRECALIFICACION IS NOT NULL AND PRECALIFICADO_EN IS NOT NULL)"
            );
            t.HasCheckConstraint(
                "CK_SOLICITUD_RESOLUCION",
                "ESTADO NOT IN ('EN_RESOLUCION', 'APROBADA', 'NEGADA') "
                    + "OR (RESULTADO IS NOT NULL AND RESULTADO IN ('APTO', 'A_REVISAR'))"
            );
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

        builder.Property(s => s.SimulacionElegidaEn).HasColumnName("SIMULACION_ELEGIDA_EN");
        builder
            .Property(s => s.Resultado)
            .HasColumnName("RESULTADO")
            .HasConversion(r => ValorCls.De(r!.Value), t => ValorCls.A<ResultadoPrecalificacion>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(s => s.CapacidadPago).HasColumnName("CAPACIDAD_PAGO").HasPrecision(14, 2);
        builder.Property(s => s.ResultadoCondicionado).HasColumnName("RESULTADO_CONDICIONADO");
        builder.Property(s => s.IdReglaPrecalificacion).HasColumnName("ID_REGLA_PRECALIFICACION");
        builder
            .Property(s => s.VersionReglas)
            .HasColumnName("VERSION_REGLAS")
            .HasMaxLength(SolicitudCredito.LargoVersionReglas);
        builder.Property(s => s.PrecalificadoEn).HasColumnName("PRECALIFICADO_EN").IsConcurrencyToken();
        builder
            .Property(s => s.NumeroCasoRevision)
            .HasColumnName("NUMERO_CASO_REVISION")
            .HasMaxLength(SolicitudCredito.LargoCaso);
        builder
            .HasIndex(s => s.NumeroCasoRevision)
            .IsUnique()
            .HasDatabaseName("UQ_SOLICITUD_CASO_REVISION")
            .HasFilter(null);
        builder.Ignore(s => s.Factores);
        builder.OwnsMany<SolicitudFactor>("_factores", hija =>
        {
            const string Id = "ID_SOLICITUD";
            hija.ToTable("SOLICITUD_FACTOR", t => t.HasCheckConstraint("CK_FACTOR_ORDEN", "ORDEN > 0"));
            hija.WithOwner().HasForeignKey(Id);
            hija.Property(f => f.Orden).HasColumnName("ORDEN").HasPrecision(5).ValueGeneratedNever();
            hija.Property(f => f.Descripcion)
                .HasColumnName("DESCRIPCION")
                .HasMaxLength(SolicitudCredito.LargoFactor)
                .IsRequired();
            hija.Property<Guid>(Id).HasColumnName(Id);
            hija.HasKey(Id, nameof(SolicitudFactor.Orden));
        });

        builder.Ignore(s => s.Documentos);
        builder.Ignore(s => s.AdmiteResolucion);
        builder.Ignore(s => s.Editable);
        builder.OwnsMany<SolicitudDocumento>("_documentos", hija =>
        {
            const string Id = "ID_SOLICITUD";
            hija.ToTable("SOLICITUD_DOCUMENTO");
            hija.WithOwner().HasForeignKey(Id);
            hija.Property(d => d.Documento).HasColumnName("DOCUMENTO").HasMaxLength(SolicitudCredito.LargoDocumento);
            hija.Property(d => d.RecibidoEn).HasColumnName("RECIBIDO_EN");
            hija.Property(d => d.RegistradoPor).HasColumnName("REGISTRADO_POR");
            hija.Property<Guid>(Id).HasColumnName(Id);
            hija.HasKey(Id, nameof(SolicitudDocumento.Documento));
        });

        builder.HasIndex(s => s.IdLead).IsUnique().HasDatabaseName("UQ_SOLICITUD_LEAD");
    }
}

public sealed class AsesorLeadConfiguracion : IEntityTypeConfiguration<AsesorLead>
{
    public void Configure(EntityTypeBuilder<AsesorLead> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ASESOR_LEAD");
        builder.HasKey(a => a.IdLead);
        builder.Property(a => a.IdLead).HasColumnName("ID_LEAD").ValueGeneratedNever();
        builder.Property(a => a.IdAsesor).HasColumnName("ID_ASESOR");
        builder.Property(a => a.AsignadoEn).HasColumnName("ASIGNADO_EN");
        builder.Property(a => a.Version).HasColumnName("VERSION").IsConcurrencyToken();
    }
}
