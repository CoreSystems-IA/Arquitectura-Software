// Une las dos páginas. Cada conversación se guarda como la lista de lo que hizo cada persona (cliente, asesor, jefe)
// y July la vuelve a ejecutar completa en cada página: así ambas ven siempre el mismo estado.
// shortcut: vive en localStorage del navegador, sin servidor ni permisos reales; en el producto lo reemplaza el BFF por rol.

const CLAVE_ALMACEN = `july-paneles-${DATOS.version}`;
const MINUTO = 60000;

function azarDesde(texto) {
  let semilla = [...texto].reduce((total, letra) => Math.imul(total ^ letra.charCodeAt(0), 16777619), 2166136261);
  return () => {
    semilla = (Math.imul(semilla, 1664525) + 1013904223) | 0;
    return (semilla >>> 0) / 4294967296;
  };
}

function aplicarEvento(sesion, evento) {
  const { july, conversacion } = sesion;
  if (evento.escribir) sesion.escribir(evento.escribir);
  if (evento.opcion !== undefined) sesion.escribir(conversacion.historial.at(-1).opciones[evento.opcion]);
  // Otra ventana pudo adelantarse: una acción que ya no corresponde a la fase se ignora.
  if (evento.accion && july.acciones().some((accion) => accion.id === evento.accion)) sesion.accion(evento.accion);
  if (evento.responder && conversacion.estado === 'DERIVADA') sesion.asesorEscribe(evento.responder);
  if (evento.reintentarCRM && july.fase && july.lead && !july.lead.idCRM) {
    sesion.escenario.crmFalla = false;
    july._registrarEnCRM();
  }
}

// --- Seguimiento del caso: qué cambió y cuándo, para el panel comercial ---

const HITOS_DE_FASE = {
  RECORDATORIO: 'Se envió el recordatorio de la cita', CITA_CONFIRMADA: 'La persona confirmó su asistencia', SIN_RESPUESTA: 'La persona no respondió los recordatorios',
  CITA_ATENDIDA: 'La agencia atendió la cita', EN_COMITE: 'Documentos registrados y enviados al Comité', ASESOR_LIBRE: 'El asesor tomó la conversación',
};

// Una marca por cada situación del caso. Cuando una marca es nueva o cambia, se anota un hito.
function situacionDe({ july, conversacion, prospecto }) {
  const { lead, solicitud: s, cita: reserva, fase } = july;
  const asesor = (lead && lead.asesor) || july.asesorDerivacion;
  return {
    inicio: conversacion.estado && `Empezó a conversar por ${conversacion.canal === 'WEB' ? 'la web' : 'WhatsApp'}`,
    consentimiento: prospecto.consentimientoAceptado && 'Aceptó el aviso de privacidad',
    interes: lead && `Le interesa: ${lead.lineaCredito.nombre}`,
    solicitud: s && s.estado !== 'EN_CAPTURA' && 'Completó su solicitud',
    resultado: s && s.resultado && `Precalificación: ${{ APTO: 'Apto', A_REVISAR: 'A revisar', NO_APTO: 'No apto' }[s.resultado]}`,
    cita: reserva && 'Reservó una cita',
    asesor: asesor && `${fase === 'DERIVACION_PENDIENTE' ? 'Pidió un asesor: se avisó a' : 'Se asignó a'} ${asesor.nombre}`,
    aceptado: lead && lead.asesor && fase && !['ASIGNADO', 'DERIVACION_PENDIENTE'].includes(fase) && 'El asesor aceptó el lead',
    fase: HITOS_DE_FASE[fase],
    resolucion: s && { APROBADA: 'El Comité aprobó el crédito', NEGADA: 'El Comité negó el crédito' }[s.estado],
    cierre: fase === 'CERRADO' && lead && `Caso cerrado: ${lead.estado === 'DESEMBOLSADO' ? 'desembolsado' : 'perdido'}`,
  };
}

function anotarHitos(sesion, t) {
  const ahora = situacionDe(sesion);
  Object.entries(ahora).forEach(([marca, texto]) => {
    if (texto && texto !== sesion.situacion[marca]) sesion.hitos.push({ t, texto });
  });
  sesion.situacion = { ...sesion.situacion, ...Object.fromEntries(Object.entries(ahora).filter(([, texto]) => texto)) };
}

// Todas las conversaciones comparten los asesores y se ejecutan en orden de hora, para que la carga de cada uno sea la real.
function reproducir(guardadas) {
  const original = { ...reloj };
  const asesores = DATOS.asesores.map((datos) => new AsesorComercial(datos));
  try {
    const sesiones = new Map(guardadas.map((guardada) => {
      reloj.ahora = () => guardada.inicio;
      return [guardada.id, Object.assign(new Sesion(guardada.escenario, () => {}, asesores), { hitos: [], situacion: {} })];
    }));
    guardadas
      .flatMap(({ id, eventos }) => eventos.map((evento, i) => ({ ...evento, id, i })))
      .sort((a, b) => a.t - b.t)
      .forEach((evento) => {
        reloj.ahora = () => evento.t;
        reloj.azar = azarDesde(`${evento.id}-${evento.i}`);
        try {
          aplicarEvento(sesiones.get(evento.id), evento);
          anotarHitos(sesiones.get(evento.id), evento.t);
        } catch (error) {
          console.error(`No se pudo aplicar el evento ${evento.i} de ${evento.id}`, error);
        }
      });
    return { sesiones, asesores };
  } finally {
    Object.assign(reloj, original);
  }
}

// --- Conversaciones de demostración ---

const cita = (agencia, horario = 0) => ['Agendar una cita', agencia, { opcion: horario }];
const hastaPrecalificar = (inicio, condiciones, datos) => [
  inicio, 'Acepto', 'Sí, es esa', 'Iniciar mi solicitud', condiciones, ...datos, 'Todo está correcto', 'Simular mi crédito', 'Ver el costo total',
  'Seguir con esta simulación', 'Precalificarme',
];

const SEMILLAS = [
  {
    id: 'demo-jorge', haceMinutos: 9 * 1440, escenario: { telefono: '0990000011', campana: '' },
    pasos: [
      ...hastaPrecalificar('Necesito maquinaria para mi taller', '6000 a 36 meses para un torno', ['Jorge Paredes Luna', '0707070702', 'jorge@ejemplo.test', '1900', 'Taller mecánico']),
      ...cita('Agencia Catamayo'), { espera: 12 }, { accion: 'ACEPTAR_LEAD' }, { accion: 'PROGRAMAR_RECORDATORIO' }, 'Confirmo mi asistencia',
      { espera: 1440 }, { accion: 'REGISTRAR_ATENCION' }, { accion: 'REGISTRAR_DOCUMENTOS' }, { espera: 2880 }, { accion: 'RESOLVER_APROBADA' }, { accion: 'CERRAR_DESEMBOLSADO' },
    ],
  },
  {
    id: 'demo-teresa', haceMinutos: 5 * 1440, escenario: { telefono: '0990000012' },
    pasos: [
      ...hastaPrecalificar('Quiero un crédito de consumo', '2500 a 24 meses para un viaje', ['Teresa Mora Santos', '0808080808', 'teresa@ejemplo.test', '1100', 'Recepcionista']),
      ...cita('Agencia Guayaquil Centro'), { espera: 30 }, { accion: 'ACEPTAR_LEAD' }, { accion: 'PROGRAMAR_RECORDATORIO' },
      { espera: 1440 }, { accion: 'VENCER_RECORDATORIO' }, { espera: 1440 }, { accion: 'VENCER_RECORDATORIO' },
    ],
  },
  {
    id: 'demo-pedro', haceMinutos: 260, escenario: { canal: 'WEB', campana: '' },
    pasos: [
      ...hastaPrecalificar('Quiero un microcrédito', '5000 a 36 meses para madera', ['Pedro Ríos Vega', '0909090904', 'pedro@ejemplo.test', '0990000013', '1250', 'Carpintería']),
      'Terminar por ahora',
    ],
  },
  {
    id: 'demo-maria', haceMinutos: 190, escenario: { telefono: '0990000001' },
    pasos: [
      ...hastaPrecalificar('Hola, necesito un crédito para mi negocio', '5000 a 24 meses para comprar mercadería', ['María Cueva Ordóñez', '0505050500', 'maria@ejemplo.test', '1400', 'Tienda de abarrotes']),
      'Usar la alternativa', 'Ver el costo total', 'Seguir con esta simulación', 'Precalificarme', 'Qué documentos necesito',
      ...cita('Agencia Loja'), { espera: 9 }, { accion: 'ACEPTAR_LEAD' }, 'Gracias. ¿Puedo ir con mi esposo?',
      { responder: 'Claro, María. Traiga también la copia de cédula a color de su esposo.' }, { accion: 'PROGRAMAR_RECORDATORIO' }, 'Confirmo mi asistencia',
    ],
  },
  {
    id: 'demo-carmen', haceMinutos: 120, escenario: { telefono: '0990000014', campana: 'Google · Microcrédito', crmFalla: true },
    pasos: [
      ...hastaPrecalificar('Quiero un microcrédito', '3000 a 24 meses para insumos', ['Carmen Tipán Cruz', '0404040404', 'carmen@ejemplo.test', '1200', 'Panadería']),
      ...cita('Agencia Quito Sur', 1), { espera: 15 }, { accion: 'ACEPTAR_LEAD' },
    ],
  },
  {
    id: 'demo-rosa', haceMinutos: 25, escenario: { telefono: '0990000002', campana: '' },
    pasos: [
      'Quiero comprar una refrigeradora, soy empleada', 'Acepto', 'Sí, es esa', 'Iniciar mi solicitud', '3000 a 24 meses para una refrigeradora',
      'Sí, son correctos', '1800', 'Docente', 'Todo está correcto', 'Simular mi crédito', 'Ver el costo total', 'Seguir con esta simulación', 'Precalificarme',
      ...cita('Agencia Loja', 2),
    ],
  },
  { id: 'demo-lucia', haceMinutos: 14, escenario: { telefono: '0990000015', campana: '' }, pasos: ['Hola', 'Acepto', 'Ahorros programados', 'Quiero hablar con un asesor'] },
  { id: 'demo-esteban', haceMinutos: 6, escenario: { canal: 'WEB' }, pasos: ['Necesito plata para mi negocio', 'Acepto', 'Sí, es esa', 'Iniciar mi solicitud', '1500 a 12 meses para insumos'] },
];

function crearSemillas(ahora) {
  return SEMILLAS.map(({ id, haceMinutos, escenario, pasos }) => {
    const inicio = ahora - haceMinutos * MINUTO;
    let t = inicio;
    const eventos = [];
    pasos.forEach((paso) => {
      if (paso.espera) {
        t += paso.espera * MINUTO;
        return;
      }
      t += MINUTO / 5;
      eventos.push({ t, ...(typeof paso === 'string' ? { escribir: paso } : paso) });
    });
    return { id, inicio, escenario, eventos };
  });
}

// --- Lectura y escritura ---

let enMemoria = null; // respaldo si el navegador no deja usar localStorage: la página funciona, pero sin la otra ventana

function guardarAlmacen(datos) {
  enMemoria = datos;
  try {
    localStorage.setItem(CLAVE_ALMACEN, JSON.stringify(datos));
  } catch (error) {
    console.warn('Sin almacenamiento local: las dos páginas no se conectan.', error);
  }
  return datos;
}

function leerAlmacen() {
  try {
    const guardado = JSON.parse(localStorage.getItem(CLAVE_ALMACEN));
    if (guardado && Array.isArray(guardado.sesiones)) return guardado;
  } catch (error) {
    console.warn('No se pudo leer lo guardado; se usa la demostración inicial.', error);
  }
  return enMemoria || restablecerAlmacen();
}

function restablecerAlmacen() {
  return guardarAlmacen({ clienteActual: null, sesiones: crearSemillas(Date.now()) });
}

function empezarConsulta() {
  const datos = leerAlmacen();
  const id = `cliente-${Date.now()}`;
  datos.sesiones.push({ id, inicio: Date.now(), escenario: { canal: 'WEB', campana: '' }, eventos: [] });
  datos.clienteActual = id;
  guardarAlmacen(datos);
  return id;
}

function agregarEvento(id, evento) {
  const datos = leerAlmacen();
  const sesion = datos.sesiones.find((guardada) => guardada.id === id);
  if (!sesion) return;
  const ultimo = sesion.eventos.at(-1);
  sesion.eventos.push({ t: Math.max(Date.now(), ultimo ? ultimo.t + 1 : 0), ...evento });
  guardarAlmacen(datos);
}

function alCambiarAlmacen(avisar) {
  window.addEventListener('storage', (evento) => {
    if (evento.key === CLAVE_ALMACEN || evento.key === null) avisar();
  });
}

// --- Consultas que usan las dos páginas ---

const HORAS_ATENCION = parseInt(DATOS.reglas.ENRUTAMIENTO.plazoAtencion, 10);

const agenciaDe = (codigo) => DATOS.agencias.find((agencia) => agencia.codigo === codigo);
const asesorDe = (sesion) => (sesion.july.lead && sesion.july.lead.asesor) || sesion.july.asesorDerivacion;
const retiroConsentimiento = (sesion) => sesion.conversacion.estado !== null && sesion.july.etapa !== 'AVISO' && !sesion.prospecto.consentimientoAceptado;
const plazoVencido = (sesion, ahora = Date.now()) => sesion.july.fase === 'ASIGNADO' && ahora - sesion.july.lead.fechaAsignacion > HORAS_ATENCION * 60 * MINUTO;

// Qué conversaciones ve cada rol: el jefe comercial, todas; el asesor, solo las suyas.
function visiblesPara(rol, sesiones) {
  return [...sesiones].filter(([, sesion]) => sesion.conversacion.estado !== null)
    .filter(([, sesion]) => rol === 'JEFE_COMERCIAL' || (asesorDe(sesion) && asesorDe(sesion).nombre === rol));
}

// El cliente pidió hablar con una persona y su caso sigue abierto.
const pidioAsesor = ({ july }) => ['DERIVACION_PENDIENTE', 'ASESOR_LIBRE'].includes(july.fase);

const ORDEN_PRIORIDAD = ['CALIENTE', 'TIBIO', 'FRIO'];

function grupoDe(sesion) {
  const { july } = sesion;
  if (retiroConsentimiento(sesion) || july.fase === 'CERRADO') return 'Cerrados';
  if (july.fase === 'ASIGNADO' || july.fase === 'DERIVACION_PENDIENTE') return 'Por aceptar';
  return july.fase ? 'En gestión' : 'Conversando con July';
}

// Por prioridad y, dentro de ella, primero quien lleva más tiempo esperando (FE-E2.H2).
function ordenar(pares) {
  const rango = ([, { july }]) => (july.lead && july.lead.prioridad ? ORDEN_PRIORIDAD.indexOf(july.lead.prioridad) : ORDEN_PRIORIDAD.length);
  const desde = ([, { july, conversacion }]) => ((july.lead && july.lead.fechaAsignacion) || conversacion.fechaUltimaActividad).getTime();
  return [...pares].sort((a, b) => rango(a) - rango(b) || desde(a) - desde(b));
}

function embudo(pares) {
  const sesiones = pares.map(([, sesion]) => sesion);
  const contar = (condicion) => sesiones.filter(condicion).length;
  return [
    ['Conversaciones', sesiones.length],
    ['Interés registrado', contar(({ july }) => july.lead)],
    ['Solicitud completa', contar(({ july }) => july.solicitud && july.solicitud.estado !== 'EN_CAPTURA')],
    ['Precalificados', contar(({ july }) => july.solicitud && july.solicitud.resultado)],
    ['Con cita', contar(({ july }) => july.cita)],
    ['Desembolsados', contar(({ july }) => july.lead && july.lead.estado === 'DESEMBOLSADO')],
  ];
}
