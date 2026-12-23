// Karıştırılan karakterler yok (0/O, 1/l/I): şifre çoğu zaman telefonda okunarak ya da elle yazılarak iletilir.
const LOWER = 'abcdefghijkmnpqrstuvwxyz'
const UPPER = 'ABCDEFGHJKLMNPQRSTUVWXYZ'
const DIGIT = '23456789'
const LENGTH = 12

/** 0 ≤ n < max, sapmasız: 256'nın katına sığmayan baytlar atılır. */
function randomInt(max: number): number {
  const limit = 256 - (256 % max)
  const byte = new Uint8Array(1)
  do crypto.getRandomValues(byte)
  while (byte[0] >= limit)
  return byte[0] % max
}

/** Rastgele 12 karakter; şifre kuralını (rakam + küçük harf) her zaman sağlar. */
export function generatePassword(): string {
  const all = LOWER + UPPER + DIGIT
  for (;;) {
    const password = Array.from({ length: LENGTH }, () => all[randomInt(all.length)]).join('')
    if (/[a-z]/.test(password) && /[A-Z]/.test(password) && /\d/.test(password)) return password
  }
}
