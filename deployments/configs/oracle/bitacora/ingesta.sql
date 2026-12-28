-- Límite de escritura del consumidor. Sin acceso directo a CLOB, secuencia o huellas.
CREATE OR REPLACE PROCEDURE registrar_evento (
    p_entrega RAW, p_entidad VARCHAR2, p_id_entidad RAW, p_atributo VARCHAR2,
    p_metodo VARCHAR2, p_capacidad VARCHAR2, p_agente VARCHAR2,
    p_origen RAW DEFAULT NULL, p_colaborador RAW DEFAULT NULL,
    p_paso VARCHAR2 DEFAULT NULL, p_anterior VARCHAR2 DEFAULT NULL,
    p_nuevo VARCHAR2 DEFAULT NULL
) AUTHID DEFINER IS
    PROCEDURE validar_id(valor RAW) IS
    BEGIN
        IF valor IS NOT NULL AND UTL_RAW.LENGTH(valor) <> 16 THEN
            RAISE_APPLICATION_ERROR(-20064, 'Identificador de auditoria invalido');
        END IF;
    END;
BEGIN
    validar_id(p_entrega);
    validar_id(p_id_entidad);
    validar_id(p_origen);
    validar_id(p_colaborador);
    IF NOT REGEXP_LIKE(p_entidad, '^[[:alpha:]][[:alnum:]_.]*$')
        OR NOT REGEXP_LIKE(p_atributo, '^[[:alpha:]][[:alnum:]_.]*$')
        OR NOT REGEXP_LIKE(p_metodo, '^[[:alpha:]][[:alnum:]_.]*$')
        OR NOT REGEXP_LIKE(p_paso, '^[0-9]+([.·][0-9]+)?[a-z]?$') THEN
        RAISE_APPLICATION_ERROR(-20065, 'Metadatos de auditoria invalidos');
    END IF;
    INSERT INTO evento (
        id_entrega, entidad, id_entidad, atributo, metodo, capacidad, agente_tipo,
        id_mensaje_origen, id_colaborador, paso, valor_anterior, valor_nuevo
    ) VALUES (
        p_entrega, p_entidad, p_id_entidad, p_atributo, p_metodo, p_capacidad, p_agente,
        p_origen, p_colaborador, p_paso, p_anterior, p_nuevo
    );
END;
/
GRANT EXECUTE ON registrar_evento TO rol_ms14_ingesta;
GRANT EXECUTE ON fn_evento_verificar TO rol_ms14_verificacion;
