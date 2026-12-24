// Piezas que comparten el panel del cliente y el comercial.

function boton(texto, clase, alPulsar) {
  const nodo = crear('button', clase, texto);
  nodo.type = 'button';
  nodo.addEventListener('click', alPulsar);
  return nodo;
}

function enlace(url, texto = url) {
  const nodo = crear('a', '', texto);
  nodo.href = url;
  nodo.target = '_blank';
  nodo.rel = 'noopener';
  return nodo;
}

function conTexto(nodo, texto) {
  texto.split(/(https:\/\/\S+)/).forEach((parte, i) => {
    if (i % 2) nodo.append(enlace(parte));
    else conNegritas(nodo, parte);
  });
  return nodo;
}

// `propio`: quién mira. Sus mensajes van a la derecha.
function crearBurbuja(mensaje, propio, nombreAsesor) {
  const clase = mensaje.emisor === propio ? 'prospecto' : { JULY: 'july', ASESOR: 'asesor', PROSPECTO: 'july' }[mensaje.emisor];
  const burbuja = crear('div', `burbuja burbuja--${clase}`);
  if (mensaje.emisor !== propio) burbuja.append(crear('span', 'burbuja__etiqueta', { JULY: 'July', ASESOR: nombreAsesor, PROSPECTO: 'Cliente' }[mensaje.emisor]));
  return conTexto(burbuja, mensaje.contenido);
}

function crearTabla({ cabecera, filas }, titulo) {
  const marco = crear('div', 'tabla-marco');
  marco.tabIndex = 0;
  marco.setAttribute('role', 'region');
  marco.setAttribute('aria-label', titulo);
  const tabla = crear('table', 'tabla');
  const encabezado = crear('tr');
  cabecera.forEach((texto) => {
    const celda = crear(texto ? 'th' : 'td', '', texto);
    if (texto) celda.scope = 'col';
    encabezado.append(celda);
  });
  const thead = crear('thead');
  thead.append(encabezado);
  const tbody = crear('tbody');
  filas.forEach(([primera, ...resto]) => {
    const fila = crear('tr');
    const rotulo = crear('th', '', primera);
    rotulo.scope = 'row';
    fila.append(rotulo, ...resto.map((valor) => crear('td', '', valor)));
    tbody.append(fila);
  });
  tabla.append(thead, tbody);
  marco.append(tabla);
  return marco;
}

function crearLista(elementos) {
  const lista = crear('ul', 'lista');
  lista.append(...elementos.map((elemento) => crear('li', '', elemento)));
  return lista;
}

function crearDatos(filas) {
  const lista = crear('dl', 'datos');
  filas.forEach(([clave, valor, marca]) => {
    const fila = crear('div');
    const celda = crear('dd', '', valor);
    if (marca) celda.append(' ', marca);
    fila.append(crear('dt', '', clave), celda);
    lista.append(fila);
  });
  return lista;
}

function condicionesDeLinea(linea) {
  return [
    ['Tasa anual', `${linea.tasa.toLocaleString('es-EC')} %`],
    ['Monto', `de ${dinero(linea.montoMinimo)} a ${dinero(linea.montoMaximo)}`],
    ['Plazo', `hasta ${Math.max(...linea.plazos)} meses`],
    ...(linea.porConfirmar ? [['Por confirmar', `${linea.porConfirmar} (valores de referencia)`]] : []),
  ];
}

// Catálogo del informe. `accion(texto)` devuelve el botón de cada producto, en una lista.
function crearCatalogo(accion) {
  const ficha = (nombre, resumen, contenido) => {
    const detalle = crear('details', 'producto');
    const titulo = crear('summary');
    titulo.append(crear('span', 'producto__nombre', nombre), crear('span', 'producto__resumen', resumen));
    const cuerpo = crear('div', 'producto__cuerpo');
    cuerpo.append(...contenido);
    detalle.append(titulo, cuerpo);
    return detalle;
  };

  const creditos = crear('section', 'bloque');
  creditos.append(crear('h2', '', 'Créditos'), crear('p', 'nota', 'Para socios, sujetos a evaluación crediticia.'));
  DATOS.lineas.forEach((linea) => creditos.append(ficha(linea.nombre, linea.descripcion, [
    crearDatos(condicionesDeLinea(linea)), crear('h3', '', 'Qué debes llevar'), crearLista([...linea.requisitos, ...DATOS.requisitosAfiliacion]),
    crear('p', 'nota', `También necesitas una ${CONDICION_BURO.toLowerCase()}. Si presentas garante, entrega los mismos documentos.`),
    ...accion(`Me interesa: ${linea.nombre}`),
  ])));

  const otros = crear('section', 'bloque');
  otros.append(crear('h2', '', 'Cuentas, ahorro, seguros y servicios'));
  DATOS.productos.forEach((producto) => {
    const contenido = producto.secciones.flatMap(({ titulo, filas, lista, tabla }) => [
      ...(titulo ? [crear('h3', '', titulo)] : []),
      ...(filas ? [crearDatos(filas)] : []), ...(lista ? [crearLista(lista)] : []), ...(tabla ? [crearTabla(tabla, `${producto.nombre}: ${titulo}`)] : []),
    ]);
    if (producto.nota) contenido.push(crear('p', 'nota', producto.nota));
    if (producto.enlace) contenido.push(enlace(producto.enlace, 'Ver en la página de la cooperativa'));
    otros.append(ficha(producto.nombre, producto.resumen, [...contenido, ...accion(producto.nombre)]));
  });
  return [creditos, otros];
}

function crearAgencias() {
  const contenedor = crear('div');
  const buscador = crear('label', 'buscador', 'Busca por ciudad, agencia o calle');
  const entrada = crear('input');
  entrada.type = 'search';
  buscador.append(entrada);
  const lista = crear('ul', 'agencias');
  const vacio = crear('p', 'nota', 'Ninguna agencia coincide. Prueba con el nombre de la ciudad.');
  const pintar = () => {
    const buscado = normalizar(entrada.value);
    const halladas = DATOS.agencias.filter(({ nombre, ciudad, direccion }) => normalizar(`${nombre} ${ciudad} ${direccion}`).includes(buscado));
    vacio.hidden = halladas.length > 0;
    lista.replaceChildren(...halladas.map((agencia) => {
      const fila = crear('li');
      const lugar = crear('div');
      lugar.append(crear('h3', '', agencia.nombre), crear('p', '', `${agencia.direccion}, ${agencia.ciudad}`));
      if (agencia.telefono) lugar.append(crear('p', '', `Teléfono: ${agencia.telefono}`));
      const detalle = crear('div');
      detalle.append(...agencia.horario.map((texto) => crear('p', '', texto)));
      fila.append(lugar, detalle);
      return fila;
    }));
  };
  entrada.addEventListener('input', pintar);
  pintar();
  contenedor.append(buscador, vacio, lista);
  return contenedor;
}

// Navegación por secciones: `alCambiar(nombre)` se llama con la sección que queda a la vista.
function conectarPestanas(alCambiar = () => {}) {
  const pestanas = [...document.querySelectorAll('[role="tab"]')];
  const visibles = () => pestanas.filter((pestana) => pestana.offsetParent !== null);
  const activar = (nombre) => {
    pestanas.forEach((pestana) => {
      const activa = pestana.id === `tab-${nombre}`;
      pestana.setAttribute('aria-selected', String(activa));
      pestana.tabIndex = activa ? 0 : -1;
      document.getElementById(pestana.getAttribute('aria-controls')).hidden = !activa;
    });
    document.body.dataset.seccion = nombre;
    alCambiar(nombre);
  };
  pestanas.forEach((pestana) => {
    pestana.addEventListener('click', () => activar(pestana.id.replace('tab-', '')));
    pestana.addEventListener('keydown', (evento) => {
      const paso = { ArrowRight: 1, ArrowLeft: -1 }[evento.key];
      if (!paso) return;
      const lista = visibles();
      const siguiente = lista[(lista.indexOf(pestana) + paso + lista.length) % lista.length];
      siguiente.focus();
      siguiente.click();
    });
  });
  return activar;
}
