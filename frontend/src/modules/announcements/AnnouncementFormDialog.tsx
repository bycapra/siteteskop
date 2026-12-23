import { useEffect, useRef, useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Autocomplete, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, IconButton,
  List, ListItem, ListItemIcon, ListItemText, Stack, Switch, TextField, ToggleButton, ToggleButtonGroup, Tooltip, Typography,
} from '@mui/material'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import UploadIcon from '@mui/icons-material/UploadFileOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type {
  AnnouncementAttachment, AnnouncementDetail, AnnouncementImportance, AnnouncementRequest, Block,
} from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtSize, importanceLabels, importances } from '../../shared/i18n/tr'
import {
  ALLOWED_EXTENSIONS, MAX_FILE_BYTES, MAX_FILES, fromLocalInput, invalidateAnnouncements, toLocalInput,
} from './queries'

interface Props { open: boolean; announcement: AnnouncementDetail | null; onClose: () => void; onSaved?: (id: string) => void }

/** Yeni duyuru / düzenleme. Ekler kayıttan sonra tek tek yüklenir. */
export function AnnouncementFormDialog({ open, announcement, onClose, onSaved }: Props) {
  const qc = useQueryClient()
  const { activeSite } = useSite()
  const fileInput = useRef<HTMLInputElement>(null)

  const [title, setTitle] = useState('')
  const [body, setBody] = useState('')
  const [importance, setImportance] = useState<AnnouncementImportance>('Normal')
  const [isPinned, setIsPinned] = useState(false)
  const [targetBlocks, setTargetBlocks] = useState(false)
  const [blockIds, setBlockIds] = useState<string[]>([])
  const [publishAt, setPublishAt] = useState('')
  const [expiresAt, setExpiresAt] = useState('')
  const [existing, setExisting] = useState<AnnouncementAttachment[]>([])
  const [removed, setRemoved] = useState<string[]>([])
  const [pending, setPending] = useState<File[]>([])
  const [fileError, setFileError] = useState<string | null>(null)

  useEffect(() => {
    if (!open) return
    const a = announcement
    setTitle(a?.title ?? ''); setBody(a?.body ?? ''); setImportance(a?.importance ?? 'Normal'); setIsPinned(a?.isPinned ?? false)
    setTargetBlocks(!!a?.blocks.length); setBlockIds(a?.blocks.map((b) => b.id) ?? [])
    setPublishAt(a ? toLocalInput(a.publishAt) : ''); setExpiresAt(toLocalInput(a?.expiresAt ?? null))
    setExisting(a?.attachments ?? []); setRemoved([]); setPending([]); setFileError(null)
  }, [open, announcement])

  const blocks = useQuery({
    queryKey: ['blocks', activeSite?.id],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: open && !!activeSite,
  })

  const save = useMutation({
    mutationFn: async () => {
      const req: AnnouncementRequest = {
        title: title.trim(), body: body.trim(), importance, isPinned,
        publishAt: fromLocalInput(publishAt), expiresAt: fromLocalInput(expiresAt),
        blockIds: targetBlocks ? blockIds : [],
      }
      const saved = announcement
        ? (await api.put<AnnouncementDetail>(`/api/announcements/${announcement.id}`, req)).data
        : (await api.post<AnnouncementDetail>('/api/announcements', req)).data
      for (const id of removed) await api.delete(`/api/announcements/${saved.id}/attachments/${id}`)
      for (const file of pending) {
        const form = new FormData()
        form.append('files', file)
        await api.post(`/api/announcements/${saved.id}/attachments`, form)
      }
      return saved
    },
    onSuccess: (saved) => { void invalidateAnnouncements(qc); onSaved?.(saved.id); close() },
    // Duyuru kaydedilip bir ek yüklenemediyse liste yine güncel olsun.
    onError: () => { void invalidateAnnouncements(qc) },
  })

  const close = () => { save.reset(); onClose() }

  const addFiles = (list: FileList | null) => {
    setFileError(null)
    if (!list) return
    const files = [...list]
    const tooBig = files.find((f) => f.size > MAX_FILE_BYTES)
    if (tooBig) { setFileError(`"${tooBig.name}" 10 MB sınırını aşıyor.`); return }
    const total = existing.length - removed.length + pending.length + files.length
    if (total > MAX_FILES) { setFileError(`Bir duyuruya en fazla ${MAX_FILES} dosya eklenebilir.`); return }
    setPending((p) => [...p, ...files])
  }

  const fe = getFieldErrors(save.error)
  const general = save.error && Object.keys(fe).filter((k) => k !== 'files').length === 0 ? getErrorMessage(save.error) : null
  const visibleExisting = existing.filter((x) => !removed.includes(x.id))
  const canSave = title.trim() && body.trim() && (!targetBlocks || blockIds.length > 0) && !save.isPending

  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="md" fullWidth>
      <DialogTitle>{announcement ? 'Duyuruyu düzenle' : 'Yeni duyuru'}</DialogTitle>
      <DialogContent dividers>
        {general && <Alert severity="error" sx={{ mb: 2 }} role="alert">{general}</Alert>}
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, '& .full': { gridColumn: '1 / -1' } }}>
          <TextField className="full" required autoFocus label="Başlık" value={title} onChange={(e) => setTitle(e.target.value)}
            error={!!fe.title} helperText={fe.title} slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField className="full" required multiline minRows={6} label="Duyuru metni" value={body} onChange={(e) => setBody(e.target.value)}
            error={!!fe.body} helperText={fe.body ?? `${body.length} / 10.000`} slotProps={{ htmlInput: { maxLength: 10000 } }} />

          <Box>
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 0.5 }}>Önem</Typography>
            <ToggleButtonGroup exclusive size="small" color="primary" value={importance} onChange={(_, v: AnnouncementImportance | null) => v && setImportance(v)}>
              {importances.map((i) => <ToggleButton key={i} value={i} sx={{ px: 2 }}>{importanceLabels[i]}</ToggleButton>)}
            </ToggleButtonGroup>
          </Box>
          <FormControlLabel control={<Switch checked={isPinned} onChange={(e) => setIsPinned(e.target.checked)} />}
            label="Sabitle (yayındayken listenin en üstünde kalır)" />

          <Box className="full">
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 0.5 }}>Kimlere</Typography>
            <ToggleButtonGroup exclusive size="small" color="primary" value={targetBlocks ? 'blocks' : 'all'} sx={{ mb: targetBlocks ? 1.5 : 0 }}
              onChange={(_, v: string | null) => v && setTargetBlocks(v === 'blocks')}>
              <ToggleButton value="all" sx={{ px: 2 }}>Tüm site</ToggleButton>
              <ToggleButton value="blocks" sx={{ px: 2 }}>Seçili bloklar</ToggleButton>
            </ToggleButtonGroup>
            {targetBlocks && (
              <Autocomplete multiple options={blocks.data ?? []} value={(blocks.data ?? []).filter((b) => blockIds.includes(b.id))}
                onChange={(_, v) => setBlockIds(v.map((b) => b.id))} getOptionLabel={(b) => b.name} isOptionEqualToValue={(a, b) => a.id === b.id}
                renderInput={(p) => <TextField {...p} label="Bloklar" error={!!fe.blockIds || blockIds.length === 0}
                  helperText={fe.blockIds ?? 'Duyuruyu yalnızca bu bloklarda oturan sakinler görür.'} />} />
            )}
          </Box>

          <TextField type="datetime-local" label="Yayın tarihi" value={publishAt} onChange={(e) => setPublishAt(e.target.value)}
            slotProps={{ inputLabel: { shrink: true } }} error={!!fe.publishAt} helperText={fe.publishAt ?? 'Boş bırakılırsa hemen yayınlanır.'} />
          <TextField type="datetime-local" label="Bitiş tarihi (isteğe bağlı)" value={expiresAt} onChange={(e) => setExpiresAt(e.target.value)}
            slotProps={{ inputLabel: { shrink: true } }} error={!!fe.expiresAt} helperText={fe.expiresAt ?? 'Bu tarihten sonra sakinlere gösterilmez.'} />
        </Box>

        <Box sx={{ mt: 3 }}>
          <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1 }}>
            <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>Ekler</Typography>
            <Button size="small" startIcon={<UploadIcon />} onClick={() => fileInput.current?.click()}
              disabled={visibleExisting.length + pending.length >= MAX_FILES}>Dosya ekle</Button>
            <input ref={fileInput} type="file" hidden multiple accept={ALLOWED_EXTENSIONS}
              onChange={(e) => { addFiles(e.target.files); e.target.value = '' }} />
          </Stack>
          {(fileError || fe.files) && <Alert severity="error" sx={{ mb: 1 }}>{fileError ?? fe.files}</Alert>}
          {visibleExisting.length + pending.length === 0 ? (
            <Typography variant="body2" color="textSecondary">
              PDF, görsel, Word, Excel veya PowerPoint ekleyebilirsiniz (dosya başına en fazla 10 MB, toplam {MAX_FILES} dosya).
            </Typography>
          ) : (
            <List dense disablePadding sx={{ border: 1, borderColor: 'divider', borderRadius: '10px' }}>
              {visibleExisting.map((x) => (
                <ListItem key={x.id} secondaryAction={
                  <Tooltip title="Kaldır"><IconButton edge="end" aria-label={`${x.fileName} kaldır`} onClick={() => setRemoved((r) => [...r, x.id])}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}>
                  <ListItemIcon sx={{ minWidth: 36 }}><AttachFileIcon fontSize="small" /></ListItemIcon>
                  <ListItemText primary={x.fileName} secondary={fmtSize(x.size)} />
                </ListItem>
              ))}
              {pending.map((f, i) => (
                <ListItem key={`${f.name}-${i}`} secondaryAction={
                  <Tooltip title="Kaldır"><IconButton edge="end" aria-label={`${f.name} kaldır`} onClick={() => setPending((p) => p.filter((_, j) => j !== i))}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}>
                  <ListItemIcon sx={{ minWidth: 36 }}><UploadIcon fontSize="small" color="primary" /></ListItemIcon>
                  <ListItemText primary={f.name} secondary={`${fmtSize(f.size)} · kaydedince yüklenecek`} />
                </ListItem>
              ))}
            </List>
          )}
        </Box>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!canSave} onClick={() => save.mutate()}>
          {save.isPending ? 'Kaydediliyor…' : announcement ? 'Kaydet' : 'Yayınla'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
