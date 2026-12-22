import { useState } from 'react'
import { useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, Typography } from '@mui/material'
import AttachFileIcon from '@mui/icons-material/AttachFileOutlined'
import type { Occurrence, WorkTaskRecordKind } from '../../shared/api/types'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateWorkTasks } from '../../shared/api/invalidate'
import { fmtDay } from '../../shared/i18n/tr'
import { markOccurrence } from './queries'

const MAX_FILES = 5

/** Yapıldı (not + en çok 5 dosya, isteğe bağlı) ya da Atla (not zorunlu) penceresi. */
export function RecordDialog({ occurrence, kind, onClose }: { occurrence: Occurrence | null; kind: WorkTaskRecordKind; onClose: () => void }) {
  const qc = useQueryClient()
  const [note, setNote] = useState('')
  const [files, setFiles] = useState<File[]>([])
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const skip = kind === 'Skipped'
  const o = occurrence

  const close = () => { setNote(''); setFiles([]); setError(null); onClose() }
  const save = async () => {
    if (!o) return
    if (skip && !note.trim()) { setError('Atlamak için not zorunludur.'); return }
    setBusy(true)
    setError(null)
    try {
      await markOccurrence(o.taskId, { date: o.date, kind, note: note.trim() || undefined }, files)
      invalidateWorkTasks(qc)
      close()
    } catch (e) {
      invalidateWorkTasks(qc)
      setError(getErrorMessage(e))
    } finally {
      setBusy(false)
    }
  }

  return (
    <Dialog open={!!o} onClose={close} fullWidth maxWidth="sm">
      <DialogTitle>{skip ? (o?.kind === 'OneOff' ? 'İşi iptal et' : 'Atla') : 'Yapıldı'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          <Typography color="text.secondary">{o?.title} · {fmtDay(o?.date ?? null)}</Typography>
          {error && <Alert severity="error">{error}</Alert>}
          <TextField label={skip ? 'Not (zorunlu)' : 'Not (isteğe bağlı)'} value={note} onChange={(e) => setNote(e.target.value)}
            multiline minRows={2} slotProps={{ htmlInput: { maxLength: 1000 } }} autoFocus />
          {!skip && (
            <Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
              <Button component="label" variant="outlined" startIcon={<AttachFileIcon />} disabled={files.length >= MAX_FILES}>
                Fotoğraf / dosya ekle
                <input hidden type="file" multiple accept="image/*,.pdf,.doc,.docx,.xls,.xlsx,.txt"
                  onChange={(e) => { setFiles((f) => [...f, ...Array.from(e.target.files ?? [])].slice(0, MAX_FILES)); e.target.value = '' }} />
              </Button>
              {files.map((f, i) => (
                <Button key={i} size="small" onClick={() => setFiles((all) => all.filter((_, j) => j !== i))}>{f.name} ✕</Button>
              ))}
            </Stack>
          )}
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={close}>Vazgeç</Button>
        <Button variant="contained" onClick={save} disabled={busy}>Kaydet</Button>
      </DialogActions>
    </Dialog>
  )
}
