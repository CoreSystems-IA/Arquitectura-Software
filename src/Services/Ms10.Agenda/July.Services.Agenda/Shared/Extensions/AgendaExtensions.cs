using FluentValidation;
using July.BuildingBlocks.Core.Cqrs;
using July.BuildingBlocks.Messaging.RabbitMQ;
using July.BuildingBlocks.Persistence.Oracle;
using July.BuildingBlocks.Security.Jwt;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Data;
using July.Services.Agenda.Dtos.V1;
using July.Services.Agenda.Features.CerrarLead.V1;
using July.Services.Agenda.Features.ConfirmarCita.V1;
using July.Services.Agenda.Features.ConsultarAgenda.V1;
using July.Services.Agenda.Features.ConsultarCita.V1;
using July.Services.Agenda.Features.ProgramarRecordatorio.V1;
using July.Services.Agenda.Features.PublicarAgencia.V1;
using July.Services.Agenda.Features.PublicarHorarios.V1;
using July.Services.Agenda.Features.RegistrarAsesor.V1;
using July.Services.Agenda.Features.RegistrarAtencion.V1;
using July.Services.Agenda.Features.ReprogramarCita.V1;
using July.Services.Agenda.Features.ReservarCita.V1;
using July.Services.Agenda.Features.VencerRecordatorio.V1;
using July.Services.Agenda.Shared.Data;
using July.Services.Shared.Recursos;
using July.Services.Shared.Seguridad;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Quartz;

namespace July.Services.Agenda.Shared.Extensions;

public static class AgendaExtensions
{
    /// <summary>Todo MS-10: casos de uso, Oracle, mensajería y JWT interno.</summary>
    public static IHostApplicationBuilder AddAgenda(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        var configuracion = builder.Configuration;
        builder.Services.AddAgendaCasosDeUso();
        builder.Services.AddJulyOracle<AgendaDbContext>(configuracion, NombresRecursos.Esquemas.Ms10);
        builder.Services.AddScoped<IAgenciaRepositorio, AgenciaRepositorio>();
        builder.Services.AddScoped<ICitaRepositorio, CitaRepositorio>();
        builder.Services.AddJulyMensajeria<AgendaDbContext>(configuracion);
        builder.Services.AddHostedService<AsesorAsignadoConsumidor<AgendaDbContext>>();
        builder.Services.AddHostedService<LeadCerradoConsumidor<AgendaDbContext>>();
        builder.Services.Configure<OpcionesAgenda>(configuracion.GetSection(OpcionesAgenda.Seccion));
        builder.Services.AddJulyJwtInterno(configuracion);
        return builder;
    }

    /// <summary>El trabajo de los recordatorios. El estado vive en Oracle; Quartz solo dispara.</summary>
    public static IHostApplicationBuilder AddAgendaTrabajos(this IHostApplicationBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.Services.AddQuartz(q =>
            q.ScheduleJob<RecordatorioJob>(t =>
                t.StartNow().WithSimpleSchedule(s => s.WithIntervalInSeconds(5).RepeatForever())
            )
        );
        builder.Services.AddQuartzHostedService(o => o.WaitForJobsToComplete = true);
        return builder;
    }

    /// <summary>Manejadores y validadores, sin infraestructura: las pruebas la sustituyen por dobles.</summary>
    public static IServiceCollection AddAgendaCasosDeUso(this IServiceCollection servicios)
    {
        servicios.TryAddSingleton(TimeProvider.System);
        servicios.AddScoped<ICommandHandler<PublicarAgenciaComando, AgenciaDto>, PublicarAgenciaManejador>();
        servicios.AddScoped<ICommandHandler<PublicarHorariosComando, HorariosDto>, PublicarHorariosManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarAgenciasConsulta, IReadOnlyList<AgenciaDto>>,
            ListarAgenciasManejador
        >();
        servicios.AddScoped<IQueryHandler<ConsultarAgendaConsulta, HorariosDto>, ConsultarAgendaManejador>();
        servicios.AddScoped<ICommandHandler<ReservarCitaComando, CitaDto>, ReservarCitaManejador>();
        servicios.AddScoped<ICommandHandler<ReprogramarCitaComando, CitaDto>, ReprogramarCitaManejador>();
        servicios.AddScoped<ICommandHandler<ConfirmarCitaComando, CitaDto>, ConfirmarCitaManejador>();
        servicios.AddScoped<IQueryHandler<ObtenerCitaConsulta, CitaDto>, ObtenerCitaManejador>();
        servicios.AddScoped<IQueryHandler<ListarCitasConsulta, IReadOnlyList<CitaDto>>, ListarCitasManejador>();
        servicios.AddScoped<ICommandHandler<ProgramarRecordatorioComando, CitaDto>, ProgramarRecordatorioManejador>();
        servicios.AddScoped<ICommandHandler<VencerRecordatorioComando, bool>, VencerRecordatorioManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarAsesorComando, bool>, RegistrarAsesorManejador>();
        servicios.AddScoped<ICommandHandler<RegistrarAtencionComando, CitaDto>, RegistrarAtencionManejador>();
        servicios.AddScoped<ICommandHandler<CerrarLeadComando, bool>, CerrarLeadManejador>();
        servicios.AddScoped<
            IQueryHandler<ListarCitasDeAgenciaConsulta, IReadOnlyList<CitaDto>>,
            ListarCitasDeAgenciaManejador
        >();
        servicios.AddScoped<
            IQueryHandler<ListarCitasDeAsesorConsulta, IReadOnlyList<CitaDto>>,
            ListarCitasDeAsesorManejador
        >();
        servicios.AddSingleton<IValidator<ProgramarRecordatorioPeticion>, ProgramarRecordatorioValidador>();
        servicios.AddSingleton<IValidator<PublicarAgenciaPeticion>, PublicarAgenciaValidador>();
        servicios.AddSingleton<IValidator<PublicarHorariosPeticion>, PublicarHorariosValidador>();
        servicios.AddSingleton<IValidator<ReservarCitaPeticion>, ReservarCitaValidador>();
        servicios.AddSingleton<IValidator<ReprogramarCitaPeticion>, ReprogramarCitaValidador>();
        return servicios;
    }

    public static IEndpointRouteBuilder MapAgendaEndpoints(this IEndpointRouteBuilder rutas)
    {
        var grupo = rutas.MapGroup(string.Empty);
        var conversacion = PoliticasJuly.SoloServicios(NombresRecursos.Servicios.Ms02Conversacion);
        grupo.MapPublicarAgencia().RequireAuthorization(p => p.RequireRole(RolesPanel.Administrador));
        grupo
            .MapListarAgencias()
            .RequireAuthorization(
                PoliticasJuly.ServiciosORol(
                    [NombresRecursos.Servicios.Ms02Conversacion],
                    RolesPanel.Administrador,
                    RolesPanel.Agencia
                )
            );
        grupo.MapPublicarHorarios().RequireAuthorization(p => p.RequireRole(RolesPanel.Agencia));
        grupo.MapConsultarAgenda().RequireAuthorization(conversacion);
        grupo.MapReservarCita().RequireAuthorization(conversacion);
        grupo.MapReprogramarCita().RequireAuthorization(conversacion);
        grupo.MapConfirmarCita().RequireAuthorization(conversacion);
        grupo.MapConsultarCita().RequireAuthorization(conversacion);
        grupo
            .MapListarCitas()
            .RequireAuthorization(
                PoliticasJuly.ServiciosORol(
                    [NombresRecursos.Servicios.Ms02Conversacion],
                    RolesPanel.Asesor,
                    RolesPanel.Agencia
                )
            );
        grupo.MapRegistrarAtencion().RequireAuthorization(p => p.RequireRole(RolesPanel.Agencia));
        grupo.MapProgramarRecordatorio().RequireAuthorization(q => q.RequireRole(RolesPanel.Asesor));
        return rutas;
    }
}
