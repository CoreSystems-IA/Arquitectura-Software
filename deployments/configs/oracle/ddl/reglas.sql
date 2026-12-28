-- DAT-01 §7.5. Solo para MS11 y MS12. MS09 ya tiene su propia migración.
CREATE TABLE regla_negocio (
    id_regla      RAW(16) DEFAULT SYS_GUID() PRIMARY KEY,
    tipo          VARCHAR2(20 CHAR) NOT NULL,
    version       VARCHAR2(20 CHAR) NOT NULL,
    vigente       BOOLEAN DEFAULT FALSE NOT NULL,
    publicado_por RAW(16) NOT NULL,
    publicado_en  TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
    CONSTRAINT uq_regla_version UNIQUE (tipo, version),
    CONSTRAINT uq_regla_tipo UNIQUE (id_regla, tipo)
);

CREATE UNIQUE INDEX ux_regla_vigente ON regla_negocio (CASE WHEN vigente THEN tipo END);

CREATE TABLE regla_parametro (
    id_regla RAW(16) NOT NULL,
    clave    VARCHAR2(60 CHAR) NOT NULL,
    valor    VARCHAR2(200 CHAR) NOT NULL,
    CONSTRAINT pk_regla_parametro PRIMARY KEY (id_regla, clave),
    CONSTRAINT fk_parametro_regla FOREIGN KEY (id_regla)
        REFERENCES regla_negocio (id_regla) ON DELETE CASCADE
);
