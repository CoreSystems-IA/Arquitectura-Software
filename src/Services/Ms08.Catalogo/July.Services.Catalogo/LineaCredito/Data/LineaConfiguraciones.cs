using July.Services.Catalogo.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Catalogo.Data;

/// <summary>Tabla <c>linea_credito</c> de DAT-02.</summary>
public sealed class LineaConfiguracion : IEntityTypeConfiguration<Linea>
{
    public void Configure(EntityTypeBuilder<Linea> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("LINEA_CREDITO");
        builder.HasKey(l => l.Codigo);
        builder.Property(l => l.Codigo).HasColumnName("CODIGO").HasMaxLength(LineaCredito.LargoCodigo);
    }
}

/// <summary>
/// Tabla <c>linea_credito_version</c> y sus tres tablas hijas. El índice de «una sola vigente» va en la
/// migración: Oracle no admite índices con <c>WHERE</c>.
/// </summary>
public sealed class LineaCreditoConfiguracion : IEntityTypeConfiguration<LineaCredito>
{
    private const string Version = "ID_LINEA_VERSION";

    public void Configure(EntityTypeBuilder<LineaCredito> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("LINEA_CREDITO_VERSION", t =>
        {
            t.HasCheckConstraint("CK_LINEA_TASA", "TASA >= 0 AND TASA < 1");
            t.HasCheckConstraint("CK_LINEA_MONTO_MINIMO", "MONTO_MINIMO > 0");
            t.HasCheckConstraint("CK_LINEA_MONTOS", "MONTO_MAXIMO >= MONTO_MINIMO");
            t.HasCheckConstraint("CK_LINEA_SEGURO", "SEGURO_TASA_MENSUAL >= 0");
            t.HasCheckConstraint("CK_LINEA_CARGOS", "CARGOS_FIJOS >= 0");
        });
        builder.HasKey(v => v.IdLineaVersion);
        builder.Property(v => v.IdLineaVersion).HasColumnName(Version).ValueGeneratedNever();
        builder.Property(v => v.Codigo).HasColumnName("LINEA_CODIGO").HasMaxLength(LineaCredito.LargoCodigo);
        builder.Property(v => v.Version).HasColumnName("VERSION").HasMaxLength(LineaCredito.LargoVersion);
        builder.Property(v => v.Vigente).HasColumnName("VIGENTE");
        builder.Property(v => v.PublicadoPor).HasColumnName("PUBLICADO_POR");
        builder.Property(v => v.PublicadoEn).HasColumnName("PUBLICADO_EN");
        builder.Property(v => v.Nombre).HasColumnName("NOMBRE").HasMaxLength(LineaCredito.LargoNombre);
        builder.Property(v => v.Tasa).HasColumnName("TASA").HasPrecision(7, 4);
        builder.Property(v => v.MontoMinimo).HasColumnName("MONTO_MINIMO").HasPrecision(14, 2);
        builder.Property(v => v.MontoMaximo).HasColumnName("MONTO_MAXIMO").HasPrecision(14, 2);
        builder.Property(v => v.SeguroTasaMensual).HasColumnName("SEGURO_TASA_MENSUAL").HasPrecision(7, 4);
        builder.Property(v => v.CargosFijos).HasColumnName("CARGOS_FIJOS").HasPrecision(14, 2);
        builder.Ignore(v => v.Plazos);
        builder.Ignore(v => v.PalabrasClave);
        builder.Ignore(v => v.Requisitos);
        builder.Ignore(v => v.RequisitosAfiliacion);
        builder
            .HasOne<Linea>()
            .WithMany()
            .HasForeignKey(v => v.Codigo)
            .OnDelete(DeleteBehavior.Restrict)
            .HasConstraintName("FK_LINEA_VERSION");
        builder.HasIndex(v => new { v.Codigo, v.Version }).IsUnique().HasDatabaseName("UQ_LINEA_VERSION");

        builder.OwnsMany<LineaPlazo>("_plazos", hija =>
        {
            hija.ToTable("LINEA_PLAZO", t => t.HasCheckConstraint("CK_LINEA_PLAZO", "PLAZO_MESES > 0"));
            hija.WithOwner().HasForeignKey(Version);
            hija.Property(p => p.Meses).HasColumnName("PLAZO_MESES").HasPrecision(5).ValueGeneratedNever();
            hija.Property<Guid>(Version).HasColumnName(Version);
            hija.HasKey(Version, nameof(LineaPlazo.Meses));
        });
        builder.OwnsMany<LineaPalabraClave>("_palabras", hija =>
        {
            hija.ToTable("LINEA_PALABRA_CLAVE");
            hija.WithOwner().HasForeignKey(Version);
            hija.Property(p => p.Palabra).HasColumnName("PALABRA").HasMaxLength(LineaCredito.LargoPalabra);
            hija.Property<Guid>(Version).HasColumnName(Version);
            hija.HasKey(Version, nameof(LineaPalabraClave.Palabra));
        });
        builder.OwnsMany<LineaRequisito>("_requisitos", hija =>
        {
            // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
            hija.ToTable("LINEA_REQUISITO", t =>
            {
                t.HasCheckConstraint("CK_REQUISITO_TIPO", "TIPO IN (''LINEA'', ''AFILIACION'')");
                t.HasCheckConstraint("CK_REQUISITO_ORDEN", "ORDEN > 0");
            });
            hija.WithOwner().HasForeignKey(Version);
            hija.Property(r => r.Tipo)
                .HasColumnName("TIPO")
                .HasConversion(
                    tipo => tipo == TipoRequisito.Linea ? "LINEA" : "AFILIACION",
                    texto => texto == "LINEA" ? TipoRequisito.Linea : TipoRequisito.Afiliacion
                )
                .HasMaxLength(10)
                .IsUnicode(false);
            hija.Property(r => r.Orden).HasColumnName("ORDEN").HasPrecision(5).ValueGeneratedNever();
            hija.Property(r => r.Descripcion).HasColumnName("DESCRIPCION").HasMaxLength(LineaCredito.LargoRequisito);
            hija.Property<Guid>(Version).HasColumnName(Version);
            hija.HasKey(Version, nameof(LineaRequisito.Tipo), nameof(LineaRequisito.Orden));
        });
    }
}

public sealed class LineaTasaConfiguracion : IEntityTypeConfiguration<LineaTasa>
{
    public void Configure(EntityTypeBuilder<LineaTasa> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("LINEA_TASA", t => t.HasCheckConstraint("CK_TASA_APROBADA", "TASA >= 0 AND TASA < 1"));
        builder.HasKey(t => t.Clave);
        // Hasta el largo de una clave de PARAMETRO.
        builder.Property(t => t.Clave).HasColumnName("LINEA_CLAVE").HasMaxLength(60);
        builder.Property(t => t.Tasa).HasColumnName("TASA").HasPrecision(7, 4);
        builder.Property(t => t.AprobadoPor).HasColumnName("APROBADO_POR");
        builder.Property(t => t.OcurridoEn).HasColumnName("OCURRIDO_EN");
        builder.Property(t => t.Revision).HasColumnName("REVISION").IsConcurrencyToken();
    }
}
