import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Card, Chip, FormControlLabel, InputAdornment, Pagination, Skeleton, Stack, Switch, TextField, Typography,
} from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import ChecklistIcon from '@mui/icons-material/ChecklistOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateWorkTasks } from '../../shared/api/invalidate'
import type { WorkTask } from '../../shared/api/types'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDay, workTaskKindLabels } from '../../shared/i18n/tr'
import { OccurrenceChip } from './WorkTaskChips'
import { WorkTaskFormDialog } from './WorkTaskFormDialog'
import { BASE, useWorkTasks } from './queries'
import { scheduleText } from './scheduleText'

const PAGE_SIZE = 20

/** Görev tanımları (site yöneticisi): liste, yeni görev, düzenle, pasife al / aktif et, sil. */
export function TasksTab() {
  const nav = useNavigate()
  const qc = useQueryClient()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [showInactive, setShowInactive] = useState(false)
  const [page, setPage] = useState(1)
  const [form, setForm] = useState<{ task: WorkTask | null } | null>(null)
  const [error, setError] = useState<string | null>(null)
  const list = useWorkTasks({ search: debounced || undefined, active: showInactive ? undefined : true, page, pageSize: PAGE_SIZE })

  const act = async (t: WorkTask, action: 'deactivate' | 'activate' | 'delete') => {
    setError(null)
    if (action === 'delete' && !window.confirm(`"${t.title}" silinsin mi?`)) return
    try {
      if (action === 'delete') await api.delete(`${BASE}/${t.id}`)
      else await api.post(`${BASE}/${t.id}/${action}`)
      invalidateWorkTasks(qc)
    } catch (e) {
      setError(getErrorMessage(e))
    }
  }

  const items = list.data?.items ?? []
  return (
    <>
      <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2} sx={{ mb: 2, alignItems: { sm: 'center' } }}>
        <TextField size="small" placeholder="Görev ara" value={search} onChange={(e) => { setSearch(e.target.value); setPage(1) }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> } }} sx={{ flex: 1 }} />
        <FormControlLabel control={<Switch checked={showInactive} onChange={(e) => { setShowInactive(e.target.checked); setPage(1) }} />} label="Pasifleri de göster" />
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => setForm({ task: null })}>Yeni görev</Button>
      </Stack>
      {error && <Alert severity="error" sx={{ mb: 2 }}>{error}</Alert>}
      <Card>
        {list.isLoading ? <Skeleton variant="rounded" height={160} /> : items.length === 0 ? (
          <EmptyState icon={<ChecklistIcon />} title="Görev yok" text="Tekrar eden ya da tek seferlik işleri buradan tanımlayın."
            action={<Button variant="outlined" onClick={() => setForm({ task: null })}>Yeni görev</Button>} />
        ) : items.map((t) => (
          <Stack key={t.id} direction={{ xs: 'column', md: 'row' }} spacing={1.5}
            sx={{ px: 2, py: 1.5, borderBottom: 1, borderColor: 'divider', alignItems: { md: 'center' }, opacity: t.isActive ? 1 : 0.65 }}>
            <Box sx={{ flex: 1, cursor: 'pointer' }} onClick={() => nav(`/gorevler/${t.id}`)}>
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 0.75 }}>
                <Typography sx={{ fontWeight: 700 }}>{t.title}</Typography>
                <Chip size="small" label={workTaskKindLabels[t.kind]} variant="outlined" />
                {!t.isActive && <Chip size="small" label="Pasif" />}
              </Stack>
              <Typography variant="body2" color="text.secondary">
                {scheduleText(t.schedule, t.kind)} · {t.assigneeName ?? 'atanmamış'}{t.location && ` · ${t.location}`}
                {t.endDate && ` · bitiş ${fmtDay(t.endDate)}`}
              </Typography>
            </Box>
            {t.nextDate && t.nextStatus && (
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                <Typography variant="body2" color="text.secondary">Sıradaki: {fmtDay(t.nextDate)}</Typography>
                {t.nextStatus === 'Overdue' && <OccurrenceChip status="Overdue" />}
              </Stack>
            )}
            <Stack direction="row" spacing={0.5}>
              <Button size="small" onClick={() => setForm({ task: t })}>Düzenle</Button>
              {t.isActive
                ? <Button size="small" color="inherit" onClick={() => act(t, 'deactivate')}>Pasife al</Button>
                : <Button size="small" onClick={() => act(t, 'activate')}>Aktif et</Button>}
              {!t.hasRecords && <Button size="small" color="error" onClick={() => act(t, 'delete')}>Sil</Button>}
            </Stack>
          </Stack>
        ))}
      </Card>
      {(list.data?.totalCount ?? 0) > PAGE_SIZE && (
        <Pagination sx={{ mt: 2 }} page={page} onChange={(_, p) => setPage(p)} count={Math.ceil((list.data?.totalCount ?? 0) / PAGE_SIZE)} />
      )}
      {form && <WorkTaskFormDialog open task={form.task} onClose={() => setForm(null)} />}
    </>
  )
}
