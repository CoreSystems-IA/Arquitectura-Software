// Panel del cliente: su conversación, su solicitud y la información pública. No muestra prioridad, ficha ni avisos internos.

const vista = { id: null, sesion: null, mostrados: 0, ocupado: false };
const ACEPTA_PREGUNTAS = ['INICIO', 'NECESIDAD', 'BASICO'];
const EJEMPLOS = {
  MONTO: 'Ej.: 5000 a 24 meses para mercadería', PLAZO: 'Ej.: 24 meses', DESTINO: 'Ej.: comprar mercadería', NOMBRES: 'Ej.: Ana Mora Paz',
  CEDULA: 'Cédula de prueba: 1111111116', CORREO: 'Ej.: ana@ejemplo.test', TELEFONO: 'Ej.: 0990000099',
  INGRESOS_MENSUALES: 'Ej.: 1400', ACTIVIDAD_ECONOMICA: 'Ej.: tienda de abarrotes',
};
const RESULTADOS = {
  APTO: 'Favorable. Es preliminar: la aprobación la da la cooperativa.',
  A_REVISAR: 'En revisión del Comité de crédito.',
  NO_APTO: 'Por ahora no entra con este monto y plazo. Un asesor puede revisar tu caso.',
};

const bloqueDe = (titulo, ...contenido) => {
  const bloque = crear('section', 'bloque');
  bloque.append(crear('h2', '', titulo), ...contenido);
  return bloque;
};

function enviar(texto) {
  if (!texto.trim()) return;
  if (!vista.id) vista.id = empezarConsulta();
  agregarEvento(vista.id, { escribir: texto.trim() });
  actualizar();
  activarSeccion(esMovil() ? 'chat' : document.body.dataset.seccion);
}

const esMovil = () => window.matchMedia('(max-width: 900px)').matches;

function actualizar() {
  const datos = leerAlmacen();
  if (datos.clienteActual !== vista.id || !vista.id) {
    vista.id = datos.clienteActual;
    vista.mostrados = 0;
    $('#mensajes').replaceChildren();
  }
  vista.sesion = vista.id ? reproducir(datos.sesiones).sesiones.get(vista.id) : null;
  pintarSolicitud();
  pintarChat();
}

// --- Chat ---

function alChat(nodo) {
  $('#mensajes').append(nodo);
  $('#mensajes').scrollTop = $('#mensajes').scrollHeight;
}

function opciones(textos) {
  const grupo = crear('div', 'opciones');
  grupo.append(...textos.map((texto) => boton(texto, 'opcion', () => {
    enviar(texto);
    $('#mensajes').focus({ preventScroll: true }); // la opción desaparece al elegirla
  })));
  return grupo;
}

async function pintarChat() {
  if (vista.ocupado) return;
  vista.ocupado = true;
  const alAbrir = vista.mostrados === 0;
  while (vista.sesion && vista.mostrados < vista.sesion.conversacion.historial.length) {
    const { id, mostrados } = vista;
    const mensaje = vista.sesion.conversacion.historial[mostrados];
    document.querySelectorAll('#mensajes .opciones, #mensajes .inicio').forEach((nodo) => nodo.remove());
    if (mensaje.emisor !== 'PROSPECTO' && !movimientoReducido() && !(alAbrir && mostrados > 3)) {
      const escribiendo = crear('div', 'burbuja burbuja--july escribiendo');
      escribiendo.append(crear('span'), crear('span'), crear('span'));
      alChat(escribiendo);
      await new Promise((listo) => { setTimeout(listo, 450); });
      escribiendo.remove();
      if (id !== vista.id) continue;
    }
    const asesor = vista.sesion.conversacion.asesorAsignado;
    alChat(crearBurbuja(mensaje, 'PROSPECTO', asesor && asesor.nombre));
    if (mensaje.tarjeta) alChat(crearTarjeta(mensaje.tarjeta));
    if (mensaje.opciones.length) alChat(opciones(mensaje.opciones));
    vista.mostrados += 1;
  }
  vista.ocupado = false;
  if (!vista.sesion && !$('#mensajes .inicio')) {
    const inicio = crear('div', 'inicio');
    inicio.append(crear('h2', '', '¿En qué te ayudamos?'), crear('p', '', 'July responde tus preguntas y te guía para pedir un crédito.'),
      opciones(['Necesito un crédito para mi negocio', 'Cuentas de ahorro', 'Agencias y horarios']));
    alChat(inicio);
  }
  const conversacion = vista.sesion && vista.sesion.conversacion;
  const conAsesor = conversacion && conversacion.asesorAsignado;
  const porLlegar = vista.sesion && !retiroConsentimiento(vista.sesion) && asesorDe(vista.sesion);
  $('#quien').textContent = conAsesor ? conAsesor.nombre : 'July';
  $('#quien-detalle').textContent = conAsesor ? 'Estás conversando con tu asesor' : porLlegar ? `${porLlegar.nombre} te atenderá en breve` : 'Asistente virtual de la cooperativa';
  $('#avatar').textContent = conAsesor ? conAsesor.nombre[0] : 'J';
  const july = vista.sesion && vista.sesion.july;
  const campo = july && july.etapa === 'CAPTURA' && july.solicitud.campoPendiente();
  $('#entrada').placeholder = EJEMPLOS[campo] || 'Escribe tu mensaje';
}

// --- Mi solicitud ---

function pintarSolicitud() {
  const { sesion } = vista;
  const july = sesion && sesion.july;
  // Las preguntas del catálogo solo entran cuando July no está esperando otro dato.
  const libre = !july || (ACEPTA_PREGUNTAS.includes(july.etapa) && !july.fase);
  document.querySelectorAll('.preguntar').forEach((nodo) => {
    nodo.disabled = !libre;
    nodo.textContent = libre ? 'Preguntar a July' : 'Termina primero tu consulta en el chat';
  });

  if (sesion && retiroConsentimiento(sesion)) {
    $('#solicitud').replaceChildren(bloqueDe('Sin tratamiento de datos', crear('p', '', 'No aceptaste o retiraste el aviso de privacidad, así que nadie está gestionando una solicitud tuya. Puedes seguir viendo productos y agencias.')));
    return;
  }
  const lead = july && july.lead;
  const asesor = sesion && asesorDe(sesion);
  const tuAsesor = asesor ? [bloqueDe('Tu asesor', crearDatos([
    ['Nombre', asesor.nombre], ['Agencia', agenciaDe(asesor.agencia).nombre],
    ['Estado', july.fase === 'CERRADO' ? 'Caso cerrado' : sesion.conversacion.asesorAsignado ? 'Conversando contigo en el chat' : 'Ya recibió tu caso, te escribirá en breve'],
  ]))] : [];
  if (!lead) {
    $('#solicitud').replaceChildren(...tuAsesor, bloqueDe('Aún no tienes una solicitud', crear('p', '', 'Cuéntale a July qué crédito necesitas. Aquí verás tu cuota, tu cita y los documentos que debes llevar.')));
    return;
  }

  const { solicitud: s, cita: reserva } = july;
  const resuelta = s && ['APROBADA', 'NEGADA'].includes(s.estado);
  const pasos = [
    ['Elegiste tu crédito', true], ['Completa tus datos', s && s.estado !== 'EN_CAPTURA'], ['Precalifica', s && s.resultado],
    ['Reserva tu cita', reserva], ['Visita la agencia', reserva && reserva.estado === 'ATENDIDA'], ['Respuesta de la cooperativa', resuelta],
  ];
  const actual = pasos.findIndex(([, hecho]) => !hecho);
  const lista = crear('ol', 'avance');
  pasos.forEach(([texto, hecho], i) => {
    const paso = crear('li', hecho ? 'avance--hecho' : '', texto);
    if (i === actual) paso.setAttribute('aria-current', 'step');
    if (hecho) paso.append(crear('span', 'oculto', ' (listo)'));
    lista.append(paso);
  });

  const elegida = s && s.simulacionElegida;
  const filas = [['Número de seguimiento', lead.numeroSeguimiento], ['Crédito', lead.lineaCredito.nombre]];
  if (elegida) filas.push(['Monto y plazo', `${dinero(elegida.monto)} a ${elegida.plazo} meses`], ['Cuota mensual', dinero(elegida.cuotaMensual)]);
  if (s && s.resultado) filas.push(['Precalificación', RESULTADOS[s.resultado]]);
  if (resuelta) filas.push(['Respuesta', s.estado === 'APROBADA' ? 'Crédito aprobado' : 'Crédito no aprobado. Tu asesor te explicará las opciones.']);
  const bloques = [lista, ...tuAsesor, bloqueDe('Tu crédito', crearDatos(filas))];
  if (reserva) {
    const agencia = agenciaDe(reserva.agencia);
    bloques.push(bloqueDe('Tu cita', crearDatos([
      ['Fecha y hora', fechaLegible(reserva.fechaHora)], ['Lugar', `${agencia.nombre}, ${agencia.direccion}`],
      ['Estado', { RESERVADA: 'Reservada', REPROGRAMADA: 'Reprogramada', CONFIRMADA: 'Confirmada', ATENDIDA: 'Atendida' }[reserva.estado]],
    ])));
  }
  if (s && s.resultado && s.resultado !== 'NO_APTO') bloques.push(bloqueDe('Qué debes llevar', crearLista(lead.lineaCredito.requisitosPara(sesion.prospecto.condicionSocio))));
  bloques.push(boton('Retirar mi consentimiento', 'boton boton--borde', () => enviar('Retiro mi consentimiento')));
  $('#solicitud').replaceChildren(...bloques);
}

const activarSeccion = conectarPestanas();
$('#productos').append(...crearCatalogo((texto) => [boton('Preguntar a July', 'boton preguntar', () => enviar(texto))]));
$('#agencias').append(crearAgencias());
$('#redactor').addEventListener('submit', (evento) => {
  evento.preventDefault();
  enviar($('#entrada').value);
  $('#entrada').value = '';
});
$('#nueva').addEventListener('click', () => {
  guardarAlmacen({ ...leerAlmacen(), clienteActual: null });
  vista.id = null;
  actualizar();
});
alCambiarAlmacen(actualizar);
activarSeccion(esMovil() ? 'chat' : 'solicitud');
actualizar();
