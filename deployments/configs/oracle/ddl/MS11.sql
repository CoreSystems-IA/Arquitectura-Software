-- Aplicar después de reglas.sql. El autor es una referencia lógica a MS12.
ALTER TABLE regla_negocio ADD CONSTRAINT ck_regla_tipo CHECK (tipo = 'PRIORIDAD');
