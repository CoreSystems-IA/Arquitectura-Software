# tests/Services · pruebas por microservicio

> **Estado:** en construcción para el backend según [PLA-04](../../Documentacion/Complementarios/planes/prompt-backend-por-epicas.md); con pruebas de MS-04 (`Ms04.Prospectos/`).

Una carpeta por microservicio con el mismo nombre que en `src/Services/` (`Ms06.Solicitud/`, …), creada junto con el servicio. Dentro: `…UnitTests` (un caso por paso de CU-08), `…IntegrationTests` (Oracle Free con Testcontainers), `…EndToEndTests` (la API en memoria), `…DependencyTests` (reglas de la sección 5 de SAD-07 y R-D1 a R-D5) y `…TestShared`. Las pruebas de carga solo para MS-01 y MS-02. Ningún servicio entra a `main` sin pruebas (lección L-10).
