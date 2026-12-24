// Datos de PRO-02: reemplazan a los de ../js/datos.js con lo que dice el «Informe Call Center: productos y servicios»
// que entregó la cooperativa. Lo que el informe no trae queda marcado como REFERENCIAL.
// El informe incluye correos y celulares del personal: no se copian aquí por ser datos personales.

const WEB = 'https://www.lorente.fin.ec';

const REQUISITOS_CREDITO = [
  'Copia de cédula a color',
  'Copia de cédula a color de tu cónyuge, si estás casado o en unión libre',
  'Copia de la matrícula del vehículo, si tienes',
  'Planilla de agua, luz o teléfono de los últimos 3 meses',
  'Rol de pagos de los 3 últimos meses o certificado de ingresos',
];

const CONDICION_BURO = 'Calificación crediticia mayor a 700 puntos';

// `clave`: palabras con las que July reconoce la pregunta. `enChat: false`: la sección solo se ve en Productos.
const PRODUCTOS = [
  {
    id: 'cuentas',
    nombre: 'Cuentas de ahorro',
    clave: 'cuenta cuentas ahorro abrir apertura aperturar cliente socio requisitos',
    resumen: 'Hay dos cuentas, según lo que necesites.',
    secciones: [
      { filas: [
        ['Cuenta Cliente', 'se abre con 1,00 USD e incluye ahorro programado y seguro médico'],
        ['Cuenta Socio', 'se abre con 30,00 USD en certificados de aportación y suma seguro de vida, seguro exequial y acceso a créditos'],
      ] },
      { titulo: 'Compáralas', enChat: false, tabla: {
        cabecera: ['', 'Cuenta Cliente', 'Cuenta Socio'],
        filas: [
          ['Valor de apertura', '1,00 USD', '30,00 USD'],
          ['Concepto', 'Apertura de cuenta', 'Certificado de aportación'],
          ['Ahorros programados', 'Sí', 'Sí'],
          ['Seguro médico', 'Sí', 'Sí'],
          ['Seguro de vida', 'No', 'Sí'],
          ['Seguro exequial', 'No', 'Sí'],
          ['Créditos', 'No', 'Sí, sujeto a evaluación'],
        ],
      } },
      { titulo: 'Qué debes llevar', lista: ['Copia de cédula a color', 'Planilla de agua, luz o teléfono de los últimos 3 meses'] },
      { titulo: 'Si la cuenta es para un menor de edad', enChat: false, lista: [
        'Copia a color de la cédula del menor', 'Copia a color de la cédula del padre o la madre',
        'Planilla de agua, luz o teléfono de los últimos 3 meses', 'El representante legal hace el trámite en persona',
      ] },
    ],
    nota: 'Los 30,00 USD de la Cuenta Socio no son de libre uso: quedan como certificados de aportación mientras la cuenta esté activa. Si la cierras, se devuelven a partir del tercer mes.',
  },
  {
    id: 'ahorros',
    nombre: 'Ahorros programados',
    clave: 'ahorro ahorros programado programados infantil escolar navideno gold ejecutivo futuro ahorrar',
    resumen: 'Ahorras un valor fijo cada mes y, al terminar el plazo, el dinero pasa solo a tu cuenta. Gana intereses según la modalidad.',
    secciones: [
      { titulo: 'Modalidades', tabla: {
        cabecera: ['Ahorro', 'Apertura', 'Cada mes', 'Mínimo'],
        filas: [
          ['Programado', '10,00 USD', '10,00 USD', '6 meses'],
          ['Infantil', '5,00 USD', '2,00 USD', '6 meses'],
          ['Escolar', '20,00 USD', '10,00 USD', '6 meses'],
          ['Navideño', '20,00 USD', '10,00 USD', '6 meses'],
          ['Gold', '200,00 USD', '50,00 USD', '12 meses'],
          ['Ejecutivo', '50,00 USD', '35,00 USD', '12 meses'],
          ['Futuro', '50,00 USD', '35,00 USD', '12 meses'],
        ],
      } },
    ],
    nota: 'No puedes retirar el dinero antes del plazo. Lo activas en línea desde la Coop Virtual.',
    enlace: `${WEB}/ahorro-programado/`,
  },
  {
    id: 'seguro-medico',
    nombre: 'Seguro médico y dental',
    clave: 'seguro seguros medico medica medicos dental dentista odontologia ginecologia pediatria traumatologia cita citas turno consulta doctor salud',
    resumen: 'Lo brinda PROASSIS LIFE y lo puedes tener con la Cuenta Cliente o la Cuenta Socio.',
    secciones: [
      { titulo: 'Cuánto cuesta', filas: [
        ['Individual', '1,25 USD al mes o 15,00 USD al año'],
        ['Familiar', '2,25 USD al mes o 27,00 USD al año, con cónyuge e hijos de hasta 23 años'],
      ] },
      { titulo: 'Qué incluye', filas: [
        ['Medicina general, ginecología, pediatría y traumatología', '4 consultas al mes de cada una'],
        ['Odontología', '2 atenciones al mes'],
      ] },
      { titulo: 'Para pedir una cita', filas: [
        ['Call center', '02 382 7358'], ['Celular', '099 338 5793'],
        ['Centro médico en Loja', 'Bolívar entre Mercadillo y Lourdes'],
      ] },
    ],
    nota: 'En las demás ciudades te atienden los centros médicos con convenio.',
  },
  {
    id: 'seguro-vida',
    nombre: 'Seguro de vida',
    clave: 'seguro seguros vida fallecimiento muerte',
    resumen: 'Es exclusivo para socios, hasta los 75 años.',
    secciones: [
      { filas: [
        ['Costo', '0,94 USD al mes más impuestos'],
        ['Fallecimiento por cualquier causa', 'cobertura de 3.500,00 USD'],
        ['Servicio de sepelio', 'cobertura de 250,00 USD'],
      ] },
    ],
    nota: 'No cubre enfermedades diagnosticadas antes de tomar el seguro ni el suicidio.',
  },
  {
    id: 'seguro-exequial',
    nombre: 'Seguro exequial',
    clave: 'seguro seguros exequial funerario funeral velacion sepelio cremacion entierro',
    resumen: 'Es exclusivo para socios. Cubre el servicio funerario completo y los trámites legales.',
    secciones: [
      { filas: [
        ['Costo', '6,00 USD al año'],
        ['Servicio de sepelio', 'cobertura de 500,00 USD'],
        ['Hasta los 69 años y 11 meses', '100 % de cobertura'],
        ['De 70 a 74 años y 11 meses', '50 % de cobertura'],
        ['Edad máxima para ingresar', '70 años'],
      ] },
      { titulo: 'Qué incluye', enChat: false, lista: [
        'Trámites legales para la inhumación o cremación', 'Traslado a la sala de velación y al cementerio, en cualquier cantón o ciudad',
        'Tanatopraxia y cofre metálico de corte lineal', 'Sala de velación hasta por 24 horas, o servicio a domicilio',
        'Tres arreglos florales y libro de asistencia', 'Servicio religioso según el culto de la familia',
      ] },
    ],
    nota: 'No cubre enfermedades diagnosticadas antes de tomar el seguro ni el suicidio.',
  },
  {
    id: 'inversiones',
    nombre: 'Inversiones a plazo fijo (DPF)',
    clave: 'inversion inversiones invertir dpf plazo fijo deposito depositos poliza ganancias',
    resumen: 'Dejas tu dinero por un tiempo definido y ganas intereses según el monto y el plazo.',
    secciones: [
      { filas: [
        ['Monto mínimo', '100,00 USD, en DPF Clásico o DPF en Línea'],
        ['Plazo mínimo', '30 días'],
        ['Pago de intereses', 'cada mes o al final, según el producto'],
        ['Beneficio', 'puedes usarla como respaldo de un crédito'],
      ] },
    ],
    nota: 'La tasa vigente te la confirma un asesor.',
    enlace: `${WEB}/inversiones/`,
  },
  {
    id: 'coop-virtual',
    nombre: 'Coop Virtual PJL',
    clave: 'coop virtual aplicacion app linea internet transferencia transferencias transferir saldo movimientos qr deuna recarga recargas',
    resumen: 'Manejas tu cuenta desde el celular o la computadora, sin costo por transacción.',
    secciones: [
      { lista: [
        'Consultar saldo, movimientos y certificado de cuenta', 'Transferir a la cooperativa y a otras entidades',
        'Pagar con QR Cash-Cash y deuna!', 'Pagar servicios, tarjetas de crédito y recargas',
        'Invertir en línea y ver tu calificación crediticia',
      ] },
    ],
    nota: 'Nunca compartas tu contraseña ni tus códigos. La cooperativa no te los pide por chat.',
    enlace: 'https://bancavirtual.lorente.fin.ec/#/',
  },
  {
    id: 'recaudacion',
    nombre: 'Recaudación en campo',
    clave: 'recaudacion campo visita visitan visitar domicilio',
    resumen: 'Un asesor de negocios te visita en tu casa, local o trabajo para que no tengas que ir a la agencia.',
    secciones: [
      { lista: ['Cobro de tus ahorros programados', 'Pagos o abonos a tu crédito', 'Asesoría para abrir cuentas y conocer los productos'] },
    ],
  },
];

const L_V = (desde, hasta) => `Lunes a viernes: ${desde} a ${hasta}`;

// `codigo` no puede ser parte del nombre de otra agencia anterior.
const AGENCIAS = [
  { codigo: 'MATRIZ', nombre: 'Matriz', ciudad: 'Loja', direccion: 'Mercadillo 162-18 y Olmedo', horario: [L_V('08h30', '18h00'), 'Sábado: 08h30 a 12h30'], telefono: '(07) 258 8389 / 257 1135 / 258 8606' },
  { codigo: 'LOJA CENTRO', nombre: 'Agencia Centro', ciudad: 'Loja', direccion: '18 de Noviembre e Imbabura', horario: [L_V('08h00', '17h30'), 'Sábado: 08h30 a 12h30'], telefono: '(07) 257 1157 / 257 1151' },
  { codigo: 'LOJA', nombre: 'Agencia Loja', ciudad: 'Loja', direccion: 'Av. Gran Colombia y Ancón', horario: [L_V('07h30', '16h30'), 'Sábado y domingo: 08h30 a 12h30'], telefono: '(07) 257 9414' },
  { codigo: 'CATAMAYO', nombre: 'Agencia Catamayo', ciudad: 'Catamayo', direccion: 'Av. Catamayo entre Isidro Ayora y Bolívar', horario: [L_V('08h00', '17h30'), 'Sábado y domingo: 08h30 a 12h30'], telefono: '(07) 267 6363 / 267 6592' },
  { codigo: 'GONZANAMÁ', nombre: 'Agencia Gonzanamá', ciudad: 'Gonzanamá', direccion: 'Sucre entre Quito y Loja', horario: [L_V('08h00', '17h30'), 'Domingo: 08h30 a 12h30'], telefono: '(07) 266 4587' },
  { codigo: 'CARIAMANGA', nombre: 'Agencia Cariamanga', ciudad: 'Cariamanga', direccion: 'Velasco Ibarra y 18 de Noviembre', horario: [L_V('08h00', '17h00'), 'Sábado y domingo: 08h30 a 13h00'], telefono: '(07) 268 8320 / 268 9429' },
  { codigo: 'AMALUZA', nombre: 'Agencia Amaluza', ciudad: 'Amaluza', direccion: 'Francisca Chigua y Manuel Rojas', horario: [L_V('07h30', '17h00'), 'Sábado y domingo: 07h30 a 12h30'], telefono: '(07) 265 3106' },
  { codigo: 'CELICA', nombre: 'Agencia Celica', ciudad: 'Celica', direccion: 'García Moreno entre 10 de Agosto y Carlos Bustamante', horario: [L_V('08h00', '17h00'), 'Domingo: 08h30 a 12h30'], telefono: '(07) 265 7222 / 265 7392' },
  { codigo: 'YANTZAZA', nombre: 'Agencia Yantzaza', ciudad: 'Yantzaza', direccion: 'Jorge Mosquera y 12 de Febrero', horario: [L_V('08h30', '18h00'), 'Domingo: 08h30 a 12h30'], telefono: '(07) 230 0799 / 230 0897' },
  { codigo: 'PANGUI', nombre: 'Agencia El Pangui', ciudad: 'El Pangui', direccion: 'Luis Imaicela entre Quito y Cordillera del Cóndor', horario: [L_V('08h30', '18h00'), 'Domingo: 08h30 a 12h30'], telefono: '(07) 231 0171 / 231 0172' },
  { codigo: 'PIÑAS', nombre: 'Agencia Piñas', ciudad: 'Piñas', direccion: 'Juan José Loaiza entre García Moreno y Juan León Mera', horario: [L_V('08h00', '17h00'), 'Sábado: 08h30 a 12h30'], telefono: '(07) 297 5500 / 297 5501' },
  { codigo: 'SANTO DOMINGO', nombre: 'Agencia Santo Domingo', ciudad: 'Santo Domingo', direccion: 'Av. Quito entre Río Mulaute y Calle Pallatanga', horario: [L_V('08h00', '17h00')], telefono: '275 9301 / 275 6148' },
  { codigo: 'EJIDO', nombre: 'Agencia Quito El Ejido', ciudad: 'Quito', direccion: '10 de Agosto N21-171 y San Gregorio, sector El Ejido', horario: [L_V('08h30', '17h00')], telefono: '(02) 256 1970 / 256 1971' },
  { codigo: 'QUITO SUR', nombre: 'Agencia Quito Sur', ciudad: 'Quito', direccion: 'Av. Mariscal Sucre y Ajaví', horario: [L_V('08h30', '17h00'), 'Sábado: 09h00 a 13h00'], telefono: '(02) 263 8222 / 284 1434' },
  { codigo: 'MACHACHI', nombre: 'Agencia Machachi', ciudad: 'Machachi', direccion: 'Av. Amazonas y Manuel Germán', horario: [L_V('08h00', '17h00'), 'Sábado: 08h00 a 13h00'], telefono: '(02) 231 0522' },
  { codigo: 'RIOBAMBA', nombre: 'Agencia Riobamba', ciudad: 'Riobamba', direccion: 'Av. Isabel de Godín y Francia', horario: [L_V('08h30', '17h50')], telefono: null },
  { codigo: 'LICTO', nombre: 'Agencia Licto', ciudad: 'Licto', direccion: 'Av. Riobamba y Ecuador', horario: [L_V('08h00', '17h00'), 'Domingo: 08h00 a 13h00'], telefono: null },
  { codigo: 'CEBADAS', nombre: 'Agencia Cebadas', ciudad: 'Cebadas', direccion: 'Av. Justo Elías Ortiz y Calderón', horario: [L_V('08h00', '17h00'), 'Domingo: 08h00 a 13h00'], telefono: null },
  { codigo: 'CALIFORNIA', nombre: 'Agencia Guayaquil California', ciudad: 'Guayaquil', direccion: 'Centro Comercial California, sector bancario Peca', horario: [L_V('08h30', '17h00'), 'Sábado: 08h30 a 12h30'], telefono: null },
  { codigo: 'GUAYAQUIL CENTRO', nombre: 'Agencia Guayaquil Centro', ciudad: 'Guayaquil', direccion: 'Alfredo Baquerizo Moreno entre Francisco P. Icaza y 9 de Octubre', horario: [L_V('08h30', '17h00'), 'Sábado: 08h30 a 12h30'], telefono: null },
  { codigo: 'CARMEN', nombre: 'Agencia El Carmen', ciudad: 'El Carmen', direccion: 'Av. Chone y Abdón Calderón', horario: [L_V('08h00', '16h30'), 'Sábado: 09h00 a 13h00'], telefono: '(05) 266 2559 / 266 2588' },
];

const LINEAS = [
  {
    codigo: 'CONSUMO',
    nombre: 'Crédito de consumo',
    descripcion: 'Cubre necesidades personales o familiares. Es para personas con ingresos fijos mensuales.',
    tasa: 14.5,
    plazos: [12, 24, 36, 48, 60, 72, 84, 96, 108, 120],
    montoMinimo: 100,
    montoMaximo: 150000,
    palabrasClave: ['consumo', 'comprar', 'electrodomestico', 'viaje', 'estudios', 'sueldo', 'empleado', 'empleada', 'gastos personales'],
    requisitos: REQUISITOS_CREDITO,
  },
  {
    codigo: 'MICRO',
    nombre: 'Microcrédito',
    descripcion: 'Financia tu negocio o actividad productiva: mercadería, materia prima, insumos, maquinaria o vehículos de trabajo.',
    tasa: 16.5,
    plazos: [6, 12, 18, 24, 36], // REFERENCIAL: el informe no da el plazo del microcrédito.
    montoMinimo: 100,
    montoMaximo: 80000,
    palabrasClave: ['microcredito', 'mi negocio', 'un negocio', 'mercaderia', 'emprendimiento', 'mi tienda', 'mi local', 'insumos', 'materia prima', 'maquinaria', 'capital de trabajo', 'microempresa', 'vehiculo de trabajo'],
    requisitos: REQUISITOS_CREDITO,
    porConfirmar: 'plazos',
  },
  {
    codigo: 'DPF',
    nombre: 'Crédito garantizado con DPF',
    descripcion: 'Se respalda con la inversión a plazo fijo que ya tienes en la cooperativa. La tasa y los montos son de referencia: te los confirma un asesor.',
    tasa: 12, // REFERENCIAL, igual que plazos y montos.
    plazos: [6, 12, 24, 36],
    montoMinimo: 100,
    montoMaximo: 50000,
    palabrasClave: ['garantizado', 'credito con dpf', 'respaldo de mi inversion'],
    requisitos: [...REQUISITOS_CREDITO, 'Certificado de tu depósito a plazo fijo'],
    porConfirmar: 'tasa, montos y plazos',
  },
  {
    codigo: 'EMERGENTE',
    nombre: 'Crédito emergente',
    descripcion: 'Cubre una necesidad económica inmediata, con un plazo máximo de 6 meses. La tasa y los montos son de referencia: te los confirma un asesor.',
    tasa: 17, // REFERENCIAL, igual que los montos.
    plazos: [3, 4, 5, 6],
    montoMinimo: 100,
    montoMaximo: 3000,
    palabrasClave: ['emergente', 'emergencia', 'urgente', 'urgencia', 'imprevisto'],
    requisitos: REQUISITOS_CREDITO,
    porConfirmar: 'tasa y montos',
  },
];

function textoDeProducto(producto) {
  const partes = [producto.resumen];
  producto.secciones.filter((seccion) => seccion.enChat !== false).forEach(({ titulo, filas, lista, tabla }) => {
    const renglones = [];
    if (titulo) renglones.push(`**${titulo}**`);
    if (filas) renglones.push(...filas.map(([clave, valor]) => `• ${clave}: ${valor}`));
    if (lista) renglones.push(...lista.map((elemento) => `• ${elemento}`));
    if (tabla) {
      const [, ...columnas] = tabla.cabecera;
      renglones.push(...tabla.filas.map(([nombre, ...valores]) => `• ${nombre}: ${valores.map((valor, i) => `${columnas[i].toLowerCase()} ${valor}`).join(', ')}`));
    }
    partes.push(renglones.join('\n'));
  });
  if (producto.nota) partes.push(producto.nota);
  if (producto.enlace) partes.push(producto.enlace);
  return partes.join('\n\n');
}

const textoDeAgencia = (agencia) => [
  `**${agencia.nombre}**`, agencia.direccion, ...agencia.horario, ...(agencia.telefono ? [`Teléfono: ${agencia.telefono}`] : []),
].join('\n');

function preguntasFrecuentes() {
  const pregunta = (clave, texto) => ({ tipo: 'PREGUNTA_FRECUENTE', clave, texto });
  const porCiudad = Map.groupBy ? Map.groupBy(AGENCIAS, (agencia) => agencia.ciudad) : AGENCIAS.reduce((mapa, agencia) => (
    mapa.set(agencia.ciudad, [...(mapa.get(agencia.ciudad) || []), agencia])
  ), new Map());
  // «domingo» se omite: es también un día de atención. Las palabras cortas («el») coincidirían con cualquier frase.
  const claveDeCiudad = (ciudad) => normalizarClave(ciudad).split(' ').filter((palabra) => palabra.length > 3 && palabra !== 'domingo').join(' ');

  // Con el mismo puntaje gana la primera, así que lo general va antes que lo específico.
  return [
    pregunta('seguro seguros', 'Tenemos tres seguros:\n\n• **Médico y dental:** desde 1,25 USD al mes, para clientes y socios\n• **De vida:** 0,94 USD al mes más impuestos, solo para socios\n• **Exequial:** 6,00 USD al año, solo para socios\n\nPregúntame por el que te interese.'),
    ...PRODUCTOS.map((producto) => pregunta(producto.clave, textoDeProducto(producto))),
    pregunta('agencia agencias contacto direccion telefono horario horarios donde ubicados oficina oficinas atencion atienden abren sabado queda',
      `Tenemos ${AGENCIAS.length} agencias. La Matriz está en Mercadillo 162-18 y Olmedo, Loja, y atiende de lunes a viernes de 08h30 a 18h00 y los sábados de 08h30 a 12h30.\n\nDime tu ciudad y te doy la dirección y el horario: ${[...porCiudad.keys()].join(', ')}.`),
    ...[...porCiudad].map(([ciudad, agencias]) => pregunta(
      `agencia agencias direccion telefono horario horarios donde oficina atencion atienden abren queda ${claveDeCiudad(ciudad)}`,
      agencias.map(textoDeAgencia).join('\n\n'),
    )),
    pregunta('socio socia hacerme afiliar afiliarme afiliacion aportacion certificado certificados', 'Para ser socio abres una **Cuenta Socio** con 30,00 USD, que quedan como tus certificados de aportación. Lleva a cualquier agencia:\n\n• Copia de cédula a color\n• Planilla de agua, luz o teléfono de los últimos 3 meses\n\nComo socio accedes a créditos, seguro de vida y seguro exequial.'),
    pregunta('menor menores hijo hija nino nina abrir cuenta', 'Para abrir la cuenta de un menor de edad, el padre o la madre hace el trámite en persona con:\n\n• Copia a color de la cédula del menor\n• Copia a color de su propia cédula\n• Planilla de agua, luz o teléfono de los últimos 3 meses'),
    pregunta('coop virtual bloqueo bloqueada bloqueado desbloquear desbloqueo contrasena olvide clave usuario celular correo actualizar cambiar', 'Por seguridad, el desbloqueo de la Coop Virtual, el cambio de contraseña y la actualización de tu celular o correo se hacen **en persona, en cualquier agencia**. No se pueden gestionar por chat ni por el call center.'),
    pregunta('requisito requisitos documentos papeles garante buro calificacion puntaje', `Para un crédito necesitas la Cuenta Socio y estos documentos:\n\n${REQUISITOS_CREDITO.map((requisito) => `• ${requisito}`).join('\n')}\n\nTambién una ${CONDICION_BURO.toLowerCase()}. Si presentas garante, debe entregar lo mismo. Todo crédito está sujeto a evaluación.`),
    pregunta('cosede protegido protegidos seguridad seguro', 'Tus depósitos están protegidos por el Seguro de Depósitos (COSEDE), hasta el tope que fija la ley.'),
    pregunta('lineas productos creditos tasa tasas interes ofrecen catalogo', 'Tenemos cuatro líneas de crédito para socios:\n\n• **Consumo:** de 100 a 150.000 USD, al 14,5 % anual y hasta 120 meses\n• **Microcrédito:** de 100 a 80.000 USD, al 16,5 % anual\n• **Garantizado con DPF:** respaldado con tu inversión\n• **Emergente:** hasta 6 meses'),
  ];
}

function normalizarClave(texto) {
  return texto.toLowerCase().normalize('NFD').replace(/[\u0300-\u036f]/g, '');
}

Object.assign(DATOS, {
  version: '2026.12-informe-call-center',
  productos: PRODUCTOS,
  segundosRespuestaJuly: 1.8, // SIMULADO: promedio fijo, no se mide en las conversaciones.
  agencias: AGENCIAS,
  lineas: LINEAS,
  requisitosAfiliacion: ['Abrir tu Cuenta Socio: 30,00 USD en certificados de aportación'],
  temasFrecuentes: ['Cuentas de ahorro', 'Ahorros programados', 'Seguros', 'Inversiones a plazo fijo', 'Agencias y horarios'],
  // Personas ficticias. El informe no dice qué productos atiende cada oficial, así que todos atienden todas las líneas.
  asesores: [
    ['Sofía Ledesma', 'LOJA'], ['Andrés Quintero', 'MATRIZ'], ['Valeria Espejo', 'LOJA CENTRO'], ['Diego Ramón', 'CATAMAYO'],
    ['Paola Celi', 'CARIAMANGA'], ['Marco Salas', 'QUITO SUR'], ['Elena Viteri', 'GUAYAQUIL CENTRO'],
  ].map(([nombre, agencia]) => ({ nombre, agencia, productos: LINEAS.map((linea) => linea.codigo) })),
  plantillas: [...DATOS.plantillas.filter((plantilla) => plantilla.tipo !== 'PREGUNTA_FRECUENTE'), ...preguntasFrecuentes()],
});
