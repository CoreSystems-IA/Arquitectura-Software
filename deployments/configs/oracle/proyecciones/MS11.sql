-- Extracción tipada para los enlaces locales de la ficha de DAT-02 §9.
CREATE OR REPLACE VIEW v_datos_ficha AS
SELECT a.tema, a.id_objeto, a.id_evento, a.ocurrido_en,
       HEXTORAW(j.prospecto) AS id_prospecto, HEXTORAW(j.conversacion) AS id_conversacion,
       HEXTORAW(j.solicitud) AS id_solicitud, HEXTORAW(j.simulacion) AS id_simulacion,
       HEXTORAW(j.lead_id) AS id_lead, j.linea_codigo, j.canal, j.condicion_socio,
       j.monto, j.plazo, j.resultado, j.capacidad_pago, j.resultado_condicionado,
       j.numero_caso_revision, j.version_reglas, j.cuota_mensual, j.total_pagar,
       j.version_linea, j.factores, j.fecha_hora
FROM v_lectura_actual a, JSON_TABLE(a.datos, '$' COLUMNS (
    prospecto VARCHAR2(32) PATH '$.idProspecto',
    conversacion VARCHAR2(32) PATH '$.idConversacion',
    solicitud VARCHAR2(32) PATH '$.idSolicitud',
    simulacion VARCHAR2(32) PATH '$.idSimulacion',
    lead_id VARCHAR2(32) PATH '$.idLead',
    linea_codigo VARCHAR2(20 CHAR) PATH '$.linea',
    canal VARCHAR2(20 CHAR) PATH '$.canal',
    condicion_socio VARCHAR2(20 CHAR) PATH '$.condicionSocio',
    monto NUMBER(14,2) PATH '$.monto',
    plazo NUMBER(5) PATH '$.plazo',
    resultado VARCHAR2(20 CHAR) PATH '$.resultado',
    capacidad_pago NUMBER(14,2) PATH '$.capacidadPago',
    resultado_condicionado VARCHAR2(5) PATH '$.resultadoCondicionado',
    numero_caso_revision VARCHAR2(20 CHAR) PATH '$.numeroCasoRevision',
    version_reglas VARCHAR2(20 CHAR) PATH '$.versionReglas',
    cuota_mensual NUMBER(14,2) PATH '$.cuotaMensual',
    total_pagar NUMBER(14,2) PATH '$.totalPagar',
    version_linea VARCHAR2(20 CHAR) PATH '$.versionLinea',
    factores CLOB FORMAT JSON PATH '$.factores',
    fecha_hora VARCHAR2(40) PATH '$.fechaHora'
)) j;

-- Los campos no publicados en los contratos quedan nulos, sin extraer PII.
CREATE OR REPLACE VIEW v_ficha_lead AS
SELECT l.id_objeto AS id_lead, CAST(NULL AS VARCHAR2(30)) AS numero_seguimiento,
       CASE WHEN p.id_evento IS NOT NULL THEN 'PRECALIFICADO' ELSE 'NUEVO' END AS estado,
       CAST(NULL AS VARCHAR2(20)) AS prioridad, l.linea_codigo, TO_CLOB(NULL) AS necesidad,
       c.canal, CAST(NULL AS VARCHAR2(60)) AS campana_codigo, CAST(NULL AS VARCHAR2(120)) AS campana_etiqueta,
       l.id_prospecto, s.condicion_socio,
       CAST(NULL AS NUMBER(5)) AS edad, CAST(NULL AS VARCHAR2(150)) AS actividad_registrada,
       CAST(NULL AS VARCHAR2(20)) AS nombres_origen, CAST(NULL AS VARCHAR2(20)) AS cedula_origen,
       CAST(NULL AS VARCHAR2(20)) AS telefono_origen, CAST(NULL AS VARCHAR2(20)) AS correo_origen,
       m.monto, m.plazo, CAST(NULL AS VARCHAR2(300)) AS destino,
       CAST(NULL AS NUMBER(14,2)) AS ingresos_mensuales, CAST(NULL AS VARCHAR2(20)) AS ingresos_origen,
       CAST(NULL AS VARCHAR2(300)) AS actividad_economica, CAST(NULL AS VARCHAR2(20)) AS actividad_origen,
       COALESCE(r.resultado, p.resultado) AS resultado, r.capacidad_pago,
       CAST(r.resultado_condicionado AS BOOLEAN) AS resultado_condicionado,
       r.numero_caso_revision, r.version_reglas AS version_reglas_precalificacion,
       CAST(NULL AS NUMBER(7,4)) AS tasa, m.cuota_mensual, m.total_pagar,
       m.version_linea, r.factores, t.proxima_cita,
       CASE WHEN e.id_evento IS NULL THEN '["simulacion"]' ELSE '[]' END AS datos_faltantes
FROM v_datos_ficha l
LEFT JOIN v_datos_ficha c ON c.tema = 'ms02.conversacion-iniciada'
    AND c.id_objeto = l.id_conversacion AND c.id_prospecto = l.id_prospecto
LEFT JOIN v_datos_ficha s ON s.tema = 'ms04.socio-reconocido' AND s.id_objeto = l.id_prospecto
LEFT JOIN v_datos_ficha e ON e.tema = 'ms06.escenario-elegido' AND e.id_objeto = l.id_objeto
LEFT JOIN v_datos_ficha m ON m.tema = 'ms07.simulacion-calculada' AND m.id_objeto = e.id_simulacion
    AND m.id_solicitud = e.id_solicitud AND m.linea_codigo = l.linea_codigo
LEFT JOIN v_datos_ficha r ON r.tema = 'ms09.precalificacion-emitida' AND r.id_objeto = l.id_objeto
    AND r.id_solicitud = e.id_solicitud
    AND (r.id_simulacion = e.id_simulacion OR (r.id_simulacion IS NULL AND r.ocurrido_en >= e.ocurrido_en))
LEFT JOIN v_datos_ficha p ON p.tema = 'ms05.lead-precalificado' AND p.id_objeto = l.id_objeto
    AND p.id_prospecto = l.id_prospecto AND p.id_conversacion = l.id_conversacion
    AND (e.ocurrido_en IS NULL OR p.ocurrido_en >= e.ocurrido_en)
LEFT JOIN (
    SELECT id_lead, MIN(TO_TIMESTAMP_TZ(fecha_hora, 'YYYY-MM-DD"T"HH24:MI:SS.FF7TZH:TZM')) AS proxima_cita
    FROM v_datos_ficha WHERE tema = 'cita' GROUP BY id_lead
) t ON t.id_lead = l.id_objeto
WHERE l.tema = 'ms05.lead-registrado';
