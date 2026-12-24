// Muestras de cada componente. Las tarjetas son las mismas funciones del prototipo (tarjetas.js), así no hay dos versiones.

function burbuja(clase, texto, etiqueta) {
  const nodo = crear('div', `burbuja burbuja--${clase}`);
  if (etiqueta) nodo.append(crear('span', 'burbuja__etiqueta', etiqueta));
  return conNegritas(nodo, texto);
}

function opciones(textos, clase = '', deshabilitadas = false) {
  const grupo = crear('div', 'opciones');
  textos.forEach((texto, i) => {
    const nodo = crear('button', `opcion ${i ? '' : clase}`, texto);
    nodo.type = 'button';
    nodo.disabled = deshabilitadas;
    grupo.append(nodo);
  });
  return grupo;
}

function escribiendo() {
  const nodo = crear('div', 'burbuja burbuja--july escribiendo');
  nodo.setAttribute('role', 'status');
  nodo.append(crear('span'), crear('span'), crear('span'), crear('b', 'oculto', 'July está escribiendo'));
  return nodo;
}

function envio(texto, accion) {
  const nodo = crear('p', `envio ${accion ? 'envio--falla' : ''}`, `${texto} `);
  if (accion) {
    const boton = crear('button', '', accion);
    boton.type = 'button';
    nodo.append(boton);
  }
  return nodo;
}

function progreso(paso, total, nombre) {
  const nodo = crear('div', 'progreso');
  const barra = crear('progress');
  barra.max = total;
  barra.value = paso;
  barra.setAttribute('aria-label', 'Avance de tu solicitud');
  nodo.append(crear('p', '', `Paso ${paso} de ${total}: ${nombre}`), barra);
  return nodo;
}

let numero = 0;
function campo({ etiqueta, ayuda, valor = '', error, modo = 'text' }) {
  const id = `campo-${++numero}`;
  const nodo = crear('div', 'campo');
  const rotulo = crear('label', '', etiqueta);
  rotulo.htmlFor = id;
  const entrada = crear('input');
  entrada.id = id;
  entrada.value = valor;
  entrada.inputMode = modo;
  entrada.setAttribute('aria-describedby', `${id}-ayuda`);
  if (error) entrada.setAttribute('aria-invalid', 'true');
  const nota = crear('p', error ? 'campo__error' : '', error || ayuda);
  nota.id = `${id}-ayuda`;
  nodo.append(rotulo, entrada, nota);
  return nodo;
}

function resumenEditable(filas) {
  const lista = crear('dl', 'resumen');
  filas.forEach(([nombre, valor]) => {
    const fila = crear('div');
    const accion = crear('dd', 'resumen__accion');
    const boton = crear('button', '', 'Corregir');
    boton.type = 'button';
    boton.append(crear('span', 'oculto', ` ${nombre.toLowerCase()}`));
    accion.append(boton);
    fila.append(crear('dt', '', nombre), crear('dd', '', valor), accion);
    lista.append(fila);
  });
  return lista;
}

// La cuota se calcula con la clase Simulacion del prototipo.
const linea = new LineaCredito({ ...DATOS.lineas[0], version: DATOS.version, publicadoPor: null, requisitosAfiliacion: [] });
const simular = (monto, plazo) => Simulacion.calcular({ lead: { lineaCredito: linea }, simulaciones: [] }, monto, plazo);
const corta = simular(5000, 24);
const larga = simular(5000, 36);
const comparar = (s, i) => ({ nombre: `Opción ${'AB'[i]}`, monto: s.monto, plazo: s.plazo, cuota: s.cuotaMensual, total: s.totalPagar });

const NOTA = 'Resultado preliminar: la aprobación la da la cooperativa.';
const resultado = (tipo, etiqueta, motivo, factores) => crearTarjeta({ tipo: 'resultado', resultado: tipo, etiqueta, motivo, factores, nota: NOTA });

const COMPONENTES = [
  ['1. Burbuja de mensaje', [
    ['July', [burbuja('july', 'Tu cuota sería de **180,76 USD** al mes.', 'July')]],
    ['Prospecto', [burbuja('prospecto', '5000 a 36 meses')]],
    ['Asesor', [burbuja('asesor', 'Hola, ya leí tu conversación con July.', 'Ana · Asesora')]],
    ['July está escribiendo', [escribiendo()]],
    ['Enviando', [burbuja('prospecto', '5000 a 36 meses'), envio('Enviando…')]],
    ['No se envió', [burbuja('prospecto', '5000 a 36 meses'), envio('No se envió. Revisa tu conexión.', 'Reintentar')]],
  ]],
  ['2. Respuestas rápidas', [
    ['Normal', [opciones(['Solicitar un crédito', 'Preguntas frecuentes', 'Hablar con un asesor'])]],
    ['Con el cursor encima', [opciones(['Solicitar un crédito', 'Preguntas frecuentes'], 'es-cursor')]],
    ['Con foco del teclado', [opciones(['Solicitar un crédito', 'Preguntas frecuentes'], 'es-foco')]],
    ['Deshabilitada mientras se envía', [opciones(['Solicitar un crédito', 'Preguntas frecuentes'], '', true)]],
    ['Aceptar y no aceptar pesan lo mismo', [opciones(['Acepto', 'No acepto'])]],
  ]],
  ['3. Indicador de avance', [
    ['Al empezar', [progreso(1, 4, 'tu crédito')]],
    ['A mitad', [progreso(2, 4, 'tus datos')]],
    ['Al terminar', [progreso(4, 4, 'revisa y confirma')]],
  ]],
  ['4. Campo con ayuda', [
    ['Normal', [campo({ etiqueta: '¿Cuánto necesitas?', ayuda: 'De 500 a 20.000 USD. Escribe solo números.', modo: 'decimal' })]],
    ['Con error', [campo({ etiqueta: '¿Cuál es tu número de cédula?', valor: '11111', error: 'La cédula tiene 10 números. Revísala y escríbela otra vez, por favor.', modo: 'numeric' })]],
  ]],
  ['5. Resumen editable', [
    ['Antes de confirmar', [resumenEditable([['Monto', '5.000,00 USD'], ['Plazo', '36 meses'], ['Correo', 'maria@ejemplo.test'], ['Ingresos al mes', '1.400,00 USD']]), opciones(['Todo está correcto'])]],
  ]],
  ['6. Tarjeta de simulación', [
    ['Una simulación', [crearTarjeta({ tipo: 'simulacion', linea: linea.nombre, cuota: larga.cuotaMensual, monto: larga.monto, plazo: larga.plazo, tasa: larga.tasa, tasaEfectiva: larga.tasaEfectiva, tabla: larga.generarTablaAmortizacion() })]],
    ['Dos simulaciones lado a lado', [crearTarjeta({ tipo: 'comparacion', opciones: [corta, larga].map(comparar) }), opciones(['Opción A', 'Opción B'])]],
  ]],
  ['7. Tarjeta de resultado', [
    ['Favorable', [resultado('APTO', 'Favorable', 'Tu cuota entra en lo que puedes pagar al mes.', ['Cuota de 180,76 USD frente a un máximo de 210,00 USD.', 'Aún no eres socio: el crédito incluye afiliarte.'])]],
    ['En revisión', [resultado('A_REVISAR', 'En revisión', 'Tu cuota está en el límite de lo que puedes pagar al mes.', ['El Comité de crédito revisará tu caso.'])]],
    ['Por ahora no', [resultado('NO_APTO', 'Por ahora no', 'Con este monto y plazo, la cuota supera lo que puedes pagar al mes.', ['Con 36 meses la cuota bajaría a 180,76 USD.']), opciones(['Usar la alternativa', 'Hablar con un asesor'])]],
  ]],
  ['8. Lista y cita', [
    ['Documentos', [crearTarjeta({ tipo: 'lista', titulo: 'Qué debes llevar', elementos: linea.requisitos })]],
    ['Cita reservada', [crearTarjeta({ tipo: 'filas', titulo: 'Tu cita', filas: [['Fecha y hora', 'lun, 11 ene, 09:00'], ['Agencia', 'Agencia Loja'], ['Seguimiento', 'PJL-000000']] })]],
  ]],
];

COMPONENTES.forEach(([nombre, estados]) => {
  const seccion = crear('section', 'componente');
  const rejilla = crear('div', 'estados');
  estados.forEach(([estado, nodos]) => {
    const muestra = crear('figure', 'muestra');
    muestra.append(...nodos, crear('figcaption', '', estado));
    rejilla.append(muestra);
  });
  seccion.append(crear('h2', '', nombre), rejilla);
  $('#muestras').append(seccion);
});
