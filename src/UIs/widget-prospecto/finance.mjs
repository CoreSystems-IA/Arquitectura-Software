import { randomUUID } from 'node:crypto'
// Ejemplo sintético exclusivo del servidor de desarrollo. Importes en centavos.
export function scenarios({monto, plazo, linea}) {
  if (!Number.isInteger(plazo) || plazo<1 || plazo>60 || !Number.isFinite(monto) || monto<1) throw Error()
  return [plazo, plazo<=48 ? plazo+12 : plazo-12].map(months=>{
    const tasa = 0.12
    const rate = tasa/12
    let balance = Math.round(monto*100)
    const payment = Math.round(balance*rate/(1-(1+rate)**(-months)))
    let total = 0
    const amortizacion = Array.from({length:months},(_,i)=>{
      const interest = Math.round(balance*rate)
      const principal = i===months-1 ? balance : Math.min(payment-interest,balance)
      balance -= principal
      total += interest+principal
      return {numero:i+1,cuota:(interest+principal)/100,capital:principal/100,interes:interest/100,saldo:balance/100}
    })
    return {idSimulacion:randomUUID(),linea,monto,plazo:months,tasa,cuotaMensual:payment/100,
      totalPagar:total/100,intereses:(total-Math.round(monto*100))/100,amortizacion}
  })
}
