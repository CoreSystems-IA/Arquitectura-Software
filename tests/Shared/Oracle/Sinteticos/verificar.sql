-- SCRUM-58. Solo cuenta de lectura del laboratorio. Ejecutar como script en DBeaver.
-- 01. Cuatro conversaciones web con un primer mensaje.
SELECT COUNT(*) AS contactos
FROM ms02.conversacion c JOIN ms02.mensaje m ON m.id_conversacion=c.id_conversacion
JOIN ms04.prospecto p ON p.id_prospecto=c.id_prospecto
WHERE c.canal='WEB' AND m.emisor='PROSPECTO';

-- 02. Tres aceptaciones y un retiro sin lead. Ningún teléfono, cédula, nombre o correo.
SELECT COUNT(*) AS sin_identidad
FROM ms04.prospecto WHERE cedula_cifrada IS NULL AND cedula_indice IS NULL
AND telefono_cifrado IS NULL AND telefono_indice IS NULL AND nombres_cifrado IS NULL AND correo_cifrado IS NULL;
SELECT COUNT(*) AS retirados FROM ms04.prospecto p
WHERE p.consentimiento_aceptado=0 AND p.fecha_consentimiento>p.creado_en
AND NOT EXISTS (SELECT 1 FROM ms05.lead l WHERE l.id_prospecto=p.id_prospecto);

-- 03. Los tres leads aceptados enlazan el mismo prospecto y conversación.
SELECT COUNT(*) AS leads FROM ms05.lead l
JOIN ms02.conversacion c ON c.id_conversacion=l.id_conversacion AND c.id_prospecto=l.id_prospecto
JOIN ms04.prospecto p ON p.id_prospecto=l.id_prospecto
WHERE p.consentimiento_aceptado=1 AND p.version_aviso=c.version_aviso;

-- 04. Solicitudes, escenarios y reglas. Una fila por resultado en orden de monto.
SELECT s.resultado FROM ms06.solicitud_credito s
JOIN ms05.lead l ON l.id_lead=s.id_lead AND l.id_prospecto=s.id_prospecto
JOIN ms07.simulacion m ON m.id_solicitud=s.id_solicitud AND m.id_simulacion=s.id_simulacion_elegida
JOIN ms08.linea_credito_version v ON v.id_linea_version=m.id_linea_version AND v.version=m.linea_version
JOIN ms09.regla_negocio r ON r.id_regla=s.id_regla_precalificacion AND r.version=s.version_reglas
WHERE v.vigente=TRUE AND r.vigente=TRUE AND s.monto=m.monto AND s.plazo=m.plazo
AND l.linea_codigo=s.linea_codigo AND s.linea_codigo=m.linea_codigo AND m.tasa=v.tasa
AND ((s.resultado='A_REVISAR' AND s.numero_caso_revision IS NOT NULL)
OR (s.resultado<>'A_REVISAR' AND s.numero_caso_revision IS NULL))
ORDER BY s.monto;

-- 05. Solo el caso APTO tiene cita, asesor y regla de enrutamiento de la demo.
SELECT COUNT(*) AS asignaciones FROM ms10.cita c
JOIN ms10.agencia a ON a.codigo=c.agencia_codigo AND a.activa=TRUE
JOIN ms05.lead l ON c.id_lead=l.id_lead
JOIN ms06.solicitud_credito s ON s.id_lead=l.id_lead
JOIN ms12.asesor_linea al ON al.id_asesor=l.id_asesor AND al.linea_codigo=l.linea_codigo
JOIN ms12.colaborador u ON u.id_colaborador=l.id_asesor AND u.agencia_codigo=a.codigo
JOIN ms12.regla_negocio r ON r.id_regla=l.id_regla_enrutamiento
WHERE s.resultado='APTO' AND l.estado='ASIGNADO' AND c.estado='RESERVADA' AND r.vigente=TRUE;

-- 06. Lecturas reconstruidas y dos asesores, uno con carga y otro libre.
SELECT resultado FROM ms11.v_ficha_lead WHERE version_linea='v2' AND version_reglas_precalificacion='v2'
AND datos_faltantes='[]' ORDER BY monto;
SELECT carga_actual FROM ms12.v_asesor_carga ORDER BY carga_actual;
SELECT total_leads FROM ms14.v_embudo_captacion WHERE etapa='ms05.lead-registrado';

-- 07. Once eventos. Cero indica cadena íntegra.
SELECT COUNT(*) AS eventos FROM ms14.evento;
SELECT ms14.fn_evento_verificar() AS primer_error FROM dual;
