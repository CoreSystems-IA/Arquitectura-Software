-- El identificador de la regla ya es obligatorio al precalificar (migración de Backend).
-- Una nueva evaluación puede sustituir el resultado y su versión en la misma operación.
ALTER TABLE solicitud_credito ADD CONSTRAINT ck_precalificacion_version
    CHECK (resultado IS NULL OR TRIM(version_reglas) IS NOT NULL);
