import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import {
  Alert, Box, Button, Card, FormControlLabel, IconButton, Skeleton, Stack, Switch, Tooltip, Typography,
} from '@mui/material'
import CheckIcon from '@mui/icons-material/Check'
import NoteAddIcon from '@mui/icons-material/NoteAddOutlined'
import UndoIcon from '@mui/icons-material/Undo'
import TaskIcon from '@mui/icons-material/TaskAltOutlined'
import PhotoIcon from '@mui/icons-material/PhotoCameraOutlined'
import type { Occurrence, WorkTaskRecordKind } from '../../shared/api/types'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateWorkTasks } from '../../shared/api/invalidate'
import { useSite } from '../../shared/site/SiteContext'
import { EmptyState } from '../../shared/ui/EmptyState'
import { fmtDay } from '../../shared/i18n/tr'
import { OccurrenceChip } from './WorkTaskChips'
import { RecordDialog } from './RecordDialog'
import { markOccurrence, undoRecord, useCanMark, useWorkTasksToday } from './queries'

const OPEN = ['Pending', 'Missed', 'Overdue']

function Row({ o, today, busy, onAction }: {
  o: Occurrence; today: string; busy: boolean
  onAction: (o: Occurrence, action: 'done' | 'note' | 'skip' | 'undo') => void
}) {
  const nav = useNavigate()
  const { canManage } = useSite()
  const canMark = useCanMark()
  const open = OPEN.includes(o.status)
  const when = o.status === 'Overdue' || o.status === 'Missed' || o.date !== today ? fmtDay(o.date) : 'Bugün'
  return (
    <Stack direction={{ xs: 'column', sm: 'row' }} spacing={1.5}
      sx={{ px: 2, py: 1.5, alignItems: { sm: 'center' }, borderBottom: 1, borderColor: 'divider', opacity: open ? 1 : 0.8 }}>
      <Box sx={{ flex: 1, minWidth: 0, cursor: 'pointer' }} onClick={() => nav(`/gorevler/${o.taskId}`)}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 0.75 }}>
          <OccurrenceChip status={o.status} daysOverdue={o.daysOverdue} />
          <Typography sx={{ fontWeight: 700 }}>{o.title}</Typography>
          {o.location && <Typography color="text.secondary">({o.location})</Typography>}
        </Stack>
        <Typography variant="body2" color="text.secondary" sx={{ mt: 0.25 }}>
          {when} · {o.assigneeName ?? 'atanmamış'}
          {o.record && ` · ${o.record.byName}`}
          {o.record?.note && ` · “${o.record.note}”`}
          {!!o.record?.attachments.length && <> · <PhotoIcon sx={{ fontSize: 14, verticalAlign: 'middle' }} /> {o.record.attachments.length}</>}
        </Typography>
      </Box>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
        {open && canMark && (
          <>
            <Button variant="contained" size="small" startIcon={<CheckIcon />} disabled={busy} onClick={() => onAction(o, 'done')}>Yapıldı</Button>
            <Tooltip title="Not / fotoğrafla işaretle">
              <IconButton size="small" onClick={() => onAction(o, 'note')} aria-label="Not ya da fotoğrafla işaretle"><NoteAddIcon /></IconButton>
            </Tooltip>
          </>
        )}
        {open && canManage && (
          <Button size="small" color="inherit" onClick={() => onAction(o, 'skip')}>{o.kind === 'OneOff' ? 'İptal et' : 'Atla'}</Button>
        )}
        {o.record && o.canUndo && (
          <Button size="small" startIcon={<UndoIcon />} disabled={busy} onClick={() => onAction(o, 'undo')}>Geri al</Button>
        )}
      </Stack>
    </Stack>
  )
}

/** Bugün: bugünün işleri, son 7 günün kaçırılanları, gecikmişler, yaklaşan tek seferlikler. */
export function TodayTab() {
  const qc = useQueryClient()
  const { role } = useSite()
  const [mine, setMine] = useState(role === 'Staff')
  const today = useWorkTasksToday(mine)
  const [dialog, setDialog] = useState<{ o: Occurrence; kind: WorkTaskRecordKind } | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [info, setInfo] = useState<string | null>(null)
  const [busyKey, setBusyKey] = useState<string | null>(null)

  const onAction = async (o: Occurrence, action: 'done' | 'note' | 'skip' | 'undo') => {
    setError(null)
    setInfo(null)
    if (action === 'note') return setDialog({ o, kind: 'Done' })
    if (action === 'skip') return setDialog({ o, kind: 'Skipped' })
    const key = `${o.taskId}-${o.date}`
    if (busyKey === key) return
    setBusyKey(key)
    try {
      if (action === 'done') await markOccurrence(o.taskId, { date: o.date, kind: 'Done' })
      else if (o.record) await undoRecord(o.taskId, o.record.id)
    } catch (e) {
      // Başka biri (ya da başka cihaz) az önce işaretlediyse hata değil: liste yenilenince kaydı görünür.
      if (action === 'done' && isAxiosError(e) && e.response?.status === 409) setInfo(getErrorMessage(e))
      else setError(getErrorMessage(e))
    } finally {
      await invalidateWorkTasks(qc)
      setBusyKey(null)
    }
  }

  const items = today.data?.items ?? []
  return (
    <>
      <Stack direction="row" sx={{ mb: 2, alignItems: 'center', justifyContent: 'space-between', flexWrap: 'wrap', gap: 1 }}>
        <Typography variant="h6">{today.data ? fmtDay(today.data.date) : 'Bugün'}</Typography>
        <FormControlLabel control={<Switch checked={mine} onChange={(e) => setMine(e.target.checked)} />} label="Yalnız benimkiler" />
      </Stack>
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      {info && <Alert severity="info" sx={{ mb: 2 }} onClose={() => setInfo(null)}>{info}</Alert>}
      <Card>
        {today.isLoading ? <Skeleton variant="rounded" height={160} /> : items.length === 0 ? (
          <EmptyState icon={<TaskIcon />} title="Bugün iş yok" text={mine ? 'Size ya da herkese açık bekleyen iş görünmüyor.' : 'Bekleyen, kaçırılan ya da gecikmiş iş yok.'} />
        ) : items.map((o) => <Row key={`${o.taskId}-${o.date}`} o={o} today={today.data!.date} busy={busyKey === `${o.taskId}-${o.date}`} onAction={onAction} />)}
      </Card>
      <RecordDialog occurrence={dialog?.o ?? null} kind={dialog?.kind ?? 'Done'} onClose={() => setDialog(null)} />
    </>
  )
}
