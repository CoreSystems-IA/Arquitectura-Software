-- Aplicar después de reglas.sql. En MS12 el autor pertenece al mismo esquema.
CREATE TABLE colaborador (
    id_colaborador RAW(16) DEFAULT SYS_GUID() PRIMARY KEY,
    nombre         VARCHAR2(150 CHAR) NOT NULL,
    rol            VARCHAR2(30 CHAR) NOT NULL,
    agencia_codigo VARCHAR2(10 CHAR),
    correo         VARCHAR2(254 CHAR) NOT NULL UNIQUE,
    CONSTRAINT ck_colaborador_rol CHECK (rol IN (
        'MARKETING', 'ADMINISTRADOR', 'PRODUCTOS_CREDITO', 'COMITE_CREDITO',
        'JEFE_COMERCIAL', 'AGENCIA', 'PROTECCION_DATOS', 'ASESOR'
    )),
    CONSTRAINT uq_colaborador_rol UNIQUE (id_colaborador, rol),
    CONSTRAINT ck_colaborador_agencia CHECK (rol NOT IN ('ASESOR', 'AGENCIA') OR agencia_codigo IS NOT NULL)
);

CREATE TABLE asesor_comercial (
    id_colaborador RAW(16) PRIMARY KEY,
    rol            VARCHAR2(30 CHAR) DEFAULT 'ASESOR' NOT NULL,
    disponible     BOOLEAN DEFAULT FALSE NOT NULL,
    CONSTRAINT ck_asesor_rol CHECK (rol = 'ASESOR'),
    CONSTRAINT fk_asesor_colaborador FOREIGN KEY (id_colaborador, rol)
        REFERENCES colaborador (id_colaborador, rol) ON DELETE CASCADE
);

CREATE TABLE asesor_linea (
    id_asesor    RAW(16) NOT NULL,
    linea_codigo VARCHAR2(20 CHAR) NOT NULL,
    CONSTRAINT pk_asesor_linea PRIMARY KEY (id_asesor, linea_codigo),
    CONSTRAINT fk_linea_asesor FOREIGN KEY (id_asesor)
        REFERENCES asesor_comercial (id_colaborador) ON DELETE CASCADE
);

ALTER TABLE regla_negocio ADD CONSTRAINT ck_regla_tipo CHECK (tipo = 'ENRUTAMIENTO');
ALTER TABLE regla_negocio ADD CONSTRAINT fk_regla_autor
    FOREIGN KEY (publicado_por) REFERENCES colaborador (id_colaborador);
