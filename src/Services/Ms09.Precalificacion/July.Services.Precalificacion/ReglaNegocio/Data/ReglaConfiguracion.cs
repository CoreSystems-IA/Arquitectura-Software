using July.Services.Precalificaciones.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Precalificaciones.Data;

/// <summary>
/// Tablas <c>regla_negocio</c> y <c>regla_parametro</c> de DAT-02. El índice de «una sola vigente» va en la
/// migración: Oracle no admite índices con <c>WHERE</c>.
/// </summary>
public sealed class ReglaConfiguracion : IEntityTypeConfiguration<ReglaNegocio>
{
    private const string Id = "ID_REGLA";

    public void Configure(EntityTypeBuilder<ReglaNegocio> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        builder.ToTable("REGLA_NEGOCIO", t =>
            t.HasCheckConstraint("CK_REGLA_TIPO", $"TIPO = ''{ValorCls.De(TipoRegla.Precalificacion)}''")
        );
        builder.HasKey(r => r.IdRegla);
        builder.Property(r => r.IdRegla).HasColumnName(Id).ValueGeneratedNever();
        builder
            .Property(r => r.Tipo)
            .HasColumnName("TIPO")
            .HasConversion(t => ValorCls.De(t), t => ValorCls.A<TipoRegla>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(r => r.Version).HasColumnName("VERSION").HasMaxLength(ReglaNegocio.LargoVersion);
        builder.Property(r => r.Vigente).HasColumnName("VIGENTE");
        builder.Property(r => r.PublicadoPor).HasColumnName("PUBLICADO_POR");
        builder.Property(r => r.PublicadoEn).HasColumnName("PUBLICADO_EN");
        builder.Ignore(r => r.Parametros);
        builder.Ignore(r => r.PorcentajeMaximoCuota);
        builder.Ignore(r => r.UmbralRevision);
        builder.Ignore(r => r.EdadMinima);
        builder.Ignore(r => r.EdadMaxima);
        builder.HasIndex(r => new { r.Tipo, r.Version }).IsUnique().HasDatabaseName("UQ_REGLA_VERSION");

        builder.OwnsMany<ReglaParametro>("_parametros", hija =>
        {
            hija.ToTable("REGLA_PARAMETRO");
            hija.WithOwner().HasForeignKey(Id);
            hija.Property(p => p.Clave).HasColumnName("CLAVE").HasMaxLength(ReglaNegocio.LargoClave);
            hija.Property(p => p.Valor).HasColumnName("VALOR").HasMaxLength(ReglaNegocio.LargoValor);
            hija.Property<Guid>(Id).HasColumnName(Id);
            hija.HasKey(Id, nameof(ReglaParametro.Clave));
        });
    }
}
