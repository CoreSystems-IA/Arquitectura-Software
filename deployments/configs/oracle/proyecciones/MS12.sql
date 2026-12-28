-- Escritura local de MS12, sin publicar contratos ni mensajes de otros servicios.
CREATE OR REPLACE PROCEDURE actualizar_carga (
    p_id RAW, p_instante TIMESTAMP WITH TIME ZONE, p_lead RAW, p_asesor RAW, p_estado VARCHAR2
) AUTHID DEFINER IS
    datos JSON_OBJECT_T := JSON_OBJECT_T();
BEGIN
    IF p_estado IS NULL OR p_estado NOT IN ('ASIGNADO', 'EN_GESTION', 'DESEMBOLSADO', 'PERDIDO')
       OR NVL(UTL_RAW.LENGTH(p_asesor), 0) <> 16 OR NVL(UTL_RAW.LENGTH(p_lead), 0) <> 16
       OR NVL(UTL_RAW.LENGTH(p_id), 0) <> 16 THEN
        RAISE_APPLICATION_ERROR(-20078, 'Cambio de carga invalido');
    END IF;
    datos.put('idAsesor', RAWTOHEX(p_asesor));
    datos.put('estado', p_estado);
    guardar_lectura(p_id, 'carga', p_lead, p_instante, datos.to_clob());
END;
/

CREATE OR REPLACE VIEW v_asesor_carga AS
SELECT a.id_colaborador, c.nombre, c.agencia_codigo, a.disponible, NVL(t.carga, 0) AS carga_actual
FROM asesor_comercial a
JOIN colaborador c ON c.id_colaborador = a.id_colaborador
LEFT JOIN (
    SELECT HEXTORAW(JSON_VALUE(datos, '$.idAsesor')) AS id_asesor, COUNT(*) AS carga
    FROM v_lectura_actual
    WHERE tema = 'carga' AND JSON_VALUE(datos, '$.estado') IN ('ASIGNADO', 'EN_GESTION')
    GROUP BY HEXTORAW(JSON_VALUE(datos, '$.idAsesor'))
) t ON t.id_asesor = a.id_colaborador;
