#!/usr/bin/env node
// Comprueba los datos del informe, las respuestas de July y la conexión entre los dos paneles. Uso: node paneles/pruebas/pruebas.js

const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');

const raiz = path.join(__dirname, '..', '..');
['js/pasos', 'js/datos', 'js/dominio', 'js/sistemas', 'js/july', 'paneles/js/datos-cooperativa', 'paneles/js/almacen'].forEach((archivo) => {
  vm.runInThisContext(fs.readFileSync(path.join(raiz, `${archivo}.js`), 'utf8'), { filename: `${archivo}.js` });
});
const { DATOS, crearSemillas, reproducir, visiblesPara, asesorDe, plazoVencido, embudo, grupoDe, retiroConsentimiento, LineaCredito, PlantillaMensaje, cedulaTieneFormatoValido } = vm.runInThisContext(
  '({ DATOS, crearSemillas, reproducir, visiblesPara, asesorDe, plazoVencido, embudo, grupoDe, retiroConsentimiento, LineaCredito, PlantillaMensaje, cedulaTieneFormatoValido })',
);

let fallas = 0;
function prueba(nombre, cuerpo) {
  const errores = [];
  const consola = console.error;
  console.error = (...partes) => errores.push(partes.join(' '));
  try {
    cuerpo();
    assert.deepEqual(errores, []);
    console.log(`  ok    ${nombre}`);
  } catch (error) {
    fallas += 1;
    console.log(`  FALLA ${nombre}\n        ${error.message}`);
  } finally {
    console.error = consola;
  }
}

const AHORA = Date.now();
const demo = () => reproducir(crearSemillas(AHORA));
const resumen = ({ sesiones }) => JSON.stringify([...sesiones].map(([id, { july, conversacion }]) => [
  id, july.fase, july.etapa, july.lead && [july.lead.numeroSeguimiento, july.lead.estado, july.lead.prioridad, july.lead.asesor && july.lead.asesor.nombre],
  july.cita && july.cita.fechaHora, conversacion.historial.map((mensaje) => mensaje.contenido),
]));

// Conversación nueva por la web, con los eventos separados un segundo.
function conversar(eventos, escenario = { canal: 'WEB', campana: '' }) {
  const guardada = { id: 'prueba', inicio: AHORA, escenario, eventos: eventos.map((evento, i) => ({ t: AHORA + (i + 1) * 1000, ...(typeof evento === 'string' ? { escribir: evento } : evento) })) };
  return reproducir([guardada]).sesiones.get('prueba');
}
const ultimo = (sesion) => sesion.conversacion.historial.at(-1).contenido;

console.log('\nDatos del informe');
prueba('21 agencias, 8 productos y 4 líneas con las tasas del informe', () => {
  assert.equal(DATOS.agencias.length, 21);
  assert.equal(DATOS.productos.length, 8);
  const linea = (codigo) => DATOS.lineas.find((l) => l.codigo === codigo);
  assert.deepEqual([linea('CONSUMO').tasa, linea('CONSUMO').montoMaximo, Math.max(...linea('CONSUMO').plazos)], [14.5, 150000, 120]);
  assert.deepEqual([linea('MICRO').tasa, linea('MICRO').montoMaximo], [16.5, 80000]);
  assert.equal(Math.max(...linea('EMERGENTE').plazos), 6);
});
prueba('No hay correos ni celulares del personal', () => {
  const texto = fs.readFileSync(path.join(raiz, 'paneles/js/datos-cooperativa.js'), 'utf8');
  assert.ok(!/@lorente/.test(texto));
  assert.deepEqual(texto.match(/\b09\d{8}\b/g), null);
});
prueba('Cada agencia se puede elegir por su nombre', () => {
  const previos = ['Quiero un microcrédito', 'Acepto', 'Sí, es esa', 'Iniciar mi solicitud', '2000 a 24 meses para insumos', 'Ana Mora Paz', '1111111116', 'ana@ejemplo.test', '0990000099', '1500', 'Costurera', 'Todo está correcto', 'Simular mi crédito', 'Ver el costo total', 'Seguir con esta simulación', 'Precalificarme', 'Agendar una cita'];
  DATOS.agencias.forEach(({ codigo, nombre }) => {
    const sesion = conversar([...previos, nombre, { opcion: 0 }]);
    assert.equal(sesion.july.cita && sesion.july.cita.agencia, codigo, nombre);
  });
});

console.log('\nPreguntas al chat');
[
  ['Cuentas de ahorro', /Cuenta Cliente: se abre con 1,00 USD/], ['¿Qué requisitos piden para abrir una cuenta?', /Cuenta Cliente/],
  ['¿Cómo abro una cuenta para mi hijo menor?', /cédula del menor/], ['Ahorros programados', /Gold: apertura 200,00 USD/], ['ahorro navideño', /Navideño/],
  ['Seguros', /tres seguros/], ['¿Cuánto cuesta el seguro médico?', /1,25 USD al mes/], ['¿Cómo saco una cita con el dentista?', /02 382 7358/],
  ['seguro de vida', /3\.500,00 USD/], ['seguro exequial', /6,00 USD al año/], ['Inversiones a plazo fijo', /30 días/], ['Agencias y horarios', /21 agencias/],
  ['¿Atienden el domingo?', /21 agencias/], ['¿Dónde queda la agencia de Quito?', /Ejido[\s\S]*Quito Sur/], ['horario en Piñas', /Juan José Loaiza/],
  ['agencia de Santo Domingo', /Pallatanga/], ['Olvidé mi contraseña de la Coop Virtual', /en persona, en cualquier agencia/], ['¿Cómo hacerme socio?', /30,00 USD/],
  ['¿Qué documentos piden y necesito garante?', /700 puntos/], ['¿Qué tasas tienen?', /14,5 %/], ['¿Me pueden visitar a domicilio?', /asesor de negocios te visita/],
].forEach(([pregunta, espera]) => prueba(pregunta, () => assert.match(ultimo(conversar(['Hola', 'Acepto', pregunta])), espera)));
prueba('La pregunta escrita antes del aviso se responde al aceptarlo', () => assert.match(ultimo(conversar(['¿Dónde queda la agencia de Machachi?', 'Acepto'])), /Amazonas/));
prueba('Cada línea se reconoce por su nombre', () => DATOS.lineas.forEach(({ nombre, codigo }) => {
  assert.equal(conversar([`Me interesa: ${nombre}`, 'Acepto']).july.lineaDetectada.codigo, codigo);
}));

console.log('\nConexión entre paneles');
prueba('Las conversaciones de demostración llegan al estado esperado', () => {
  const { sesiones } = demo();
  const estado = (id) => { const { july } = sesiones.get(`demo-${id}`); return [july.fase, july.lead && july.lead.prioridad]; };
  assert.deepEqual(estado('jorge'), ['CERRADO', 'CALIENTE']);
  assert.deepEqual(estado('teresa'), ['SIN_RESPUESTA', 'FRIO']);
  assert.deepEqual(estado('pedro'), ['ASIGNADO', 'TIBIO']);
  assert.deepEqual(estado('maria'), ['CITA_CONFIRMADA', 'CALIENTE']);
  assert.deepEqual(estado('carmen'), ['GESTION', 'CALIENTE']);
  assert.deepEqual(estado('rosa'), ['ASIGNADO', 'CALIENTE']);
  assert.deepEqual(estado('lucia'), ['DERIVACION_PENDIENTE', null]);
  assert.deepEqual(estado('esteban'), [null, null]);
  assert.ok(plazoVencido(sesiones.get('demo-pedro'), AHORA));
  assert.ok(!plazoVencido(sesiones.get('demo-rosa'), AHORA));
  assert.equal(sesiones.get('demo-carmen').july.lead.idCRM, null);
});
prueba('Las cédulas de demostración son válidas para el formato', () => {
  demo().sesiones.forEach(({ prospecto }) => assert.ok(!prospecto.cedula || cedulaTieneFormatoValido(prospecto.cedula)));
});
prueba('Repetir lo guardado da el mismo resultado en las dos páginas', () => assert.equal(resumen(demo()), resumen(demo())));
prueba('El asesor ve solo lo suyo y el jefe comercial, todo', () => {
  const { sesiones } = demo();
  assert.equal(visiblesPara('JEFE_COMERCIAL', sesiones).length, sesiones.size);
  DATOS.asesores.forEach(({ nombre }) => visiblesPara(nombre, sesiones).forEach(([, sesion]) => assert.equal(asesorDe(sesion).nombre, nombre)));
  assert.ok(visiblesPara('Sofía Ledesma', sesiones).length > 0);
});
prueba('El seguimiento anota cada cambio del caso una vez y en orden', () => {
  const { sesiones } = demo();
  const textos = (id) => sesiones.get(`demo-${id}`).hitos.map(({ texto }) => texto);
  const jorge = textos('jorge');
  assert.equal(new Set(jorge).size, jorge.length);
  assert.match(jorge[0], /^Empezó a conversar/);
  assert.equal(jorge.at(-1), 'Caso cerrado: desembolsado');
  assert.ok(jorge.indexOf('Completó su solicitud') < jorge.indexOf('El asesor aceptó el lead'));
  assert.ok(textos('teresa').includes('La persona no respondió los recordatorios'));
  assert.match(textos('lucia').at(-1), /^Pidió un asesor: se avisó a /);
  sesiones.forEach(({ hitos }) => assert.deepEqual(hitos.map(({ t }) => t), hitos.map(({ t }) => t).sort((a, b) => a - b)));
});
prueba('El embudo nunca crece de una etapa a la siguiente', () => {
  const valores = embudo(visiblesPara('JEFE_COMERCIAL', demo().sesiones)).map(([, valor]) => valor);
  assert.deepEqual(valores, [...valores].sort((a, b) => b - a));
  assert.equal(valores.at(-1), 1);
});
prueba('Reasignar cambia de asesor y reintentar el CRM lo registra', () => {
  const guardadas = crearSemillas(AHORA);
  const antes = asesorDe(reproducir(guardadas).sesiones.get('demo-pedro')).nombre;
  guardadas.find(({ id }) => id === 'demo-pedro').eventos.push({ t: AHORA, accion: 'VENCER_ATENCION' });
  guardadas.find(({ id }) => id === 'demo-carmen').eventos.push({ t: AHORA, reintentarCRM: true });
  const { sesiones } = reproducir(guardadas);
  assert.notEqual(asesorDe(sesiones.get('demo-pedro')).nombre, antes);
  assert.ok(sesiones.get('demo-carmen').july.lead.idCRM);
});
prueba('Una acción fuera de fase se ignora y el asesor no escribe sin haber tomado el caso', () => {
  const sesion = conversar(['Hola', { accion: 'ACEPTAR_LEAD' }, { responder: 'Hola' }]);
  assert.ok(!sesion.conversacion.historial.some((mensaje) => mensaje.emisor === 'ASESOR'));
});
prueba('Al pedir un asesor, July dice quién es y el caso aparece en su panel', () => {
  const pedido = ['Hola', 'Acepto', 'Quiero hablar con un asesor'];
  const sesion = conversar(pedido);
  const { nombre } = asesorDe(sesion);
  assert.ok(ultimo(sesion).includes(nombre));
  assert.ok(ultimo(conversar([...pedido, '¿Siguen ahí?'])).includes(nombre));
  assert.equal(visiblesPara(nombre, new Map([['prueba', sesion]])).length, 1);
  assert.equal(conversar([...pedido, { accion: 'ACEPTAR_DERIVACION' }]).conversacion.asesorAsignado.nombre, nombre);
});
prueba('Retirar el consentimiento cierra el caso para el panel comercial', () => {
  const guardadas = crearSemillas(AHORA);
  guardadas.find(({ id }) => id === 'demo-maria').eventos.push({ t: AHORA, escribir: 'Retiro mi consentimiento' });
  const sesion = reproducir(guardadas).sesiones.get('demo-maria');
  assert.ok(retiroConsentimiento(sesion));
  assert.equal(grupoDe(sesion), 'Cerrados');
});

console.log(fallas ? `\n${fallas} prueba(s) fallaron.\n` : '\nTodas las pruebas pasaron.\n');
process.exit(fallas ? 1 : 0);
