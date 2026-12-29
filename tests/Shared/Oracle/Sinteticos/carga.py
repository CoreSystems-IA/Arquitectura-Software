"""Solo literales internos y escenarios validados. Sin CSV, datos personales ni conexiones externas."""

from .escenarios import PARAMETROS, identificador

CITA = "TIMESTAMP '2027-01-07 15:00:00'"


def fecha(minuto):
    return f"TO_TIMESTAMP_TZ('2027-01-06 15:{minuto:02d} +00:00','YYYY-MM-DD HH24:MI TZH:TZM')"


def clave(n):
    return f"HEXTORAW('{identificador(n).bytes_le.hex()}')"


def asesor(n):
    # Las tablas de asesores y su carga de SCRUM-55 enlazan el UUID del mensaje.
    return f"HEXTORAW('{identificador(n).hex}')"


def catalogo():
    yield "MS10", f"""
        INSERT INTO agencia (codigo,nombre,activa) VALUES ('D58','Agencia de ensayo',TRUE);
        INSERT INTO horario_agencia (agencia,fecha_hora,publicado_por,publicado_en)
        VALUES ('D58',{CITA},{clave(15)},{fecha(0)});
    """
    for n, rol in ((12, "COMITE_CREDITO"), (13, "ASESOR"), (14, "ASESOR"),
                   (15, "ADMINISTRADOR"), (16, "PRODUCTOS_CREDITO"), (17, "JEFE_COMERCIAL")):
        colaborador = asesor(n) if rol == "ASESOR" else clave(n)
        yield "MS12", f"""
            INSERT INTO colaborador (id_colaborador,nombre,rol,agencia_codigo,correo)
            VALUES ({colaborador},'SINTETICO-{n}','{rol}','D58','demo-{n}@example.invalid');
        """
    for n in (13, 14):
        yield "MS12", f"""
            INSERT INTO asesor_comercial (id_colaborador,disponible) VALUES ({asesor(n)},TRUE);
            INSERT INTO asesor_linea (id_asesor,linea_codigo) VALUES ({asesor(n)},'DEMO');
        """
    yield "MS08", "INSERT INTO linea_credito (codigo) VALUES ('DEMO');"
    yield "MS02", f"""
        INSERT INTO plantilla_mensaje (id_plantilla,tipo,version,vigente,publicado_por,publicado_en,texto)
        VALUES ({clave(2)},'AVISO_PRIVACIDAD','v2',TRUE,{clave(15)},{fecha(0)},'Aviso solo para pruebas');
    """
    for version, offset, vigente in (("v1", 50, "FALSE"), ("v2", 0, "TRUE")):
        publicado = fecha(0) + ("-INTERVAL '1' DAY" if offset else "")
        linea = clave(8 + offset)
        tasa = "0.11" if offset else "0.12"
        yield "MS08", f"""
            INSERT INTO linea_credito_version (id_linea_version,linea_codigo,nombre,tasa,monto_minimo,
                monto_maximo,seguro_tasa_mensual,cargos_fijos,publicado_en,version,vigente,publicado_por)
            VALUES ({linea},'DEMO','Linea de ensayo',{tasa},100,5000,0,0,{publicado},
                '{version}',{vigente},{clave(16)});
            INSERT INTO linea_plazo (id_linea_version,plazo_meses) VALUES ({linea},12);
        """
        for ms, tipo, autor, n in (("MS09", "PRECALIFICACION", 12, 9), ("MS11", "PRIORIDAD", 17, 11),
                                   ("MS12", "ENRUTAMIENTO", 17, 18)):
            yield ms, f"""
                INSERT INTO regla_negocio (id_regla,tipo,publicado_en,version,vigente,publicado_por)
                VALUES ({clave(n + offset)},'{tipo}',{publicado},'{version}',{vigente},{clave(autor)});
            """
        for campo, valor in PARAMETROS.items():
            yield "MS09", f"""
                INSERT INTO regla_parametro (id_regla,clave,valor)
                VALUES ({clave(9 + offset)},'{campo}','{valor}');
            """


def contacto(base, retirado=False):
    persona = clave(base + 4)
    yield "MS04", f"""
        INSERT INTO prospecto (id_prospecto,canal,condicion_socio,edad,consentimiento_aceptado,
            version_aviso,fecha_consentimiento,creado_en)
        VALUES ({persona},'WEB','{"POR_VERIFICAR" if retirado else "SOCIO"}',
            {"NULL" if retirado else 35},1,'v2',{fecha(2)},{fecha(1)});
    """
    yield "MS02", f"""
        INSERT INTO conversacion (id_conversacion,id_prospecto,canal,estado,ultimo_paso,
            fecha_ultima_actividad,abierta_en,version_aviso,version)
        VALUES ({clave(base + 2)},{persona},'WEB','{"CERRADA" if retirado else "ACTIVA"}',
            '{"RETIRO" if retirado else "2.68"}',{fecha(8)},{fecha(1)},'v2',1);
        INSERT INTO mensaje (id_mensaje,id_conversacion,emisor,tipo,contenido,fecha_hora)
        VALUES ({clave(base + 3)},{clave(base + 2)},'PROSPECTO','TEXTO','Consulta de ensayo',{fecha(1)});
    """
    if retirado:
        yield "MS04", f"""
            UPDATE prospecto SET consentimiento_aceptado=0,fecha_consentimiento={fecha(8)}
            WHERE id_prospecto={persona} AND consentimiento_aceptado=1;
        """


def recorrido(caso):
    b = caso.base
    yield from contacto(b)
    lead, solicitud, simulacion = clave(b + 5), clave(b + 6), clave(b + 7)
    revision = f"'{caso.revision}'" if caso.revision else "NULL"
    yield "MS05", f"""
        INSERT INTO lead (id_lead,numero_seguimiento,id_prospecto,id_conversacion,linea_codigo,
            necesidad,estado,fecha_registro)
        VALUES ({lead},'DEMO-{b}',{clave(b + 4)},{clave(b + 2)},'DEMO','Ensayo','PRECALIFICADO',{fecha(3)});
    """
    yield "MS06", f"""
        INSERT INTO solicitud_credito (id_solicitud,id_lead,id_prospecto,linea_codigo,estado,creada_en,
            monto,plazo,destino,ingresos_mensuales,ingresos_origen,actividad_economica,actividad_origen,
            id_simulacion_elegida,simulacion_elegida_en,resultado,capacidad_pago,numero_caso_revision,
            id_regla_precalificacion,version_reglas,precalificado_en)
        VALUES ({solicitud},{lead},{clave(b + 4)},'DEMO','CONFIRMADA',{fecha(4)},{caso.monto},12,
            'Ensayo',1400,'DECLARADO','Prueba','DECLARADO',{simulacion},{fecha(6)},'{caso.resultado}',
            {caso.capacidad},{revision},{clave(9)},'v2',{fecha(7)});
    """
    yield "MS07", f"""
        INSERT INTO simulacion (id_simulacion,id_solicitud,id_linea_version,linea_codigo,linea_version,
            origen,monto,plazo,tasa,cuota_mensual,intereses,seguros,cargos,total_pagar,calculada_en)
        VALUES ({simulacion},{solicitud},{clave(8)},'DEMO','v2','SOLICITADA',{caso.monto},12,
            0.12,{caso.cuota},{caso.intereses},0,0,{caso.total},{fecha(5)});
    """
    if caso.resultado == "APTO":
        yield "MS10", f"""
            INSERT INTO cita (id_cita,id_lead,agencia_codigo,fecha_hora,estado,reservada_en,version)
            VALUES ({clave(b + 10)},{lead},'D58',{CITA},'RESERVADA',{fecha(8)},1);
        """
        yield "MS05", f"""
            UPDATE lead SET estado='ASIGNADO',id_asesor={asesor(13)},fecha_asignacion={fecha(9)},
                id_regla_enrutamiento={clave(18)} WHERE id_lead={lead};
        """


def lote(casos):
    yield from catalogo()
    for caso in casos:
        yield from recorrido(caso)
    yield from contacto(400, retirado=True)
