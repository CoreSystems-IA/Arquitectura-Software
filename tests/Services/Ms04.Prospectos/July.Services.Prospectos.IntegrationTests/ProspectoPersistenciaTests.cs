using July.BuildingBlocks.Core.Messaging;
using July.BuildingBlocks.Persistence.Oracle;
using July.Services.Prospectos.Contracts;
using July.Services.Prospectos.Data;
using July.Services.Prospectos.Dtos.V1;
using July.Services.Prospectos.Features.CrearProspecto.V1;
using July.Services.Prospectos.Models;
using July.Services.Prospectos.Shared.Data;
using July.Services.Prospectos.TestShared;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Prospectos;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Oracle.ManagedDataAccess.Client;
using Tests.Shared.Fixtures;

[assembly: AssemblyFixture(typeof(OracleFixture))]

namespace July.Services.Prospectos.IntegrationTests;

/// <summary>Migración, repositorio, cifrado, restricciones y outbox contra Oracle real.</summary>
public sealed class ProspectoPersistenciaTests(OracleFixture oracle) : IAsyncLifetime
{
    private static string? _cadena;

    private ServiceProvider _servicios = null!;

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _cadena ??= await oracle.CrearEsquemaAsync("ms04");
        var configuracion = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:ms04"] = _cadena })
            .Build();
        var servicios = new ServiceCollection();
        servicios.AddSingleton(Datos.Cifrador);
        servicios.AddJulyOracle<ProspectosDbContext>(configuracion, "ms04");
        servicios.AddScoped<IProspectoRepositorio, ProspectoRepositorio>();
        _servicios = servicios.BuildServiceProvider();
        await _servicios.MigrarAsync<ProspectosDbContext>(Cancelacion);
    }

    public ValueTask DisposeAsync() => _servicios.DisposeAsync();

    [Fact]
    public async Task La_migracion_queda_aplicada_y_sin_cambios_de_modelo_pendientes()
    {
        await using var alcance = _servicios.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ProspectosDbContext>();

        (await contexto.Database.GetAppliedMigrationsAsync(Cancelacion)).Should().NotBeEmpty();
        (await contexto.Database.GetPendingMigrationsAsync(Cancelacion)).Should().BeEmpty();
        contexto.Database.HasPendingModelChanges().Should().BeFalse();
    }

    [Fact]
    public async Task Todas_las_columnas_van_y_vuelven()
    {
        var prospecto = Completo();
        await GuardarAsync(prospecto);

        var leido = await ConAlcanceAsync(r => r.ObtenerAsync(prospecto.IdProspecto, Cancelacion));

        ProspectoDto
            .De(leido!)
            .Should()
            .BeEquivalentTo(ProspectoDto.De(prospecto), o =>
                o.Using<DateTimeOffset>(c => c.Subject.Should().BeCloseTo(c.Expectation, TimeSpan.FromMicroseconds(1)))
                    .WhenTypeIs<DateTimeOffset>()
            );
    }

    [Fact]
    public async Task Un_prospecto_sin_datos_va_y_vuelve_con_nulos()
    {
        var prospecto = Datos.Web();
        await GuardarAsync(prospecto);

        var leido = await ConAlcanceAsync(r => r.ObtenerAsync(prospecto.IdProspecto, Cancelacion));

        leido!.Cedula.Should().BeNull();
        leido.FechaIngresoSocio.Should().BeNull();
        leido.CondicionSocio.Should().Be(CondicionSocio.PorVerificar);
        (await ConAlcanceAsync(r => r.ObtenerAsync(Guid.NewGuid(), Cancelacion))).Should().BeNull();
    }

    [Fact]
    public async Task Cedula_telefono_nombres_y_correo_no_quedan_en_claro()
    {
        var prospecto = Completo();
        await GuardarAsync(prospecto);

        var fila = await FilaAsync(prospecto.IdProspecto);

        (string, string)[] datos =
        [
            ("CEDULA_CIFRADA", prospecto.Cedula!),
            ("TELEFONO_CIFRADO", prospecto.Telefono!),
            ("NOMBRES_CIFRADO", prospecto.Nombres!),
            ("CORREO_CIFRADO", prospecto.Correo!),
        ];
        foreach (var (columna, claro) in datos)
        {
            var guardado = (byte[])fila[columna];
            System.Text.Encoding.UTF8.GetString(guardado).Should().NotContain(claro);
            Datos.Cifrador.Descifrar(guardado).Should().Be(claro);
        }

        fila.Values.OfType<string>().Should().NotContain([prospecto.Cedula!, prospecto.Telefono!]);
        ((byte[])fila["CEDULA_INDICE"]).Should().Equal(Datos.Cifrador.Indice(prospecto.Cedula!));
        ((byte[])fila["TELEFONO_INDICE"]).Should().Equal(Datos.Cifrador.Indice(prospecto.Telefono!));
        fila["CANAL"].Should().Be("WEB");
        fila["CONDICION_SOCIO"].Should().Be("SOCIO");
    }

    [Fact]
    public async Task El_indice_ciego_se_actualiza_al_cambiar_el_dato()
    {
        var prospecto = Completo();
        await GuardarAsync(prospecto);
        var cedula = Datos.Cedula();

        await using (var alcance = _servicios.CreateAsyncScope())
        {
            var repositorio = alcance.ServiceProvider.GetRequiredService<IProspectoRepositorio>();
            var leido = await repositorio.ObtenerAsync(prospecto.IdProspecto, Cancelacion);
            leido!.RegistrarIdentidad(null, cedula, null, null);
            await repositorio.GuardarAsync(Cancelacion);
        }

        var fila = await FilaAsync(prospecto.IdProspecto);
        ((byte[])fila["CEDULA_INDICE"]).Should().Equal(Datos.Cifrador.Indice(cedula));
    }

    [Fact]
    public async Task Busca_por_telefono_solo_entre_los_de_WhatsApp()
    {
        var telefono = Datos.Telefono();
        var web = Datos.ConConsentimiento();
        web.RegistrarIdentidad(null, null, null, telefono);
        await GuardarAsync(web);
        (await BuscarAsync(telefono)).Should().BeNull();

        var whatsapp = Datos.Whatsapp(telefono);
        await GuardarAsync(whatsapp);

        (await BuscarAsync(telefono))!.IdProspecto.Should().Be(whatsapp.IdProspecto);
        (await BuscarAsync(Datos.Telefono())).Should().BeNull();
    }

    [Theory]
    [InlineData("CONSENTIMIENTO_ACEPTADO = 1, VERSION_AVISO = NULL", "CK_PROSPECTO_CONSENTIMIENTO")]
    [InlineData("CONSENTIMIENTO_ACEPTADO = 2", "CK_PROSPECTO_ACEPTADO")]
    [InlineData("CONDICION_SOCIO = 'NO_SOCIO'", "CK_PROSPECTO_SOCIO")]
    [InlineData("CONDICION_SOCIO = 'OTRO', FECHA_INGRESO_SOCIO = NULL", "CK_PROSPECTO_CONDICION")]
    [InlineData("CANAL = 'SMS'", "CK_PROSPECTO_CANAL")]
    [InlineData("EDAD = 121", "CK_PROSPECTO_EDAD")]
    [InlineData("CEDULA_INDICE = NULL", "CK_PROSPECTO_CEDULA")]
    [InlineData("TELEFONO_ORIGEN = NULL", "CK_PROSPECTO_TELEFONO")]
    [InlineData("NOMBRES_ORIGEN = NULL", "CK_PROSPECTO_NOMBRES")]
    [InlineData("CORREO_CIFRADO = NULL", "CK_PROSPECTO_CORREO")]
    [InlineData("CEDULA_ORIGEN = 'OTRO'", "CK_CEDULA_ORIGEN")]
    public async Task Las_restricciones_de_DAT_02_se_aplican(string cambio, string restriccion)
    {
        var prospecto = Completo();
        await GuardarAsync(prospecto);
        await using var alcance = _servicios.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ProspectosDbContext>();

#pragma warning disable EF1002 // El cambio es una constante de la prueba.
        var actualizar = () =>
            contexto.Database.ExecuteSqlRawAsync(
                $"UPDATE PROSPECTO SET {cambio} WHERE ID_PROSPECTO = {{0}}",
                [prospecto.IdProspecto.ToByteArray()],
                Cancelacion
            );
#pragma warning restore EF1002

        (await actualizar.Should().ThrowAsync<OracleException>()).Which.Message.Should().Contain(restriccion);
    }

    [Fact]
    public async Task El_cambio_y_el_evento_se_guardan_en_la_misma_transaccion()
    {
        var prospecto = Datos.ConConsentimiento();
        var evento = new ConsentimientoAceptado(prospecto.IdProspecto, Datos.Version, prospecto.Canal);
        await GuardarAsync(prospecto, evento);
        (await EnOutboxAsync(evento.Id)).Should().BeTrue();

        // Un evento que no se puede guardar arrastra el cambio de estado.
        var otro = Datos.Web();
        var repetido = () => GuardarAsync(otro, evento);

        await repetido.Should().ThrowAsync<DbUpdateException>();
        (await ConAlcanceAsync(r => r.ObtenerAsync(otro.IdProspecto, Cancelacion))).Should().BeNull();
    }

    [Fact]
    public async Task Dos_altas_simultaneas_del_mismo_id_terminan_bien_y_dejan_una_fila()
    {
        var comando = new CrearProspectoComando(Guid.NewGuid(), TipoCanal.Web);
        // Ninguna guarda hasta que las dos hayan leído nulo.
        var ambas = new TaskCompletionSource();
        var lecturas = 0;
        var rechazadas = 0;

        async Task<Guid> CrearAsync()
        {
            await using var alcance = _servicios.CreateAsyncScope();
            var repositorio = new EsperaTrasLeer(
                alcance.ServiceProvider.GetRequiredService<IProspectoRepositorio>(),
                () =>
                {
                    if (Interlocked.Increment(ref lecturas) == 2)
                    {
                        ambas.SetResult();
                    }

                    return ambas.Task;
                },
                () => Interlocked.Increment(ref rechazadas)
            );
            var resultado = await new CrearProspectoManejador(repositorio).HandleAsync(comando, Cancelacion);
            return resultado.Valor.IdProspecto;
        }

        var ids = await Task.WhenAll(CrearAsync(), CrearAsync());

        ids.Should().Equal(comando.IdProspecto, comando.IdProspecto);
        rechazadas.Should().Be(1);
        await using var final = _servicios.CreateAsyncScope();
        var contexto = final.ServiceProvider.GetRequiredService<ProspectosDbContext>();
        (await contexto.Prospectos.CountAsync(p => p.IdProspecto == comando.IdProspecto, Cancelacion)).Should().Be(1);
    }

    private static Prospecto Completo()
    {
        var prospecto = Datos.ConConsentimiento();
        prospecto.RegistrarIdentidad("Ana Prueba Núñez", Datos.Cedula(), Datos.Correo(), Datos.Telefono());
        prospecto.CompletarDesdeCore(
            CondicionSocio.Socio,
            new DateOnly(2017, 2, 28),
            edad: 35,
            actividadRegistrada: "Comercio"
        );
        return prospecto;
    }

    private static async Task<Dictionary<string, object>> FilaAsync(Guid id)
    {
        await using var conexion = new OracleConnection(_cadena);
        await conexion.OpenAsync(Cancelacion);
        await using var comando = new OracleCommand("SELECT * FROM PROSPECTO WHERE ID_PROSPECTO = :id", conexion);
        comando.Parameters.Add("id", OracleDbType.Raw).Value = id.ToByteArray();
        await using var lector = await comando.ExecuteReaderAsync(Cancelacion);
        (await lector.ReadAsync(Cancelacion)).Should().BeTrue();
        return Enumerable.Range(0, lector.FieldCount).ToDictionary(lector.GetName, lector.GetValue);
    }

    private async Task GuardarAsync(Prospecto prospecto, IntegrationEvent? evento = null)
    {
        await using var alcance = _servicios.CreateAsyncScope();
        var repositorio = alcance.ServiceProvider.GetRequiredService<IProspectoRepositorio>();
        alcance.ServiceProvider.GetRequiredService<ProspectosDbContext>().Prospectos.Add(prospecto);
        if (evento is not null)
        {
            await alcance.ServiceProvider.GetRequiredService<IEventPublisher>().PublishAsync(evento, Cancelacion);
        }

        await repositorio.GuardarAsync(Cancelacion);
    }

    private async Task<T> ConAlcanceAsync<T>(Func<IProspectoRepositorio, Task<T>> accion)
    {
        await using var alcance = _servicios.CreateAsyncScope();
        return await accion(alcance.ServiceProvider.GetRequiredService<IProspectoRepositorio>());
    }

    private Task<Prospecto?> BuscarAsync(string telefono) =>
        ConAlcanceAsync(r => r.BuscarPorTelefonoWhatsappAsync(telefono, Cancelacion));

    private async Task<bool> EnOutboxAsync(Guid id)
    {
        await using var alcance = _servicios.CreateAsyncScope();
        var contexto = alcance.ServiceProvider.GetRequiredService<ProspectosDbContext>();
        return await contexto.Outbox.AnyAsync(m => m.Id == id, Cancelacion);
    }

    private sealed class EsperaTrasLeer(IProspectoRepositorio real, Func<Task> esperar, Action rechazada)
        : IProspectoRepositorio
    {
        public async Task<Prospecto?> ObtenerAsync(Guid idProspecto, CancellationToken cancelacion)
        {
            var leido = await real.ObtenerAsync(idProspecto, cancelacion);
            await esperar();
            return leido;
        }

        public Task<Prospecto?> BuscarPorTelefonoWhatsappAsync(string telefono, CancellationToken cancelacion) =>
            real.BuscarPorTelefonoWhatsappAsync(telefono, cancelacion);

        public async Task<bool> CrearAsync(Prospecto prospecto, CancellationToken cancelacion)
        {
            var creado = await real.CrearAsync(prospecto, cancelacion);
            if (!creado)
            {
                rechazada();
            }

            return creado;
        }

        public Task GuardarAsync(CancellationToken cancelacion) => real.GuardarAsync(cancelacion);
    }
}
