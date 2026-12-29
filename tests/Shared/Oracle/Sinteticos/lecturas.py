"""Contratos sintéticos para las proyecciones de SCRUM-55 y la bitácora de SCRUM-54."""

import json

from .carga import clave
from .escenarios import identificador


def uuid(n):
    return str(identificador(n))


def mensajes(caso):
    b = caso.base
    lead = dict(idLead=uuid(b + 5), idProspecto=uuid(b + 4), idConversacion=uuid(b + 2), linea="DEMO")
    eleccion = dict(idLead=lead["idLead"], idSolicitud=uuid(b + 6), idSimulacion=uuid(b + 7))
    yield 1, "ms02.conversacion-iniciada", ("MS11",), dict(
        idConversacion=lead["idConversacion"], idProspecto=lead["idProspecto"], canal="WEB")
    yield 3, "ms05.lead-registrado", ("MS11", "MS14"), dict(lead, estado="NUEVO")
    yield 4, "ms06.solicitud-confirmada", ("MS14",), dict(
        idSolicitud=eleccion["idSolicitud"], idLead=lead["idLead"], idProspecto=lead["idProspecto"], linea="DEMO")
    yield 5, "ms07.simulacion-calculada", ("MS11",), dict(
        idSolicitud=eleccion["idSolicitud"], idSimulacion=eleccion["idSimulacion"], linea="DEMO",
        versionLinea="v2", monto=caso.monto, plazo=12, cuotaMensual=float(caso.cuota), totalPagar=float(caso.total))
    yield 6, "ms06.escenario-elegido", ("MS11", "MS14"), eleccion
    yield 7, "ms09.precalificacion-emitida", ("MS11",), dict(
        eleccion, resultado=caso.resultado, versionReglas="v2", capacidadPago=float(caso.capacidad),
        resultadoCondicionado=False, numeroCasoRevision=caso.revision)
    yield 8, "ms05.lead-precalificado", ("MS11", "MS14"), dict(lead, resultado=caso.resultado)
    if caso.resultado == "APTO":
        yield 9, "ms10.cita-reservada", ("MS11", "MS14"), dict(
            idLead=lead["idLead"], idCita=uuid(b + 10), agencia="D58", fechaHora="2027-01-07T15:00:00Z")
        yield 10, "ms12.asignacion-aceptada", ("MS12", "MS14"), dict(
            idLead=lead["idLead"], idConversacion=lead["idConversacion"], idAsesor=uuid(13))


def proyectar(caso):
    for paso, tema, destinos, campos in mensajes(caso):
        evento = dict(campos, id=uuid(caso.base + 20 + paso), ocurridoEn=f"2027-01-06T15:{paso:02d}:00Z")
        cuerpo = json.dumps(evento, separators=(",", ":")).replace("'", "''")
        for destino in destinos:
            yield destino, f"BEGIN aplicar_evento('{tema}', '{cuerpo}'); END;\n/\n"


def auditar(base, entidad, objeto, atributo, metodo, valor):
    return f"""BEGIN ms14.registrar_evento({clave(base + 40 + objeto)},'{entidad}',{clave(base + objeto)},
        '{atributo}','{metodo}','1.1.1.1','JULY',{clave(base + 3)},NULL,NULL,NULL,'{valor}'); END;
/
"""


def bitacora(casos):
    for caso in casos:
        yield auditar(caso.base, "Prospecto", 4, "consentimiento", "RegistrarConsentimiento", "ACEPTADO")
        yield auditar(caso.base, "Lead", 5, "estado", "RegistrarLead", "NUEVO")
        yield auditar(caso.base, "SolicitudCredito", 6, "resultado", "Precalificar", caso.resultado)
    yield auditar(100, "Cita", 10, "estado", "ReservarCita", "RESERVADA")
    yield auditar(400, "Prospecto", 4, "consentimiento", "RegistrarConsentimiento", "RETIRADO")
