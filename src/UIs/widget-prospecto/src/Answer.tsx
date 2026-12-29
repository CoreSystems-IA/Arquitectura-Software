import {answer} from './answers'

export function Answer({text}:{text:string}) {
  const a=answer(text)
  if(a.kind==='text') return <p>{text}</p>
  return <div className="reply"><strong>{a.title}</strong>
    {a.kind==='card' && <div>{a.detail}</div>}
    {a.kind==='compare' && a.options.map(([key,amount,months,fee,total])=>
      <div className="offer" key={key}><b>Opción {key} · {months} meses</b>
        <div>Monto {amount}</div><div>Cuota {fee}</div><div>Total {total}</div></div>)}
    {a.kind==='table' && <>
      <details><summary>Ver tabla de amortización</summary>
        <div className="scrollTable" tabIndex={0} role="region" aria-label="Cuotas en USD">
          <table><caption>Valores en USD</caption>
            <thead><tr>{a.columns.map(c=><th scope="col" key={c}>{c}</th>)}</tr></thead>
            <tbody>{a.rows.map(([n,...cells])=><tr key={n}><th scope="row">{n}</th>
              {cells.map((c,i)=><td key={i}>{c}</td>)}</tr>)}</tbody>
          </table>
        </div>
      </details>
      {a.more && <small>Tabla parcial {a.more}</small>}
    </>}
  </div>
}
