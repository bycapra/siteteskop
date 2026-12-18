import { z } from 'zod'

/** Telefon biçimi: (999) 999 99 99 — backend'deki PhoneRules ile aynı. */
export const PHONE_PATTERN = /^\(\d{3}\) \d{3} \d{2} \d{2}$/
export const PHONE_PLACEHOLDER = '(5xx) xxx xx xx'

/** Rakamları alır; başta yazılan ülke kodu (+90 / 0090) veya 0 atılır, en fazla 10 hane. */
export function phoneDigits(value: string): string {
  let d = value.replace(/\D/g, '')
  if (d.length > 10 && d.startsWith('0090')) d = d.slice(4)
  else if (d.length > 10 && d.startsWith('90')) d = d.slice(2)
  if (d.startsWith('0')) d = d.slice(1)
  return d.slice(0, 10)
}

/** Rakamları yazıldıkça (999) 999 99 99 maskesine yerleştirir. Sonda ayraç bırakmaz ki silme takılmasın. */
export function formatPhone(value: string): string {
  const d = phoneDigits(value)
  if (!d) return ''
  let out = `(${d.slice(0, 3)}`
  if (d.length > 3) out += `) ${d.slice(3, 6)}`
  if (d.length > 6) out += ` ${d.slice(6, 8)}`
  if (d.length > 8) out += ` ${d.slice(8, 10)}`
  return out
}

/** Listelerde gösterim: eski biçimsiz kayıtlar 10 haneliyse maskeyle, değilse olduğu gibi gösterilir. */
export function displayPhone(value: string | null | undefined): string {
  if (!value) return '—'
  return phoneDigits(value).length === 10 ? formatPhone(value) : value
}

/** İsteğe bağlı telefon alanı için zod şeması. */
export const phoneSchema = z.string().refine((v) => v === '' || PHONE_PATTERN.test(v), 'Telefon (999) 999 99 99 biçiminde olmalıdır.')
