import { useMemo, useEffect, useRef, useState, type ReactNode } from 'react'
import { Link as RouterLink, useParams } from 'react-router-dom'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Autocomplete, Box, Button, Card, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, FormControlLabel, IconButton,
  MenuItem, Skeleton, Stack, Switch, Table, TableBody, TableCell, TableRow, TextField, Tooltip, Typography,
} from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import EditIcon from '@mui/icons-material/EditOutlined'
import PersonAddIcon from '@mui/icons-material/PersonAddAltOutlined'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import DownloadIcon from '@mui/icons-material/DownloadOutlined'
import SendIcon from '@mui/icons-material/SendOutlined'
import LinkIcon from '@mui/icons-material/LinkOutlined'
import LinkOffIcon from '@mui/icons-material/LinkOffOutlined'
import AddIcon from '@mui/icons-material/Add'
import LockIcon from '@mui/icons-material/LockOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type {
  CashEntry, CashEntryPage, MaintenanceAttachment, MaintenanceDetail, MaintenanceEvent, MaintenanceStatus,
} from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDate, fmtDateTime, fmtDay, fmtMoney, fmtSize, maintenanceStatuses, maintenanceStatusLabels, roleLabels } from '../../shared/i18n/tr'
import { CashEntryFormDialog } from '../treasury/CashEntryFormDialog'
import { MaintenanceStatusChip, PriorityChip } from './MaintenanceChips'
import { MaintenanceFormDialog } from './MaintenanceFormDialog'
import {
  ALLOWED_EXTENSIONS, MAX_FILE_BYTES, downloadAttachment, fetchAttachment, invalidateMaintenance, placeText, uploadAttachment,
  useMaintenanceAssignees,
} from './queries'

const BASE = '/api/maintenance-requests'

// ------------------------------------------------------------------ durum geçişleri

interface TransitionText { button: string; title: string; text: string; noteLabel: string; noteRequired: boolean; danger?: boolean }

function transitionText(from: MaintenanceStatus, to: MaintenanceStatus, mine: boolean, staff: boolean): TransitionText {
  switch (to) {
    case 'InProgress':
      return { button: from === 'Resolved' ? 'Yeniden işleme al' : 'İşleme al', title: 'Talep işleme alınıyor',
        text: 'Talep sahibi, talebin üzerinde çalışıldığını görür.', noteLabel: 'Not (isteğe bağlı, talep sahibi görür)', noteRequired: false }
    case 'Resolved':
      return { button: 'Çözüldü olarak işaretle', title: 'Talep çözüldü mü?',
        text: 'Talep sahibi onaylarsa ya da 3 gün içinde itiraz etmezse talep kendiliğinden kapanır.',
        noteLabel: 'Yapılan iş (isteğe bağlı, talep sahibi görür)', noteRequired: false }
    case 'Closed':
      return mine && from === 'Resolved' && !staff
        ? { button: 'Onayla ve kapat', title: 'Sorun çözüldü mü?', text: 'Talep kapanır ve bir daha açılamaz.', noteLabel: 'Not (isteğe bağlı)', noteRequired: false }
        : { button: 'Kapat', title: 'Talep kapatılıyor', text: 'Kapanan talep bir daha açılamaz.', noteLabel: 'Not (isteğe bağlı)', noteRequired: false }
    case 'Open':
      return from === 'Resolved'
        ? { button: 'Sorun devam ediyor', title: 'Sorun hâlâ sürüyor mu?', text: 'Talep yeniden açılır ve yönetime bildirilir.',
          noteLabel: 'Sorun neden devam ediyor?', noteRequired: true, danger: true }
        : { button: 'Açık duruma geri al', title: 'Talep açık duruma alınıyor', text: 'Talep yeniden işlem bekleyenler arasına döner.',
          noteLabel: 'Not (isteğe bağlı)', noteRequired: false }
    case 'Cancelled':
      return mine && !staff
        ? { button: 'Talebi geri çek', title: 'Talebi geri çekmek istiyor musunuz?', text: 'Talep iptal edilir.', noteLabel: 'Neden geri çekiyorsunuz?', noteRequired: true, danger: true }
        : { button: 'İptal et', title: 'Talep iptal ediliyor', text: 'İptal edilen talep bir daha açılamaz.', noteLabel: 'İptal gerekçesi (talep sahibi görür)', noteRequired: true, danger: true }
  }
}

function StatusDialog({ request, target, onClose }: { request: MaintenanceDetail; target: MaintenanceStatus | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { isStaff } = useSite()
  const [note, setNote] = useState('')
  const t = target ? transitionText(request.status, target, request.isMine, isStaff) : null
  const save = useMutation({
    mutationFn: async () => (await api.post<MaintenanceDetail>(`${BASE}/${request.id}/status`, { status: target, note: note.trim() || null })).data,
    onSuccess: () => { void invalidateMaintenance(qc); close() },
  })
  const close = () => { save.reset(); setNote(''); onClose() }
  const fe = getFieldErrors(save.error)
  return (
    <Dialog open={!!target} onClose={save.isPending ? undefined : close} maxWidth="sm" fullWidth>
      <DialogTitle>{t?.title}</DialogTitle>
      <DialogContent>
        {save.error && !fe.note && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(save.error)}</Alert>}
        <Typography color="textSecondary" sx={{ mb: 2 }}>{t?.text}</Typography>
        <TextField fullWidth multiline minRows={3} autoFocus label={t?.noteLabel} required={t?.noteRequired} value={note}
          onChange={(e) => setNote(e.target.value)} error={!!fe.note} helperText={fe.note} slotProps={{ htmlInput: { maxLength: 4000 } }} />
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" color={t?.danger ? 'error' : 'primary'} disabled={save.isPending || (t?.noteRequired && !note.trim())}
          onClick={() => save.mutate()}>{t?.button}</Button>
      </DialogActions>
    </Dialog>
  )
}

// ------------------------------------------------------------------ atama

function AssignDialog({ request, open, onClose }: { request: MaintenanceDetail; open: boolean; onClose: () => void }) {
  const qc = useQueryClient()
  const assignees = useMaintenanceAssignees(open)
  const [assignee, setAssignee] = useState<string>(request.assigneeUserId ?? '')
  const [contractor, setContractor] = useState(request.contractor ?? '')
  const save = useMutation({
    mutationFn: async () => (await api.put(`${BASE}/${request.id}/assignment`, { assigneeUserId: assignee || null, contractor: contractor.trim() || null })).data,
    onSuccess: () => { void invalidateMaintenance(qc); close() },
  })
  const close = () => { save.reset(); onClose() }
  const fe = getFieldErrors(save.error)
  return (
    <Dialog open={open} onClose={save.isPending ? undefined : close} maxWidth="xs" fullWidth
      slotProps={{ transition: { onEnter: () => { setAssignee(request.assigneeUserId ?? ''); setContractor(request.contractor ?? '') } } }}>
      <DialogTitle>Sorumlu ve firma</DialogTitle>
      <DialogContent>
        {save.error && Object.keys(fe).length === 0 && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(save.error)}</Alert>}
        <Stack spacing={2} sx={{ pt: 1 }}>
          <TextField select label="Sorumlu personel" value={assignee} onChange={(e) => setAssignee(e.target.value)}
            error={!!fe.assigneeUserId} helperText={fe.assigneeUserId ?? 'Atanan kişi talebi "Bana atananlar" sekmesinde görür.'}>
            <MenuItem value="">Atanmadı</MenuItem>
            {(assignees.data ?? []).map((a) => <MenuItem key={a.userId} value={a.userId}>{a.fullName} ({roleLabels[a.role]})</MenuItem>)}
          </TextField>
          <TextField label="Dış firma / usta (isteğe bağlı)" value={contractor} onChange={(e) => setContractor(e.target.value)}
            error={!!fe.contractor} helperText={fe.contractor ?? 'ör. Yıldız Asansör, Elektrikçi Mehmet Usta'} slotProps={{ htmlInput: { maxLength: 200 } }} />
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, pb: 2 }}>
        <Button onClick={close} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={save.isPending} onClick={() => save.mutate()}>Kaydet</Button>
      </DialogActions>
    </Dialog>
  )
}

// ------------------------------------------------------------------ ekler

function AttachmentItem({ requestId, att, canDelete }: { requestId: string; att: MaintenanceAttachment; canDelete: boolean }) {
  const qc = useQueryClient()
  const isImage = att.contentType.startsWith('image/')
  const [preview, setPreview] = useState(false)
  const blob = useQuery({
    queryKey: ['maintenance', 'file', att.id],
    queryFn: () => fetchAttachment(requestId, att.id),
    enabled: isImage,
    staleTime: Infinity,
  })
  const url = useMemo(() => (blob.data ? URL.createObjectURL(blob.data) : null), [blob.data])
  useEffect(() => () => { if (url) URL.revokeObjectURL(url) }, [url])
  const remove = useMutation({
    mutationFn: async () => api.delete(`${BASE}/${requestId}/attachments/${att.id}`),
    onSuccess: () => void invalidateMaintenance(qc),
  })
  const download = () => void downloadAttachment(requestId, att.id, att.fileName)

  return (
    <>
      <Box sx={{ position: 'relative', width: isImage ? 112 : 'auto' }}>
        {isImage ? (
          <Box component="button" type="button" onClick={() => setPreview(true)} aria-label={`${att.fileName} önizle`}
            sx={{ width: 112, height: 84, p: 0, border: 1, borderColor: 'divider', borderRadius: '10px', overflow: 'hidden', cursor: 'zoom-in', bgcolor: '#F4F7FD', display: 'block' }}>
            {url ? <Box component="img" src={url} alt={att.fileName} sx={{ width: '100%', height: '100%', objectFit: 'cover' }} />
              : <Skeleton variant="rectangular" width={112} height={84} />}
          </Box>
        ) : (
          <Chip icon={<AttachFileIcon />} label={`${att.fileName} · ${fmtSize(att.size)}`} onClick={download} variant="outlined"
            onDelete={canDelete ? () => remove.mutate() : undefined} deleteIcon={<DeleteIcon aria-label={`${att.fileName} kaldır`} />} />
        )}
        {isImage && canDelete && (
          <Tooltip title="Kaldır">
            <IconButton size="small" aria-label={`${att.fileName} kaldır`} onClick={() => remove.mutate()}
              sx={{ position: 'absolute', top: 4, right: 4, bgcolor: 'rgba(255,255,255,.9)', '&:hover': { bgcolor: '#fff' } }}>
              <DeleteIcon sx={{ fontSize: 16 }} />
            </IconButton>
          </Tooltip>
        )}
      </Box>
      <Dialog open={preview} onClose={() => setPreview(false)} maxWidth="lg">
        <DialogContent sx={{ p: 1 }}>
          {url && <Box component="img" src={url} alt={att.fileName} sx={{ maxWidth: '100%', maxHeight: '80vh', display: 'block' }} />}
        </DialogContent>
        <DialogActions>
          <Typography variant="body2" color="textSecondary" sx={{ flex: 1, pl: 1 }}>{att.fileName}</Typography>
          <Button startIcon={<DownloadIcon />} onClick={download}>İndir</Button>
          <Button onClick={() => setPreview(false)} color="inherit">Kapat</Button>
        </DialogActions>
      </Dialog>
    </>
  )
}

function Attachments({ request, items, canDelete }: { request: MaintenanceDetail; items: MaintenanceAttachment[]; canDelete: (a: MaintenanceAttachment) => boolean }) {
  if (!items.length) return null
  return (
    <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 1, mt: 1.5 }}>
      {items.map((a) => <AttachmentItem key={a.id} requestId={request.id} att={a} canDelete={canDelete(a)} />)}
    </Stack>
  )
}

// ------------------------------------------------------------------ zaman çizelgesi

function authorOf(e: MaintenanceEvent) {
  if (e.isMine) return 'Siz'
  return e.authorName ?? (e.byStaff ? 'Yönetim' : 'Talep sahibi')
}

function eventLine(e: MaintenanceEvent): ReactNode {
  switch (e.kind) {
    case 'StatusChange':
      return e.isAuto
        ? '3 gün içinde onay ya da itiraz gelmediği için talep kendiliğinden kapandı.'
        : <><b>{authorOf(e)}</b> durumu <b>{e.toStatus ? maintenanceStatusLabels[e.toStatus] : ''}</b> olarak değiştirdi.</>
    case 'Assignment':
      return <><b>{authorOf(e)}</b> {e.assigneeName ? <>sorumlu olarak <b>{e.assigneeName}</b> kişisini atadı</> : 'sorumluyu kaldırdı'}
        {e.body ? <>; firma/usta: <b>{e.body}</b></> : ''}.</>
    case 'ExpenseLinked':
      return <><b>{authorOf(e)}</b> gider bağladı: {e.body}</>
    case 'ExpenseUnlinked':
      return <><b>{authorOf(e)}</b> gider bağlantısını kaldırdı: {e.body}</>
    default:
      return null
  }
}

function Timeline({ request, canDelete }: { request: MaintenanceDetail; canDelete: (a: MaintenanceAttachment) => boolean }) {
  return (
    <Stack spacing={1.5}>
      <Typography variant="body2" color="textSecondary">
        {fmtDateTime(request.createdAt)} · {request.isMine ? 'Talebi siz açtınız.' : request.reporterName ? `Talebi ${request.reporterName} açtı.` : 'Talep açıldı.'}
      </Typography>
      {request.events.map((e) => {
        if (e.kind === 'Comment' || e.kind === 'InternalNote') {
          const internal = e.kind === 'InternalNote'
          return (
            <Box key={e.id} sx={{
              p: 1.75, borderRadius: '10px', border: 1,
              borderColor: internal ? '#FCD34D' : e.byStaff ? '#BFDBFE' : 'divider',
              bgcolor: internal ? '#FFFBEB' : e.byStaff ? '#EFF6FF' : '#fff',
              ml: e.byStaff ? 0 : { sm: 4 }, mr: e.byStaff ? { sm: 4 } : 0,
            }}>
              <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: 0.5, flexWrap: 'wrap' }}>
                <Typography sx={{ fontWeight: 700, fontSize: 14 }}>{authorOf(e)}</Typography>
                {e.byStaff && !internal && <Chip size="small" label="Yönetim" sx={{ height: 20, fontSize: 11 }} />}
                {internal && <Chip size="small" icon={<LockIcon sx={{ fontSize: 14 }} />} label="İç not · sakin görmez" color="warning" variant="outlined" sx={{ height: 20, fontSize: 11 }} />}
                <Typography variant="caption" color="textSecondary">{fmtDateTime(e.at)}</Typography>
              </Stack>
              <Typography sx={{ whiteSpace: 'pre-wrap', fontSize: 14.5 }}>{e.body}</Typography>
              <Attachments request={request} items={e.attachments} canDelete={canDelete} />
            </Box>
          )
        }
        return (
          <Box key={e.id} sx={{ pl: 1.5, borderLeft: 3, borderColor: e.kind === 'StatusChange' ? 'primary.light' : 'divider' }}>
            <Typography variant="body2">{eventLine(e)}</Typography>
            {e.body && e.kind === 'StatusChange' && <Typography variant="body2" sx={{ whiteSpace: 'pre-wrap', mt: 0.25 }}>“{e.body}”</Typography>}
            <Typography variant="caption" color="textSecondary">{fmtDateTime(e.at)}</Typography>
          </Box>
        )
      })}
    </Stack>
  )
}

function Composer({ request }: { request: MaintenanceDetail }) {
  const qc = useQueryClient()
  const fileInput = useRef<HTMLInputElement>(null)
  const [body, setBody] = useState('')
  const [internal, setInternal] = useState(false)
  const [files, setFiles] = useState<File[]>([])
  const [fileError, setFileError] = useState<string | null>(null)
  const send = useMutation({
    mutationFn: async () => {
      const ev = (await api.post<MaintenanceEvent>(`${BASE}/${request.id}/comments`, { body: body.trim(), isInternal: internal })).data
      for (const f of files) await uploadAttachment(request.id, f, ev.id)
    },
    onSuccess: () => { setBody(''); setFiles([]); setInternal(false); void invalidateMaintenance(qc) },
    onError: () => void invalidateMaintenance(qc),
  })
  const add = (list: FileList | null) => {
    setFileError(null)
    const picked = [...(list ?? [])]
    const tooBig = picked.find((f) => f.size > MAX_FILE_BYTES)
    if (tooBig) { setFileError(`"${tooBig.name}" 10 MB sınırını aşıyor.`); return }
    setFiles((f) => [...f, ...picked])
  }

  return (
    <Box component="form" onSubmit={(e) => { e.preventDefault(); if (body.trim()) send.mutate() }}>
      {send.error && <Alert severity="error" sx={{ mb: 1 }}>{getErrorMessage(send.error)}</Alert>}
      {fileError && <Alert severity="error" sx={{ mb: 1 }}>{fileError}</Alert>}
      <TextField fullWidth multiline minRows={2} placeholder={internal ? 'Yalnızca yönetimin göreceği not…' : 'Mesajınızı yazın…'} value={body}
        onChange={(e) => setBody(e.target.value)} slotProps={{ htmlInput: { maxLength: 4000, 'aria-label': 'Mesaj' } }}
        sx={internal ? { '& .MuiOutlinedInput-root': { bgcolor: '#FFFBEB' } } : undefined} />
      {files.length > 0 && (
        <Stack direction="row" sx={{ flexWrap: 'wrap', gap: 1, mt: 1 }}>
          {files.map((f, i) => <Chip key={`${f.name}-${i}`} size="small" label={f.name} onDelete={() => setFiles((x) => x.filter((_, j) => j !== i))} />)}
        </Stack>
      )}
      <Stack direction="row" spacing={1} sx={{ mt: 1, alignItems: 'center', flexWrap: 'wrap' }}>
        {request.actions.canAttach && (
          <Button size="small" startIcon={<AttachFileIcon />} onClick={() => fileInput.current?.click()}>Dosya</Button>
        )}
        <input ref={fileInput} type="file" hidden multiple accept={ALLOWED_EXTENSIONS} onChange={(e) => { add(e.target.files); e.target.value = '' }} />
        {request.actions.canAddInternalNote && (
          <FormControlLabel sx={{ mx: 0.5, '& .MuiSwitch-root': { mr: 0.75 } }} control={<Switch size="small" checked={internal} onChange={(e) => setInternal(e.target.checked)} />} label="İç not" />
        )}
        <Box sx={{ flex: 1 }} />
        <Button type="submit" variant="contained" startIcon={<SendIcon />} disabled={!body.trim() || send.isPending}>
          {send.isPending ? 'Gönderiliyor…' : 'Gönder'}
        </Button>
      </Stack>
    </Box>
  )
}

// ------------------------------------------------------------------ giderler

function LinkExpenseDialog({ request, open, onClose }: { request: MaintenanceDetail; open: boolean; onClose: () => void }) {
  const qc = useQueryClient()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [picked, setPicked] = useState<CashEntry | null>(null)
  const [newOpen, setNewOpen] = useState(false)
  const linked = new Set((request.expenses ?? []).map((e) => e.cashEntryId))
  const entries = useQuery({
    queryKey: ['cash', 'entries', 'link-search', debounced],
    queryFn: async () => (await api.get<CashEntryPage>('/api/cash-entries', {
      params: { kind: 'Expense', status: 'Active', search: debounced || undefined, pageSize: 25 },
    })).data.items,
    enabled: open,
  })
  const link = useMutation({
    mutationFn: async (cashEntryId: string) => api.post(`${BASE}/${request.id}/expenses`, { cashEntryId }),
    onSuccess: () => { void invalidateMaintenance(qc); void qc.invalidateQueries({ queryKey: ['cash'] }); close() },
  })
  const close = () => { link.reset(); setPicked(null); setSearch(''); onClose() }

  return (
    <>
      <Dialog open={open && !newOpen} onClose={link.isPending ? undefined : close} maxWidth="sm" fullWidth>
        <DialogTitle>Gider bağla</DialogTitle>
        <DialogContent>
          {link.error && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(link.error)}</Alert>}
          <Typography color="textSecondary" sx={{ mb: 2 }}>
            Gelir & Gider'e kaydedilmiş bir gideri seçin ya da yeni gider kaydedin. Gider kaydı değişmez; yalnızca bu talebe bağlanır.
          </Typography>
          <Autocomplete options={(entries.data ?? []).filter((e) => !linked.has(e.id))} value={picked} onChange={(_, v) => setPicked(v)}
            loading={entries.isFetching} filterOptions={(x) => x} onInputChange={(_, v, reason) => { if (reason === 'input') setSearch(v) }}
            getOptionLabel={(e) => `${fmtDay(e.date)} · ${e.description} · ${fmtMoney(e.amount)}`} isOptionEqualToValue={(a, b) => a.id === b.id}
            noOptionsText="Gider bulunamadı"
            renderOption={(props, e) => (
              <li {...props} key={e.id}>
                <Box>
                  <Typography sx={{ fontWeight: 600 }}>{e.description} · {fmtMoney(e.amount)}</Typography>
                  <Typography variant="caption" color="textSecondary">{fmtDay(e.date)} · {e.categoryName} · {e.accountName}{e.counterparty ? ` · ${e.counterparty}` : ''}</Typography>
                </Box>
              </li>
            )}
            renderInput={(p) => <TextField {...p} label="Gider ara (açıklama, firma, belge no)" />} />
        </DialogContent>
        <DialogActions sx={{ px: 3, pb: 2 }}>
          <Button startIcon={<AddIcon />} onClick={() => setNewOpen(true)} sx={{ mr: 'auto' }}>Yeni gider kaydet</Button>
          <Button onClick={close} color="inherit" disabled={link.isPending}>Vazgeç</Button>
          <Button variant="contained" disabled={!picked || link.isPending} onClick={() => picked && link.mutate(picked.id)}>Bağla</Button>
        </DialogActions>
      </Dialog>
      <CashEntryFormDialog open={open && newOpen} initialKind="Expense" onClose={() => setNewOpen(false)}
        onCreated={(e) => { setNewOpen(false); link.mutate(e.id) }} />
    </>
  )
}

function ExpensesCard({ request }: { request: MaintenanceDetail }) {
  const qc = useQueryClient()
  const [open, setOpen] = useState(false)
  const unlink = useMutation({
    mutationFn: async (cashEntryId: string) => api.delete(`${BASE}/${request.id}/expenses/${cashEntryId}`),
    onSuccess: () => void invalidateMaintenance(qc),
  })
  const expenses = request.expenses ?? []
  return (
    <Card sx={{ p: 2.5 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 1 }}>
        <Typography variant="h6">Masraf</Typography>
        <Typography variant="h6" sx={{ fontVariantNumeric: 'tabular-nums' }}>{fmtMoney(request.totalCost ?? 0)}</Typography>
      </Stack>
      {unlink.error && <Alert severity="error" sx={{ mb: 1 }}>{getErrorMessage(unlink.error)}</Alert>}
      {expenses.length === 0 ? (
        <Typography variant="body2" color="textSecondary" sx={{ mb: 1.5 }}>Bu talebe bağlı gider yok.</Typography>
      ) : (
        <Table size="small" sx={{ mb: 1.5 }}>
          <TableBody>
            {expenses.map((e) => (
              <TableRow key={e.cashEntryId} sx={{ opacity: e.isReversed ? 0.55 : 1 }}>
                <TableCell sx={{ px: 0 }}>
                  <Typography variant="body2" sx={{ fontWeight: 600 }}>{e.description}</Typography>
                  <Typography variant="caption" color="textSecondary">{fmtDay(e.date)} · {e.categoryName}{e.counterparty ? ` · ${e.counterparty}` : ''}</Typography>
                  {e.isReversed && <Chip size="small" label="İptal edildi" sx={{ ml: 1, height: 18, fontSize: 11 }} />}
                </TableCell>
                <TableCell align="right" sx={{ whiteSpace: 'nowrap', textDecoration: e.isReversed ? 'line-through' : 'none' }}>{fmtMoney(e.amount)}</TableCell>
                {request.actions.canLinkExpense && (
                  <TableCell padding="checkbox" sx={{ pr: 0 }}>
                    <Tooltip title="Bağlantıyı kaldır"><IconButton size="small" aria-label={`${e.description} bağlantısını kaldır`} onClick={() => unlink.mutate(e.cashEntryId)}><LinkOffIcon fontSize="small" /></IconButton></Tooltip>
                  </TableCell>
                )}
              </TableRow>
            ))}
          </TableBody>
        </Table>
      )}
      {request.actions.canLinkExpense && <Button size="small" startIcon={<LinkIcon />} onClick={() => setOpen(true)}>Gider bağla</Button>}
      <LinkExpenseDialog request={request} open={open} onClose={() => setOpen(false)} />
    </Card>
  )
}

// ------------------------------------------------------------------ sayfa

function Info({ label, children }: { label: string; children: ReactNode }) {
  return (
    <Box>
      <Typography variant="caption" color="textSecondary">{label}</Typography>
      <Typography sx={{ fontWeight: 600 }}>{children}</Typography>
    </Box>
  )
}

export function MaintenanceDetailPage() {
  const { id } = useParams<{ id: string }>()
  const qc = useQueryClient()
  const { activeSite, isStaff, isFinance } = useSite()
  const fileInput = useRef<HTMLInputElement>(null)
  const [target, setTarget] = useState<MaintenanceStatus | null>(null)
  const [assignOpen, setAssignOpen] = useState(false)
  const [editOpen, setEditOpen] = useState(false)

  const q = useQuery({
    queryKey: ['maintenance', activeSite?.id, 'detail', id],
    queryFn: async () => (await api.get<MaintenanceDetail>(`${BASE}/${id}`)).data,
    enabled: !!activeSite && !!id,
  })
  const upload = useMutation({
    mutationFn: async (files: File[]) => { for (const f of files) await uploadAttachment(id!, f) },
    onSettled: () => void invalidateMaintenance(qc),
  })

  const back = <Button component={RouterLink} to="/talepler" startIcon={<ArrowBackIcon />} color="inherit" sx={{ mb: 1 }}>Arıza & Talepler</Button>
  if (q.isLoading) return <>{back}<Skeleton variant="rounded" height={320} /></>
  if (q.isError || !q.data) return <>{back}<Alert severity="error">{getErrorMessage(q.error)}</Alert></>

  const r = q.data
  const final = r.status === 'Closed' || r.status === 'Cancelled'
  const canDelete = (a: MaintenanceAttachment) => !final && (a.isMine || isFinance)
  const awaitingMe = r.status === 'Resolved' && r.isMine

  return (
    <>
      {back}
      <PageHeader help="10-ariza-ve-talepler" title={`#${r.number} ${r.title}`}
        actions={<>
          {r.actions.canEdit && <Button variant="outlined" startIcon={<EditIcon />} onClick={() => setEditOpen(true)}>Düzenle</Button>}
          {r.actions.canAssign && <Button variant="outlined" startIcon={<PersonAddIcon />} onClick={() => setAssignOpen(true)}>Sorumlu</Button>}
        </>} />

      {awaitingMe && r.autoCloseAt && (
        <Alert severity="success" sx={{ mb: 2 }}>
          Yönetim sorunun çözüldüğünü bildirdi. Sorun gerçekten çözüldüyse onaylayın; sürüyorsa “Sorun devam ediyor” deyin.
          {` ${fmtDateTime(r.autoCloseAt)} tarihine kadar yanıt vermezseniz talep kendiliğinden kapanır.`}
        </Alert>
      )}
      {!awaitingMe && r.status === 'Resolved' && r.autoCloseAt && isStaff && (
        <Alert severity="info" sx={{ mb: 2 }}>Talep sahibinin onayı bekleniyor. Yanıt gelmezse {fmtDateTime(r.autoCloseAt)} tarihinde kendiliğinden kapanır.</Alert>
      )}

      <Box sx={{ display: 'grid', gap: 2.5, gridTemplateColumns: { xs: '1fr', lg: '2fr 1fr' }, alignItems: 'start' }}>
        <Stack spacing={2.5}>
          <Card sx={{ p: 2.5 }}>
            <Stack direction="row" spacing={1} sx={{ mb: 1.5, flexWrap: 'wrap', gap: 1 }}>
              <MaintenanceStatusChip status={r.status} />
              <PriorityChip priority={r.priority} />
              <Chip size="small" variant="outlined" label={r.categoryName} />
            </Stack>
            <Typography sx={{ whiteSpace: 'pre-wrap' }}>{r.description}</Typography>
            <Attachments request={r} items={r.attachments} canDelete={canDelete} />
            {r.actions.canAttach && (
              <Box sx={{ mt: 1.5 }}>
                <Button size="small" startIcon={<AttachFileIcon />} disabled={upload.isPending} onClick={() => fileInput.current?.click()}>
                  {upload.isPending ? 'Yükleniyor…' : 'Fotoğraf / dosya ekle'}
                </Button>
                <input ref={fileInput} type="file" hidden multiple accept={ALLOWED_EXTENSIONS}
                  onChange={(e) => { const f = [...(e.target.files ?? [])]; e.target.value = ''; if (f.length) upload.mutate(f) }} />
              </Box>
            )}
            {upload.error && <Alert severity="error" sx={{ mt: 1 }}>{getErrorMessage(upload.error)}</Alert>}
          </Card>

          <Card sx={{ p: 2.5 }}>
            <Typography variant="h6" sx={{ mb: 2 }}>Geçmiş ve yazışma</Typography>
            <Timeline request={r} canDelete={canDelete} />
            {r.actions.canComment && (<><Divider sx={{ my: 2 }} /><Composer request={r} /></>)}
            {!r.actions.canComment && !isStaff && !r.isMine && (
              <Typography variant="body2" color="textSecondary" sx={{ mt: 2 }}>Ortak alan talebidir; yalnızca talep sahibi ve yönetim yazabilir.</Typography>
            )}
          </Card>
        </Stack>

        <Stack spacing={2.5}>
          {r.actions.transitions.length > 0 && (
            <Card sx={{ p: 2.5 }}>
              <Typography variant="h6" sx={{ mb: 1.5 }}>İşlemler</Typography>
              <Stack spacing={1}>
                {r.actions.transitions.map((s) => {
                  const t = transitionText(r.status, s, r.isMine, isStaff)
                  // İleri adım birincil düğmedir; bir önceki duruma dönmek ikincil kalır.
                  const back = maintenanceStatuses.indexOf(s) < maintenanceStatuses.indexOf(r.status)
                  return (
                    <Button key={s} fullWidth variant={t.danger || back ? 'outlined' : 'contained'} color={t.danger ? 'error' : 'primary'} onClick={() => setTarget(s)}>
                      {t.button}
                    </Button>
                  )
                })}
              </Stack>
            </Card>
          )}

          <Card sx={{ p: 2.5 }}>
            <Stack spacing={1.5}>
              <Info label="Yer">{placeText(r.unit, r.location)}</Info>
              {(isStaff || r.isMine) && <Info label="Talep sahibi">{r.isMine ? 'Siz' : r.reporterName ?? '—'}</Info>}
              <Info label="Sorumlu">{r.assigneeName ?? 'Atanmadı'}</Info>
              {r.contractor && <Info label="Dış firma / usta">{r.contractor}</Info>}
              <Info label="Açılış">{fmtDateTime(r.createdAt)}</Info>
              {r.resolvedAt && r.status !== 'Open' && r.status !== 'InProgress' && <Info label="Çözüldü">{fmtDateTime(r.resolvedAt)}</Info>}
              {r.closedAt && <Info label="Kapandı">{fmtDate(r.closedAt)}</Info>}
              {r.cancelledAt && <Info label="İptal">{fmtDateTime(r.cancelledAt)}</Info>}
            </Stack>
          </Card>

          {r.expenses && <ExpensesCard request={r} />}
        </Stack>
      </Box>

      <StatusDialog request={r} target={target} onClose={() => setTarget(null)} />
      {r.actions.canAssign && <AssignDialog request={r} open={assignOpen} onClose={() => setAssignOpen(false)} />}
      <MaintenanceFormDialog open={editOpen} request={r} onClose={() => setEditOpen(false)} />
    </>
  )
}
