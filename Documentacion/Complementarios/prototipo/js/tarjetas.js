// Piezas de pantalla que comparten PRO-01 (interfaz.js) y PRO-02 (paneles/): nodos, negritas y tarjetas del chat.

const $ = (selector) => document.querySelector(selector);

function crear(etiqueta, clase, texto) {
  const nodo = document.createElement(etiqueta);
  if (clase) nodo.className = clase;
  if (texto !== undefined) nodo.textContent = texto;
  return nodo;
}

// Convierte **texto** en negrita sin usar innerHTML.
function conNegritas(nodo, texto) {
  texto.split('**').forEach((parte, i) => {
    nodo.append(i % 2 ? crear('strong', '', parte) : document.createTextNode(parte));
  });
  return nodo;
}

const movimientoReducido = () => window.matchMedia('(prefers-reduced-motion: reduce)').matches;

function crearFilas(filas, total) {
  const lista = crear('dl', 'tarjeta__filas');
  filas.forEach(([clave, valor]) => {
    const fila = crear('div');
    fila.append(crear('dt', '', clave), crear('dd', '', valor));
    lista.append(fila);
  });
  if (total) {
    const fila = crear('div', 'tarjeta__total');
    fila.append(crear('dt', '', total[0]), crear('dd', '', total[1]));
    lista.append(fila);
  }
  return lista;
}

function crearTablaAmortizacion(tabla) {
  const detalle = crear('details');
  detalle.append(crear('summary', '', 'Ver tabla de amortización'));
  const contenedor = crear('div', 'tabla-amortizacion');
  contenedor.tabIndex = 0;
  const elemento = crear('table');
  const cabecera = crear('tr');
  ['N.º', 'Cuota', 'Capital', 'Interés', 'Saldo'].forEach((titulo) => {
    const celda = crear('th', '', titulo);
    celda.scope = 'col';
    cabecera.append(celda);
  });
  const cabeceraTabla = crear('thead');
  cabeceraTabla.append(cabecera);
  const cuerpo = crear('tbody');
  const numero = (valor) => valor.toLocaleString('es-EC', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
  tabla.forEach((fila) => {
    const tr = crear('tr');
    tr.append(crear('td', '', fila.numero), crear('td', '', numero(fila.cuota)), crear('td', '', numero(fila.capital)), crear('td', '', numero(fila.interes)), crear('td', '', numero(fila.saldo)));
    cuerpo.append(tr);
  });
  elemento.append(cabeceraTabla, cuerpo);
  contenedor.append(elemento);
  detalle.append(contenedor);
  return detalle;
}

function crearTarjeta(datos) {
  const tarjeta = crear('div', 'tarjeta');
  if (datos.tipo === 'filas') {
    tarjeta.append(crear('h3', 'tarjeta__titulo', datos.titulo), crearFilas(datos.filas, datos.total));
  }
  if (datos.tipo === 'lista') {
    const lista = crear('ul', 'tarjeta__lista');
    datos.elementos.forEach((elemento) => lista.append(crear('li', '', elemento)));
    tarjeta.append(crear('h3', 'tarjeta__titulo', datos.titulo), lista);
  }
  if (datos.tipo === 'simulacion') {
    const cuota = crear('div', 'cuota');
    cuota.append(crear('span', 'cuota__rotulo', 'Cuota mensual fija'), crear('span', 'cuota__valor', dinero(datos.cuota)));
    tarjeta.append(cuota, crearFilas([
      ['Línea', datos.linea],
      ['Monto', dinero(datos.monto)],
      ['Plazo', `${datos.plazo} meses`],
      ['Tasa nominal anual', `${datos.tasa.toLocaleString('es-EC')} %`],
      ['Tasa efectiva anual', `${datos.tasaEfectiva.toLocaleString('es-EC')} %`],
    ]), crearTablaAmortizacion(datos.tabla));
  }
  if (datos.tipo === 'comparacion') {
    const rejilla = crear('div', 'comparacion');
    datos.opciones.forEach((opcion) => {
      const columna = crear('div');
      columna.append(
        crear('h3', '', opcion.nombre),
        crear('strong', '', dinero(opcion.cuota)),
        crear('p', '', `${dinero(opcion.monto)} a ${opcion.plazo} meses`),
        crear('p', '', `Total: ${dinero(opcion.total)}`),
      );
      rejilla.append(columna);
    });
    tarjeta.append(rejilla);
  }
  if (datos.tipo === 'resultado') {
    tarjeta.classList.add(`resultado--${datos.resultado}`);
    const lista = crear('ul', 'tarjeta__lista');
    datos.factores.forEach((factor) => lista.append(crear('li', '', factor)));
    if (datos.condicionado) lista.append(crear('li', '', 'Calculado solo con los datos que declaraste.'));
    tarjeta.append(
      crear('div', 'resultado__cabecera', `Precalificación: ${datos.etiqueta}`),
      crear('p', 'resultado__motivo', datos.motivo),
      lista,
      crear('p', 'resultado__nota', datos.nota),
    );
  }
  return tarjeta;
}
