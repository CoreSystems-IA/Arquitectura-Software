-- DAT-02 §6. Solo se ensaya sobre la migración Inicial de MS05 de Backend.
ALTER TABLE lead ADD (
    prioridad               VARCHAR2(10 CHAR),
    id_regla_prioridad      RAW(16),
    tipo_regla_prioridad    VARCHAR2(20 CHAR) DEFAULT 'PRIORIDAD' NOT NULL,
    id_asesor               RAW(16),
    id_regla_enrutamiento   RAW(16),
    tipo_regla_enrutamiento VARCHAR2(20 CHAR) DEFAULT 'ENRUTAMIENTO' NOT NULL,
    fecha_asignacion        TIMESTAMP WITH TIME ZONE,
    intentos_reactivacion   NUMBER(5) DEFAULT 0 NOT NULL,
    id_crm                  VARCHAR2(64 CHAR),
    crm_sincronizado_en     TIMESTAMP WITH TIME ZONE,
    motivo_cierre           VARCHAR2(300 CHAR),
    CONSTRAINT uq_lead_crm UNIQUE (id_crm),
    CONSTRAINT ck_lead_tipo_prioridad CHECK (tipo_regla_prioridad = 'PRIORIDAD'),
    CONSTRAINT ck_lead_tipo_enrutamiento CHECK (tipo_regla_enrutamiento = 'ENRUTAMIENTO'),
    CONSTRAINT ck_lead_intentos CHECK (intentos_reactivacion BETWEEN 0 AND 32767),
    CONSTRAINT ck_lead_prioridad_valor CHECK (prioridad IN ('CALIENTE', 'TIBIO', 'FRIO')),
    CONSTRAINT ck_lead_prioridad CHECK (
        (prioridad IS NULL AND id_regla_prioridad IS NULL)
        OR (prioridad IS NOT NULL AND id_regla_prioridad IS NOT NULL)
    ),
    CONSTRAINT ck_lead_asignacion CHECK (
        (id_asesor IS NULL AND fecha_asignacion IS NULL AND id_regla_enrutamiento IS NULL)
        OR (id_asesor IS NOT NULL AND fecha_asignacion IS NOT NULL AND id_regla_enrutamiento IS NOT NULL)
    ),
    CONSTRAINT ck_lead_estado_asesor CHECK (estado NOT IN ('ASIGNADO', 'EN_GESTION') OR id_asesor IS NOT NULL),
    CONSTRAINT ck_lead_motivo CHECK (estado <> 'PERDIDO' OR motivo_cierre IS NOT NULL),
    CONSTRAINT ck_lead_crm CHECK (crm_sincronizado_en IS NULL OR id_crm IS NOT NULL)
);

CREATE INDEX ix_lead_asesor ON lead (id_asesor, CASE WHEN id_asesor IS NOT NULL THEN estado END);
CREATE INDEX ix_lead_pendiente_crm ON lead (
    CASE WHEN id_crm IS NULL AND estado <> 'NUEVO' THEN fecha_registro END
);
