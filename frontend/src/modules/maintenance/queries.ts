import { useQuery, type QueryClient } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { useSite } from '../../shared/site/SiteContext'
import type {
  MaintenanceAssignee, MaintenanceCategory, MaintenancePriority, MaintenanceReporter, MaintenanceStatus, MaintenanceSummary, MaintenanceUnitOption,
} from '../../shared/api/types'

const BASE = '/api/maintenance-requests'

/** Talep listesi, ayrıntı, sayılar ve kategorileri yeniler. */
export const invalidateMaintenance = (qc: QueryClient) => qc.invalidateQueries({ queryKey: ['maintenance'] })

/** Görülebilen taleplerin durum sayıları (menü rozeti, genel bakış). */
export function useMaintenanceSummary() {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['maintenance', activeSite?.id, 'summary'],
    queryFn: async () => (await api.get<MaintenanceSummary>(`${BASE}/summary`)).data,
    enabled: !!activeSite,
    refetchInterval: 120_000,
  })
}

/** Kategoriler (yönetim kadrosuna pasifler dahil). */
export function useMaintenanceCategories(enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['maintenance', activeSite?.id, 'categories'],
    queryFn: async () => (await api.get<MaintenanceCategory[]>('/api/maintenance-categories')).data,
    enabled: enabled && !!activeSite,
  })
}

/** Talep açılabilecek bölümler (sakine yalnızca oturduğu bölümler). */
export function useMaintenanceUnits(enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['maintenance', activeSite?.id, 'unit-options'],
    queryFn: async () => (await api.get<MaintenanceUnitOption[]>(`${BASE}/unit-options`)).data,
    enabled: enabled && !!activeSite,
  })
}

/** Adına talep açılabilecek sakinler (yönetim kadrosu). */
export function useMaintenanceReporters(enabled = true) {
  const { activeSite, isStaff } = useSite()
  return useQuery({
    queryKey: ['maintenance', activeSite?.id, 'reporters'],
    queryFn: async () => (await api.get<MaintenanceReporter[]>(`${BASE}/reporters`)).data,
    enabled: enabled && !!activeSite && isStaff,
  })
}

/** Talep atanabilecek personel. */
export function useMaintenanceAssignees(enabled = true) {
  const { activeSite, isStaff } = useSite()
  return useQuery({
    queryKey: ['maintenance', activeSite?.id, 'assignees'],
    queryFn: async () => (await api.get<MaintenanceAssignee[]>(`${BASE}/assignees`)).data,
    enabled: enabled && !!activeSite && isStaff,
  })
}

/** Eki yetkili istekle alır. */
export async function fetchAttachment(requestId: string, attachmentId: string) {
  return (await api.get<Blob>(`${BASE}/${requestId}/attachments/${attachmentId}`, { responseType: 'blob' })).data
}

/** Eki indirip tarayıcıya kaydettirir. */
export async function downloadAttachment(requestId: string, attachmentId: string, fileName: string) {
  const url = URL.createObjectURL(await fetchAttachment(requestId, attachmentId))
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}

/** Tek dosyayı yükler (nginx sınırı nedeniyle istek başına bir dosya). */
export async function uploadAttachment(requestId: string, file: File, eventId?: string) {
  const form = new FormData()
  form.append('files', file)
  if (eventId) form.append('eventId', eventId)
  await api.post(`${BASE}/${requestId}/attachments`, form)
}

export const MAX_FILES = 10
export const MAX_FILE_BYTES = 10 * 1024 * 1024
export const ALLOWED_EXTENSIONS = '.jpg,.jpeg,.png,.webp,.gif,.pdf,.txt,.doc,.docx,.xls,.xlsx,.ppt,.pptx'

/** Bölüm "A Blok / 12" ya da "Ortak alan" (+ yer bilgisi). */
export const placeText = (unit: { blockName: string; number: string } | null, location: string | null) => {
  const base = unit ? `${unit.blockName} / ${unit.number}` : 'Ortak alan'
  return location ? `${base} · ${location}` : base
}

/** Etkin talepler (Açık, İşlemde, Çözüldü). */
export const isActiveStatus = (s: MaintenanceStatus) => s === 'Open' || s === 'InProgress' || s === 'Resolved'

/** Kart kenarındaki öncelik rengi. */
export const priorityAccent: Record<MaintenancePriority, string> = { Low: 'transparent', Normal: 'transparent', High: '#F59E0B', Urgent: '#DC2626' }
