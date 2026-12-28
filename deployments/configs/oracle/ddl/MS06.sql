-- SCRUM-49 · Complemento de la migración de Backend de MS06, solo en pruebas.
ALTER TABLE solicitud_credito ADD (
    tipo_regla_precalificacion VARCHAR2(20 CHAR) DEFAULT 'PRECALIFICACION' NOT NULL,
    CONSTRAINT ck_solicitud_tipo_regla CHECK (tipo_regla_precalificacion = 'PRECALIFICACION')
);

CREATE TABLE solicitud_documento (
    id_solicitud   RAW(16) NOT NULL,
    documento      VARCHAR2(150 CHAR) NOT NULL,
    recibido_en    TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
    registrado_por RAW(16) NOT NULL,
    CONSTRAINT pk_solicitud_documento PRIMARY KEY (id_solicitud, documento),
    CONSTRAINT fk_documento_solicitud FOREIGN KEY (id_solicitud)
        REFERENCES solicitud_credito (id_solicitud) ON DELETE CASCADE
);
