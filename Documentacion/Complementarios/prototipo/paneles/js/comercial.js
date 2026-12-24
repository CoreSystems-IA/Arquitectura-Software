// Panel comercial. El jefe ve el tablero y todos los leads; el asesor, solo los suyos y es quien los atiende.
// shortcut: el rol se elige en una lista, sin contraseña; en el producto lo da el token (RolesPanel) y lo aplica el BFF.

const JEFE = 'JEFE_COMERCIAL';
const vista = { rol: JEFE, id: null, borrador: '', mensajes: '' };
const ESTADOS = { NUEVO: 'Con July', EN_CAPTURA: 'Completando datos', PRECALIFICADO: 'Precalificado', ASIGNADO: 'Por aceptar', EN_GESTION: 'En gestión', DESEMBOLSADO: 'Desembolsado', PERDIDO: 'Perdido' };
const RESULTADOS = { APTO: 'Apto', A_REVISAR: 'A revisar', NO_APTO: 'No apto' };
const pastilla = (texto, clase = '') => crear('span', `pastilla ${clase}`, texto);

function hace(fecha) {
  const minutos = Math.max(0, Math.round((Date.now() - fecha) / MINUTO));
  if (minutos < 60) return `hace ${minutos} min`;
  return minutos < 1440 ? `hace ${Math.floor(minutos / 60)} h` : `hace ${Math.floor(minutos / 1440)} d`;
}

const nombreDe = (sesion) => (retiroConsentimiento(sesion) ? 'Datos retirados' : sesion.prospecto.nombres || 'Cliente sin identificar');

function registrar(evento) {
  agregarEvento(vista.id, evento);
  actualizar();
  if (!evento.accion) return;
  // El botón pulsado desaparece: el foco pasa a «Qué sigue» y el lector de pantalla oye qué cambió.
  $('#detalle .sigue h2')?.focus();
  $('#aviso').textContent = $('.seguimiento li span')?.textContent || '';
}

function actualizar() {
  const { sesiones, asesores } = reproducir(leerAlmacen().sesiones);
  const pares = visiblesPara(vista.rol, sesiones);
  if (!pares.some(([id]) => id === vista.id)) vista.id = null;
  $('#tab-tablero').hidden = vista.rol !== JEFE;
  $('#respuesta').hidden = vista.rol === JEFE;
  const porAceptar = pares.filter(([, sesion]) => grupoDe(sesion) === 'Por aceptar').length;
  $('#pendientes').hidden = !porAceptar;
  $('#pendientes').textContent = porAceptar;
  pintarLista(pares);
  pintarDetalle(sesiones.get(vista.id));
  if (vista.rol === JEFE) pintarTablero(pares, asesores);
}

// --- Leads ---

function pintarLista(pares) {
  const grupos = ['Por aceptar', 'En gestión', 'Conversando con July', 'Cerrados'].flatMap((grupo) => {
    const delGrupo = ordenar(pares.filter(([, sesion]) => grupoDe(sesion) === grupo));
    if (!delGrupo.length) return [];
    const lista = crear('ul', 'leads');
    lista.append(...delGrupo.map(([id, sesion]) => {
      const { lead } = sesion.july;
      const nodo = boton('', 'lead', () => {
        vista.id = id;
        vista.borrador = '';
        actualizar();
        $('#detalle').scrollIntoView({ block: 'nearest' });
      });
      nodo.dataset.id = id;
      if (id === vista.id) nodo.setAttribute('aria-current', 'true');
      const marcas = crear('span', 'lead__marcas');
      if (lead && lead.prioridad) marcas.append(pastilla(lead.prioridad, `prioridad--${lead.prioridad}`));
      if (pidioAsesor(sesion)) marcas.append(pastilla('Pidió un asesor'));
      if (plazoVencido(sesion)) marcas.append(pastilla('Plazo vencido', 'pastilla--alerta'));
      const asesor = asesorDe(sesion);
      nodo.append(crear('strong', '', nombreDe(sesion)), crear('span', 'lead__detalle', [
        lead ? lead.lineaCredito.nombre : 'Consulta', vista.rol === JEFE && asesor ? asesor.nombre : null, hace(sesion.conversacion.fechaUltimaActividad),
      ].filter(Boolean).join(' · ')), marcas);
      const fila = crear('li');
      fila.append(nodo);
      return fila;
    }));
    return [crear('h2', '', `${grupo} (${delGrupo.length})`), lista];
  });
  const enfocado = document.activeElement && document.activeElement.dataset.id;
  $('#lista').replaceChildren(...(grupos.length ? grupos : [crear('p', 'nota', 'Aún no tienes leads. Cuando July te asigne uno, aparecerá aquí.')]));
  if (enfocado) document.querySelector(`#lista [data-id="${enfocado}"]`)?.focus();
}

function crearQueSigue(sesion) {
  const bloque = crear('section', 'bloque sigue');
  const asesor = asesorDe(sesion);
  const acciones = sesion.july.acciones();
  const titulo = crear('h2', '', 'Qué sigue');
  titulo.tabIndex = -1;
  bloque.append(titulo);
  if (!acciones.length) {
    const { lead } = sesion.july;
    bloque.append(crear('p', '', sesion.july.fase === 'CERRADO' ? `Caso cerrado: ${ESTADOS[lead.estado]}${lead.motivoCierre ? `. ${lead.motivoCierre}` : ''}.`
      : asesor ? 'Conversa con el cliente por el chat.' : 'July sigue conversando con el cliente. Se asignará un asesor al terminar.'));
    return bloque;
  }
  const botones = crear('div', 'fila-botones');
  const simulados = crear('div', 'fila-botones');
  acciones.forEach(({ id, rol, etiqueta, secundaria }) => {
    if (id === 'VENCER_ATENCION') {
      if (vista.rol === JEFE) botones.append(boton('Reasignar a otro asesor', 'boton', () => registrar({ accion: id })));
    } else if (rol === 'Asesor comercial') {
      if (vista.rol === JEFE) bloque.append(crear('p', '', `Le toca a ${asesor.nombre}: ${etiqueta.toLowerCase()}.`));
      else botones.append(boton(etiqueta, `boton ${secundaria ? 'boton--borde' : 'boton--verde'}`, () => registrar({ accion: id })));
    } else {
      simulados.append(boton(rol === 'Temporizador' ? etiqueta : `${rol}: ${etiqueta.toLowerCase()}`, 'boton boton--borde', () => registrar({ accion: id })));
    }
  });
  if (botones.children.length) bloque.append(botones);
  if (simulados.children.length) bloque.append(crear('p', 'nota', 'Depende de otra persona. Para la demostración, simula su respuesta:'), simulados);
  return bloque;
}

// Lo verificado y lo declarado van en grupos con título, símbolo y borde distintos: nunca depende solo del color.
function crearGrupoDeDatos(clase, simbolo, titulo, nota, filas) {
  if (!filas.length) return [];
  const grupo = crear('div', `ficha__grupo ficha__grupo--${clase}`);
  const encabezado = crear('h3');
  const icono = crear('span', 'ficha__simbolo', simbolo);
  icono.setAttribute('aria-hidden', 'true');
  encabezado.append(icono, titulo);
  grupo.append(encabezado, crear('p', 'nota', nota), crearDatos(filas));
  return [grupo];
}

function crearDeUnVistazo(sesion) {
  const { solicitud: s, cita: reserva } = sesion.july;
  const elegida = s && s.simulacionElegida;
  const cifras = [];
  if (elegida) {
    cifras.push(['Pide', dinero(elegida.monto), `a ${elegida.plazo} meses`]);
    cifras.push(['Cuota simulada', dinero(elegida.cuotaMensual), s.capacidadPago ? `podría pagar hasta ${dinero(s.capacidadPago)}` : 'al mes']);
  }
  if (s && s.resultado) cifras.push(['Precalificación', RESULTADOS[s.resultado], 'Preliminar: decide el Comité']);
  if (reserva) cifras.push(['Cita', fechaLegible(reserva.fechaHora), `${agenciaDe(reserva.agencia).nombre} (${reserva.estado.toLowerCase()})`]);
  if (!cifras.length) return [];
  const lista = crear('dl', 'vistazo');
  lista.append(...cifras.map(([nombre, valor, detalle]) => {
    const celda = crear('div');
    celda.append(crear('dt', '', nombre), crear('dd', 'vistazo__valor', valor), crear('dd', 'lead__detalle', detalle));
    return celda;
  }));
  return [lista];
}

function crearFicha(sesion) {
  const { prospecto: p, july, conversacion: c } = sesion;
  const { lead, solicitud: s } = july;
  const socio = p.condicionSocio === 'SOCIO';
  const verificados = [];
  const declarados = [];
  const faltan = [];
  const clasificar = (nombre, valor, ok) => (valor ? (ok ? verificados : declarados).push([nombre, valor]) : faltan.push(nombre.toLowerCase()));
  clasificar('Cédula', p.cedula, socio || july.fase);
  clasificar('Teléfono', p.telefono, socio || c.canal === 'WHATSAPP');
  clasificar('Correo', p.correo, socio);
  if (p.condicionSocio !== 'POR_VERIFICAR') verificados.push(['Condición', socio ? 'Socio' : 'No es socio: debe abrir la Cuenta Socio']);
  if (s && s.ingresosMensuales) declarados.push(['Ingresos', dinero(s.ingresosMensuales)]);
  if (s && s.actividadEconomica) declarados.push(['Actividad', s.actividadEconomica]);
  if (s && s.destino) declarados.push(['Destino', s.destino]);
  const caso = [];
  if (lead) caso.push(['Seguimiento', lead.numeroSeguimiento]);
  if (july.fase && lead) caso.push(['CRM', lead.idCRM || 'Pendiente de sincronizar']);
  caso.push(['Origen', `${c.campana || 'Directo'}, por ${c.canal === 'WEB' ? 'la web' : 'WhatsApp'}`]);

  const bloque = crear('section', 'bloque');
  bloque.append(
    crear('h2', '', 'Ficha'),
    ...crearGrupoDeDatos('verificado', '✓', 'Datos verificados', 'Confirmados con el sistema de la cooperativa o el canal.', verificados),
    ...crearGrupoDeDatos('declarado', '?', 'Datos declarados', 'Los dijo la persona. Confírmalos antes de enviar al Comité.', declarados),
  );
  if (faltan.length) bloque.append(crear('p', 'ficha__faltan', `Falta pedir: ${faltan.join(', ')}.`));
  bloque.append(crear('h3', '', 'Caso'), crearDatos(caso));
  if (lead && july.fase !== 'CERRADO') {
    bloque.append(crear('h3', '', 'Pídele para la visita'), crearLista(lead.lineaCredito.requisitosPara(p.condicionSocio)),
      crear('p', 'nota', `Antes de enviar al Comité, revisa: ${CONDICION_BURO.toLowerCase()}.`));
  }
  return bloque;
}

function crearConversacion(sesion) {
  const { conversacion: c } = sesion;
  const bloque = crear('section', 'bloque');
  const historial = crear('div', 'conversacion');
  historial.tabIndex = 0;
  historial.setAttribute('role', 'region');
  historial.setAttribute('aria-label', 'Historial de la conversación');
  historial.append(...c.historial.map((mensaje) => crearBurbuja(mensaje, 'ASESOR')));
  bloque.append(crear('h2', '', 'Conversación'), historial);
  if (vista.rol !== JEFE && c.estado === 'DERIVADA') {
    const formulario = crear('form', 'responder');
    const entrada = crear('input');
    entrada.placeholder = 'Escribe al cliente';
    entrada.setAttribute('aria-label', 'Escribe al cliente');
    entrada.value = vista.borrador;
    entrada.addEventListener('input', () => { vista.borrador = entrada.value; });
    formulario.append(entrada, crear('button', 'boton', 'Enviar'));
    formulario.addEventListener('submit', (evento) => {
      evento.preventDefault();
      const texto = vista.borrador.trim();
      if (!texto) return;
      vista.borrador = '';
      registrar({ responder: texto });
    });
    bloque.append(formulario);
  }
  return bloque;
}

function crearSeguimiento({ hitos }) {
  const bloque = crear('section', 'bloque');
  const lista = crear('ol', 'seguimiento');
  lista.append(...[...hitos].reverse().map(({ t, texto }) => {
    const fila = crear('li');
    const hora = crear('time', 'lead__detalle', new Date(t).toLocaleString('es-EC', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit', hour12: false }));
    hora.dateTime = new Date(t).toISOString();
    fila.append(crear('span', '', texto), hora);
    return fila;
  }));
  bloque.append(crear('h2', '', 'Seguimiento'), crear('p', 'nota', 'Lo más reciente va primero.'), lista);
  return bloque;
}

function pintarDetalle(sesion) {
  const escribiendo = document.activeElement && document.activeElement.closest('.responder');
  const enfocables = () => [...$('#detalle').querySelectorAll('button, [tabindex]')];
  const enfocado = enfocables().indexOf(document.activeElement); // se repinta cada minuto: el foco no debe perderse
  const anterior = $('.conversacion');
  const desplazado = anterior && anterior.scrollTop;
  if (!sesion) {
    $('#detalle').replaceChildren(crear('p', 'nota vacio', 'Elige un lead de la lista para ver su ficha y su conversación.'));
    return;
  }
  const { lead } = sesion.july;
  const cabecera = crear('div', 'detalle__cabecera');
  cabecera.append(crear('h1', '', nombreDe(sesion)));
  if (retiroConsentimiento(sesion)) {
    $('#detalle').replaceChildren(cabecera, crear('p', '', 'Esta persona no aceptó o retiró su consentimiento. Su ficha y su conversación ya no están disponibles.'));
    return;
  }
  if (lead) cabecera.append(crear('span', '', lead.lineaCredito.nombre), pastilla(ESTADOS[lead.estado]));
  if (lead && lead.prioridad) cabecera.append(pastilla(lead.prioridad, `prioridad--${lead.prioridad}`));
  if (pidioAsesor(sesion)) cabecera.append(pastilla('Pidió un asesor'));
  const asesor = asesorDe(sesion);
  if (asesor) cabecera.append(crear('p', 'detalle__asesor', `${sesion.conversacion.asesorAsignado ? 'Conversa con' : 'Asignado a'} ${asesor.nombre}, ${agenciaDe(asesor.agencia).nombre}`));
  const columnas = crear('div', 'detalle__columnas');
  const derecha = crear('div');
  derecha.append(crearConversacion(sesion), crearSeguimiento(sesion));
  columnas.append(crearFicha(sesion), derecha);
  $('#detalle').replaceChildren(cabecera, ...crearDeUnVistazo(sesion), crearQueSigue(sesion), columnas);

  const clave = `${vista.id}-${sesion.conversacion.historial.length}`;
  const historial = $('.conversacion');
  historial.scrollTop = clave === vista.mensajes ? desplazado : historial.scrollHeight;
  vista.mensajes = clave;
  if (escribiendo) $('.responder input')?.focus();
  else if (enfocado >= 0) enfocables()[enfocado]?.focus({ preventScroll: true });
}

// --- Tablero del jefe comercial ---

function abrirLead(id) {
  vista.id = id;
  activarSeccion('bandeja');
  actualizar();
}

// Por qué un lead necesita al jefe: [texto, clase de la marca]. Un mismo lead puede tener varios motivos.
function motivosDeAtencion(sesion) {
  const { july } = sesion;
  return [
    plazoVencido(sesion) && [`Sin aceptar en más de ${HORAS_ATENCION} horas`, 'pastilla--alerta'],
    july.fase && july.lead && !july.lead.idCRM && ['Sin sincronizar con el CRM', 'pastilla--alerta'],
    pidioAsesor(sesion) && ['Pidió un asesor', ''],
  ].filter(Boolean);
}

function crearTarjetaTablero(titulo, nota, ...contenido) {
  const tarjeta = crear('section', 'tablero__tarjeta');
  tarjeta.append(crear('h2', '', titulo), crear('p', 'nota', nota), ...contenido);
  return tarjeta;
}

const iniciales = (nombre) => nombre.split(' ').slice(0, 2).map((parte) => parte[0]).join('');

function crearIndicadores(vigentes, desembolsados) {
  const contar = (condicion) => vigentes.filter(([, sesion]) => condicion(sesion)).length;
  const vencidos = contar((sesion) => plazoVencido(sesion));
  const lista = crear('dl', 'indicadores');
  [
    ['Leads activos', vigentes.length], ['Calientes', contar(({ july }) => july.lead && july.lead.prioridad === 'CALIENTE')],
    ['Por aceptar', contar((sesion) => grupoDe(sesion) === 'Por aceptar')], ['Plazo vencido', vencidos, vencidos > 0], ['Desembolsados', desembolsados],
  ].forEach(([nombre, valor, alerta]) => {
    const celda = crear('div', alerta ? 'indicadores--alerta' : '');
    celda.append(crear('dt', '', nombre), crear('dd', '', valor));
    lista.append(celda);
  });
  return lista;
}

function crearPendientes(vigentes) {
  const pendientes = vigentes.map(([id, sesion]) => [id, sesion, motivosDeAtencion(sesion)]).filter(([, , motivos]) => motivos.length)
    .sort((a, b) => plazoVencido(b[1]) - plazoVencido(a[1]));
  if (!pendientes.length) return crear('p', 'pendientes__vacio', 'Todo al día: no hay casos que necesiten tu atención.');
  const lista = crear('ul', 'pendientes');
  pendientes.forEach(([id, sesion, motivos]) => {
    const { lead } = sesion.july;
    const fila = crear('li');
    const texto = crear('div', 'pendientes__texto');
    const marcas = crear('div', 'lead__marcas');
    marcas.append(...motivos.map(([motivo, clase]) => pastilla(motivo, clase)));
    texto.append(crear('strong', '', nombreDe(sesion)), crear('span', 'lead__detalle', [
      lead ? lead.lineaCredito.nombre : 'Consulta', `${sesion.conversacion.asesorAsignado ? 'con' : 'asignado a'} ${asesorDe(sesion).nombre}`, hace(sesion.conversacion.fechaUltimaActividad),
    ].join(' · ')), marcas);
    const botones = crear('div', 'fila-botones');
    if (motivos.some(([motivo]) => motivo.includes('CRM'))) {
      botones.append(boton('Reintentar', 'boton', () => { agregarEvento(id, { reintentarCRM: true }); actualizar(); }));
    }
    botones.append(boton('Ver lead', 'boton boton--borde', () => abrirLead(id)));
    fila.append(texto, botones);
    lista.append(fila);
  });
  return lista;
}

function crearEmbudo(etapas) {
  const total = etapas[0][1];
  const lista = crear('ol', 'embudo');
  etapas.forEach(([nombre, valor], i) => {
    const porcentaje = total ? Math.round((valor / total) * 100) : 0;
    const previo = i ? etapas[i - 1][1] : 0;
    const fila = crear('li');
    if (previo) fila.title = `${nombre}: ${Math.round((valor / previo) * 100)} % de la etapa anterior`;
    const carril = crear('span', 'embudo__carril');
    const barra = crear('span', 'embudo__barra');
    barra.style.width = `${porcentaje}%`;
    carril.append(barra);
    fila.append(crear('span', '', nombre), carril, crear('strong', '', valor), crear('span', 'embudo__porcentaje', `${porcentaje} %`));
    lista.append(fila);
  });
  return lista;
}

function crearEquipo(vigentes, asesores) {
  const maximo = DATOS.reglas.ENRUTAMIENTO.cargaMaxima;
  const lista = crear('ul', 'equipo');
  asesores.map((asesor) => ({ ...asesor, suyos: vigentes.map(([, sesion]) => sesion).filter((sesion) => asesorDe(sesion) && asesorDe(sesion).nombre === asesor.nombre) }))
    .sort((a, b) => b.suyos.length - a.suyos.length)
    .forEach(({ nombre, agencia, suyos }) => {
      const porAceptar = suyos.filter((sesion) => grupoDe(sesion) === 'Por aceptar').length;
      const vencidos = suyos.filter((sesion) => plazoVencido(sesion)).length;
      const fila = crear('li');
      const avatar = crear('span', 'equipo__avatar', iniciales(nombre));
      avatar.setAttribute('aria-hidden', 'true');
      const persona = crear('div');
      persona.append(crear('strong', '', nombre), crear('span', 'lead__detalle', agenciaDe(agencia).nombre));
      const marcas = crear('div', 'lead__marcas');
      if (porAceptar) marcas.append(pastilla(`${porAceptar} por aceptar`));
      if (vencidos) marcas.append(pastilla(`${vencidos} vencido${vencidos > 1 ? 's' : ''}`, 'pastilla--alerta'));
      const carga = crear('div', 'equipo__carga');
      const carril = crear('span', 'embudo__carril');
      const barra = crear('span', 'embudo__barra');
      barra.style.width = `${Math.min(100, (suyos.length / maximo) * 100)}%`;
      carril.append(barra);
      carga.append(crear('span', '', suyos.length === 1 ? '1 activo' : `${suyos.length} activos`), carril);
      fila.append(avatar, persona, marcas, carga);
      lista.append(fila);
    });
  return lista;
}

function pintarTablero(pares, asesores) {
  const etapas = embudo(pares);
  const vigentes = pares.filter(([, sesion]) => grupoDe(sesion) !== 'Cerrados');
  const titulo = crear('div', 'tablero__titulo');
  titulo.append(crear('h1', '', 'Tablero comercial'), crear('p', '', new Date().toLocaleDateString('es-EC', { weekday: 'long', day: 'numeric', month: 'long' })));
  $('#tablero').replaceChildren(
    titulo,
    crearIndicadores(vigentes, etapas.at(-1)[1]),
    crearTarjetaTablero('Necesitan tu atención', 'Casos demorados, con fallas o que esperan a una persona.', crearPendientes(vigentes)),
    crearTarjetaTablero('Embudo de captación', 'Cuántas conversaciones llegan a cada etapa y qué parte del total son.', crearEmbudo(etapas)),
    crearTarjetaTablero('Carga del equipo', `Leads activos de cada asesor. La barra se llena con ${DATOS.reglas.ENRUTAMIENTO.cargaMaxima}, el máximo por persona.`, crearEquipo(vigentes, asesores)),
  );
}

function cambiarRol(rol) {
  const valido = rol === JEFE || DATOS.asesores.some(({ nombre }) => nombre === rol);
  vista.rol = valido ? rol : JEFE;
  vista.id = null;
  vista.borrador = '';
  $('#rol').value = vista.rol;
  activarSeccion(vista.rol === JEFE ? 'tablero' : 'bandeja');
  actualizar();
}

const activarSeccion = conectarPestanas();
$('#respuesta-valor').textContent = `${DATOS.segundosRespuestaJuly.toLocaleString('es-EC')} segundos`;
$('#rol').append(new Option('Jefe comercial', JEFE), ...DATOS.asesores.map(({ nombre }) => new Option(`Asesor: ${nombre}`, nombre)));
$('#rol').addEventListener('change', (evento) => { window.location.hash = evento.target.value; });
window.addEventListener('hashchange', () => cambiarRol(decodeURIComponent(window.location.hash.slice(1))));
alCambiarAlmacen(actualizar);
setInterval(actualizar, MINUTO); // los plazos vencen aunque nadie toque la pantalla
cambiarRol(decodeURIComponent(window.location.hash.slice(1)));
