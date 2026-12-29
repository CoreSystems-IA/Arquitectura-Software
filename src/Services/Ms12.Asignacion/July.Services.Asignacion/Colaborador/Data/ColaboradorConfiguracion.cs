using July.BuildingBlocks.Security.Cifrado;
using July.Services.Asignacion.Models;
using July.Services.Shared.Enumeraciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace July.Services.Asignacion.Data;

/// <summary>Tablas <c>colaborador</c>, <c>asesor_comercial</c> y <c>asesor_linea</c> de DAT-02.</summary>
public sealed class ColaboradorConfiguracion(CifradorColumna cifrador) : IEntityTypeConfiguration<Models.Colaborador>
{
    public void Configure(EntityTypeBuilder<Models.Colaborador> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        // shortcut: el proveedor de Oracle mete el CHECK en EXECUTE IMMEDIATE '…' sin escapar; por eso van dobles.
        var roles = string.Join(", ", Enum.GetValues<RolColaborador>().Select(r => $"''{ValorCls.De(r)}''"));
        builder.UseTptMappingStrategy();
        builder.ToTable("COLABORADOR", t =>
        {
            t.HasCheckConstraint("CK_COLABORADOR_ROL", $"ROL IN ({roles})");
            t.HasCheckConstraint(
                "CK_COLABORADOR_AGENCIA",
                "ROL NOT IN (''ASESOR'', ''AGENCIA'') OR AGENCIA_CODIGO IS NOT NULL"
            );
        });
        builder.HasKey(c => c.IdColaborador);
        builder.Property(c => c.IdColaborador).HasColumnName("ID_COLABORADOR").ValueGeneratedNever();
        builder.Property(c => c.Nombre).HasColumnName("NOMBRE").HasMaxLength(Models.Colaborador.LargoNombre);
        builder
            .Property(c => c.Rol)
            .HasColumnName("ROL")
            .HasConversion(r => ValorCls.De(r), t => ValorCls.A<RolColaborador>(t))
            .HasMaxLength(20)
            .IsUnicode(false);
        builder.Property(c => c.Agencia).HasColumnName("AGENCIA_CODIGO").HasMaxLength(Models.Colaborador.LargoAgencia);
        builder
            .Property(c => c.Correo)
            .HasColumnName("CORREO_CIFRADO")
            .HasColumnType("BLOB")
            .HasConversion(t => cifrador.Cifrar(t), b => cifrador.Descifrar(b));
        builder.Property(c => c.CorreoIndice).HasColumnName("CORREO_INDICE").HasMaxLength(32);
        builder.HasIndex(c => c.CorreoIndice).IsUnique().HasDatabaseName("UQ_COLABORADOR_CORREO");
    }
}

public sealed class AsesorComercialConfiguracion : IEntityTypeConfiguration<AsesorComercial>
{
    private const string Id = "ID_ASESOR";

    public void Configure(EntityTypeBuilder<AsesorComercial> builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.ToTable("ASESOR_COMERCIAL");
        builder.Property(a => a.Disponible).HasColumnName("DISPONIBLE");
        builder.Property(a => a.Version).HasColumnName("VERSION").IsConcurrencyToken();
        builder.Ignore(a => a.Productos);
        builder.OwnsMany<AsesorLinea>("_lineas", hija =>
        {
            hija.ToTable("ASESOR_LINEA");
            hija.WithOwner().HasForeignKey(Id);
            hija.Property<Guid>(Id).HasColumnName(Id);
            hija.Property(l => l.LineaCodigo).HasColumnName("LINEA_CODIGO").HasMaxLength(AsesorComercial.LargoLinea);
            hija.HasKey(Id, nameof(AsesorLinea.LineaCodigo));
        });
    }
}
