// Formatos emitidos por FlujoDosSimulacion de MS-02. Nunca recalcular cifras.
export function answer(text:string) {
  const [title,header,...lines]=text.split(/\r?\n/)
  if(title==='Compáralas:' && lines.length===1) {
    const options=[header,...lines].map(s=>s.match(/^Opción ([AB]): (\d+\.\d{2} USD) a (\d+) meses, cuota (\d+\.\d{2} USD), total (\d+\.\d{2} USD)$/))
    if(options[0]?.[1]==='A' && options[1]?.[1]==='B')
      return {kind:'compare',title,options:options.map(m=>m!.slice(1))} as const
  }
  const term=title.match(/^Tu cuota mensual sería de .+ a (\d+) meses, .+ anual\)\.$/)
  if(term && header==='Cuota | valor | capital | interés | saldo') {
    const more=lines.at(-1)?.match(/^… y faltan (\d+) cuotas\.$/)
    if(more) lines.pop()
    const rows=lines.map(l=>l.split(' | '))
    if(rows.length && rows.length+Number(more?.[1]??0)===Number(term[1]) &&
      rows.every(([n,...cells],i)=>n===String(i+1) && cells.length===4 && cells.every(c=>/^\d+\.\d{2}$/.test(c))))
      return {kind:'table',title,columns:header.split(' | '),rows,more:more?.[0]} as const
  }
  if(title.startsWith('Resultado preliminar y no vinculante: ') || title==='Revisa que todo esté bien:' ||
     title==='Costo total del crédito:' || title.startsWith('Tu cita quedó') || title==='Esto es lo que debes preparar:')
    return {kind:'card',title,detail:[header,...lines].join('\n')} as const
  return {kind:'text',text} as const
}

export function mask(text:string) {
  return text.replace(/[^\s@]+@[^\s@]+|\d(?:[ -]*\d){9,}/g,'••••')
}
