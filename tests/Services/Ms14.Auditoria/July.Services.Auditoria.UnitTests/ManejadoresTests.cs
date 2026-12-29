using July.BuildingBlocks.Core.Results;
using July.Services.Auditoria.Features.ConsultarBitacora.V1;
using July.Services.Auditoria.Features.ConsultarEmbudo.V1;
using July.Services.Auditoria.Features.ConsultarRecorrido.V1;
using July.Services.Auditoria.Features.RegistrarEvento.V1;
using July.Services.Auditoria.Features.VerificarCadena.V1;
using July.Services.Auditoria.Models;
using July.Services.Auditoria.TestShared;
using July.Services.Shared.Asignacion;
using July.Services.Shared.Enumeraciones;
using July.Services.Shared.Leads;
using July.Services.Shared.Prospectos;

namespace July.Services.Auditoria.UnitTests;

public class ManejadoresTests
{
    private readonly BitacoraEnMemoria _bitacora = new();

    private static CancellationToken Cancelacion => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Registrar_anota_las_filas_y_los_vinculos()
    {
        var evento = Datos.Traducido(
            new LeadRegistrado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO", EstadoLead.Nuevo)
        );

        var resultado = await new RegistrarEventoManejador(_bitacora).HandleAsync(new(evento), Cancelacion);

        resultado.Valor.Should().BeTrue();
        _bitacora.Eventos.Should().HaveCount(2);
        _bitacora.Vinculos.Should().HaveCount(2);
    }

    [Fact]
    public async Task La_bitacora_pagina_de_200_en_200()
    {
        for (var i = 0; i < 201; i++)
        {
            _bitacora.Anotar(new IdentidadValidada(Guid.NewGuid()));
        }

        var manejador = new ConsultarBitacoraManejador(_bitacora);
        var primera = (await manejador.HandleAsync(new(new(null, null, null, null, 0)), Cancelacion)).Valor;
        var segunda = (
            await manejador.HandleAsync(new(new(null, null, null, null, primera.Siguiente!.Value)), Cancelacion)
        ).Valor;

        (primera.Eventos.Count, primera.Siguiente).Should().Be((200, 200));
        segunda.Eventos.Should().ContainSingle().Which.Secuencia.Should().Be(201);
        segunda.Siguiente.Should().BeNull();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(500)]
    [InlineData(501)]
    public async Task C2_una_cadena_entera_es_integra_en_cualquier_numero_de_tramos(int filas)
    {
        for (var i = 0; i < filas; i++)
        {
            _bitacora.Anotar(new IdentidadValidada(Guid.NewGuid()));
        }

        var resultado = await VerificarAsync();

        (resultado.Integra, resultado.Verificados, resultado.Problema).Should().Be((true, filas, null));
    }

    [Fact]
    public async Task C2_una_fila_borrada_rompe_la_cadena()
    {
        for (var i = 0; i < 3; i++)
        {
            _bitacora.Anotar(new IdentidadValidada(Guid.NewGuid()));
        }

        _bitacora.Eventos.RemoveAt(1);

        var resultado = await VerificarAsync();

        (resultado.Integra, resultado.Secuencia, resultado.Problema).Should().Be((false, 3, EventoBitacora.CadenaRota));
    }

    [Fact]
    public async Task C3_el_recorrido_junta_lo_del_lead_y_lo_vinculado_aunque_llegue_desordenado()
    {
        var lead = Guid.NewGuid();
        var muestras = Datos.Muestras(lead);
        _bitacora.Anotar([.. muestras.Reverse()]);
        _bitacora.Anotar([.. Datos.Muestras()]); // Otro lead.

        var recorrido = (await RecorridoAsync(lead)).Valor;

        recorrido.Should().BeInAscendingOrder(e => e.OcurridoEn);
        recorrido
            .Select(e => e.Entidad)
            .Distinct()
            .Should()
            .BeEquivalentTo("Lead", "Conversacion", "Prospecto", "SolicitudCredito", "Simulacion", "Cita");
        recorrido.Where(e => e.Entidad == "Lead").Should().OnlyContain(e => e.IdEntidad == lead);
        recorrido
            .Count(e => e.Entidad == "Cita")
            .Should()
            .Be(14, "solo lo de este lead: cuatro citas con tres atributos y los dos avisos del recordatorio");
    }

    [Fact]
    public async Task El_recorrido_de_un_lead_sin_nada_no_se_encuentra()
    {
        var resultado = await RecorridoAsync(Guid.NewGuid());

        resultado.Error.Codigo.Should().Be("MS14.RECORRIDO_NO_ENCONTRADO");
    }

    [Fact]
    public async Task C3_el_embudo_cuenta_cada_uno_una_vez_por_etapa()
    {
        var lead = Guid.NewGuid();
        var muestras = Datos.Muestras(lead);
        _bitacora.Anotar([.. muestras]);
        _bitacora.Anotar([.. muestras]); // Lo mismo otra vez no suma.
        _bitacora.Anotar(
            new LeadRegistrado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MICRO", EstadoLead.Nuevo),
            new AsignacionAceptada(lead, Guid.NewGuid(), Guid.NewGuid())
        );
        var manejador = new ConsultarEmbudoManejador(_bitacora);

        var todo = (await manejador.HandleAsync(new(null, null), Cancelacion)).Valor;
        var nada = (await manejador.HandleAsync(new(null, Datos.Ahora.AddYears(-9)), Cancelacion)).Valor;

        todo.Should().Be(new Dtos.V1.EmbudoDto(1, 2, 1, 1, 1, 1, 1, 0, 1));
        nada.Should().Be(new Dtos.V1.EmbudoDto(0, 0, 0, 0, 0, 0, 0, 0, 0));
    }

    private async Task<Dtos.V1.VerificacionDto> VerificarAsync() =>
        (await new VerificarCadenaManejador(_bitacora).HandleAsync(new(), Cancelacion)).Valor;

    private Task<Result<IReadOnlyList<Dtos.V1.EventoDto>>> RecorridoAsync(Guid lead) =>
        new ConsultarRecorridoManejador(_bitacora).HandleAsync(new(lead), Cancelacion);
}
