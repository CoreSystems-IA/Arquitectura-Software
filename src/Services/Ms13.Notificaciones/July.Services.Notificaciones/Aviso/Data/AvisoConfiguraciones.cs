using July.Services.Notificaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Notificaciones.Data;

/// <summary>Tablas <c>AVISO</c>, <c>AVISO_ENVIO</c> y <c>AVISO_LECTURA</c> (fuera de DAT-01).</summary>
public sealed class AvisoConfiguraciones
    : IEntityTypeConfiguration<Aviso>,
        IEntityTypeConfiguration<EnvioAviso>,
        IEntityTypeConfiguration<LecturaAviso>
{
    public void Configure(EntityTypeBuilder<Aviso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        // shortcut: el proveedor de Oracle no escapa el CHECK en EXECUTE IMMEDIATE; por eso van dobles.
        var estados = string.Join(", ", Enum.GetValues<EstadoAviso>().Select(e => $"''{ValorCls.De(e)}''"));
        builder.ToTable("AVISO", t =>
        {
            t.HasCheckConstraint("CK_AVISO_ESTADO", $"ESTADO IN ({estados})");
            t.HasCheckConstraint(
                "CK_AVISO_DESTINO",
                "(ROL_DESTINO IS NULL AND ID_COLABORADOR IS NOT NULL) "
                    + "OR (ROL_DESTINO IS NOT NULL AND ID_COLABORADOR IS NULL)"
            );
        });

        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).HasColumnName("ID_AVISO").ValueGeneratedNever();
        builder
            .Property(a => a.RolDestino)
            .HasColumnName("ROL_DESTINO")
            .HasConversion(r => ValorCls.De(r!.Value), t => ValorCls.A<RolColaborador>(t))
            .HasMaxLength(30)
            .IsUnicode(false);
        builder.Property(a => a.IdColaborador).HasColumnName("ID_COLABORADOR");
        builder.Property(a => a.Agencia).HasColumnName("AGENCIA").HasMaxLength(Aviso.LargoAgencia).IsUnicode(false);
        builder.Property(a => a.Contenido).HasColumnName("CONTENIDO").HasMaxLength(Aviso.LargoContenido).IsRequired();
        builder
            .Property(a => a.Estado)
            .HasColumnName("ESTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoAviso>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(a => a.Intentos).HasColumnName("INTENTOS");
        builder.Property(a => a.ProximoIntento).HasColumnName("PROXIMO_INTENTO");
        builder.Property(a => a.CreadoEn).HasColumnName("CREADO_EN");
        builder.Property(a => a.Version).HasColumnName("VERSION_FILA").IsConcurrencyToken();

        builder.HasIndex(a => new { a.Estado, a.ProximoIntento }).HasDatabaseName("IX_AVISO_PENDIENTE");
        builder.HasIndex(a => a.CreadoEn).HasDatabaseName("IX_AVISO_CREADO");
    }

    public void Configure(EntityTypeBuilder<EnvioAviso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("AVISO_ENVIO");
        builder.HasKey(e => new { e.IdAviso, e.Intento });
        builder.Property(e => e.IdAviso).HasColumnName("ID_AVISO");
        builder.Property(e => e.Intento).HasColumnName("INTENTO").ValueGeneratedNever();
        builder.Property(e => e.Fecha).HasColumnName("FECHA");
        builder
            .Property(e => e.Resultado)
            .HasColumnName("RESULTADO")
            .HasConversion(e => ValorCls.De(e), t => ValorCls.A<EstadoAviso>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(e => e.Motivo).HasColumnName("MOTIVO").HasMaxLength(40).IsUnicode(false);
        builder.HasOne<Aviso>().WithMany().HasForeignKey(e => e.IdAviso);
    }

    public void Configure(EntityTypeBuilder<LecturaAviso> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("AVISO_LECTURA");
        builder.HasKey(l => new { l.IdAviso, l.IdColaborador });
        builder.Property(l => l.IdAviso).HasColumnName("ID_AVISO");
        builder.Property(l => l.IdColaborador).HasColumnName("ID_COLABORADOR");
        builder.Property(l => l.LeidoEn).HasColumnName("LEIDO_EN");
        builder.HasOne<Aviso>().WithMany().HasForeignKey(l => l.IdAviso);
    }
}
