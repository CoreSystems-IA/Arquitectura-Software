# Prueba de tasas de consumo y disponibilidad de Redis

Se ejecutaron los clientes de [Frontend 89f802f](https://github.com/CoreSystems-IA/Arquitectura-Software/commit/89f802f) contra [SCRUM-40 en d486571](https://github.com/CoreSystems-IA/Arquitectura-Software/commit/d486571706a5e9bd9a0225c67c9b3f3f86076a57). Se usaron una copia de July.Flujos.Tests en Docker, Oracle, RabbitMQ y dos instancias Redis para aislar MS-08 de los servicios de sesión. Solo se adaptó el entorno de pruebas. Se usaron datos ficticios, autenticación de prueba y proveedores simulados. Se probaron WebChannel y el cliente del BFF con Node, sin navegador ni WSO2.

## Resultado de SCRUM-72 y SCRUM-78

En cada simulación se abrió una sesión nueva y se solicitaron USD 5.000 a 24 meses. El administrador propuso el parámetro tasaCONSUMO y Productos y Crédito lo aprobó. Se contrastaron la consulta configuracion/CATALOGO, la primera cuota del widget y la versión vigente en MS08.LINEA_CREDITO_VERSION.

| Escenario en orden de ejecución | Oracle | Catálogo del panel | Simulación del widget |
| --- | --- | --- | --- |
| Valor inicial | v1 · 16 % | v1 · 16 % | 16 % · USD 244,82 |
| Aprobación con Redis activo | v2 · 17 % | v2 · 17 % | 17 % · USD 247,21 |
| Aprobación sin Redis de MS-08 | v3 · 15 % | v3 · 15 % | 15 % · USD 242,43 |
| Reinicio con la entrada anterior conservada | v3 · 15 % | v2 · 17 % | 17 % · USD 247,21 |
| Caída de ambas instancias | v3 · 15 % | v3 · 15 % | Sin sesión nueva en 35 s. Se reprodujo el estado offline. |
| Tras restaurar Redis y caducar la entrada | v3 · 15 % | v3 · 15 % | 15 % · USD 242,43 |

## Incidencia reproducible al recuperar la caché

1. Consultar el catálogo para poblar la caché con v2. Detener únicamente el Redis de MS-08 conservando sus datos.
2. Aprobar el 15 % y comprobar v3 en Oracle. Simular desde una sesión nueva con el resto de servicios disponibles.
3. Restaurar Redis antes de que caduque la entrada anterior. En esta ejecución quedaban 247 segundos en ms08:vigentes:6 al comprobar el reinicio.
4. Consultar el parámetro y el catálogo desde el mismo cliente del panel. El parámetro aprobado indicaba 15 y el catálogo devolvía 0,17. Una simulación nueva mostró USD 4,78 más en la primera cuota.
5. Esperar la caducidad natural sin borrar claves. Cuatro segundos antes de expirar, el panel aún devolvía v2. Tras la expiración, Redis indicó TTL -2 (clave inexistente). La siguiente consulta recuperó v3 y volvió a poblar la caché. La nueva simulación confirmó el 15 %.

El método Invalidar de RepositorioConCache intenta incrementar la generación en Redis. Si falla, registra una advertencia y la escritura de Oracle permanece confirmada. La versión anterior puede seguir disponible al reconectar. Se recomienda que backend asegure la invalidación tras recuperar la conexión y añada este escenario a sus pruebas. El criterio de aceptación es que una nueva consulta tras la recuperación devuelva la versión vigente sin esperar la caducidad.

## Otras comprobaciones

Pasaron 15 pruebas locales del widget y 14 del panel. Se verificaron también retiro repetido del consentimiento, comparación, precalificación y reserva con la tasa inicial, SignalR, ficha, agenda, parámetros, permisos, rechazo del desembolso sin aprobación, ambos cierres y CRM simulado. Tras restaurar ambas instancias, una nueva conexión del widget alcanzó el estado online.
