-- SCRUM-57. Solo laboratorio. Una decisión por evento y objeto local.
-- Sin plazos por defecto ni permiso de escritura para el consumidor.
CREATE TABLE orden_retiro (
    id_evento RAW(16) NOT NULL CHECK (LENGTH(RAWTOHEX(id_evento)) = 32),
    id_objeto RAW(16) NOT NULL CHECK (LENGTH(RAWTOHEX(id_objeto)) = 32),
    id_decision RAW(16) NOT NULL CHECK (LENGTH(RAWTOHEX(id_decision)) = 32),
    ejecutar_desde TIMESTAMP(7) WITH TIME ZONE NOT NULL,
    suspendida NUMBER(1) DEFAULT 1 NOT NULL CHECK (suspendida IN (0, 1)),
    aplicada_en TIMESTAMP(7) WITH TIME ZONE,
    PRIMARY KEY (id_evento, id_objeto)
);

-- El propietario comprueba y bloquea la decisión en la transacción del consumidor.
CREATE OR REPLACE FUNCTION retiro_pendiente(p_evento RAW, p_objeto RAW)
RETURN BOOLEAN AUTHID DEFINER IS
    orden orden_retiro%ROWTYPE;
BEGIN
    SELECT * INTO orden FROM orden_retiro
    WHERE id_evento = p_evento AND id_objeto = p_objeto FOR UPDATE WAIT 10;
    IF orden.aplicada_en IS NOT NULL THEN RETURN FALSE; END IF;
    IF orden.suspendida = 1 OR orden.ejecutar_desde > SYSTIMESTAMP THEN
        RAISE_APPLICATION_ERROR(-20091, 'Orden suspendida o fuera de plazo');
    END IF;
    RETURN TRUE;
EXCEPTION WHEN NO_DATA_FOUND THEN
    RAISE_APPLICATION_ERROR(-20090, 'Falta una decision para el evento y objeto');
END;
/
