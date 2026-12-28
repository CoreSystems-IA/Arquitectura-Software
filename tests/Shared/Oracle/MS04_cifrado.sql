-- Datos generados por el cliente de prueba. Nunca seleccionar valores de identidad en la salida.
DECLARE
    formato EXCEPTION;
    PRAGMA EXCEPTION_INIT(formato, -2290);
    cantidad NUMBER;
BEGIN
    SELECT COUNT(*) INTO cantidad FROM prospecto WHERE
        LENGTH(RAWTOHEX(cedula_indice)) = 64 AND LENGTH(RAWTOHEX(telefono_indice)) = 64
        AND cedula_indice <> telefono_indice
        AND SUBSTR(RAWTOHEX(cedula_cifrada), 1, 2) = '02'
        AND SUBSTR(RAWTOHEX(telefono_cifrado), 1, 2) = '02';
    IF cantidad <> 1 THEN RAISE_APPLICATION_ERROR(-20083, 'Rotacion de identidad incompleta'); END IF;
    BEGIN
        UPDATE prospecto SET telefono_indice = HEXTORAW('00');
        RAISE_APPLICATION_ERROR(-20084, 'Se admitio un indice incompleto');
    EXCEPTION WHEN formato THEN
        IF INSTR(SQLERRM, 'CK_TELEFONO_FORMATO') = 0 THEN RAISE; END IF;
    END;
    BEGIN
        UPDATE prospecto SET cedula_cifrada = HEXTORAW('00');
        RAISE_APPLICATION_ERROR(-20085, 'Se admitio un sobre incompleto');
    EXCEPTION WHEN formato THEN
        IF INSTR(SQLERRM, 'CK_CEDULA_FORMATO') = 0 THEN RAISE; END IF;
    END;
    ROLLBACK;
END;
/
