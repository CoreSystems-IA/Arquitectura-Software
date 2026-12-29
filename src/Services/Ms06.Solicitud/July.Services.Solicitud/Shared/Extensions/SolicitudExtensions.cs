using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Data;
using July.Services.Solicitudes.Dtos.V1;
using July.Services.Solicitudes.Features.CambiarLinea.V1;
using July.Services.Solicitudes.Features.ConfirmarSolicitud.V1;
using July.Services.Solicitudes.Features.ConsultarRevision.V1;
using July.Services.Solicitudes.Features.ConsultarSolicitud.V1;
using July.Services.Solicitudes.Features.ElegirSimulacion.V1;
using July.Services.Solicitudes.Features.IniciarSolicitud.V1;
using July.Services.Solicitudes.Features.RegistrarAsesor.V1;
using July.Services.Solicitudes.Features.RegistrarDatos.V1;
using July.Services.Solicitudes.Features.RegistrarDocumento.V1;
using July.Services.Solicitudes.Features.RegistrarPrecalificacion.V1;
using July.Services.Solicitudes.Features.ResolverSolicitud.V1;
using July.Services.Solicitudes.Shared.Clients;
using July.Services.Solicitudes.Shared.Data;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;

namespace July.Services.Solicitudes.Shared.Extensions;

public static class SolicitudExtensions
{
    /// <summary>Todo MS-06: casos de uso, Oracle, clientes de MS-04, MS-07 y MS-08, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddSolicitud(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddSolicitudCasosDeUso();
        builder.Services.AddJulyOracle<SolicitudDbContext>(configuracion, NombresRecursos.Esquemas.Ms06);
        builder.Services.AddScoped<ISolicitudRepositorio, SolicitudRepositorio>();
        builder.Services.AddHttpClient<IProspectos, ProspectosHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms04Prospectos, 10)
        );
        builder.Services.AddHttpClient<ICatalogoLineas, CatalogoLineasHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms08Catalogo, 5)
        );
        builder.Services.AddHttpClient<ISimulaciones, SimulacionesHttp>(c =>
            Configurar(c, NombresRecursos.Servicios.Ms07Simulacion, 5)
        );
        builder.Services.AddJulyMensajeria<SolicitudDbContext>(configuracion);
        builder.Services.AddHostedService<PrecalificacionEmitidaConsumidor<SolicitudDbContext>>();
        builder.Services.AddHostedService<AsesorAsignadoConsumidor<SolicitudDbContext>>();
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddSolicitudCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<IQueryHandler<ObtenerRevisionConsulta, SolicitudRevisionDto>, ObtenerRevisionManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarRevisionesConsulta, IReadOnlyList<SolicitudRevisionDto>>,
            ListarRevisionesManejador
        >();
        servicios.AddScoped<ICommandHandler<IniciarSolicitudComando, SolicitudDto>, IniciarSolicitudManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerSolicitudConsulta, SolicitudDto>, ObtenerSolicitudManejador>();
        servicios.AddScoped<
            IQueryHandler<ConsultarCampoPendienteConsulta, CampoPendienteDto>,
            ConsultarCampoPendienteManejador
        >();
        servicios.AddScoped<IQueryHandler<ResumirSolicitudConsulta, ResumenDto>, ResumirSolicitudManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarDatosComando, RegistroDto>, RegistrarDatosManejador>();
        servicios.AddScoped<ICommandHandler<ConfirmarSolicitudComando, SolicitudDto>, ConfirmarSolicitudManejador>();
        servicios.AddScoped<ICommandHandler<CambiarLineaComando, CambioLineaDto>, CambiarLineaManejador>();
        servicios.AddScoped<ICommandHandler<ElegirSimulacionComando, SolicitudDto>, ElegirSimulacionManejador>();
        servicios.AddScoped<
            ICommandHandler<RegistrarPrecalificacionComando, bool>,
            RegistrarPrecalificacionManejador
        >();
        servicios.AddScoped<ICommandHandler<RegistrarAsesorComando, bool>, RegistrarAsesorManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarDocumentoComando, ResolucionDto>, RegistrarDocumentoManejador>();
        servicios.AddScoped<ICommandHandler<EnviarAResolucionComando, ResolucionDto>, EnviarAResolucionManejador>();
        servicios.AddScoped<ICommandHandler<ResolverSolicitudComando, ResolucionDto>, ResolverSolicitudManejador>();
        servicios.AddSingleton<IValidator<RegistrarDocumentoPeticion>, RegistrarDocumentoValidador>();
        servicios.AddSingleton<IValidator<ResolverSolicitudPeticion>, ResolverSolicitudValidador>();
        servicios.AddSingleton<IValidator<ElegirSimulacionPeticion>, ElegirSimulacionValidador>();
        servicios.AddSingleton<IValidator<IniciarSolicitudComando>, IniciarSolicitudValidador>();
        servicios.AddSingleton<IValidator<RegistrarDatosPeticion>, RegistrarDatosValidador>();
        servicios.AddSingleton<IValidator<CambiarLineaPeticion>, CambiarLineaValidador>();
        return servicios;
    }

    /// <summary>Escribe solo MS-02; la solicitud la lee también MS-09.</summary>
    public static IEndpointRouteBuilder MapSolicitudEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        grupo.AddEndpointFilter(
            async (contexto, siguiente) =>
            {
                try
                {
                    return await siguiente(contexto).ConfigureAwait(false);
                }
                catch (DependenciaNoDisponibleException ex)
                {
                    return ResultadosHttp.Problema(ex.Error);
                }
            }
        );
        // Colaboradores: sin datos del prospecto. La lectura con ellos sigue siendo solo de servicios.
        grupo
            .MapListarRevisiones()
            .RequireAuthorization(p => p.RequireRole(RolesPanel.ComiteCredito, RolesPanel.Asesor));
        grupo
            .MapObtenerRevision()
            .RequireAuthorization(p => p.RequireRole(RolesPanel.ComiteCredito, RolesPanel.Asesor));
        var conversacion = PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion);
        grupo.MapIniciarSolicitud().RequireAuthorization(conversacion);
        grupo.MapAvanceSolicitud().RequireAuthorization(conversacion);
        grupo.MapRegistrarDatos().RequireAuthorization(conversacion);
        grupo.MapConfirmarSolicitud().RequireAuthorization(conversacion);
        grupo.MapCambiarLinea().RequireAuthorization(conversacion);
        grupo.MapElegirSimulacion().RequireAuthorization(conversacion);
        grupo
            .MapObtenerSolicitud()
            .RequireAuthorization(
                PoliticasJuly.SoloServicios(
                    NombresRecursos.Servicios.Ms02Conversacion,
                    NombresRecursos.Servicios.Ms09Precalificacion,
                    NombresRecursos.Servicios.Ms11Entrega
                )
            );
        grupo.MapRegistrarDocumento().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        grupo.MapEnviarAResolucion().RequireAuthorization(p => p.RequireRole(RolesPanel.Asesor));
        grupo.MapResolverSolicitud().RequireAuthorization(p => p.RequireRole(RolesPanel.ComiteCredito));
        return rutas;
    }

    private static void Configurar(HttpClient cliente, string servicio, int segundos)
    {
        cliente.BaseAddress = new Uri($"https+http://{servicio}");
        cliente.Timeout = TimeSpan.FromSeconds(segundos);
    }
}
