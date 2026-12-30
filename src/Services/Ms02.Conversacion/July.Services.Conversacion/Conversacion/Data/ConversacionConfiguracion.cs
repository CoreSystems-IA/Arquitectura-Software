using July.Services.Conversaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Conversaciones.Data;

/// <summary>Tabla <c>conversacion</c> de DAT-02, sin claves foráneas a otros esquemas.</summary>
public sealed class ConversacionConfiguracion : IEntityTypeConfiguration<Conversacion>
{
    public void Configure(EntityTypeBuilder<Conversacion> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("CONVERSACION", t =>
        {
            t.HasCheckConstraint("CK_CONVERSACION_CAMPO", $"CAMPO_POR_CORREGIR IN ({Sql.Lista<CampoSolicitud>()})");
            t.HasCheckConstraint("CK_CONVERSACION_CANAL", $"CANAL IN ({Sql.Lista<TipoCanal>()})");
            t.HasCheckConstraint("CK_CONVERSACION_ESTADO", $"ESTADO IN ({Sql.Lista<EstadoConversacion>()})");
            t.HasCheckConstraint("CK_CONVERSACION_TOKEN", "CANAL = ''WEB'' OR TOKEN_SESION_HASH IS NULL");
            t.HasCheckConstraint(
                "CK_CONVERSACION_DERIVADA",
                "ESTADO <> ''DERIVADA'' OR ID_ASESOR_ASIGNADO IS NOT NULL"
            );
            t.HasCheckConstraint("CK_CONVERSACION_CAMPANA", "CAMPANA_CODIGO IS NULL OR CAMPANA_ETIQUETA IS NOT NULL");
        });
        builder.HasKey(c => c.IdConversacion);
        builder.Property(c => c.IdConversacion).HasColumnName("ID_CONVERSACION").ValueGeneratedNever();
        builder.Property(c => c.IdProspecto).HasColumnName("ID_PROSPECTO");
        builder
            .Property(c => c.Canal)
            .HasColumnName("CANAL")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<TipoCanal>(v))
            .HasMaxLength(10)
            .IsUnicode(false);
        builder
            .Property(c => c.CampanaEtiqueta)
            .HasColumnName("CAMPANA_ETIQUETA")
            .HasMaxLength(Conversacion.LargoEtiqueta);
        builder.Property(c => c.CampanaCodigo).HasColumnName("CAMPANA_CODIGO").HasMaxLength(60);
        builder.Property(c => c.TokenSesionHash).HasColumnName("TOKEN_SESION_HASH").HasMaxLength(32);
        builder
            .Property(c => c.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<EstadoConversacion>(v))
            .HasMaxLength(12)
            .IsUnicode(false);
        builder.Property(c => c.UltimoPaso).HasColumnName("ULTIMO_PASO").HasMaxLength(12);
        builder.Property(c => c.FechaUltimaActividad).HasColumnName("FECHA_ULTIMA_ACTIVIDAD");
        builder.Property(c => c.IdAsesorAsignado).HasColumnName("ID_ASESOR_ASIGNADO");
        builder.Property(c => c.AbiertaEn).HasColumnName("ABIERTA_EN");

        // Provisionales: DAT-02 no las tiene.
        builder.Property(c => c.LineaPropuesta).HasColumnName("LINEA_PROPUESTA").HasMaxLength(20);
        builder.Property(c => c.Necesidad).HasColumnName("NECESIDAD").HasColumnType("NCLOB");
        builder.Property(c => c.NumeroSeguimiento).HasColumnName("NUMERO_SEGUIMIENTO").HasMaxLength(20);
        builder.Property(c => c.VersionAviso).HasColumnName("VERSION_AVISO").HasMaxLength(20);
        builder.Property(c => c.Version).HasColumnName("VERSION").IsConcurrencyToken();
        builder
            .Property(c => c.CampoPorCorregir)
            .HasColumnName("CAMPO_POR_CORREGIR")
            .HasConversion(v => ValorCls.De(v!.Value), v => ValorCls.A<CampoSolicitud>(v))
            .HasMaxLength(20)
            .IsUnicode(false);

        builder.Property(c => c.IdCitaPorConfirmar).HasColumnName("ID_CITA_POR_CONFIRMAR");
        builder.Property(c => c.PasoCita).HasColumnName("PASO_CITA").HasMaxLength(12);
        builder.Property(c => c.AgenciaPropuesta).HasColumnName("AGENCIA_PROPUESTA").HasMaxLength(10).IsUnicode(false);

        builder.HasMany(c => c.Historial).WithOne().HasForeignKey(m => m.IdConversacion);
        builder.HasIndex(c => c.IdProspecto).HasDatabaseName("IX_CONVERSACION_PROSPECTO");
        builder.HasIndex(c => new { c.Estado, c.FechaUltimaActividad }).HasDatabaseName("IX_CONVERSACION_ABANDONO");
    }
}

/// <summary>Tablas <c>mensaje</c>, <c>mensaje_opcion</c> y <c>mensaje_adjunto</c>.</summary>
public sealed class MensajeConfiguracion : IEntityTypeConfiguration<Mensaje>
{
    public void Configure(EntityTypeBuilder<Mensaje> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("MENSAJE", t =>
        {
            t.HasCheckConstraint("CK_MENSAJE_EMISOR_VALOR", $"EMISOR IN ({Sql.Lista<Emisor>()})");
            t.HasCheckConstraint("CK_MENSAJE_TIPO", $"TIPO IN ({Sql.Lista<TipoMensaje>()})");
            t.HasCheckConstraint(
                "CK_MENSAJE_EMISOR",
                "(EMISOR IN (''ASESOR'', ''COLABORADOR'') AND ID_COLABORADOR_EMISOR IS NOT NULL) OR "
                    + "(EMISOR NOT IN (''ASESOR'', ''COLABORADOR'') AND ID_COLABORADOR_EMISOR IS NULL)"
            );
        });
        builder.HasKey(m => m.IdMensaje);
        builder.Property(m => m.IdMensaje).HasColumnName("ID_MENSAJE").ValueGeneratedNever();
        builder.Property(m => m.IdConversacion).HasColumnName("ID_CONVERSACION");
        builder.Property(m => m.IdExterno).HasColumnName("ID_EXTERNO").HasMaxLength(128);
        builder
            .Property(m => m.Emisor)
            .HasColumnName("EMISOR")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<Emisor>(v))
            .HasMaxLength(12)
            .IsUnicode(false);
        builder.Property(m => m.IdColaboradorEmisor).HasColumnName("ID_COLABORADOR_EMISOR");
        builder.Property(m => m.IdColaboradorDestino).HasColumnName("ID_COLABORADOR_DESTINO");
        builder
            .Property(m => m.Tipo)
            .HasColumnName("TIPO")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<TipoMensaje>(v))
            .HasMaxLength(10)
            .IsUnicode(false);
        builder.Property(m => m.Contenido).HasColumnName("CONTENIDO").HasColumnType("NCLOB");
        builder.Property(m => m.FechaHora).HasColumnName("FECHA_HORA");

        builder.OwnsMany(
            m => m.Opciones,
            o =>
            {
                o.ToTable("MENSAJE_OPCION", t => t.HasCheckConstraint("CK_MENSAJE_OPCION_ORDEN", "ORDEN > 0"));
                o.WithOwner().HasForeignKey("ID_MENSAJE");
                o.Property(x => x.Orden).HasColumnName("ORDEN").ValueGeneratedNever();
                o.Property(x => x.Texto).HasColumnName("TEXTO").HasMaxLength(Mensaje.LargoOpcion);
                o.HasKey("ID_MENSAJE", nameof(OpcionMensaje.Orden));
            }
        );
        builder.OwnsMany(
            m => m.Adjuntos,
            a =>
            {
                a.ToTable("MENSAJE_ADJUNTO", t => t.HasCheckConstraint("CK_MENSAJE_ADJUNTO_ORDEN", "ORDEN > 0"));
                a.WithOwner().HasForeignKey("ID_MENSAJE");
                a.Property(x => x.Orden).HasColumnName("ORDEN").ValueGeneratedNever();
                a.Property(x => x.Url).HasColumnName("URL").HasMaxLength(Mensaje.LargoAdjunto);
                a.HasKey("ID_MENSAJE", nameof(AdjuntoMensaje.Orden));
            }
        );

        builder.HasIndex(m => m.IdExterno).IsUnique().HasDatabaseName("UX_MENSAJE_ID_EXTERNO");
        builder.HasIndex(m => new { m.IdConversacion, m.FechaHora }).HasDatabaseName("IX_MENSAJE_HISTORIAL");
    }
}

/// <summary>Tabla <c>retiro_pendiente</c>; DAT-02 no la tiene.</summary>
public sealed class RetiroPendienteConfiguracion : IEntityTypeConfiguration<RetiroPendiente>
{
    public void Configure(EntityTypeBuilder<RetiroPendiente> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("RETIRO_PENDIENTE", t =>
            t.HasCheckConstraint("CK_RETIRO_PENDIENTE_CANAL", $"CANAL IN ({Sql.Lista<TipoCanal>()})")
        );
        builder.HasKey(r => r.Clave);
        builder.Property(r => r.Clave).HasColumnName("CLAVE").HasMaxLength(64).IsUnicode(false);
        builder
            .Property(r => r.Canal)
            .HasColumnName("CANAL")
            .HasConversion(v => ValorCls.De(v), v => ValorCls.A<TipoCanal>(v))
            .HasMaxLength(10)
            .IsUnicode(false);
        builder.Property(r => r.TelefonoCifrado).HasColumnName("TELEFONO_CIFRADO").HasMaxLength(256).IsUnicode(false);
        builder.Property(r => r.RecibidoEn).HasColumnName("RECIBIDO_EN");
    }
}

internal static class Sql
{
    // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
    public static string Lista<TEnum>()
        where TEnum : struct, Enum => string.Join(", ", Enum.GetValues<TEnum>().Select(e => $"''{ValorCls.De(e)}''"));
}
