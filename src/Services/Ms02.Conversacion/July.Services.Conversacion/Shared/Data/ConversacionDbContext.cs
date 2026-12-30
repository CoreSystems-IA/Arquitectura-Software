using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Conversaciones.Data;
using July.Services.Conversaciones.Models;
using July.Services.Shared.Recursos;
using Microsoft.EntityFrameworkCore;

namespace July.Services.Conversaciones.Shared.Data;

/// <summary>Esquema <c>ms02</c>.</summary>
public sealed class ConversacionDbContext(DbContextOptions<ConversacionDbContext> opciones)
    : JulyDbContext(opciones, NombresRecursos.Esquemas.Ms02)
{
    public DbSet<Conversacion> Conversaciones => Set<Conversacion>();

    public DbSet<Mensaje> Mensajes => Set<Mensaje>();

    public DbSet<PlantillaMensaje> Plantillas => Set<PlantillaMensaje>();

    public DbSet<Parametro> Parametros => Set<Parametro>();

    public DbSet<RetiroPendiente> Retiros => Set<RetiroPendiente>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.ApplyConfiguration(new ConversacionConfiguracion());
        modelBuilder.ApplyConfiguration(new MensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new PlantillaMensajeConfiguracion());
        modelBuilder.ApplyConfiguration(new ParametroConfiguracion());
        modelBuilder.ApplyConfiguration(new RetiroPendienteConfiguracion());
    }
}
