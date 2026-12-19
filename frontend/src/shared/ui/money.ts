/** "1.500,50" / "1500.5" / "1500" → 1500.5; geçersizse null. En fazla 2 ondalık. */
export function parseMoney(input: string): number | null {
  let s = input.replace(/\s|₺/g, '')
  if (!s) return null
  if (s.includes(',')) s = s.replace(/\./g, '').replace(',', '.')
  if (!/^\d+(\.\d{1,2})?$/.test(s)) return null
  const n = Number(s)
  return Number.isFinite(n) && n > 0 ? n : null
}

const pad = (n: number) => String(n).padStart(2, '0')
export const isoDate = (y: number, m: number, d: number) => `${y}-${pad(m)}-${pad(d)}`

/** Bir sonraki ay (aidat için varsayılan dönem). */
export function nextPeriod(): { year: number; month: number } {
  const n = new Date()
  const d = new Date(n.getFullYear(), n.getMonth() + 1, 1)
  return { year: d.getFullYear(), month: d.getMonth() + 1 }
}
