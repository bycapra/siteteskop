import { isAxiosError } from 'axios'
import { api } from './client'
import { todayIso } from '../i18n/tr'

export { todayIso }

/** Bu yılın ilk günü (YYYY-MM-DD, site saatiyle); ekstre kısa yollarının varsayılan başlangıcı. */
export const yearStartIso = () => `${todayIso().slice(0, 4)}-01-01`

function fileNameFrom(header: string | undefined, fallback: string): string {
  if (!header) return fallback
  const star = /filename\*=UTF-8''([^;]+)/i.exec(header)
  if (star) return decodeURIComponent(star[1])
  const plain = /filename="?([^";]+)"?/i.exec(header)
  return plain ? plain[1] : fallback
}

/**
 * Dosyayı (token ve X-Site-Id ile) indirir ve tarayıcıya kaydettirir. Hata yanıtı blob olarak gelir; JSON'a çevrilip
 * yeniden fırlatılır ki getErrorMessage Türkçe mesajı gösterebilsin.
 */
export async function downloadFile(url: string, params: Record<string, string | undefined>): Promise<void> {
  try {
    const res = await api.get<Blob>(url, { params, responseType: 'blob' })
    const fallback = params.format === 'xlsx' ? 'rapor.xlsx' : 'rapor.pdf'
    const name = fileNameFrom(res.headers['content-disposition'] as string | undefined, fallback)
    const href = URL.createObjectURL(res.data)
    const a = document.createElement('a')
    a.href = href
    a.download = name
    document.body.appendChild(a)
    a.click()
    a.remove()
    setTimeout(() => URL.revokeObjectURL(href), 1000)
  } catch (err) {
    if (isAxiosError(err) && err.response?.data instanceof Blob) {
      try {
        err.response.data = JSON.parse(await err.response.data.text())
      } catch {
        // gövde JSON değil: olduğu gibi bırak
      }
    }
    throw err
  }
}
