import { isAxiosError } from 'axios'

interface Problem { title?: string; detail?: string; errors?: Record<string, string[] | string> }

/** Backend (RFC 7807) hata gövdesinden kullanıcıya gösterilecek Türkçe mesajı çıkarır. */
export function getErrorMessage(err: unknown): string {
  if (isAxiosError<Problem>(err)) {
    if (!err.response) return 'Sunucuya ulaşılamadı. Bağlantınızı kontrol edin.'
    const p = err.response.data
    if (p?.errors) {
      const first = Object.values(p.errors)[0]
      const msg = Array.isArray(first) ? first[0] : first
      if (msg) return msg
    }
    if (p?.detail) return p.detail
    if (err.response.status === 403) return 'Bu işlem için yetkiniz yok.'
    if (err.response.status === 429) return 'Çok fazla deneme yaptınız. Biraz bekleyip tekrar deneyin.'
    if (p?.title) return p.title
  }
  return 'Beklenmeyen bir hata oluştu.'
}

/** Doğrulama hatalarını alan adı -> mesaj olarak döner (alan adları camelCase). */
export function getFieldErrors(err: unknown): Record<string, string> {
  const out: Record<string, string> = {}
  if (isAxiosError<Problem>(err) && err.response?.data?.errors) {
    for (const [k, v] of Object.entries(err.response.data.errors)) {
      const msg = Array.isArray(v) ? v[0] : v
      if (msg) out[k.charAt(0).toLowerCase() + k.slice(1)] = msg
    }
  }
  return out
}
