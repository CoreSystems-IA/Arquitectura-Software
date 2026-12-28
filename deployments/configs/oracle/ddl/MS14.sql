-- DAT-02 §8. Estructura únicamente. Encadenamiento y protección de escritura en SCRUM-54.
CREATE TABLE evento (
    id_evento         NUMBER(19) GENERATED ALWAYS AS IDENTITY PRIMARY KEY,
    secuencia         NUMBER(19) NOT NULL UNIQUE,
    ocurrido_en       TIMESTAMP WITH TIME ZONE DEFAULT SYSTIMESTAMP NOT NULL,
    entidad           VARCHAR2(40 CHAR) NOT NULL,
    id_entidad        RAW(16) NOT NULL,
    atributo          VARCHAR2(60 CHAR) NOT NULL,
    valor_anterior    CLOB,
    valor_nuevo       CLOB,
    metodo            VARCHAR2(80 CHAR) NOT NULL,
    paso              VARCHAR2(12 CHAR),
    capacidad         VARCHAR2(10 CHAR) NOT NULL,
    agente_tipo       VARCHAR2(20 CHAR) NOT NULL,
    id_colaborador    RAW(16),
    id_mensaje_origen RAW(16),
    hash_anterior     RAW(32),
    hash              RAW(32) NOT NULL,
    CONSTRAINT ck_evento_agente CHECK (agente_tipo IN (
        'PROSPECTO', 'JULY', 'COLABORADOR', 'CANAL', 'SISTEMA_CORE', 'CRM', 'TEMPORIZADOR'
    )),
    CONSTRAINT ck_evento_colaborador CHECK (
        (agente_tipo = 'COLABORADOR' AND id_colaborador IS NOT NULL)
        OR (agente_tipo <> 'COLABORADOR' AND id_colaborador IS NULL)
    ),
    CONSTRAINT ck_evento_capacidad CHECK (REGEXP_LIKE(capacidad, '^[1-3]\.[1-3]\.[1-2]\.[1-3]$'))
);
CREATE INDEX ix_evento_entidad ON evento (entidad, id_entidad, ocurrido_en);
