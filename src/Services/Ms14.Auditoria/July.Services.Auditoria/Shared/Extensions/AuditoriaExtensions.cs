using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Auditoria.Contracts;
using July.Services.Auditoria.Data;
using July.Services.Auditoria.Dtos.V1;
using July.Services.Auditoria.Features.ConsultarBitacora.V1;
using July.Services.Auditoria.Features.ConsultarEmbudo.V1;
using July.Services.Auditoria.Features.ConsultarRecorrido.V1;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Auditoria.Features.VerificarCadena.V1;
using July.Services.Auditoria.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace July.Services.Auditoria.Shared.Extensions;

public static class AuditoriaExtensions
{
    /// <summary>Todo MS-14: casos de uso, Oracle, consumidor y JWT interno. No publica nada.</summary>
    public static IHostApplicationBuilder AddAuditoria(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddAuditoriaCasosDeUso();
        builder.Services.AddJulyOracle<AuditoriaDbContext>(configuracion, NombresRecursos.Esquemas.Ms14);
        builder.Services.AddScoped<IBitacoraRepositorio, BitacoraRepositorio>();
        // Solo consume: sin despachador de outbox.
        builder.Services.Configure<OpcionesRabbitMq>(configuracion.GetSection(OpcionesRabbitMq.Seccion));
        builder.Services.AddSingleton<ConexionRabbitMq>();
        builder.Services.AddHostedService<AuditoriaConsumidor<AuditoriaDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddAuditoriaCasosDeUso(this IServiceCollection servicios)
    {
        servicios.AddScoped<ICommandHandler<RegistrarEventoComando, bool>, RegistrarEventoManejador>();
        servicios.AddScoped<IQueryHandler<ConsultarBitacoraConsulta, PaginaBitacoraDto>, ConsultarBitacoraManejador>();
        servicios.AddScoped<IQueryHandler<VerificarCadenaConsulta, VerificacionDto>, VerificarCadenaManejador>();
        servicios.AddScoped<
            IQueryHandler<ConsultarRecorridoConsulta, IReadOnlyList<EventoDto>>,
            ConsultarRecorridoManejador
        >();
        servicios.AddScoped<IQueryHandler<ConsultarEmbudoConsulta, EmbudoDto>, ConsultarEmbudoManejador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapAuditoriaEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.MapConsultarBitacora().RequireAuthorization(p => p.RequireRole(RolesPanel.ProteccionDatos));
        grupo.MapVerificarCadena().RequireAuthorization(p => p.RequireRole(RolesPanel.ProteccionDatos));
        grupo
            .MapConsultarRecorrido()
            .RequireAuthorization(p => p.RequireRole(RolesPanel.ProteccionDatos, RolesPanel.JefeComercial));
        grupo
            .MapConsultarEmbudo()
            .RequireAuthorization(p =>
                p.RequireRole(RolesPanel.JefeComercial, RolesPanel.Marketing, RolesPanel.ProteccionDatos)
            );
        return rutas;
    }
}
