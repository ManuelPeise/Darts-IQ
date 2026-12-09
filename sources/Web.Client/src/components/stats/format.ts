export const fmt1 = (v: number | null | undefined) =>
  v === null || v === undefined ? '–' : v.toLocaleString('de-DE', { minimumFractionDigits: 1, maximumFractionDigits: 1 })

export const fmtInt = (v: number | null | undefined) => (v === null || v === undefined ? '–' : v.toLocaleString('de-DE'))

export const fmtPct = (v: number | null | undefined) =>
  v === null || v === undefined ? '–' : `${v.toLocaleString('de-DE', { maximumFractionDigits: 1 })} %`
