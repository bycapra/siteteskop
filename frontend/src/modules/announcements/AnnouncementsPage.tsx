import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import {
  Alert, Box, Button, Card, CardActionArea, FormControlLabel, InputAdornment, MenuItem, Pagination, Skeleton, Stack,
  Switch, TextField, Typography,
} from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import CampaignIcon from '@mui/icons-material/CampaignOutlined'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import DoneAllIcon from '@mui/icons-material/DoneAllOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type {
  AnnouncementDetail, AnnouncementImportance, AnnouncementListItem, AnnouncementStatus, PagedResult,
} from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { announcementStatusLabels, fmtDateTime, importanceLabels, importances } from '../../shared/i18n/tr'
import { ImportanceChip, PinnedChip, StatusChip } from './AnnouncementChips'
import { AnnouncementDetailDialog } from './AnnouncementDetailDialog'
import { AnnouncementFormDialog } from './AnnouncementFormDialog'
import { audienceText } from './queries'

const PAGE_SIZE = 10
const statuses: AnnouncementStatus[] = ['Published', 'Scheduled', 'Expired']
const accent: Record<AnnouncementImportance, string> = { Normal: 'transparent', Important: '#F59E0B', Urgent: '#DC2626' }

function AnnouncementCard({ a, staff, onOpen }: { a: AnnouncementListItem; staff: boolean; onOpen: () => void }) {
  return (
    <Card sx={{ borderLeft: 4, borderLeftColor: accent[a.importance], opacity: a.status === 'Published' ? 1 : 0.75 }}>
      <CardActionArea onClick={onOpen} sx={{ p: 2.5 }}>
        <Stack direction="row" spacing={1} sx={{ mb: 1, alignItems: 'center', flexWrap: 'wrap', gap: 1 }}>
          {!a.isRead && a.status === 'Published' && <Box role="img" aria-label="Okunmadı" sx={{ width: 10, height: 10, borderRadius: '50%', bgcolor: 'primary.main', flexShrink: 0 }} />}
          <Typography variant="h6" sx={{ fontWeight: a.isRead ? 600 : 800, flex: 1, minWidth: 200 }}>{a.title}</Typography>
          {a.isPinned && <PinnedChip />}
          <ImportanceChip importance={a.importance} />
          {staff && <StatusChip status={a.status} />}
        </Stack>
        <Typography color="text.secondary" sx={{ mb: 1.5 }}>{a.excerpt}</Typography>
        <Stack direction="row" spacing={2} sx={{ flexWrap: 'wrap', gap: 1, color: 'text.secondary', fontSize: 13 }}>
          <span>{fmtDateTime(a.publishAt)}</span>
          <span>{audienceText(a.blocks)}</span>
          {a.authorName && <span>{a.authorName}</span>}
          {a.attachmentCount > 0 && (
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}><AttachFileIcon sx={{ fontSize: 16 }} /><span>{a.attachmentCount} ek</span></Stack>
          )}
          {staff && a.audienceCount != null && (
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center' }}>
              <DoneAllIcon sx={{ fontSize: 16 }} /><span>{a.readCount} / {a.audienceCount} okudu</span>
            </Stack>
          )}
        </Stack>
      </CardActionArea>
    </Card>
  )
}

export function AnnouncementsPage() {
  const { activeSite, isStaff } = useSite()
  const siteId = activeSite?.id
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [status, setStatus] = useState<AnnouncementStatus | ''>('')
  const [importance, setImportance] = useState<AnnouncementImportance | ''>('')
  const [unreadOnly, setUnreadOnly] = useState(false)
  const [page, setPage] = useState(1)
  const [detailId, setDetailId] = useState<string | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<AnnouncementDetail | null>(null)
  const reset = () => setPage(1)

  const q = useQuery({
    queryKey: ['announcements', siteId, 'list', { debounced, status, importance, unreadOnly, page }],
    queryFn: async () => (await api.get<PagedResult<AnnouncementListItem>>('/api/announcements', {
      params: {
        search: debounced || undefined, status: status || undefined, importance: importance || undefined,
        unreadOnly: unreadOnly || undefined, page, pageSize: PAGE_SIZE,
      },
    })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })

  const pages = q.data ? Math.max(1, Math.ceil(q.data.totalCount / PAGE_SIZE)) : 1
  const filtered = !!(debounced || status || importance || unreadOnly)

  return (
    <>
      <PageHeader help="09-duyurular" title="Duyurular" subtitle={activeSite?.name}
        actions={isStaff && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni duyuru</Button>} />

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2, alignItems: { md: 'center' } }}>
        <TextField placeholder="Başlık veya metin ara…" value={search} onChange={(e) => { setSearch(e.target.value); reset() }} sx={{ maxWidth: { md: 300 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Duyuru ara' } }} />
        {isStaff && (
          <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as AnnouncementStatus | ''); reset() }} sx={{ minWidth: 170 }}>
            <MenuItem value="">Tümü</MenuItem>
            {statuses.map((s) => <MenuItem key={s} value={s}>{announcementStatusLabels[s]}</MenuItem>)}
          </TextField>
        )}
        <TextField select label="Önem" value={importance} onChange={(e) => { setImportance(e.target.value as AnnouncementImportance | ''); reset() }} sx={{ minWidth: 150 }}>
          <MenuItem value="">Tümü</MenuItem>
          {importances.map((i) => <MenuItem key={i} value={i}>{importanceLabels[i]}</MenuItem>)}
        </TextField>
        <FormControlLabel control={<Switch checked={unreadOnly} onChange={(e) => { setUnreadOnly(e.target.checked); reset() }} />} label="Yalnızca okunmamışlar" />
      </Stack>

      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}

      {q.isLoading ? (
        <Stack spacing={2}>{[0, 1, 2].map((i) => <Skeleton key={i} variant="rounded" height={130} />)}</Stack>
      ) : !q.data?.items.length ? (
        <Card>
          <EmptyState icon={<CampaignIcon />} title={filtered ? 'Duyuru bulunamadı' : 'Henüz duyuru yok'}
            text={filtered ? 'Filtreleri değiştirin.' : isStaff ? 'İlk duyurunuzu yayınlayın; sakinler bu sayfada görür.' : 'Yönetim bir duyuru yayınladığında burada göreceksiniz.'}
            action={!filtered && isStaff ? <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni duyuru</Button> : undefined} />
        </Card>
      ) : (
        <Stack spacing={2}>
          {q.data.items.map((a) => <AnnouncementCard key={a.id} a={a} staff={isStaff} onOpen={() => setDetailId(a.id)} />)}
          {pages > 1 && (
            <Box sx={{ display: 'flex', justifyContent: 'center', pt: 1 }}>
              <Pagination count={pages} page={page} onChange={(_, p) => setPage(p)} color="primary" />
            </Box>
          )}
        </Stack>
      )}

      <AnnouncementDetailDialog id={detailId} onClose={() => setDetailId(null)}
        onEdit={(a) => { setEditing(a); setFormOpen(true) }} />
      <AnnouncementFormDialog open={formOpen} announcement={editing} onClose={() => setFormOpen(false)} />
    </>
  )
}
