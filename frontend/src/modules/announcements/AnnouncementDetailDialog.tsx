import { useEffect, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, LinearProgress, List, ListItem,
  ListItemButton, ListItemIcon, ListItemText, Skeleton, Stack, Tab, Tabs, Typography,
} from '@mui/material'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import DownloadIcon from '@mui/icons-material/DownloadOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { AnnouncementDetail, AnnouncementReader } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { fmtDateTime, fmtSize, roleLabels } from '../../shared/i18n/tr'
import { ImportanceChip, PinnedChip, StatusChip } from './AnnouncementChips'
import { audienceText, downloadAttachment, invalidateAnnouncements } from './queries'

interface Props { id: string | null; onClose: () => void; onEdit: (a: AnnouncementDetail) => void }

/** Duyuru detayı. Açılınca okundu sayılır. Yönetim kadrosu okuyanları görür, düzenler veya siler. */
export function AnnouncementDetailDialog({ id, onClose, onEdit }: Props) {
  const qc = useQueryClient()
  const { activeSite, isStaff } = useSite()
  const [tab, setTab] = useState<'content' | 'readers'>('content')
  const [deleting, setDeleting] = useState(false)
  const [downloadError, setDownloadError] = useState<string | null>(null)

  const q = useQuery({
    queryKey: ['announcements', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<AnnouncementDetail>(`/api/announcements/${id}`)).data,
    enabled: !!id,
  })
  const a = q.data

  // İlk açılışta okundu işaretle (yalnızca yayındaysa ve henüz okunmadıysa).
  const markRead = useMutation({
    mutationFn: async (annId: string) => api.post(`/api/announcements/${annId}/read`),
    onSuccess: () => { void invalidateAnnouncements(qc) },
  })
  const { mutate: mark } = markRead
  useEffect(() => {
    if (a && !a.isRead && a.status === 'Published') mark(a.id)
  }, [a, mark])

  const readers = useQuery({
    queryKey: ['announcements', activeSite?.id, 'readers', id],
    queryFn: async () => (await api.get<AnnouncementReader[]>(`/api/announcements/${id}/readers`)).data,
    enabled: !!id && isStaff && tab === 'readers',
  })

  const del = useMutation({
    mutationFn: async () => api.delete(`/api/announcements/${id}`),
    // Önce kapat: açık detay sorgusu silinen kaydı yeniden çekip 404 almasın.
    onSuccess: () => { setDeleting(false); close(); void invalidateAnnouncements(qc) },
  })

  const close = () => { setTab('content'); setDownloadError(null); del.reset(); onClose() }

  const download = async (attId: string, name: string) => {
    setDownloadError(null)
    try { await downloadAttachment(a!.id, attId, name) } catch (e) { setDownloadError(getErrorMessage(e)) }
  }

  const unread = readers.data?.filter((r) => !r.readAt) ?? []
  const read = readers.data?.filter((r) => r.readAt) ?? []

  return (
    <Dialog open={!!id} onClose={close} maxWidth="md" fullWidth>
      <DialogTitle sx={{ pb: 1 }}>
        {a ? a.title : 'Duyuru'}
        {a && (
          <Stack direction="row" spacing={1} sx={{ mt: 1, flexWrap: 'wrap', gap: 1 }}>
            {a.isPinned && <PinnedChip />}
            <ImportanceChip importance={a.importance} />
            {isStaff && <StatusChip status={a.status} />}
            <Chip size="small" variant="outlined" label={audienceText(a.blocks)} />
          </Stack>
        )}
      </DialogTitle>
      {isStaff && a && (
        <Tabs value={tab} onChange={(_, v) => setTab(v)} sx={{ px: 3, borderBottom: 1, borderColor: 'divider' }}>
          <Tab value="content" label="Duyuru" />
          <Tab value="readers" label={`Okuyanlar${a.audienceCount != null ? ` (${a.readCount} / ${a.audienceCount})` : ''}`} />
        </Tabs>
      )}
      <DialogContent dividers={!isStaff}>
        {q.isError && <Alert severity="error">{getErrorMessage(q.error)}</Alert>}
        {q.isLoading || !a ? <Skeleton variant="rounded" height={200} /> : tab === 'content' ? (
          <>
            <Typography variant="body2" color="textSecondary" sx={{ mb: 2 }}>
              {fmtDateTime(a.publishAt)}{a.authorName ? ` · ${a.authorName}` : ''}
              {a.expiresAt ? ` · ${fmtDateTime(a.expiresAt)} tarihine kadar` : ''}
              {a.updatedAt ? ` · düzenlendi ${fmtDateTime(a.updatedAt)}` : ''}
            </Typography>
            <Typography sx={{ whiteSpace: 'pre-line', lineHeight: 1.7 }}>{a.body}</Typography>

            {a.attachments.length > 0 && (
              <>
                <Divider sx={{ my: 2.5 }} />
                <Typography variant="subtitle2" sx={{ mb: 1 }}>Ekler</Typography>
                {downloadError && <Alert severity="error" sx={{ mb: 1 }}>{downloadError}</Alert>}
                <List dense disablePadding sx={{ border: 1, borderColor: 'divider', borderRadius: '10px' }}>
                  {a.attachments.map((x) => (
                    <ListItemButton key={x.id} onClick={() => void download(x.id, x.fileName)}>
                      <ListItemIcon sx={{ minWidth: 36 }}><AttachFileIcon fontSize="small" /></ListItemIcon>
                      <ListItemText primary={x.fileName} secondary={fmtSize(x.size)} />
                      <DownloadIcon fontSize="small" color="primary" />
                    </ListItemButton>
                  ))}
                </List>
              </>
            )}
          </>
        ) : (
          <Box>
            <Alert severity="info" sx={{ mb: 2 }}>
              Okuma durumu, duyurunun gittiği kat maliki ve kiracılar için gösterilir. Bir sakin duyuruyu açtığında okundu sayılır.
            </Alert>
            {readers.isLoading && <LinearProgress />}
            {readers.isError && <Alert severity="error">{getErrorMessage(readers.error)}</Alert>}
            {readers.data && readers.data.length === 0 && <Typography color="textSecondary">Bu duyurunun hedefinde sakin yok.</Typography>}
            {readers.data && readers.data.length > 0 && (
              <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
                {[{ title: `Okumayanlar (${unread.length})`, rows: unread }, { title: `Okuyanlar (${read.length})`, rows: read }].map((g) => (
                  <Box key={g.title}>
                    <Typography variant="subtitle2" sx={{ mb: 1 }}>{g.title}</Typography>
                    <List dense disablePadding sx={{ border: 1, borderColor: 'divider', borderRadius: '10px', maxHeight: 360, overflow: 'auto' }}>
                      {g.rows.length === 0 && <ListItem><ListItemText secondary="—" /></ListItem>}
                      {g.rows.map((r) => (
                        <ListItem key={r.userId}>
                          <ListItemText primary={r.fullName}
                            secondary={`${roleLabels[r.role]}${r.units.length ? ' · ' + r.units.join(', ') : ''}${r.readAt ? ' · ' + fmtDateTime(r.readAt) : ''}`} />
                        </ListItem>
                      ))}
                    </List>
                  </Box>
                ))}
              </Box>
            )}
          </Box>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        {isStaff && a && <>
          <Button color="error" onClick={() => setDeleting(true)} sx={{ mr: 'auto' }}>Sil</Button>
          <Button onClick={() => onEdit(a)}>Düzenle</Button>
        </>}
        <Button onClick={close} color="inherit">Kapat</Button>
      </DialogActions>
      <ConfirmDialog open={deleting} title="Duyuruyu sil" loading={del.isPending}
        text={del.isError ? getErrorMessage(del.error) : `“${a?.title}” duyurusu ve ekleri silinecek. Sakinler artık göremez.`}
        onConfirm={() => del.mutate()} onClose={() => setDeleting(false)} />
    </Dialog>
  )
}
