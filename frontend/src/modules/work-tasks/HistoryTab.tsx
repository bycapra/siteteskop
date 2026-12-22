import { useState } from 'react'
import { Box, Card, MenuItem, Pagination, Skeleton, Stack, TextField, Typography } from '@mui/material'
import HistoryIcon from '@mui/icons-material/HistoryOutlined'
import { EmptyState } from '../../shared/ui/EmptyState'
import { fmtDay, occurrenceStatusLabels, occurrenceStatuses, todayIso } from '../../shared/i18n/tr'
import type { OccurrenceStatus } from '../../shared/api/types'
import { OccurrenceChip } from './WorkTaskChips'
import { useWorkTaskAssignees, useWorkTaskHistory, useWorkTasks } from './queries'

const PAGE_SIZE = 50
const monthStart = () => `${todayIso().slice(0, 8)}01`

function Count({ label, value, color }: { label: string; value: number | undefined; color: string }) {
  return (
    <Box sx={{ p: 1.5, borderRadius: 2.5, border: 1, borderColor: 'divider', bgcolor: '#fff' }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color, fontVariantNumeric: 'tabular-nums' }}>{value ?? '–'}</Typography>
      <Typography variant="body2" color="text.secondary">{label}</Typography>
    </Box>
  )
}

/** Geçmiş: tarih aralığı, görev, kişi ve durum süzgeçleri; durum sayıları. */
export function HistoryTab() {
  const [from, setFrom] = useState(monthStart)
  const [to, setTo] = useState(todayIso)
  const [taskId, setTaskId] = useState('')
  const [userId, setUserId] = useState('')
  const [status, setStatus] = useState<OccurrenceStatus | ''>('')
  const [page, setPage] = useState(1)
  const tasks = useWorkTasks({ page: 1, pageSize: 200 })
  const people = useWorkTaskAssignees()
  const history = useWorkTaskHistory({
    from, to, taskId: taskId || undefined, userId: userId || undefined, status: status || undefined, page, pageSize: PAGE_SIZE,
  })
  const reset = () => setPage(1)
  const c = history.data?.counts

  return (
    <>
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField type="date" size="small" label="Başlangıç" value={from} onChange={(e) => { setFrom(e.target.value); reset() }}
          slotProps={{ inputLabel: { shrink: true } }} />
        <TextField type="date" size="small" label="Bitiş" value={to} onChange={(e) => { setTo(e.target.value); reset() }}
          slotProps={{ inputLabel: { shrink: true }, htmlInput: { max: todayIso() } }} />
        <TextField select size="small" label="Görev" value={taskId} onChange={(e) => { setTaskId(e.target.value); reset() }} sx={{ minWidth: 200 }}>
          <MenuItem value="">Tümü</MenuItem>
          {(tasks.data?.items ?? []).map((t) => <MenuItem key={t.id} value={t.id}>{t.title}</MenuItem>)}
        </TextField>
        <TextField select size="small" label="Kişi" value={userId} onChange={(e) => { setUserId(e.target.value); reset() }} sx={{ minWidth: 180 }}>
          <MenuItem value="">Herkes</MenuItem>
          {(people.data ?? []).map((p) => <MenuItem key={p.userId} value={p.userId}>{p.fullName}</MenuItem>)}
        </TextField>
        <TextField select size="small" label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as OccurrenceStatus | ''); reset() }} sx={{ minWidth: 150 }}>
          <MenuItem value="">Tümü</MenuItem>
          {occurrenceStatuses.map((s) => <MenuItem key={s} value={s}>{occurrenceStatusLabels[s]}</MenuItem>)}
        </TextField>
      </Stack>
      <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, mb: 2 }}>
        <Count label="Yapıldı" value={c?.done} color="#047857" />
        <Count label="Geç yapıldı" value={c?.late} color="#B45309" />
        <Count label="Atlandı / iptal" value={c?.skipped} color="#475569" />
        <Count label="Kaçırıldı" value={c?.missed} color="#B91C1C" />
      </Box>
      <Card>
        {history.isLoading ? <Skeleton variant="rounded" height={160} /> : !history.data?.items.length ? (
          <EmptyState icon={<HistoryIcon />} title="Kayıt yok" text="Seçilen aralıkta iş bulunmuyor." />
        ) : history.data.items.map((o) => (
          <Stack key={`${o.taskId}-${o.date}`} direction={{ xs: 'column', sm: 'row' }} spacing={1.5}
            sx={{ px: 2, py: 1.25, borderBottom: 1, borderColor: 'divider', alignItems: { sm: 'center' } }}>
            <Typography sx={{ width: 110, fontVariantNumeric: 'tabular-nums' }}>{fmtDay(o.date)}</Typography>
            <Box sx={{ flex: 1 }}>
              <Typography sx={{ fontWeight: 600 }}>{o.title}</Typography>
              <Typography variant="body2" color="text.secondary">
                {o.assigneeName ?? 'atanmamış'}
                {o.record && ` · ${o.record.byName}${o.record.doneOn !== o.date ? ` (${fmtDay(o.record.doneOn)})` : ''}`}
                {o.record?.note && ` · “${o.record.note}”`}
              </Typography>
            </Box>
            <OccurrenceChip status={o.status} />
          </Stack>
        ))}
      </Card>
      {(history.data?.totalCount ?? 0) > PAGE_SIZE && (
        <Pagination sx={{ mt: 2 }} page={page} onChange={(_, p) => setPage(p)} count={Math.ceil((history.data?.totalCount ?? 0) / PAGE_SIZE)} />
      )}
    </>
  )
}
