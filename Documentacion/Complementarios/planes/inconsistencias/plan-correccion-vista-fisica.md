# Plan de correccion de la vista fisica y el despliegue

| Campo | Valor |
|---|---|
| **ID** | PLA-01 |
| **Version** | 1.0 |
| **Fecha** | 2026-12-13 |
| **Estado** | Borrador |
| **Deriva de** | REV-04, SAD-01, SAD-05, SAD-07, SAD-09, DAT-01 |
| **Relacionado con** | El modelo ArchiMate, el XML Open Exchange, el diagrama UML draw.io, los PNG, PO-08 y PO-09 |

## 1. Objetivo

Corregir las inconsistencias confirmadas entre la vista fisica, el despliegue, el modelo ArchiMate, SAD-01 y el modelo de datos de July. El plan es arquitectónico y documental; no implementa infraestructura ni amplía el código.

## 2. Alcance

- SAD-09.
- `despliegue-july.archimate`.
- `despliegue-july.xml`.
- `diagrama-de-despliegue-july.drawio`.
- PNG derivados de ArchiMate y UML.
- Sección 8 y figura 14 de SAD-01.
- Reparto Oracle por microservicio y PO-09.
- Registro de la subcarpeta `planes/inconsistencias/`.

## 3. Snapshot revisado

| Campo | Valor |
|---|---|
| Commit | `9843983711dbf2d39f184ae89bb41e30e8555879` |
| Rama | `main` |
| Estado Git al comenzar | Limpio |
| Fecha | 2026-12-13 |

## 4. Fuente de verdad

La jerarquia documental confirmada es:

1. SAD-09 define la vista fisica y el despliegue.
2. El `.archimate` es la fuente del modelo ArchiMate.
3. El XML Open Exchange es la exportación derivada del modelo.
4. El `.drawio` es el diagrama UML editable derivado.
5. Los PNG son vistas derivadas de sus fuentes editables.
6. SAD-05 es el stack vigente para el equipo; SAD-04 esta Obsoleto.

Las decisiones propuestas no se presentan como ratificadas por la cooperativa.

## 5. Inconsistencias confirmadas

| ID | Severidad | Tipo | Inconsistencia | Evidencia | Archivos |
|---|---|---|---|---|---|
| PLA-FIS-01 | ALTA | Despliegue | SAD-01 conserva una figura con seis desplegables aunque se exige un desplegable por microservicio. | La figura 14 y su texto indican que agrupa los servicios en seis desplegables. | `Complementarios/arquitectura/documento-arquitectura-software-july.docx` |
| PLA-FIS-02 | ALTA | Sincronización | El ArchiMate/XML no contiene External Secrets Operator ni NodeLocal DNSCache, presentes en el UML v1.9. | Ambos nombres aparecen en el `.drawio`, pero no en el `.archimate` ni en el XML. | `4-vista-fisica/Archi/despliegue-july.archimate`, `.xml` y `diagrama-de-despliegue-july.drawio` |
| PLA-FIS-03 | ALTA | Sincronización | Las cifras declaradas no pueden aplicarse igual a todos los formatos. | El XML contiene 219 elementos y 251 relaciones. El `.archimate` contiene 220 elementos si se incluye su elemento de vista y 251 relaciones. | `despliegue-july.archimate` y `despliegue-july.xml` |
| PLA-FIS-04 | ALTA | Tecnológica | SAD-01 presenta PostgreSQL como persistencia vigente, mientras SAD-05 establece Oracle. | El texto de SAD-01 dice que cada servicio escribe en PostgreSQL y cita PostgreSQL 16 en el DDL. | SAD-01, SAD-05 y DAT-01 |
| PLA-FIS-05 | ALTA | Tecnológica | SAD-01 presenta GitHub Actions como CI/CD, mientras SAD-05 establece Jenkins con tuberías Groovy. | Sección 8.1 del DOCX: GitHub Actions ejecuta pruebas, firma y despliegue. | SAD-01 y SAD-05 |
| PLA-FIS-06 | ALTA | Base de datos | No existe el DDL Oracle por esquema; solo existe el DDL ejecutable PostgreSQL. | DAT-01 define el reparto y las 24 referencias; DAT-02 declara PostgreSQL; PO-09 sigue abierto. | DAT-01, DAT-02 y SAD-07 |
| PLA-FIS-07 | MEDIA | Decisiones abiertas | P2, P4, P5, P7, P8, P10, réplicas y Data Guard no están resueltos. | SAD-05 y SAD-09 mantienen los puntos como pendientes. | SAD-05 y SAD-09 |
| PLA-FIS-08 | MEDIA | Documentación | `planes/inconsistencias/` no está registrado en el índice documental ni en CLAUDE. | La carpeta existe con `.demo`, pero no aparece en `Documentacion/README.md` ni en `CLAUDE.md`. | `Complementarios/planes/inconsistencias/`, `Documentacion/README.md` y `CLAUDE.md` |
| PLA-FIS-09 | ALTA | Seguridad | H1-H4 de SAD-02 siguen sin aplicarse en los artefactos derivados. | SAD-02 indica que los cuatro hallazgos y sus cambios no están aplicados. | SAD-02 y documentos derivados |

## 6. Restricción de implementación

No se implementa infraestructura real, no se amplían microservicios y no se inicia la configuración o el código de las etapas 0-B y 0-C. El plan solo prepara decisiones, modelos, diagramas y documentación.

## 7. Fases de corrección

### Fase 0 - Cerrar decisiones críticas

- Confirmar la ratificación de SAD-05 por la cooperativa.
- Resolver P2, P4, P5, P7, P8 y P10.
- Fijar réplicas y decidir si existe Data Guard.

**Criterio de salida:** cada decisión tiene responsable, estado y fecha.

### Fase 1 - Corregir el modelo ArchiMate

- Añadir al modelo External Secrets Operator y NodeLocal DNSCache si forman parte de la topología aprobada.
- Reconciliar elementos, relaciones y la vista.
- Validar elementos huérfanos y relaciones duplicadas.

**Criterio de salida:** el `.archimate` representa la topología acordada sin elementos huérfanos.

### Fase 2 - Regenerar derivados

- Exportar `despliegue-july.xml`.
- Regenerar `despliegue-july-archimate.png`.
- Actualizar el `.drawio`.
- Regenerar `diagrama-de-despliegue-july.png`.

**Criterio de salida:** modelo, XML, UML y PNG muestran la misma topología.

### Fase 3 - Actualizar SAD-01

- Redactar las secciones 8.1 y 8.2.
- Reemplazar la figura 14 por los 15 despliegues: BFF y MS-01 a MS-14.
- Sustituir PostgreSQL por Oracle en el contenido vigente.
- Sustituir GitHub Actions por Jenkins con tuberías Groovy.
- Referenciar SAD-05, SAD-06, SAD-07 y SAD-09.

**Criterio de salida:** PO-08 queda cerrado en sus artefactos relacionados.

### Fase 4 - Completar datos y persistencia

- Traducir el DDL PostgreSQL a Oracle por esquema.
- Cerrar PO-09.
- Definir migraciones EF Core por esquema.
- Incorporar outbox, Quartz.NET, bitácora, AI Vector Search y respaldos.

**Criterio de salida:** existe un DDL Oracle revisable y alineado con DAT-01.

### Fase 5 - Integrar seguridad

- Aplicar H1-H4 en CU-08, CLS-01 y CLS-02.
- Mantener H5 como control obligatorio.
- Completar límites de confianza y NetworkPolicy.
- Evitar secretos en ConfigMap o en el repositorio.
- Registrar evaluación de impacto y riesgos.

**Criterio de salida:** controles, riesgos y responsables quedan trazados.

### Fase 6 - Validar y registrar

- Actualizar `Documentacion/README.md`.
- Registrar esta subcarpeta como excepción.
- Actualizar el estado y versión de SAD-09 si se modifica.
- Ejecutar las reglas de trazabilidad disponibles.
- Revisar enlaces e imágenes.

**Criterio de salida:** matriz, cabeceras y rutas reflejan el estado real.

## 8. Dependencias

1. No corregir SAD-01 antes de cerrar el modelo fuente SAD-09.
2. No exportar XML antes de aprobar el `.archimate`.
3. No regenerar PNG antes de actualizar su fuente.
4. No crear DDL Oracle antes de cerrar las decisiones de versión y licencia.
5. No aplicar cambios de seguridad derivados antes de decidir los controles H1-H4.

## 9. Criterios de aceptación globales

- SAD-01 representa 15 despliegues independientes: BFF y MS-01 a MS-14.
- Modelo, XML, `.drawio`, Markdown y PNG muestran la misma topología.
- External Secrets Operator y NodeLocal DNSCache aparecen en el nivel acordado.
- PostgreSQL no se presenta como motor vigente de producción.
- GitHub Actions no se presenta como entrega vigente.
- Las decisiones P2, P4, P5, P7, P8, P10, réplicas y Data Guard tienen estado explícito.
- El DDL Oracle por esquema existe o PO-09 permanece explícitamente abierto.
- El plan y sus documentos derivados están registrados en `Documentacion/README.md`.

## 10. Historial de cambios

| Versión | Fecha | Cambio |
|---|---|---|
| 1.0 | 2026-12-13 | Primera propuesta basada en las fases 0 a 7 de la auditoría |
