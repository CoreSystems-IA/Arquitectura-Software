using July.Services.Conversaciones.Features.EnviarMensajeAsesor.V1;
using July.Services.Conversaciones.Features.PublicarPlantilla.V1;
using July.Services.Conversaciones.Models;
using July.Services.Conversaciones.TestShared;
using July.Services.Shared.Enumeraciones;

namespace July.Services.Conversaciones.UnitTests;

public sealed class ModelosYValidadoresTests
{
    [Fact]
    public void Abrir_solo_guarda_la_huella_en_la_web()
    {
        byte[] huella = [1, 2, 3];

        Conversacion
            .Abrir(Guid.NewGuid(), TipoCanal.Web, huella, DateTimeOffset.UtcNow)
            .TokenSesionHash.Should()
            .Equal(huella);
        Conversacion
            .Abrir(Guid.NewGuid(), TipoCanal.Whatsapp, huella, DateTimeOffset.UtcNow)
            .TokenSesionHash.Should()
            .BeNull();
    }

    [Fact]
    public void Cada_cambio_sube_la_version_y_recorta_lo_que_no_cabe()
    {
        var ahora = DateTimeOffset.UtcNow;
        var c = Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Whatsapp, null, ahora);

        c.RegistrarMensaje(Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "a", ahora.AddMinutes(1)));
        c.RegistrarMensaje(Mensaje.Crear(Emisor.Prospecto, TipoMensaje.Texto, "b", ahora.AddMinutes(-1)));
        c.EtiquetarOrigen(new string('e', 200), "COD");
        c.ProponerLinea("MICRO", new string('n', 3000));
        c.Traspasar(Guid.NewGuid());

        c.Version.Should().Be(5);
        c.FechaUltimaActividad.Should().Be(ahora.AddMinutes(1));
        c.CampanaEtiqueta.Should().HaveLength(Conversacion.LargoEtiqueta);
        c.Necesidad.Should().HaveLength(Conversacion.LargoNecesidad);
        c.Historial.Should().OnlyContain(m => m.IdConversacion == c.IdConversacion);
    }

    [Fact]
    public void Un_origen_sin_etiqueta_es_directo_aunque_llegue_codigo()
    {
        var c = Conversacion.Abrir(Guid.NewGuid(), TipoCanal.Whatsapp, null, DateTimeOffset.UtcNow);

        c.EtiquetarOrigen(null, "COD");

        c.CampanaCodigo.Should().BeNull();
    }

    [Fact]
    public void Mensaje_guarda_nulo_el_texto_vacio_numera_y_recorta_opciones_y_adjuntos()
    {
        var m = Mensaje.Crear(
            Emisor.Prospecto,
            TipoMensaje.Audio,
            string.Empty,
            DateTimeOffset.UtcNow,
            [new string('o', 200), "dos"],
            [new string('u', 2000)]
        );

        m.Contenido.Should().BeNull();
        m.Opciones.Select(o => o.Orden).Should().Equal(1, 2);
        m.Opciones[0].Texto.Should().HaveLength(Mensaje.LargoOpcion);
        m.Adjuntos.Single().Url.Should().HaveLength(Mensaje.LargoAdjunto);
    }

    [Theory]
    [InlineData("¿Cuál es el HORARIO de atención?", "atención")]
    [InlineData("horario", "corta")]
    [InlineData("horarios", null)]
    [InlineData("nada que ver", null)]
    public void BuscarRespuesta_exige_todas_las_palabras_de_la_clave_y_prefiere_la_mas_larga(
        string texto,
        string? esperado
    )
    {
        PlantillaMensaje[] frecuentes =
        [
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "corta", clave: "horario"),
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "atención", clave: "horario atencion"),
            Datos.Plantilla(TipoPlantilla.PreguntaFrecuente, "sin palabras", clave: "¿?"),
        ];

        PlantillaMensaje.BuscarRespuesta(frecuentes, texto)?.Texto.Should().Be(esperado);
        if (esperado is null)
        {
            PlantillaMensaje.BuscarRespuesta(frecuentes, texto).Should().BeNull();
        }
    }

    [Fact]
    public void Componer_sustituye_los_datos_y_deja_lo_demas()
    {
        var plantilla = Datos.Plantilla(TipoPlantilla.Menu, "Hola {nombre}, {otro}");

        plantilla.Componer(new Dictionary<string, string> { ["nombre"] = "Ana" }).Should().Be("Hola Ana, {otro}");
    }

    [Theory]
    [InlineData(TipoPlantilla.Retoma, true)]
    [InlineData(TipoPlantilla.Recordatorio, true)]
    [InlineData(TipoPlantilla.Reactivacion, true)]
    [InlineData(TipoPlantilla.Menu, false)]
    public void Las_plantillas_fuera_de_ventana_exigen_la_del_proveedor(TipoPlantilla tipo, bool exige) =>
        PlantillaMensaje.ExigeProveedor(tipo).Should().Be(exige);

    [Theory]
    [InlineData(TipoPlantilla.Menu, null, "v1", "texto", "op", null, true)]
    [InlineData(TipoPlantilla.PreguntaFrecuente, "horario", "v1", "texto", null, null, true)]
    [InlineData(TipoPlantilla.Retoma, null, "v1", "texto", null, "prov", true)]
    [InlineData(null, null, "v1", "texto", null, null, false)]
    [InlineData(TipoPlantilla.PreguntaFrecuente, null, "v1", "texto", null, null, false)]
    [InlineData(TipoPlantilla.Menu, "clave", "v1", "texto", null, null, false)]
    [InlineData(TipoPlantilla.Menu, null, "", "texto", null, null, false)]
    [InlineData(TipoPlantilla.Menu, null, "123456789012345678901", "texto", null, null, false)]
    [InlineData(TipoPlantilla.Menu, null, "v1", "", null, null, false)]
    [InlineData(TipoPlantilla.Menu, null, "v1", "texto", "", null, false)]
    [InlineData(TipoPlantilla.Retoma, null, "v1", "texto", null, null, false)]
    [InlineData(TipoPlantilla.AvisoPrivacidad, null, "v1", "Guardamos {dias} días.", null, null, false)]
    [InlineData(TipoPlantilla.AvisoPrivacidad, null, "v1", "Guardamos {} datos.", null, null, true)]
    [InlineData(TipoPlantilla.Menu, null, "v1", "Tasa {tasaConsumo}", null, null, true)]
    [InlineData(TipoPlantilla.Menu, null, "v1", "texto", "Desde {tasaConsumo}", null, false)]
    public void Publicar_valida_las_reglas_de_DAT_02(
        TipoPlantilla? tipo,
        string? clave,
        string version,
        string texto,
        string? opcion,
        string? proveedor,
        bool valida
    )
    {
        var peticion = new PublicarPlantillaPeticion(
            tipo,
            clave,
            version,
            texto,
            opcion is null ? null : [opcion],
            proveedor
        );

        new PublicarPlantillaValidador().Validate(peticion).IsValid.Should().Be(valida);
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(" ", false)]
    [InlineData("hola", true)]
    public void El_mensaje_del_asesor_es_obligatorio(string? contenido, bool valido)
    {
        var validador = new MensajeAsesorValidador();

        validador.Validate(new MensajeAsesorPeticion(Guid.NewGuid(), contenido)).IsValid.Should().Be(valido);
        validador.Validate(new MensajeAsesorPeticion(Guid.NewGuid(), new string('a', 4097))).IsValid.Should().BeFalse();
        validador.Validate(new MensajeAsesorPeticion(Guid.Empty, "hola")).IsValid.Should().BeFalse();
    }
}
