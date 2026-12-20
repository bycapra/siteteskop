import { useQuery, type QueryClient } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { useSite } from '../../shared/site/SiteContext'
import type { BlockRef } from '../../shared/api/types'

/** Duyuru listesi, detay ve okunmamış sayısını yeniler. */
export const invalidateAnnouncements = (qc: QueryClient) => qc.invalidateQueries({ queryKey: ['announcements'] })

/** Menü rozeti için okunmamış (yayındaki) duyuru sayısı. */
export function useUnreadAnnouncements() {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['announcements', activeSite?.id, 'unread-count'],
    queryFn: async () => (await api.get<{ count: number }>('/api/announcements/unread-count')).data.count,
    enabled: !!activeSite,
    refetchInterval: 120_000,
  })
}

/** Eki yetkili istekle indirir ve tarayıcıya kaydettirir. */
export async function downloadAttachment(announcementId: string, attachmentId: string, fileName: string) {
  const res = await api.get<Blob>(`/api/announcements/${announcementId}/attachments/${attachmentId}`, { responseType: 'blob' })
  const url = URL.createObjectURL(res.data)
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}

/** Yerel saat <-> ISO ("datetime-local" alanı için). */
export const toLocalInput = (iso: string | null) => {
  if (!iso) return ''
  const d = new Date(iso)
  const p = (n: number) => String(n).padStart(2, '0')
  return `${d.getFullYear()}-${p(d.getMonth() + 1)}-${p(d.getDate())}T${p(d.getHours())}:${p(d.getMinutes())}`
}
export const fromLocalInput = (v: string) => (v ? new Date(v).toISOString() : null)

export const ALLOWED_EXTENSIONS = '.pdf,.jpg,.jpeg,.png,.webp,.gif,.txt,.doc,.docx,.xls,.xlsx,.ppt,.pptx'
export const MAX_FILES = 5
export const MAX_FILE_BYTES = 10 * 1024 * 1024

/** "Tüm site" ya da hedef blok adları. */
export const audienceText = (blocks: BlockRef[]) => (blocks.length ? blocks.map((b) => b.name).join(', ') : 'Tüm site')
