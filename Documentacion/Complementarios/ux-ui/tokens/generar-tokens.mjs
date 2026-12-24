#!/usr/bin/env node
// Genera tokens.css desde tokens.json y comprueba el contraste y la copia del prototipo.
// Uso: node generar-tokens.mjs            escribe tokens.css
//      node generar-tokens.mjs --revisar  solo comprueba; falla si algo no coincide

import { readFileSync, writeFileSync } from 'node:fs';

const leer = (ruta) => readFileSync(new URL(ruta, import.meta.url), 'utf8');
const { color, ...otros } = JSON.parse(leer('tokens.json'));
const entradas = (grupo) => Object.entries(grupo).filter(([nombre]) => !nombre.startsWith('$'));
const valorCss = (valor) => (Array.isArray(valor) ? valor.map((v) => (v.includes(' ') ? `'${v}'` : v)).join(', ') : valor);

const lineas = [
  ...entradas(color).map(([nombre, { $value }]) => `  --july-color-${nombre}: ${$value};`),
  ...Object.entries(otros).flatMap(([grupo, tokens]) => entradas(tokens).map(([nombre, { $value }]) => `  --july-${grupo}-${nombre}: ${valorCss($value)};`)),
];
// :host los hace llegar al Shadow DOM del widget; :root, al panel.
const css = `/* Generado desde tokens.json con generar-tokens.mjs. No editar a mano. */\n:root, :host {\n${lineas.join('\n')}\n}\n`;

function luminancia(hex) {
  const [r, g, b] = [1, 3, 5].map((i) => parseInt(hex.slice(i, i + 2), 16) / 255).map((c) => (c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4));
  return 0.2126 * r + 0.7152 * g + 0.0722 * b;
}
function contraste(a, b) {
  const [claro, oscuro] = [luminancia(a), luminancia(b)].sort((x, y) => y - x);
  return (claro + 0.05) / (oscuro + 0.05);
}

// Pares que se usan de verdad: [primer plano, fondo, mínimo WCAG 2.2 AA]
const pares = [
  ['texto', 'blanco', 4.5], ['texto', 'fondo', 4.5], ['texto', 'azul-claro', 4.5], ['texto-suave', 'blanco', 4.5], ['texto-suave', 'fondo', 4.5], ['texto-suave', 'azul-claro', 4.5], ['texto-suave', 'neutro-claro', 4.5],
  ['azul', 'blanco', 4.5], ['azul', 'fondo', 4.5], ['azul', 'azul-claro', 4.5], ['azul-oscuro', 'blanco', 4.5], ['azul-oscuro', 'azul-claro', 4.5],
  ['verde', 'blanco', 4.5], ['verde', 'verde-claro', 4.5], ['blanco', 'verde-oscuro', 4.5], ['alerta', 'blanco', 4.5], ['alerta', 'alerta-claro', 4.5], ['neutro', 'blanco', 4.5], ['neutro', 'neutro-claro', 4.5],
  ['borde-campo', 'blanco', 3], ['borde-campo', 'fondo', 3],
];

let fallas = 0;
const revisar = (bien, texto) => { if (!bien) fallas += 1; console.log(`${bien ? 'ok   ' : 'FALLA'} ${texto}`); };
pares.forEach(([a, b, minimo]) => {
  const valor = contraste(color[a].$value, color[b].$value);
  revisar(valor >= minimo, `${a} sobre ${b}: ${valor.toFixed(2)} (mínimo ${minimo})`);
});

// El prototipo guarda su copia, porque su servidor no llega a esta carpeta.
const prototipo = leer('../../prototipo/css/estilos.css');
entradas(color).forEach(([nombre, { $value }]) => revisar(prototipo.includes(`--${nombre}: ${$value};`), `estilos.css del prototipo usa --${nombre}`));

if (process.argv.includes('--revisar')) revisar(leer('tokens.css') === css, 'tokens.css está al día');
else writeFileSync(new URL('tokens.css', import.meta.url), css);
process.exit(fallas ? 1 : 0);
