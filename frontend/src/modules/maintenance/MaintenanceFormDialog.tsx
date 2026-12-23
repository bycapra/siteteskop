import { useEffect, useRef, useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Autocomplete, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, List, ListItem, ListItemIcon,
  ListItemText, MenuItem, Stack, TextField, ToggleButton, ToggleButtonGroup, Tooltip, Typography,
} from '@mui/material'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import PhotoIcon from '@mui/icons-material/AddPhotoAlternateOutlined'
import UploadIcon from '@mui/icons-material/UploadFileOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type { MaintenanceDetail, MaintenancePriority, MaintenanceRequestInput, MaintenanceReporter } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtSize, maintenancePriorities, maintenancePriorityLabels, roleLabels } from '../../shared/i18n/tr'
import {
  ALLOWED_EXTENSIONS, MAX_FILE_BYTES, MAX_FILES, invalidateMaintenance, uploadAttachment, useMaintenanceCategories,
  useMaintenanceReporters, useMaintenanceUnits,
} from './queries'

interface Props { open: boolean; request: MaintenanceDetail | null; onClose: () => void; onSaved?: (id: string) => void }

/** Yeni talep / düzenleme. Fotoğraflar talep kaydedildikten sonra tek tek yüklenir (yalnızca yeni talepte). */
export function MaintenanceFormDialog({ open, request, onClose, onSaved }: Props) {
  const qc = useQueryClient()
  const { isStaff } = useSite()
  const fileInput = useRef<HTMLInputElement>(null)

  const [title, setTitle] = useState('')
  const [description, setDescription] = useState('')
  const [categoryId, setCategoryId] = useState('')
  const [priority, setPriority] = useState<MaintenancePriority>('Normal')
  const [pickedCommon, setCommon] = useState(false)
  const [pickedUnitId, setUnitId] = useState<string | null>(null)
  const [location, setLocation] = useState('')
  const [reporter, setReporter] = useState<MaintenanceReporter | null>(null)
  const [pending, setPending] = useState<File[]>([])
  const [fileError, setFileError] = useState<string | null>(null)

  const categories = useMaintenanceCategories(open)
  const units = useMaintenanceUnits(open)
  const reporters = useMaintenanceReporters(open && isStaff && !request)
  const unitOptions = units.data ?? []
  const myUnits = unitOptions.filter((u) => u.isMine)
  const hasOwnUnit = isStaff ? unitOptions.length > 0 : myUnits.length > 0

  useEffect(() => {
    if (!open) return
    const r = request
    setTitle(r?.title ?? ''); setDescription(r?.description ?? ''); setCategoryId(r?.categoryId ?? '')
    setPriority(r?.priority ?? 'Normal'); setUnitId(r?.unit?.id ?? null); setLocation(r?.location ?? '')
    setCommon(r ? !r.unit : false); setReporter(null); setPending([]); setFileError(null)
  }, [open, request])

  // Sakinin tek bölümü varsa o seçili gelir; hiç bölümü yoksa yalnızca ortak alan.
  const common = pickedCommon || (!isStaff && units.isSuccess && myUnits.length === 0)
  const unitId = pickedUnitId ?? (!isStaff && !request && myUnits.length === 1 ? myUnits[0].id : null)

  const pickReporter = (r: MaintenanceReporter | null) => {
    setReporter(r)
    if (r && r.unitIds.length === 1 && !pickedCommon) setUnitId(r.unitIds[0])
  }

  const save = useMutation({
    mutationFn: async () => {
      const body: MaintenanceRequestInput = {
        title: title.trim(), description: description.trim(), categoryId, priority,
        unitId: common ? null : unitId, location: location.trim() || null,
        reporterUserId: request ? null : reporter?.userId ?? null,
      }
      const saved = request
        ? (await api.put<MaintenanceDetail>(`/api/maintenance-requests/${request.id}`, body)).data
        : (await api.post<MaintenanceDetail>('/api/maintenance-requests', body)).data
      for (const file of pending) await uploadAttachment(saved.id, file)
      return saved
    },
    onSuccess: (saved) => { void invalidateMaintenance(qc); onSaved?.(saved.id); close() },
    onError: () => { void invalidateMaintenance(qc) },
  })

  const close = () => { save.reset(); onClose() }

  const addFiles = (list: FileList | null) => {
    setFileError(null)
    if (!list) return
    const files = [...list]
    const tooBig = files.find((f) => f.size > MAX_FILE_BYTES)
    if (tooBig) { setFileError(`"${tooBig.name}" 10 MB sınırını aşıyor.`); return }
    if (pending.length + files.length > MAX_FILES) { setFileError(`Bir talebe en fazla ${MAX_FILES} dosya eklenebilir.`); return }
    setPending((p) => [...p, ...files])
  }

  const fe = getFieldErrors(save.error)
  const general = save.error && Object.keys(fe).filter((k) => k !== 'files').length === 0 ? getErrorMessage(save.error) : null
  const activeCategories = (categories.data ?? []).filter((c) => c.isActive || c.id === request?.categoryId)
  const unitChoices = isStaff
    ? [...unitOptions].sort((a, b) => Number(reporter?.unitIds.includes(b.id) ?? 0) - Number(reporter?.unitIds.includes(a.id) ?? 0))
    : myUnits
  const selectedUnit = unitOptions.find((u) => u.id === unitId) ?? null
  const canSave = title.trim() && description.trim() && categoryId && (common || unitId) && !save.isPending

  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="md" fullWidth>
      <DialogTitle>{request ? `Talebi düzenle (#${request.number})` : 'Yeni arıza / talep'}</DialogTitle>
      <DialogContent dividers>
        {general && <Alert severity="error" sx={{ mb: 2 }} role="alert">{general}</Alert>}
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, '& .full': { gridColumn: '1 / -1' } }}>
          {isStaff && !request && (
            <Autocomplete className="full" options={reporters.data ?? []} value={reporter} onChange={(_, v) => pickReporter(v)}
              getOptionLabel={(r) => `${r.fullName} (${roleLabels[r.role]})`} isOptionEqualToValue={(a, b) => a.userId === b.userId}
              renderInput={(p) => <TextField {...p} label="Kimin adına (isteğe bağlı)" error={!!fe.reporterUserId}
                helperText={fe.reporterUserId ?? 'Telefonla veya yüz yüze bildirilen talepler için sakini seçin; onay ve itiraz ona düşer. Boş bırakırsanız talep sizin adınıza açılır.'} />} />
          )}

          <TextField className="full" required autoFocus label="Başlık" placeholder="ör. Banyoda su kaçağı" value={title}
            onChange={(e) => setTitle(e.target.value)} error={!!fe.title} helperText={fe.title} slotProps={{ htmlInput: { maxLength: 200 } }} />
          <TextField className="full" required multiline minRows={4} label="Açıklama" value={description} onChange={(e) => setDescription(e.target.value)}
            placeholder="Sorunu, ne zamandır sürdüğünü ve varsa ulaşılabileceğiniz saatleri yazın."
            error={!!fe.description} helperText={fe.description ?? `${description.length} / 4.000`} slotProps={{ htmlInput: { maxLength: 4000 } }} />

          <TextField select required label="Kategori" value={categoryId} onChange={(e) => setCategoryId(e.target.value)}
            error={!!fe.categoryId} helperText={fe.categoryId ?? ' '}>
            {activeCategories.map((c) => <MenuItem key={c.id} value={c.id}>{c.name}</MenuItem>)}
          </TextField>
          <Box>
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 0.5 }}>Öncelik</Typography>
            <ToggleButtonGroup exclusive size="small" color="primary" value={priority} onChange={(_, v: MaintenancePriority | null) => v && setPriority(v)}>
              {maintenancePriorities.map((p) => <ToggleButton key={p} value={p} sx={{ px: 1.75 }}>{maintenancePriorityLabels[p]}</ToggleButton>)}
            </ToggleButtonGroup>
          </Box>

          <Box className="full">
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mb: 0.5 }}>Nerede</Typography>
            <ToggleButtonGroup exclusive size="small" color="primary" value={common ? 'common' : 'unit'} sx={{ mb: 1.5 }}
              onChange={(_, v: string | null) => v && setCommon(v === 'common')}>
              <ToggleButton value="unit" sx={{ px: 2 }} disabled={!hasOwnUnit}>{isStaff ? 'Bağımsız bölüm' : 'Dairem / bölümüm'}</ToggleButton>
              <ToggleButton value="common" sx={{ px: 2 }}>Ortak alan</ToggleButton>
            </ToggleButtonGroup>
            {!isStaff && !hasOwnUnit && units.isSuccess && (
              <Typography variant="body2" color="textSecondary" sx={{ mb: 1.5 }}>
                Size bağlı bir bağımsız bölüm olmadığı için yalnızca ortak alan talebi açabilirsiniz.
              </Typography>
            )}
            <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' } }}>
              {!common && (
                <Autocomplete options={unitChoices} value={selectedUnit} onChange={(_, v) => setUnitId(v?.id ?? null)}
                  getOptionLabel={(u) => `${u.blockName} / ${u.number}`} isOptionEqualToValue={(a, b) => a.id === b.id}
                  renderOption={(props, u) => (
                    <li {...props} key={u.id}>{u.blockName} / {u.number}{reporter?.unitIds.includes(u.id) ? ' · sakinin bölümü' : ''}</li>
                  )}
                  renderInput={(p) => <TextField {...p} required label="Bağımsız bölüm" error={!!fe.unitId} helperText={fe.unitId} />} />
              )}
              <TextField label={common ? 'Yer (ör. B blok asansörü)' : 'Bölüm içinde yer (isteğe bağlı)'} value={location}
                onChange={(e) => setLocation(e.target.value)} error={!!fe.location} helperText={fe.location}
                slotProps={{ htmlInput: { maxLength: 200 } }} />
            </Box>
            {common && (
              <Typography variant="body2" color="textSecondary" sx={{ mt: 1 }}>
                Ortak alan talepleri sitedeki bütün sakinlere görünür; adınız gösterilmez.
              </Typography>
            )}
          </Box>
        </Box>

        {!request && (
          <Box sx={{ mt: 3 }}>
            <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1 }}>
              <Typography variant="subtitle1" sx={{ fontWeight: 700 }}>Fotoğraf / dosya</Typography>
              <Button size="small" startIcon={<PhotoIcon />} onClick={() => fileInput.current?.click()} disabled={pending.length >= MAX_FILES}>Ekle</Button>
              <input ref={fileInput} type="file" hidden multiple accept={ALLOWED_EXTENSIONS}
                onChange={(e) => { addFiles(e.target.files); e.target.value = '' }} />
            </Stack>
            {(fileError || fe.files) && <Alert severity="error" sx={{ mb: 1 }}>{fileError ?? fe.files}</Alert>}
            {pending.length === 0 ? (
              <Typography variant="body2" color="textSecondary">
                Sorunun fotoğrafı işi hızlandırır. Görsel, PDF veya ofis belgesi ekleyebilirsiniz (dosya başına en fazla 10 MB).
              </Typography>
            ) : (
              <List dense disablePadding sx={{ border: 1, borderColor: 'divider', borderRadius: '10px' }}>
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
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!canSave} onClick={() => save.mutate()}>
          {save.isPending ? 'Kaydediliyor…' : request ? 'Kaydet' : 'Talebi gönder'}
        </Button>
      </DialogActions>
    </Dialog>
  )
}
