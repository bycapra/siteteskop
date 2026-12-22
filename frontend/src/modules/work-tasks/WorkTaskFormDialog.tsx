import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import {
  Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Stack, TextField, ToggleButton, ToggleButtonGroup, Typography,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateWorkTasks } from '../../shared/api/invalidate'
import type { ScheduleFrequency, WorkTask, WorkTaskInput, WorkTaskKind } from '../../shared/api/types'
import { frequencyLabels, roleLabels, todayIso, weekdayShort, workTaskKindLabels, workTaskKinds } from '../../shared/i18n/tr'
import { BASE, useWorkTaskAssignees } from './queries'

const DAYS = [1, 2, 3, 4, 5, 6, 7]

function initial(t: WorkTask | null): WorkTaskInput {
  return {
    title: t?.title ?? '', description: t?.description ?? null, location: t?.location ?? null, kind: t?.kind ?? 'Calendar',
    frequency: t?.schedule.frequency ?? 'Weekly', weekdays: t?.schedule.weekdays ?? [1], monthDay: t?.schedule.monthDay ?? 1,
    intervalDays: t?.schedule.intervalDays ?? 7, dueDate: t?.schedule.dueDate ?? todayIso(), startDate: null,
    endDate: t?.endDate ?? null, assigneeUserId: t?.schedule.assigneeUserId ?? null,
  }
}

/** Yeni görev / düzenleme. Kural ya da atanan değişikliği bugünden geçerli olur; geçmiş korunur. */
export function WorkTaskFormDialog({ open, task, onClose }: { open: boolean; task: WorkTask | null; onClose: () => void }) {
  const qc = useQueryClient()
  const assignees = useWorkTaskAssignees(open)
  const [v, setV] = useState<WorkTaskInput>(() => initial(task))
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const set = <K extends keyof WorkTaskInput>(k: K, value: WorkTaskInput[K]) => setV((s) => ({ ...s, [k]: value }))

  const save = async () => {
    setBusy(true)
    setError(null)
    const body: WorkTaskInput = {
      ...v,
      description: v.description?.trim() || null,
      location: v.location?.trim() || null,
      startDate: task ? null : v.startDate || null,
      endDate: v.kind === 'OneOff' ? null : v.endDate || null,
    }
    try {
      if (task) await api.put(`${BASE}/${task.id}`, body)
      else await api.post(BASE, body)
      invalidateWorkTasks(qc)
      onClose()
    } catch (e) {
      setError(getErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open={open} onClose={onClose} fullWidth maxWidth="sm">
      <DialogTitle>{task ? 'Görevi düzenle' : 'Yeni görev'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          {error && <Alert severity="error">{error}</Alert>}
          {task && <Alert severity="info">Kural ya da atanan değişikliği bugünden itibaren geçerli olur; geçmiş kayıtlar değişmez.</Alert>}
          <TextField label="Başlık" value={v.title} onChange={(e) => set('title', e.target.value)} required autoFocus
            slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField label="Yer (isteğe bağlı)" value={v.location ?? ''} onChange={(e) => set('location', e.target.value)}
            placeholder="ör. A Blok merdivenleri" slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField label="Açıklama (isteğe bağlı)" value={v.description ?? ''} onChange={(e) => set('description', e.target.value)}
            multiline minRows={2} slotProps={{ htmlInput: { maxLength: 2000 } }} />
          <TextField select label="Tür" value={v.kind} onChange={(e) => set('kind', e.target.value as WorkTaskKind)}
            disabled={!!task?.hasRecords} helperText={task?.hasRecords ? 'Kaydı olan görevin türü değiştirilemez.' : undefined}>
            {workTaskKinds.map((k) => <MenuItem key={k} value={k}>{workTaskKindLabels[k]}</MenuItem>)}
          </TextField>

          {v.kind === 'Calendar' && (
            <>
              <TextField select label="Tekrar" value={v.frequency ?? 'Weekly'} onChange={(e) => set('frequency', e.target.value as ScheduleFrequency)}>
                {(Object.keys(frequencyLabels) as ScheduleFrequency[]).map((f) => <MenuItem key={f} value={f}>{frequencyLabels[f]}</MenuItem>)}
              </TextField>
              {v.frequency === 'Weekly' && (
                <ToggleButtonGroup value={v.weekdays ?? []} onChange={(_, days: number[]) => set('weekdays', [...days].sort((a, b) => a - b))} size="small"
                  aria-label="Haftanın günleri" sx={{ flexWrap: 'wrap' }}>
                  {DAYS.map((d) => <ToggleButton key={d} value={d} sx={{ px: 1.75 }}>{weekdayShort[d]}</ToggleButton>)}
                </ToggleButtonGroup>
              )}
              {v.frequency === 'Monthly' && (
                <TextField type="number" label="Ayın günü" value={v.monthDay ?? ''} onChange={(e) => set('monthDay', Number(e.target.value) || null)}
                  helperText="Ayda o gün yoksa (ör. 31) ayın son günü." slotProps={{ htmlInput: { min: 1, max: 31 } }} />
              )}
            </>
          )}
          {v.kind === 'Interval' && (
            <TextField type="number" label="Kaç günde bir" value={v.intervalDays ?? ''} onChange={(e) => set('intervalDays', Number(e.target.value) || null)}
              helperText="Sıradaki iş, son yapıldığı günden bu kadar gün sonra." slotProps={{ htmlInput: { min: 1, max: 365 } }} />
          )}
          {v.kind === 'OneOff' && (
            <TextField type="date" label="Son gün" value={v.dueDate ?? ''} onChange={(e) => set('dueDate', e.target.value || null)}
              slotProps={{ inputLabel: { shrink: true } }} />
          )}

          {v.kind !== 'OneOff' && (
            <Stack direction="row" spacing={2}>
              {!task && (
                <TextField type="date" label="Başlangıç" value={v.startDate ?? todayIso()} onChange={(e) => set('startDate', e.target.value || null)}
                  slotProps={{ inputLabel: { shrink: true }, htmlInput: { min: todayIso() } }} fullWidth />
              )}
              <TextField type="date" label="Bitiş (isteğe bağlı)" value={v.endDate ?? ''} onChange={(e) => set('endDate', e.target.value || null)}
                slotProps={{ inputLabel: { shrink: true } }} fullWidth />
            </Stack>
          )}

          <TextField select label="Atanan (isteğe bağlı)" value={v.assigneeUserId ?? ''} onChange={(e) => set('assigneeUserId', e.target.value || null)}>
            <MenuItem value=""><Typography color="text.secondary">Atanmamış (herkes görür)</Typography></MenuItem>
            {(assignees.data ?? []).map((a) => <MenuItem key={a.userId} value={a.userId}>{a.fullName} · {roleLabels[a.role]}</MenuItem>)}
          </TextField>
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={onClose}>Vazgeç</Button>
        <Button variant="contained" onClick={save} disabled={busy}>Kaydet</Button>
      </DialogActions>
    </Dialog>
  )
}
