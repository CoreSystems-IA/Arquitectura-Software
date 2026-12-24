# Tokens de diseño de July

**ID:** UXI-04 · **Versión:** 1.0 · **Fecha:** 2026-12-24 · **Estado:** Borrador, con el verde por confirmar  
**Historia:** [SCRUM-88](https://coresystems-ia.atlassian.net/browse/SCRUM-88) · **Deriva de:** INF-04, INF-03, SAD-05 (sección 3), PRO-01

Son los colores, letras, tamaños y espacios de July en un solo archivo. El widget (React) y el panel (Angular) los importan, así se ven como una sola marca y un color se cambia una vez.

| Archivo | Qué es |
|---|---|
| `tokens.json` | La fuente. Es el único que se edita |
| `tokens.css` | Variables CSS generadas desde la fuente |
| `generar-tokens.mjs` | Genera el CSS y comprueba el contraste. No tiene dependencias |

## Cómo cambiar un color

```bash
node Documentacion/Complementarios/ux-ui/tokens/generar-tokens.mjs
```

1. Edita `tokens.json`.
2. Corre el comando: escribe `tokens.css` y revisa cada par de colores.
3. Copia el valor en `prototipo/css/estilos.css`. El comando avisa si no coincide.

Con `--revisar` solo comprueba. Termina con error si un par no cumple o si algo no está al día.

## Cómo los usa Frontend

**Widget en React, con Shadow DOM.** El selector `:host` hace que las variables lleguen dentro del componente:

```ts
import tokens from './tokens.css?inline';

const estilos = document.createElement('style');
estilos.textContent = tokens;
shadowRoot.append(estilos);
```

**Panel en Angular.** Se importa una vez en los estilos globales:

```css
@import './tokens.css';

.boton { background: var(--july-color-azul); min-height: var(--july-control-alto-minimo); }
```

Los tamaños van en `rem` para respetar la letra grande del navegador. Un `rem` depende del sitio donde se incrusta el widget. Si la página de la cooperativa cambia el tamaño de letra de `html`, Frontend debe probarlo ahí.

Cuando se abra la etapa de interfaz de SAD-07, esta carpeta se mueve a `src/UIs/`. Hasta entonces, los tokens son documentación.

## Qué color usar

| Token | Para qué | No usar para |
|---|---|---|
| `azul` | Acción principal, enlaces, mensajes del prospecto | |
| `azul-oscuro` | Títulos y cabecera del panel comercial | |
| `verde` | Confirmar, dato verificado, resultado favorable | Decir que un crédito está aprobado |
| `alerta` | Error, plazo vencido, falla del CRM | El resultado «no apto», que va en `neutro` |
| `neutro` | Resultado «no apto», prioridad fría | |
| `linea` | Separadores decorativos | El borde de un campo |
| `borde-campo` | Borde de campos y listas desplegables | |

Ningún estado se comunica solo con color: siempre lleva texto.

## Contraste

Los 21 pares que se usan cumplen WCAG 2.2 AA: 4,5 a 1 en texto y 3 a 1 en bordes de campo. El más ajustado en texto es verde sobre verde claro, con 4,62.

Se corrigió un problema del prototipo: el borde de los campos usaba `linea`, con 1,34 a 1 sobre blanco. Ahora usa `borde-campo`, con 3,97 a 1.

## Estado de los criterios

| Criterio | Estado |
|---|---|
| Paleta de la cooperativa con contraste AA | Cumple el contraste; falta que la cooperativa confirme el verde, que no está en su sitio ni en su logo |
| Tokens exportables a React y Angular | Cumplido: variables CSS que leen los dos |
| Documentados en el repositorio | Cumplido |
