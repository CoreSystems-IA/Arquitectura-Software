# .husky

Hooks de Git de July (SAD-07). Con el stack de SAD-04 se instalan con Husky (npm) cuando se retome la etapa 0-B; los hooks anteriores de Husky.Net se quitaron al volver de SAD-05 a SAD-04 (decisión D-07 de REV-04).

Llamarán a lo que ya existe en `scripts/`: `verificar-secretos.sh` (pre-commit), `verificar-mensaje-commit.sh` (commit-msg) y `make check` (pre-push).
