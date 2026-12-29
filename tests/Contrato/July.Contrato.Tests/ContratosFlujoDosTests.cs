using System.Net;
using July.BuildingBlocks.Core.Messaging;
using July.Services.Agenda.Contracts;
using July.Services.Agenda.Shared.Extensions;
using July.Services.Catalogo.Contracts;
using July.Services.Catalogo.Shared.Extensions;
using July.Services.Conversaciones.Contracts;
using July.Services.Conversaciones.Shared.Clients;
using July.Services.Precalificaciones.Shared.Extensions;
using July.Services.Shared.Enumeraciones;
using July.Services.Simulaciones.Shared.Extensions;
using July.Services.Solicitudes.Contracts;
using July.Services.Solicitudes.Shared.Extensions;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.DependencyInjection;
using PactNet;
using PactNet.Matchers;
using Agenda = July.Services.Agenda.TestShared;
using Catalogo = July.Services.Catalogo.TestShared;
using Precalificacion = July.Services.Precalificaciones.TestShared;
using Simulacion = July.Services.Simulaciones.TestShared;
using Simulaciones = July.Services.Simulaciones;
using Solicitudes = July.Services.Solicitudes.TestShared;

namespace July.Contrato.Tests;

/// <summary>
/// Lo que MS-02 llama en los pasos 37 a 86: MS-06, MS-07, MS-08, MS-09 y MS-10, cada uno verificado contra su API.
/// </summary>
public sealed class ContratosFlujoDosTests
{
    private const string Ms02 = "ms02-conversacion";
    private const string Ms06 = "ms06-solicitud";
    private const string Ms07 = "ms07-simulacion";
    private const string Ms08 = "ms08-catalogo";
    private const string Ms09 = "ms09-precalificacion";
    private const string Ms10 = "ms10-agenda";

    private static readonly Guid Solicitud = new("66666666-6666-6666-6666-666666666661");
    private static readonly Guid Base = new("66666666-6666-6666-6666-666666666662");
    private static readonly Guid Nueva = new("66666666-6666-6666-6666-666666666663");
    private static readonly Guid Alterna = new("66666666-6666-6666-6666-666666666664");
    private static readonly Guid Ausente = new("66666666-6666-6666-6666-666666666665");
    private static readonly Guid Cita = new("66666666-6666-6666-6666-666666666666");
    private static readonly Guid Lead = new("66666666-6666-6666-6666-666666666667");
    private static readonly Guid Recordada = new("66666666-6666-6666-6666-666666666668");

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task MS06_cumple_la_lectura_el_cambio_de_linea_y_la_eleccion()
    {
        var publicador = new Solicitudes.PublicadorEnMemoria();
        var repositorio = new Solicitudes.RepositorioEnMemoria(publicador);
        var confirmada = await Solicitudes.Datos.CompletaAsync();
        typeof(July.Services.Solicitudes.Models.SolicitudCredito)
            .GetProperty(nameof(July.Services.Solicitudes.Models.SolicitudCredito.IdSolicitud))!
            .SetValue(confirmada, Solicitud);
        confirmada.ActualizarEstado(EstadoSolicitud.Confirmada);
        confirmada.Elegir(Base, DateTimeOffset.UtcNow);
        repositorio.Sembrar(confirmada);
        var simulaciones = new Solicitudes.SimulacionesFalso();
        simulaciones.Filas[Base] = new(Solicitud, "MICRO");

        await ContratosHttpTests.VerificarAsync(
            await PactoSolicitudAsync(),
            Ms06,
            builder =>
            {
                builder.Services.AddSolicitudCasosDeUso();
                builder.Services.AddSingleton<ISolicitudRepositorio>(repositorio);
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.IProspectos>(
                    new Solicitudes.ProspectosFalso()
                );
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.ICatalogoLineas>(
                    new Solicitudes.CatalogoFalso()
                );
                builder.Services.AddSingleton<July.Services.Solicitudes.Contracts.ISimulaciones>(simulaciones);
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSolicitudEndpoints()
        );
    }

    [Fact]
    public async Task MS07_cumple_el_calculo_la_lista_la_tabla_y_la_alternativa()
    {
        var publicador = new Simulacion.PublicadorEnMemoria();
        var repositorio = new Simulacion.RepositorioEnMemoria(publicador);
        repositorio.Sembrar(Simulacion.Datos.Simulacion(id: Base, solicitud: Solicitud));

        await ContratosHttpTests.VerificarAsync(
            await PactoSimulacionAsync(),
            Ms07,
            builder =>
            {
                builder.Services.AddSimulacionCasosDeUso();
                builder.Services.AddSingleton<Simulaciones.Contracts.ISimulacionRepositorio>(repositorio);
                builder.Services.AddSingleton<Simulaciones.Contracts.ICatalogoLineas>(new Simulacion.CatalogoFalso());
                builder.Services.AddSingleton<IEventPublisher>(publicador);
            },
            app => app.MapSimulacionEndpoints()
        );
    }

    [Fact]
    public async Task MS08_cumple_los_requisitos_y_la_tasa()
    {
        var repositorio = new Catalogo.RepositorioEnMemoria();
        repositorio.Sembrar(Catalogo.Datos.Version());

        await ContratosHttpTests.VerificarAsync(
            await PactoCatalogoAsync(),
            Ms08,
            builder =>
            {
                builder.Services.AddCatalogoCasosDeUso();
                builder.Services.AddSingleton<ILineaRepositorio>(repositorio);
                builder.Services.AddSingleton<IEventPublisher>(new Catalogo.PublicadorEnMemoria());
            },
            app => app.MapCatalogoEndpoints()
        );
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MS09_cumple_la_precalificacion_y_el_rechazo_sin_regla(bool conRegla)
    {
        var fuentes = Precalificacion.FuentesFalsas.Confirmada(solicitud: Solicitud);
        var reglas = new Precalificacion.ReglasEnMemoria();
        if (conRegla)
        {
            reglas.Filas.Add(Precalificacion.Datos.Regla());
        }

        var outbox = new Precalificacion.OutboxEnMemoria();

        await ContratosHttpTests.VerificarAsync(
            await PactoPrecalificacionAsync(conRegla),
            Ms09,
            builder =>
            {
                builder.Services.AddPrecalificacionCasosDeUso();
                builder.Services.AddSingleton<July.Services.Precalificaciones.Contracts.IReglaRepositorio>(reglas);
                builder.Services.AddSingleton<July.Services.Precalificaciones.Contracts.ISolicitudes>(fuentes);
                builder.Services.AddSingleton<July.Services.Precalificaciones.Contracts.ISimulaciones>(fuentes);
                builder.Services.AddSingleton<July.Services.Precalificaciones.Contracts.IProspectos>(fuentes);
                builder.Services.AddSingleton<July.Services.Precalificaciones.Contracts.IEmisiones>(outbox);
                builder.Services.AddSingleton<IEventPublisher>(outbox);
            },
            app => app.MapPrecalificacionEndpoints()
        );
    }

    [Fact]
    public async Task MS10_cumple_las_agencias_los_horarios_y_las_citas()
    {
        var agenda = Agenda.AgendaEnMemoria.Con(Agenda.Datos.Horario(5), Agenda.Datos.Horario(6));
        var previa = Guid.NewGuid();
        agenda.Citas.Add(
            previa,
            July.Services.Agenda.Models.Cita.Reservar(
                previa,
                Lead,
                Agenda.Datos.Agencia,
                Agenda.Datos.Horario(7),
                Agenda.Datos.Ahora
            )
        );

        agenda.Citas.Add(
            Recordada,
            July.Services.Agenda.Models.Cita.Reservar(
                Recordada,
                Guid.NewGuid(),
                Agenda.Datos.Agencia,
                Agenda.Datos.Horario(9),
                Agenda.Datos.Ahora
            )
        );

        await ContratosHttpTests.VerificarAsync(
            await PactoAgendaAsync(),
            Ms10,
            builder =>
            {
                builder.Services.AddSingleton<TimeProvider>(new Agenda.RelojFijo(Agenda.Datos.Ahora));
                builder.Services.AddAgendaCasosDeUso();
                builder.Services.AddSingleton<IAgenciaRepositorio>(agenda);
                builder.Services.AddSingleton<ICitaRepositorio>(agenda);
                builder.Services.AddSingleton<IEventPublisher>(agenda);
            },
            app => app.MapAgendaEndpoints()
        );

        agenda.Citas.Should().ContainKey(Cita);
    }

    private static async Task<FileInfo> PactoSolicitudAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms06, config).WithHttpInteractions();
        var id = Match.Type(Guid.Empty.ToString());
        pacto
            .UponReceiving("la lectura de una solicitud confirmada")
            .WithRequest(HttpMethod.Get, $"/v1/solicitudes/{Solicitud}")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                new
                {
                    estado = "CONFIRMADA",
                    idLead = id,
                    linea = "MICRO",
                    monto = Match.Number(5000),
                    plazo = Match.Integer(24),
                    idSimulacionElegida = Base,
                }
            );
        pacto
            .UponReceiving("la lectura de una solicitud que no existe")
            .WithRequest(HttpMethod.Get, $"/v1/solicitudes/{Ausente}")
            .WillRespond()
            .WithStatus(HttpStatusCode.NotFound);
        pacto
            .UponReceiving("la elección de una simulación")
            .WithRequest(HttpMethod.Put, $"/v1/solicitudes/{Solicitud}/simulacion-elegida")
            .WithJsonBody(new { idSimulacion = Base })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK);
        pacto
            .UponReceiving("un cambio de línea")
            .WithRequest(HttpMethod.Put, $"/v1/solicitudes/{Solicitud}/linea")
            .WithJsonBody(new { linea = "VIVIENDA" })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { motivo = Match.Type("Monto fuera de Vivienda.") });

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new SolicitudesHttp(http);
            var leida = await cliente.ObtenerAsync(Solicitud, Cancelacion);
            (leida!.Estado, leida.Linea, leida.Monto, leida.Plazo)
                .Should()
                .Be((EstadoSolicitud.Confirmada, "MICRO", 5000m, 24));
            (await cliente.ObtenerAsync(Ausente, Cancelacion)).Should().BeNull();
            await cliente.ElegirAsync(Solicitud, Base, Cancelacion);
            (await cliente.CambiarLineaAsync(Solicitud, "VIVIENDA", Cancelacion)).Valor!.Motivo.Should().NotBeNull();
        });
        return Pactos.Archivo(config, Ms02, Ms06);
    }

    private static async Task<FileInfo> PactoSimulacionAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms07, config).WithHttpInteractions();
        object Forma(string origen) =>
            new
            {
                idSimulacion = Match.Type(Guid.Empty.ToString()),
                linea = "MICRO",
                origen,
                monto = Match.Number(5000),
                plazo = Match.Integer(24),
                tasa = Match.Decimal(0.16m),
                cuotaMensual = Match.Number(244.82),
                intereses = Match.Number(875.68),
                seguros = Match.Number(60),
                cargos = Match.Number(10),
                totalPagar = Match.Number(5945.68),
            };
        pacto
            .UponReceiving("un cálculo")
            .WithRequest(HttpMethod.Post, "/v1/simulaciones")
            .WithJsonBody(
                new
                {
                    idSimulacion = Nueva,
                    idSolicitud = Solicitud,
                    linea = "MICRO",
                    monto = 6000,
                    plazo = 12,
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Forma("COMPARADA"));
        pacto
            .UponReceiving("un monto fuera de la línea")
            .WithRequest(HttpMethod.Post, "/v1/simulaciones")
            .WithJsonBody(
                new
                {
                    idSimulacion = Ausente,
                    idSolicitud = Solicitud,
                    linea = "MICRO",
                    monto = 100,
                    plazo = 12,
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.Conflict)
            .WithBody(
                """{"codigo":"MS07.FUERA_DE_RANGO","title":"Fuera de rango: de 500 a 20000 dólares, a 6, 12, 24 y 36 meses."}""",
                "application/problem+json"
            );
        pacto
            .UponReceiving("las simulaciones de una solicitud")
            .WithRequest(HttpMethod.Get, "/v1/simulaciones")
            .WithQuery("solicitud", Solicitud.ToString())
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Match.MinType(Forma("SOLICITADA"), 1));
        pacto
            .UponReceiving("la tabla de amortización")
            .WithRequest(HttpMethod.Get, $"/v1/simulaciones/{Base}/amortizacion")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                Match.MinType(
                    new
                    {
                        numero = Match.Integer(1),
                        cuota = Match.Number(244.82),
                        capital = Match.Number(178.15),
                        interes = Match.Number(66.67),
                        saldo = Match.Number(4821.85),
                    },
                    1
                )
            );
        pacto
            .UponReceiving("una alternativa que cabe")
            .WithRequest(HttpMethod.Post, $"/v1/simulaciones/{Base}/alternativa")
            .WithJsonBody(new { idSimulacion = Alterna, capacidadPago = 200 })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { simulacion = Forma("SUGERIDA") });

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new SimulacionesHttp(http);
            (await cliente.CalcularAsync(Nueva, Solicitud, "MICRO", 6000, 12, Cancelacion))
                .Valor!.Origen.Should()
                .Be("COMPARADA");
            (await cliente.CalcularAsync(Ausente, Solicitud, "MICRO", 100, 12, Cancelacion))
                .Rechazo!.Codigo.Should()
                .Be("MS07.FUERA_DE_RANGO");
            (await cliente.ListarAsync(Solicitud, Cancelacion)).Should().NotBeEmpty();
            (await cliente.TablaAsync(Base, Cancelacion)).Should().NotBeEmpty();
            (await cliente.AlternativaAsync(Base, Alterna, 200, Cancelacion))!.Origen.Should().Be("SUGERIDA");
        });
        return Pactos.Archivo(config, Ms02, Ms07);
    }

    private static async Task<FileInfo> PactoCatalogoAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms08, config).WithHttpInteractions();
        pacto
            .UponReceiving("las líneas vigentes con su tasa")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(
                Match.MinType(
                    new
                    {
                        codigo = "MICRO",
                        nombre = "Microcrédito",
                        tasa = Match.Decimal(0.16m),
                    },
                    1
                )
            );
        pacto
            .UponReceiving("una línea con su tasa y su nombre")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { nombre = Match.Type("Microcrédito"), tasa = Match.Decimal(0.16m) });
        pacto
            .UponReceiving("los requisitos de quien no es socio")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/MICRO/requisitos")
            .WithQuery("condicion", "NO_SOCIO")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Match.MinType("Cédula", 1));
        pacto
            .UponReceiving("los requisitos de una línea que no está vigente")
            .WithRequest(HttpMethod.Get, "/v1/lineas-credito/NADA/requisitos")
            .WithQuery("condicion", "SOCIO")
            .WillRespond()
            .WithStatus(HttpStatusCode.NotFound);

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new CatalogoLineasHttp(http);
            (await cliente.VigentesAsync(Cancelacion))[0].Tasa.Should().Be(0.16m);
            (await cliente.ObtenerAsync("MICRO", Cancelacion)).Tasa.Should().Be(0.16m);
            (await cliente.RequisitosAsync("MICRO", CondicionSocio.NoSocio, Cancelacion)).Should().NotBeNull();
            (await cliente.RequisitosAsync("NADA", CondicionSocio.Socio, Cancelacion)).Should().BeNull();
        });
        return Pactos.Archivo(config, Ms02, Ms08);
    }

    private static async Task<FileInfo> PactoPrecalificacionAsync(bool conRegla)
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms09, config).WithHttpInteractions();
        var peticion = pacto
            .UponReceiving("una precalificación")
            .WithRequest(HttpMethod.Post, "/v1/precalificaciones")
            .WithJsonBody(new { idSolicitud = Solicitud })
            .WillRespond();
        if (conRegla)
        {
            peticion
                .WithStatus(HttpStatusCode.OK)
                .WithJsonBody(
                    new
                    {
                        resultado = "APTO",
                        capacidadPago = Match.Number(490),
                        explicacion = Match.Type("Es preliminar."),
                    }
                );
        }
        else
        {
            peticion
                .WithStatus(HttpStatusCode.Conflict)
                .WithBody(
                    """{"codigo":"MS09.SIN_REGLA","title":"No hay reglas de precalificación vigentes."}""",
                    "application/problem+json"
                );
        }

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var contestacion = await new PrecalificacionesHttp(http).PrecalificarAsync(Solicitud, Cancelacion);
            (contestacion.Valor?.Resultado == ResultadoPrecalificacion.Apto).Should().Be(conRegla);
            (contestacion.Rechazo?.Codigo == "MS09.SIN_REGLA").Should().Be(!conRegla);
        });
        return Pactos.Archivo(config, Ms02, Ms09);
    }

    private static async Task<FileInfo> PactoAgendaAsync()
    {
        var config = Pactos.Configuracion();
        var pacto = Pact.V4(Ms02, Ms10, config).WithHttpInteractions();
        var fecha = Match.Type("2027-01-05T15:00:00+00:00");
        object CitaLeida() => new { agencia = Agenda.Datos.Agencia, fechaHora = fecha };
        pacto
            .UponReceiving("las agencias activas")
            .WithRequest(HttpMethod.Get, "/v1/agencias")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Match.MinType(new { codigo = Agenda.Datos.Agencia, nombre = "Matriz Loja" }, 1));
        pacto
            .UponReceiving("los horarios libres")
            .WithRequest(HttpMethod.Get, $"/v1/agencias/{Agenda.Datos.Agencia}/horarios")
            .WithQuery("desde", "2027-01-04T12:00:00Z")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(new { horarios = Match.MinType("2027-01-05T15:00:00+00:00", 1) });
        pacto
            .UponReceiving("una reserva")
            .WithRequest(HttpMethod.Post, "/v1/citas")
            .WithJsonBody(
                new
                {
                    idCita = Cita,
                    idLead = Lead,
                    agencia = Agenda.Datos.Agencia,
                    fechaHora = "2027-01-05T10:00:00-05:00",
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(CitaLeida());
        pacto
            .UponReceiving("una reserva fuera de lo publicado")
            .WithRequest(HttpMethod.Post, "/v1/citas")
            .WithJsonBody(
                new
                {
                    idCita = Ausente,
                    idLead = Lead,
                    agencia = Agenda.Datos.Agencia,
                    fechaHora = "2027-01-09T10:00:00-05:00",
                }
            )
            .WillRespond()
            .WithStatus(HttpStatusCode.Conflict)
            .WithBody(
                """{"codigo":"MS10.HORARIO_NO_PUBLICADO","title":"La agencia no publicó ese horario."}""",
                "application/problem+json"
            );
        pacto
            .UponReceiving("las citas de un lead")
            .WithRequest(HttpMethod.Get, "/v1/citas")
            .WithQuery("lead", Lead.ToString())
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(Match.MinType(CitaLeida(), 1));
        pacto
            .UponReceiving("el cambio de una cita")
            .WithRequest(HttpMethod.Post, $"/v1/citas/{Recordada}/reprogramacion")
            .WithJsonBody(new { fechaHora = "2027-01-06T10:00:00-05:00" })
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(CitaLeida());
        pacto
            .UponReceiving("la confirmación de una cita")
            .WithRequest(HttpMethod.Post, $"/v1/citas/{Recordada}/confirmacion")
            .WillRespond()
            .WithStatus(HttpStatusCode.OK)
            .WithJsonBody(CitaLeida());

        await pacto.VerifyAsync(async servidor =>
        {
            using var http = new HttpClient { BaseAddress = servidor.MockServerUri };
            var cliente = new AgendaHttp(http);
            (await cliente.AgenciasAsync(Cancelacion)).Should().NotBeEmpty();
            (await cliente.HorariosAsync(Agenda.Datos.Agencia, Agenda.Datos.Ahora, Cancelacion)).Should().NotBeEmpty();
            var diez = new DateTimeOffset(2027, 1, 5, 10, 0, 0, TimeSpan.FromHours(-5));
            (await cliente.ReservarAsync(Cita, Lead, Agenda.Datos.Agencia, diez, Cancelacion))
                .Valor!.Agencia.Should()
                .Be(Agenda.Datos.Agencia);
            (await cliente.ReservarAsync(Ausente, Lead, Agenda.Datos.Agencia, diez.AddDays(4), Cancelacion))
                .Rechazo!.Codigo.Should()
                .Be("MS10.HORARIO_NO_PUBLICADO");
            await cliente.CitasAsync(Lead, Cancelacion);
            (await cliente.ReprogramarAsync(Recordada, diez.AddDays(1), Cancelacion)).Valor.Should().NotBeNull();
            (await cliente.ConfirmarAsync(Recordada, Cancelacion)).Valor.Should().NotBeNull();
        });
        return Pactos.Archivo(config, Ms02, Ms10);
    }
}
