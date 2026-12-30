using July.Services.Shared.Recursos;

// Entorno local de July. Uso: make run (o dotnet run --project src/Aspire/July.AppHost).
// La infraestructura usa las mismas imágenes que deployments/docker-compose y que Testcontainers.
var builder = DistributedApplication.CreateBuilder(args);

var claveOracle = builder.AddParameter("oracle-password", secret: true);
var claveEsquemas = builder.AddParameter("oracle-schema-password", secret: true);

// Oracle Database Free con un usuario por esquema (ms01…ms14 y quartz), creados por
// deployments/configs/oracle/init/01-usuarios.sh. Imagen gvenzl, la misma de Testcontainers.Oracle.
var oracle = builder
    .AddContainer(NombresRecursos.Oracle, "gvenzl/oracle-free", "23-slim-faststart")
    .WithEnvironment("ORACLE_PASSWORD", claveOracle)
    .WithEnvironment("JULY_SCHEMA_PASSWORD", claveEsquemas)
    .WithBindMount("../../../deployments/configs/oracle/init", "/container-entrypoint-initdb.d", isReadOnly: true)
    .WithVolume("july-oracle-datos", "/opt/oracle/oradata")
    .WithEndpoint(port: 1521, targetPort: 1521, name: "tcp")
    .WithLifetime(ContainerLifetime.Persistent);

// Mismo exchange de eventos y misma política de mensajes fallidos que en docker-compose.
// El usuario es el que crea rabbitmq.conf.
var rabbitmq = builder
    .AddRabbitMQ(NombresRecursos.RabbitMq, userName: builder.AddParameter("rabbitmq-user", "july"))
    .WithManagementPlugin()
    .WithDataVolume()
    .WithBindMount(
        "../../../deployments/configs/rabbitmq/rabbitmq.conf",
        "/etc/rabbitmq/conf.d/20-july.conf",
        isReadOnly: true
    )
    .WithBindMount(
        "../../../deployments/configs/rabbitmq/definitions.json",
        "/etc/rabbitmq/definitions.json",
        isReadOnly: true
    );

var redis = builder.AddRedis(NombresRecursos.Redis);

var vault = builder
    .AddContainer("vault", "hashicorp/vault", "1.20")
    .WithEnvironment("VAULT_DEV_ROOT_TOKEN_ID", "july-dev")
    .WithEnvironment("VAULT_DEV_LISTEN_ADDRESS", "0.0.0.0:8200")
    .WithHttpEndpoint(port: 8200, targetPort: 8200, name: "http")
    .WithArgs("server", "-dev");

// Los microservicios se registran aquí cuando empieza su etapa (SAD-07, sección 10; lección L-02).
// Llaves de cifrado por columna de desarrollo (32 bytes en Base64), en secretos de usuario.
var llaveCifrado = builder.AddParameter("cifrado-llave-1", secret: true);
var llaveIndice = builder.AddParameter("cifrado-llave-indice", secret: true);
var oracleTcp = oracle.GetEndpoint("tcp");

// Lo común de cada servicio: RabbitMQ, el JWT interno y, si tiene estado, su esquema de Oracle.
var ms04 = Servicio(
    NombresRecursos.Servicios.Ms04Prospectos,
    "../../Services/Ms04.Prospectos/July.Services.Prospectos.Api",
    NombresRecursos.Esquemas.Ms04
);
ms04.WithEnvironment("Cifrado__Llaves__1", llaveCifrado).WithEnvironment("Cifrado__LlaveIndice", llaveIndice);

var ms08 = Servicio(
    NombresRecursos.Servicios.Ms08Catalogo,
    "../../Services/Ms08.Catalogo/July.Services.Catalogo.Api",
    NombresRecursos.Esquemas.Ms08
);
ms08.WithReference(redis).WaitFor(redis);

var ms05 = Servicio(
    NombresRecursos.Servicios.Ms05Leads,
    "../../Services/Ms05.Leads/July.Services.Leads.Api",
    NombresRecursos.Esquemas.Ms05
);
ms05.WithReference(ms08);

var ms07 = Servicio(
    NombresRecursos.Servicios.Ms07Simulacion,
    "../../Services/Ms07.Simulacion/July.Services.Simulacion.Api",
    NombresRecursos.Esquemas.Ms07
);
ms07.WithReference(ms08);

var ms06 = Servicio(
    NombresRecursos.Servicios.Ms06Solicitud,
    "../../Services/Ms06.Solicitud/July.Services.Solicitud.Api",
    NombresRecursos.Esquemas.Ms06
);
ms06.WithReference(ms04).WithReference(ms07).WithReference(ms08);

var ms09 = Servicio(
    NombresRecursos.Servicios.Ms09Precalificacion,
    "../../Services/Ms09.Precalificacion/July.Services.Precalificacion.Api",
    NombresRecursos.Esquemas.Ms09
);
ms09.WithReference(ms04).WithReference(ms06).WithReference(ms07);

var ms10 = Servicio(
    NombresRecursos.Servicios.Ms10Agenda,
    "../../Services/Ms10.Agenda/July.Services.Agenda.Api",
    NombresRecursos.Esquemas.Ms10
);

// MS-11 arma la ficha leyendo a MS-04, MS-05, MS-06 y MS-07; comparte las llaves de MS-04.
var ms11 = Servicio(
    NombresRecursos.Servicios.Ms11Entrega,
    "../../Services/Ms11.Entrega/July.Services.Entrega.Api",
    NombresRecursos.Esquemas.Ms11
);
ms11.WithEnvironment("Cifrado__Llaves__1", llaveCifrado)
    .WithEnvironment("Cifrado__LlaveIndice", llaveIndice)
    .WithReference(ms04)
    .WithReference(ms05)
    .WithReference(ms06)
    .WithReference(ms07);

// MS-12 lee de MS-11 el tope de reactivaciones; comparte las llaves de MS-04 para el correo.
var ms12 = Servicio(
        NombresRecursos.Servicios.Ms12Asignacion,
        "../../Services/Ms12.Asignacion/July.Services.Asignacion.Api",
        NombresRecursos.Esquemas.Ms12
    )
    .WithEnvironment("Cifrado__Llaves__1", llaveCifrado)
    .WithEnvironment("Cifrado__LlaveIndice", llaveIndice)
    .WithReference(ms11);

// MS-13 recibe los avisos por el broker: no lee de nadie y solo lo llama el panel.
var ms13 = Servicio(
    NombresRecursos.Servicios.Ms13Notificaciones,
    "../../Services/Ms13.Notificaciones/July.Services.Notificaciones.Api",
    NombresRecursos.Esquemas.Ms13
);

// MS-14 solo escucha el broker: no lee de nadie; el panel lo consulta.
var ms14 = Servicio(
    NombresRecursos.Servicios.Ms14Auditoria,
    "../../Services/Ms14.Auditoria/July.Services.Auditoria.Api",
    NombresRecursos.Esquemas.Ms14
);

// MS-03 no tiene estado: sin esquema de Oracle.
var ms03 = Servicio(
    NombresRecursos.Servicios.Ms03Comprension,
    "../../Services/Ms03.Comprension/July.Services.Comprension.Api"
);
ms03.WithReference(ms08);

// Sin la firma real (SCRUM-59) el webhook se rechaza; solo aquí, en desarrollo, se omite.
Servicio(
        NombresRecursos.Servicios.Ms01Canales,
        "../../Services/Ms01.Canales/July.Services.Canales.Api",
        NombresRecursos.Esquemas.Ms01
    )
    .WithEnvironment("Cifrado__Llaves__1", llaveCifrado)
    .WithEnvironment("Cifrado__LlaveIndice", llaveIndice)
    .WithEnvironment("Canales__OmitirFirmaWebhook", "true")
    .WithReference(redis)
    .WaitFor(redis);

// MS-02 orquesta: llama a MS-03, MS-04, MS-05, MS-06, MS-07, MS-08, MS-09 y MS-10 y comparte las llaves de MS-04.
var ms02 = Servicio(
        NombresRecursos.Servicios.Ms02Conversacion,
        "../../Services/Ms02.Conversacion/July.Services.Conversacion.Api",
        NombresRecursos.Esquemas.Ms02
    )
    .WithEnvironment("Cifrado__Llaves__1", llaveCifrado)
    .WithEnvironment("Cifrado__LlaveIndice", llaveIndice)
    .WithReference(ms03)
    .WithReference(ms04)
    .WithReference(ms05)
    .WithReference(ms06)
    .WithReference(ms07)
    .WithReference(ms08)
    .WithReference(ms09)
    .WithReference(ms10);

// BFF del panel: sin esquema; lee y escribe en los servicios y escucha el broker.
Servicio(NombresRecursos.Servicios.BffPanel, "../../Bffs/Panel.Bff/July.Panel.Bff")
    .WithReference(ms02)
    .WithReference(ms05)
    .WithReference(ms06)
    .WithReference(ms08)
    .WithReference(ms09)
    .WithReference(ms10)
    .WithReference(ms11)
    .WithReference(ms12)
    .WithReference(ms13)
    .WithReference(ms14);

_ = vault;

builder.Build().Run();

IResourceBuilder<Aspire.Hosting.Dotnet.DotnetProjectResource> Servicio(
    string nombre,
    string ruta,
    string? esquema = null
)
{
    var servicio = builder
        .AddDotnetProject(nombre, ruta)
        // Un puerto por servicio: sin él todos escuchan en el mismo y WithReference no da su dirección.
        .WithHttpEndpoint()
        .WithEnvironment("ASPNETCORE_ENVIRONMENT", "Development")
        // Aún no hay Identity Server local: las llamadas responden 401 hasta que exista.
        .WithEnvironment("JwtInterno__Autoridad", "https://localhost:9443/oauth2/token")
        .WithReference(rabbitmq)
        .WaitFor(rabbitmq);
    return esquema is null
        ? servicio
        : servicio
            .WithEnvironment(
                $"ConnectionStrings__{esquema}",
                ReferenceExpression.Create(
                    $"User Id={esquema};Password={claveEsquemas};Data Source=//{oracleTcp.Property(EndpointProperty.HostAndPort)}/FREEPDB1"
                )
            )
            .WaitFor(oracle);
}
