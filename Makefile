# Punto de entrada único de July (SAD-07, sección 4). `make` sin objetivo muestra la ayuda.
SHELL := /bin/bash
.DEFAULT_GOAL := help

SOLUCION    := July.slnx
COMPOSE_INF := deployments/docker-compose/docker-compose.infrastructure.yaml
ENV_INF     := deployments/docker-compose/.env
OVERRIDE_INF ?=
COMPOSE_JULY = docker compose -f $(COMPOSE_INF) $(if $(OVERRIDE_INF),-f "$(OVERRIDE_INF)") --env-file $(ENV_INF)
UIS         := src/UIs

.PHONY: help prepare restore build check format test test-oracle test-ddl-oracle test-versionado-oracle test-bitacora-oracle test-proyecciones-oracle test-cifrado-oracle test-retencion-oracle test-sinteticos-oracle demo-sinteticos-oracle trazabilidad run infra-up infra-down infra-wso2 helm-lint version

help: ## Muestra los objetivos disponibles
	@grep -E '^[a-z-]+:.*## ' $(MAKEFILE_LIST) | awk -F':.*## ' '{printf "  \033[36m%-14s\033[0m %s\n", $$1, $$2}'

prepare: ## Restaura herramientas y paquetes, e instala los hooks de Git
	dotnet tool restore
	dotnet restore $(SOLUCION)
	dotnet husky install
	@if [ -f $(UIS)/package.json ]; then npm ci --prefix $(UIS); else echo "src/UIs aún no existe (etapa 1)"; fi
	@[ -f $(ENV_INF) ] || cp deployments/docker-compose/.env.sample $(ENV_INF)

restore: ## Restaura los paquetes de la solución
	dotnet restore $(SOLUCION)

build: ## Compila la solución
	dotnet build $(SOLUCION) --no-restore

check: ## Las mismas comprobaciones que el hook y Jenkins (formato, analizadores, dependencias)
	dotnet csharpier check .
	dotnet build $(SOLUCION) -p:TreatWarningsAsErrors=true
	dotnet test --solution $(SOLUCION) --no-build --filter-trait "Category=Dependencias"
	python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py

format: ## Aplica el formato de csharpier
	dotnet csharpier format .

test: ## Pruebas unitarias, de integración y de contrato
	dotnet test --solution $(SOLUCION)

test-oracle: ## Prueba el arranque y aislamiento en un Oracle temporal sin puertos
	bash scripts/probar-oracle.sh

test-ddl-oracle: ## Ensaya las migraciones de Backend y compara el resultado con DAT-01 y DAT-02
	bash scripts/probar-oracle.sh --ddl

test-versionado-oracle: ## Comprueba concurrencia, inmutabilidad e historial sobre el DDL de SCRUM-49
	bash scripts/probar-oracle.sh --versionado

test-bitacora-oracle: ## Ensaya la cadena de MS14 después del DDL y el versionado
	python3 -B tests/Shared/Oracle/test_bitacora.py
	bash scripts/probar-oracle.sh --bitacora

test-proyecciones-oracle: ## Prueba los modelos de lectura locales y su reconstrucción en Oracle
	python3 -B tests/Shared/Oracle/test_proyecciones.py
	bash scripts/probar-oracle.sh --proyecciones

test-cifrado-oracle: ## Ensaya MS04 con Vault, cifrado de aplicación y tablespace TDE desechable
	python3 -X utf8 -B tests/Shared/Oracle/test_cifrado.py
	python3 -X utf8 -B tests/Shared/Oracle/prueba_cifrado.py

test-retencion-oracle: ## Prueba retiros autorizados, proyecciones y bitácora en Oracle aislado
	python3 -X utf8 -B tests/Shared/Oracle/test_retencion.py
	bash scripts/probar-oracle.sh --retencion

test-sinteticos-oracle: ## Genera y comprueba los tres flujos en un Oracle sin puertos publicados
	python3 -X utf8 -B tests/Shared/Oracle/test_sinteticos.py
	bash scripts/probar-oracle.sh --sinteticos

demo-sinteticos-oracle: ## Conserva el laboratorio abierto para DBeaver en localhost hasta pulsar Intro
	bash scripts/probar-oracle.sh --demo-sinteticos

trazabilidad: ## Reglas V1–V8 de la cadena de trazabilidad de Documentacion/
	python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py

run: ## Levanta el entorno local con Aspire (infraestructura y servicios)
	dotnet aspire run --project src/Aspire/July.AppHost

infra-up: ## Levanta Oracle Free, RabbitMQ, Redis y Vault con Docker Compose
	@[ -f $(ENV_INF) ] || cp deployments/docker-compose/.env.sample $(ENV_INF)
	$(COMPOSE_JULY) up -d --wait --wait-timeout 900
	$(COMPOSE_JULY) exec -T oracle bash -s < scripts/verificar-oracle.sh

infra-wso2: ## Añade el API Manager, el Identity Server y el Micro Integrator de WSO2
	$(COMPOSE_JULY) --profile wso2 up -d

infra-down: ## Detiene la infraestructura local (los volúmenes se conservan)
	$(COMPOSE_JULY) --profile wso2 down

helm-lint: ## Valida el chart de biblioteca y los charts de servicio
	helm lint deployments/helm/july-servicio
	@for c in deployments/helm/ms*/ deployments/helm/bff-*/; do [ -d "$$c" ] && helm lint "$$c" || true; done

version: ## Muestra la versión calculada por nbgv
	./scripts/calculate-version.sh
