import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import {
  Alert, Box, Button, Card, CardActionArea, Chip, InputAdornment, MenuItem, Pagination, Skeleton, Stack, Tab, Tabs, TextField, Typography,
} from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import BuildIcon from '@mui/icons-material/BuildOutlined'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import ChatIcon from '@mui/icons-material/ChatBubbleOutlineOutlined'
import PersonIcon from '@mui/icons-material/PersonOutlineOutlined'
import CategoryIcon from '@mui/icons-material/CategoryOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { MaintenanceListItem, MaintenancePriority, MaintenanceScope, MaintenanceStatus, PagedResult } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import {
  fmtDate, fmtDateTime, maintenancePriorities, maintenancePriorityLabels, maintenanceStatusLabels, maintenanceStatuses,
} from '../../shared/i18n/tr'
import { MaintenanceStatusChip, PriorityChip } from './MaintenanceChips'
import { MaintenanceFormDialog } from './MaintenanceFormDialog'
import { MaintenanceCategoriesDialog } from './MaintenanceCategoriesDialog'
import { placeText, priorityAccent, useMaintenanceCategories, useMaintenanceSummary } from './queries'

const PAGE_SIZE = 15
type View = 'active' | 'all' | 'assigned' | 'mine'

function RequestCard({ r, staff, onOpen }: { r: MaintenanceListItem; staff: boolean; onOpen: () => void }) {
  const done = r.status === 'Closed' || r.status === 'Cancelled'
  return (
    <Card sx={{ borderLeft: 4, borderLeftColor: priorityAccent[r.priority], opacity: done ? 0.75 : 1 }}>
      <CardActionArea onClick={onOpen} sx={{ p: 2.25 }}>
        <Stack direction="row" spacing={1} sx={{ mb: 0.75, alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
          <Typography color="text.secondary" sx={{ fontWeight: 700, fontVariantNumeric: 'tabular-nums' }}>#{r.number}</Typography>
          <Typography variant="h6" sx={{ fontWeight: 700, flex: 1, minWidth: 200 }}>{r.title}</Typography>
          <PriorityChip priority={r.priority} />
          <MaintenanceStatusChip status={r.status} />
        </Stack>
        <Stack direction="row" spacing={2} sx={{ flexWrap: 'wrap', gap: 1, color: 'text.secondary', fontSize: 13.5 }}>
          <span>{r.categoryName}</span>
          <span>{placeText(r.unit, r.location)}</span>
          <span>{fmtDateTime(r.createdAt)}</span>
          {staff && r.reporterName && <span>{r.reporterName}</span>}
          {!staff && r.isMine && <span>Sizin talebiniz</span>}
          {r.assigneeName && (
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}><PersonIcon sx={{ fontSize: 16 }} /><span>{r.assigneeName}</span></Stack>
          )}
          {r.contractor && <span>{r.contractor}</span>}
          {r.commentCount > 0 && (
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}><ChatIcon sx={{ fontSize: 15 }} /><span>{r.commentCount}</span></Stack>
          )}
          {r.attachmentCount > 0 && (
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}><AttachFileIcon sx={{ fontSize: 16 }} /><span>{r.attachmentCount}</span></Stack>
          )}
        </Stack>
        {r.status === 'Resolved' && r.isMine && r.autoCloseAt && (
          <Alert severity="success" icon={false} sx={{ mt: 1.5, py: 0 }}>
            Yönetim sorunun çözüldüğünü bildirdi. Onaylayın ya da {fmtDate(r.autoCloseAt)} tarihine kadar itiraz edin.
          </Alert>
        )}
      </CardActionArea>
    </Card>
  )
}

export function MaintenancePage() {
  const nav = useNavigate()
  const { activeSite, isStaff, isFinance } = useSite()
  const siteId = activeSite?.id
  const [view, setView] = useState<View>('active')
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [status, setStatus] = useState<MaintenanceStatus | ''>('')
  const [categoryId, setCategoryId] = useState('')
  const [priority, setPriority] = useState<MaintenancePriority | ''>('')
  const [scope, setScope] = useState<MaintenanceScope | ''>('')
  const [page, setPage] = useState(1)
  const [formOpen, setFormOpen] = useState(false)
  const [categoriesOpen, setCategoriesOpen] = useState(false)
  const reset = () => setPage(1)

  const summary = useMaintenanceSummary()
  const categories = useMaintenanceCategories()

  const q = useQuery({
    queryKey: ['maintenance', siteId, 'list', { view, debounced, status, categoryId, priority, scope, page }],
    queryFn: async () => (await api.get<PagedResult<MaintenanceListItem>>('/api/maintenance-requests', {
      params: {
        activeOnly: view === 'active' && !status ? true : undefined,
        assignedToMe: view === 'assigned' || undefined,
        mine: view === 'mine' || undefined,
        search: debounced || undefined, status: status || undefined, categoryId: categoryId || undefined,
        priority: priority || undefined, scope: scope || undefined, page, pageSize: PAGE_SIZE,
      },
    })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })

  const pages = q.data ? Math.max(1, Math.ceil(q.data.totalCount / PAGE_SIZE)) : 1
  const filtered = !!(debounced || status || categoryId || priority || scope)
  const s = summary.data

  return (
    <>
      <PageHeader help="10-ariza-ve-talepler" title="Arıza & Talepler" subtitle={activeSite?.name}
        actions={<>
          {isFinance && <Button variant="outlined" startIcon={<CategoryIcon />} onClick={() => setCategoriesOpen(true)}>Kategoriler</Button>}
          <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni talep</Button>
        </>} />

      {s && isStaff && (
        <Stack direction="row" spacing={1} sx={{ mb: 2, flexWrap: 'wrap', gap: 1 }}>
          <Chip label={`Açık: ${s.open}`} color="info" variant={s.open ? 'filled' : 'outlined'} onClick={() => { setStatus('Open'); reset() }} />
          <Chip label={`İşlemde: ${s.inProgress}`} color="warning" variant={s.inProgress ? 'filled' : 'outlined'} onClick={() => { setStatus('InProgress'); reset() }} />
          <Chip label={`Onay bekleyen: ${s.resolved}`} color="success" variant={s.resolved ? 'filled' : 'outlined'} onClick={() => { setStatus('Resolved'); reset() }} />
          {s.urgentActive > 0 && <Chip label={`Acil: ${s.urgentActive}`} color="error" onClick={() => { setPriority('Urgent'); setView('active'); reset() }} />}
          {s.unassigned > 0 && <Chip label={`Sorumlusu yok: ${s.unassigned}`} variant="outlined" />}
        </Stack>
      )}
      {s && !isStaff && s.awaitingMyConfirmation > 0 && (
        <Alert severity="success" sx={{ mb: 2 }}>
          {s.awaitingMyConfirmation} talebiniz çözüldü olarak işaretlendi. Açıp onaylayın ya da sorun sürüyorsa itiraz edin.
        </Alert>
      )}

      <Tabs value={view} onChange={(_, v: View) => { setView(v); reset() }} sx={{ mb: 2 }} variant="scrollable" allowScrollButtonsMobile>
        <Tab value="active" label="Aktif" />
        <Tab value="all" label="Tümü" />
        {isStaff && <Tab value="assigned" label={`Bana atananlar${s?.assignedToMe ? ` (${s.assignedToMe})` : ''}`} />}
        <Tab value="mine" label="Açtıklarım" />
      </Tabs>

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2, alignItems: { md: 'center' }, flexWrap: 'wrap', gap: 2 }}>
        <TextField placeholder="No, başlık, yer veya firma ara…" value={search} onChange={(e) => { setSearch(e.target.value); reset() }} sx={{ maxWidth: { md: 280 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Talep ara' } }} />
        <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as MaintenanceStatus | ''); reset() }} sx={{ minWidth: 150 }}>
          <MenuItem value="">Tümü</MenuItem>
          {maintenanceStatuses.map((x) => <MenuItem key={x} value={x}>{maintenanceStatusLabels[x]}</MenuItem>)}
        </TextField>
        <TextField select label="Kategori" value={categoryId} onChange={(e) => { setCategoryId(e.target.value); reset() }} sx={{ minWidth: 170 }}>
          <MenuItem value="">Tümü</MenuItem>
          {(categories.data ?? []).map((c) => <MenuItem key={c.id} value={c.id}>{c.name}</MenuItem>)}
        </TextField>
        <TextField select label="Öncelik" value={priority} onChange={(e) => { setPriority(e.target.value as MaintenancePriority | ''); reset() }} sx={{ minWidth: 130 }}>
          <MenuItem value="">Tümü</MenuItem>
          {maintenancePriorities.map((x) => <MenuItem key={x} value={x}>{maintenancePriorityLabels[x]}</MenuItem>)}
        </TextField>
        <TextField select label="Yer" value={scope} onChange={(e) => { setScope(e.target.value as MaintenanceScope | ''); reset() }} sx={{ minWidth: 150 }}>
          <MenuItem value="">Tümü</MenuItem>
          <MenuItem value="Unit">Bağımsız bölüm</MenuItem>
          <MenuItem value="Common">Ortak alan</MenuItem>
        </TextField>
        {filtered && (
          <Button color="inherit" onClick={() => { setSearch(''); setStatus(''); setCategoryId(''); setPriority(''); setScope(''); reset() }}>Filtreleri temizle</Button>
        )}
      </Stack>

      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}

      {q.isLoading ? (
        <Stack spacing={2}>{[0, 1, 2].map((i) => <Skeleton key={i} variant="rounded" height={96} />)}</Stack>
      ) : !q.data?.items.length ? (
        <Card>
          <EmptyState icon={<BuildIcon />}
            title={filtered || view !== 'all' ? 'Talep bulunamadı' : 'Henüz talep yok'}
            text={filtered ? 'Filtreleri değiştirin.' : view === 'active' ? 'Şu anda bekleyen ya da süren bir arıza/talep yok.'
              : isStaff ? 'Sakinlerin bildirdiği arızalar ve talepler burada listelenir.' : 'Dairenizdeki ya da ortak alandaki bir sorunu buradan bildirebilirsiniz.'}
            action={!filtered ? <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni talep</Button> : undefined} />
        </Card>
      ) : (
        <Stack spacing={1.5}>
          {q.data.items.map((r) => <RequestCard key={r.id} r={r} staff={isStaff} onOpen={() => nav(`/talepler/${r.id}`)} />)}
          {pages > 1 && (
            <Box sx={{ display: 'flex', justifyContent: 'center', pt: 1 }}>
              <Pagination count={pages} page={page} onChange={(_, p) => setPage(p)} color="primary" />
            </Box>
          )}
        </Stack>
      )}

      <MaintenanceFormDialog open={formOpen} request={null} onClose={() => setFormOpen(false)} onSaved={(id) => nav(`/talepler/${id}`)} />
      <MaintenanceCategoriesDialog open={categoriesOpen} onClose={() => setCategoriesOpen(false)} />
    </>
  )
}
