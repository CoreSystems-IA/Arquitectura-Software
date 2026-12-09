# Punto de entrada único de July (SAD-07, sección 4). `make` sin objetivo muestra la ayuda.
# shortcut: solo objetivos independientes del lenguaje; los de compilación y pruebas (NestJS, FastAPI, React) vuelven con la etapa 0-B sobre SAD-04.
SHELL := /bin/bash
.DEFAULT_GOAL := help

COMPOSE_INF := deployments/docker-compose/docker-compose.infrastructure.yaml
ENV_INF     := deployments/docker-compose/.env

.PHONY: help check trazabilidad infra-up infra-down infra-wso2 helm-lint

help: ## Muestra los objetivos disponibles
	@grep -E '^[a-z0-9-]+:.*## ' $(MAKEFILE_LIST) | awk -F':.*## ' '{printf "  \033[36m%-14s\033[0m %s\n", $$1, $$2}'

check: trazabilidad ## Comprobaciones locales (hoy, la trazabilidad de Documentacion/)

trazabilidad: ## Reglas V1–V8 de la cadena de trazabilidad de Documentacion/
	python3 Documentacion/Complementarios/revisiones/verificar-trazabilidad.py

infra-up: ## Levanta PostgreSQL, RabbitMQ, Redis y Vault con Docker Compose
	@[ -f $(ENV_INF) ] || cp deployments/docker-compose/.env.sample $(ENV_INF)
	docker compose -f $(COMPOSE_INF) --env-file $(ENV_INF) up -d --wait

infra-wso2: ## Añade el API Manager, el Identity Server y el Micro Integrator de WSO2
	docker compose -f $(COMPOSE_INF) --env-file $(ENV_INF) --profile wso2 up -d

infra-down: ## Detiene la infraestructura local (los volúmenes se conservan)
	docker compose -f $(COMPOSE_INF) --env-file $(ENV_INF) --profile wso2 down

helm-lint: ## Valida el chart de biblioteca y los charts de servicio
	helm lint deployments/helm/july-servicio
	@for c in deployments/helm/ms*/ deployments/helm/bff-*/; do [ -d "$$c" ] && helm lint "$$c" || true; done
