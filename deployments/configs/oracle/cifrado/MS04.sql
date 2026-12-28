-- SCRUM-56. Complemento de la migración original de Prospectos en el esquema MS04.
-- El formato del CifradorColumna existente usa 29 bytes de cabecera y un índice de 32.
-- Las restricciones de presencia conjunta y los índices ya pertenecen a Backend.
ALTER TABLE prospecto ADD (
    CONSTRAINT ck_cedula_formato CHECK (
        cedula_cifrada IS NULL OR (LENGTH(RAWTOHEX(cedula_cifrada)) > 58 AND LENGTH(RAWTOHEX(cedula_indice)) = 64)
    ),
    CONSTRAINT ck_telefono_formato CHECK (
        telefono_cifrado IS NULL OR (LENGTH(RAWTOHEX(telefono_cifrado)) > 58 AND LENGTH(RAWTOHEX(telefono_indice)) = 64)
    )
);

-- Vista privada de la aplicación para leer y renovar los sobres sin exponer índices.
CREATE OR REPLACE VIEW v_identidad_cifrada AS
SELECT id_prospecto, cedula_cifrada, telefono_cifrado
FROM prospecto;

-- La consulta operativa no devuelve los valores, las huellas ni los sobres.
CREATE OR REPLACE VIEW v_contacto_enmascarado AS
SELECT id_prospecto,
       CASE WHEN cedula_cifrada IS NOT NULL THEN '***' END AS cedula,
       CASE WHEN telefono_cifrado IS NOT NULL THEN '***' END AS telefono
FROM prospecto;

-- No suponer unicidad de cédula. El índice de MS04 no es único.
CREATE OR REPLACE PROCEDURE buscar_por_cedula (p_indice RAW, p_filas OUT SYS_REFCURSOR)
AUTHID DEFINER IS
BEGIN
    IF p_indice IS NULL OR UTL_RAW.LENGTH(p_indice) <> 32 THEN
        RAISE_APPLICATION_ERROR(-20081, 'Longitud de indice invalida');
    END IF;
    OPEN p_filas FOR
        SELECT m.id_prospecto, m.cedula, m.telefono
        FROM prospecto p JOIN v_contacto_enmascarado m ON m.id_prospecto = p.id_prospecto
        WHERE p.cedula_indice = p_indice;
END;
/

GRANT SELECT ON v_identidad_cifrada TO rol_ms04_identidad;
GRANT INSERT (id_prospecto, canal, condicion_socio, consentimiento_aceptado, creado_en,
              cedula_cifrada, cedula_indice, cedula_origen, telefono_cifrado, telefono_indice, telefono_origen)
    ON prospecto TO rol_ms04_identidad;
-- Renovación optimista. Un cambio concurrente de identidad exige volver a leer la fila.
CREATE OR REPLACE PROCEDURE renovar_identidad (
    p_id RAW, p_cedula_anterior RAW, p_telefono_anterior RAW, p_cedula RAW, p_telefono RAW
) AUTHID DEFINER IS
BEGIN
    UPDATE prospecto SET cedula_cifrada = p_cedula, telefono_cifrado = p_telefono
    WHERE id_prospecto = p_id
        AND DECODE(cedula_cifrada, p_cedula_anterior, 1, 0) = 1
        AND DECODE(telefono_cifrado, p_telefono_anterior, 1, 0) = 1;
    IF SQL%ROWCOUNT <> 1 THEN
        RAISE_APPLICATION_ERROR(-20082, 'La identidad cambio durante la rotacion');
    END IF;
END;
/

GRANT EXECUTE ON renovar_identidad TO rol_ms04_identidad;
GRANT EXECUTE ON buscar_por_cedula TO rol_ms04_busqueda;
