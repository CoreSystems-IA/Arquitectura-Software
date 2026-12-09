# Proyecto Arq Software

Proyecto de arquitectura de software y empresarial: mapa de capacidades de negocio, casos de uso y modelos ArchiMate del asistente July (Cooperativa Padre Julián Lorente). Se trabaja en español.

## Documentación

- Todo documento que se genere en el proyecto va dentro de `Documentacion/`, en una de sus dos carpetas: `Arquitectura/` para los artefactos de arquitectura, agrupados por las vistas 4+1 de Kruchten y, dentro de cada vista, numerados en su orden en la cadena de trazabilidad: `0-escenarios/` (`01-mapa-capacidades/`, `02-casos-de-uso/`, `03-especificacion-casos-de-uso/`), `1-vista-logica/` (`04-modelo-de-dominio/`, `05-diccionario-de-datos/`, `06-diagrama-de-clases/`, `08-diagrama-de-robustez/`, `09-linaje-de-datos/`, `10-modelo-de-datos/`), `2-vista-de-procesos/` (`07-diagrama-de-secuencia/`), `3-vista-de-desarrollo/` (microservicios y stack tecnológico) y `4-vista-fisica/` (despliegue), y `Complementarios/` para el material de apoyo, sin numeración (`referencias/`, `revisiones/`, `planes/`, `realizado/`, `negocio/`, `arquitectura/`, `plantillas/`, `informesROL/`, `prototipo/`, `presentacion/`). Fuera de `Documentacion/` solo quedan la portada del repositorio (`README.md` y sus imágenes en `Assets/`), los archivos de configuración de la raíz y el código del monorrepositorio de July según SAD-07 (`Documentacion/Complementarios/planes/plan-organizacion-monorepositorio.md`): `src/`, `tests/`, `deployments/`, `scripts/`, `_httpclients/`, `.husky/` y `.vscode/` (y `.github/workflows/` cuando se retome la etapa 0-B). Como documentación, en esas carpetas solo va un `README.md` por carpeta (qué va ahí, quién responde y en qué etapa recibe su contenido); la documentación de arquitectura sigue en `Documentacion/`.

- **Todo plan** que se genere (qué se va a hacer, en qué orden y cómo se comprueba) va en `Documentacion/Complementarios/planes/`, y **todo documento sobre lo que ya se hizo** (guías de lo construido, registros de cambios) va en `Documentacion/Complementarios/realizado/`.
- Cada documento nuevo o modificado se registra en `Documentacion/README.md` en el mismo cambio, con su ID, origen («Deriva de»), relaciones, fecha y estado. Ahí están las convenciones de nombres e identificadores.
- Las imágenes van en una subcarpeta `imagenes/` junto al documento que las usa y se enlazan con rutas relativas.
- El modelo nativo de Archi (`.archimate`) es la fuente; la exportación XML (Open Exchange) se regenera a partir de él y debe estar sincronizada.

## Código

- **Por ahora solo organización (etapa 0-A de SAD-07).** No se añade ni se amplía configuración ni código. La primera versión en .NET de 0-B y 0-C se borró al volver a SAD-04 (decisión D-07 de REV-04); lo que queda de 0-B, independiente del lenguaje, está en pausa hasta que se retome esa etapa.
- El árbol, los nombres y las etapas de construcción salen de SAD-07; las capas y reglas de dependencia, de SAD-06; el stack, de SAD-04, vigente desde la decisión D-07 de REV-04: React (panel y widget), WSO2 (gateway, identidad, Micro Integrator y AI Gateway), NestJS, FastAPI solo en MS-03, PostgreSQL 16, RabbitMQ, Redis y GitHub Actions. SAD-05 (Angular, .NET, Oracle, Groovy y Jenkins) está obsoleto: no se usan esas tecnologías.
- Versiones fijadas en `package-lock.json` (y en el `pyproject.toml` de MS-03); herramientas solo como `devDependencies` del `package.json` raíz, y cada una con un uso en el `Makefile`, un hook o un flujo de GitHub Actions.
- Cada carpeta del árbol de la etapa 0-A lleva su `README.md`; los paquetes de npm y de Python no llevan uno propio (los describe el `README.md` de su carpeta). La carpeta de cada microservicio existe desde la etapa 0-A solo con su `README.md`; sus paquetes se crean cuando empieza su etapa, con sus pruebas y su contrato: no hay proyectos esqueleto (lección L-02 de SAD-07).
- Las clases, métodos, enumeraciones y tablas conservan los nombres de CLS-01 y DAT-01; las carpetas técnicas (`src`, `Features`, `Models`) van en inglés.
- Comprobación local: `make check` (hoy, la trazabilidad de `Documentacion/`; formato, ESLint y reglas de dependencias se suman en la etapa 0-B).
