import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { useSite } from '../../shared/site/SiteContext'
import type {
  PagedResult, WorkTask, WorkTaskAssignee, WorkTaskDetail, WorkTaskHistory, WorkTaskRecord, WorkTaskRecordKind,
  WorkTaskSummary, WorkTaskToday,
} from '../../shared/api/types'

export const BASE = '/api/work-tasks'

/** Görev işaretleyebilir mi: site yöneticisi, görevli, sistem yöneticisi (muhasebeci yalnızca görür). */
export function useCanMark() {
  const { canManage, role } = useSite()
  return canManage || role === 'Staff'
}

export function useWorkTaskSummary() {
  const { activeSite, isStaff } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'summary'],
    queryFn: async () => (await api.get<WorkTaskSummary>(`${BASE}/summary`)).data,
    enabled: !!activeSite && isStaff,
    refetchInterval: 120_000,
  })
}

export function useWorkTasksToday(mine: boolean) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'today', mine],
    queryFn: async () => (await api.get<WorkTaskToday>(`${BASE}/today`, { params: { mine } })).data,
    enabled: !!activeSite,
  })
}

export function useWorkTasks(params: { search?: string; active?: boolean; page: number; pageSize: number }) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'list', params],
    queryFn: async () => (await api.get<PagedResult<WorkTask>>(BASE, { params })).data,
    enabled: !!activeSite,
  })
}

export function useWorkTaskHistory(params: { from: string; to: string; taskId?: string; userId?: string; status?: string; page: number; pageSize: number }) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'history', params],
    queryFn: async () => (await api.get<WorkTaskHistory>(`${BASE}/history`, { params })).data,
    enabled: !!activeSite && !!params.from && !!params.to,
  })
}

export function useWorkTask(id: string | undefined) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<WorkTaskDetail>(`${BASE}/${id}`)).data,
    enabled: !!activeSite && !!id,
  })
}

export function useWorkTaskAssignees(enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['workTasks', activeSite?.id, 'assignees'],
    queryFn: async () => (await api.get<WorkTaskAssignee[]>(`${BASE}/assignees`)).data,
    enabled: enabled && !!activeSite,
  })
}

/** Kayıt oluşturur; dosyalar varsa kayıttan sonra tek tek yüklenir (nginx sınırı istek başına). */
export async function markOccurrence(taskId: string, body: { date?: string; kind: WorkTaskRecordKind; note?: string }, files: File[] = []) {
  const rec = (await api.post<WorkTaskRecord>(`${BASE}/${taskId}/records`, body)).data
  for (const f of files) {
    const form = new FormData()
    form.append('files', f)
    await api.post(`${BASE}/${taskId}/records/${rec.id}/attachments`, form)
  }
  return rec
}

export async function undoRecord(taskId: string, recordId: string) {
  await api.delete(`${BASE}/${taskId}/records/${recordId}`)
}

/** Eki indirip tarayıcıya kaydettirir. */
export async function downloadRecordAttachment(taskId: string, recordId: string, attachmentId: string, fileName: string) {
  const blob = (await api.get<Blob>(`${BASE}/${taskId}/records/${recordId}/attachments/${attachmentId}`, { responseType: 'blob' })).data
  const url = URL.createObjectURL(blob)
  const a = document.createElement('a')
  a.href = url
  a.download = fileName
  document.body.appendChild(a)
  a.click()
  a.remove()
  setTimeout(() => URL.revokeObjectURL(url), 10_000)
}
