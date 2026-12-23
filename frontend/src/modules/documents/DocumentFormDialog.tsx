import { useRef, useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, MenuItem, TextField, ToggleButton, ToggleButtonGroup, Typography } from '@mui/material'
import UploadIcon from '@mui/icons-material/UploadFileOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import { invalidateDocuments } from '../../shared/api/invalidate'
import type { ArchiveDocument, DocumentInput, DocumentVisibility } from '../../shared/api/types'
import { documentVisibilities, documentVisibilityLabels, fmtSize, todayIso } from '../../shared/i18n/tr'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { ALLOWED_EXTENSIONS, checkFile, useDocumentCategories } from './queries'

interface Props { document: ArchiveDocument | null; onClose: () => void }

/** Belge yükleme / bilgilerini düzenleme. Yüklenen dosya sonradan değiştirilmez. Yalnızca açıkken bağlanır; durum her açılışta sıfırdır. */
export function DocumentFormDialog({ document: doc, onClose }: Props) {
  const qc = useQueryClient()
  const fileInput = useRef<HTMLInputElement>(null)
  const categories = useDocumentCategories()
  const [title, setTitle] = useState(doc?.title ?? '')
  // Dosya adından doldurulan başlık; kullanıcı değiştirmediyse başka dosya seçilince yenilenir.
  const [autoTitle, setAutoTitle] = useState('')
  const [categoryId, setCategoryId] = useState(doc?.categoryId ?? '')
  const [documentDate, setDocumentDate] = useState(doc?.documentDate ?? todayIso())
  const [description, setDescription] = useState(doc?.description ?? '')
  const [visibility, setVisibility] = useState<DocumentVisibility>(doc?.visibility ?? 'Management')
  const [file, setFile] = useState<File | null>(null)
  const [fileError, setFileError] = useState<string | null>(null)
  const [missing, setMissing] = useState<Record<string, string>>({})

  const save = useMutation({
    mutationFn: async () => {
      const input: DocumentInput = { title: title.trim(), categoryId, documentDate, description: description.trim() || null, visibility }
      if (doc) return api.put(`/api/documents/${doc.id}`, input)
      const form = new FormData()
      for (const [key, value] of Object.entries(input)) if (value) form.append(key, value)
      form.append('files', file!)
      return api.post('/api/documents', form)
    },
    onSuccess: () => { invalidateDocuments(qc); onClose() },
  })

  const pickFile = (picked: File | undefined) => {
    if (!picked) return
    const problem = checkFile(picked)
    setFileError(problem)
    // Reddedilen seçim önceki dosyayı da kaldırır; yoksa "Yükle" yanlışlıkla eskisini gönderir.
    setFile(problem ? null : picked)
    if (problem) return
    if (!title.trim() || title === autoTitle) {
      const name = picked.name.normalize('NFC').replace(/\.[^.]+$/, '').slice(0, 200)
      setTitle(name); setAutoTitle(name)
    }
  }

  const submit = () => {
    const m: Record<string, string> = {}
    if (!title.trim()) m.title = 'Başlık zorunludur.'
    if (!categoryId) m.categoryId = 'Kategori seçin.'
    if (!documentDate) m.documentDate = 'Belge tarihi zorunludur.'
    if (!doc && !file) m.files = 'Dosya seçin.'
    setMissing(m)
    if (Object.keys(m).length === 0) save.mutate()
  }

  const fe: Record<string, string> = { ...getFieldErrors(save.error), ...missing }
  const general = save.error && Object.keys(getFieldErrors(save.error)).length === 0 ? getErrorMessage(save.error) : null
  // Pasif kategori yalnızca belgenin zaten bulunduğu kategoriyse seçenekte kalır.
  const options = (categories.data ?? []).filter((c) => c.isActive || c.id === doc?.categoryId)

  return (
    <FormDialog open title={doc ? 'Belgeyi düzenle' : 'Belge yükle'} submitLabel={doc ? 'Kaydet' : 'Yükle'}
      submitting={save.isPending} error={general} onClose={onClose} onSubmit={submit}>
      {categories.isError && <Alert severity="error" sx={{ mb: 2 }}>Kategoriler yüklenemedi: {getErrorMessage(categories.error)}</Alert>}
      <FormGrid>
        <Box className="full">
          {doc ? (
            <Typography variant="body2" color="text.secondary">Dosya: <b>{doc.fileName}</b> ({fmtSize(doc.size)})</Typography>
          ) : (
            <>
              <Button variant="outlined" startIcon={<UploadIcon />} onClick={() => fileInput.current?.click()}>{file ? 'Başka dosya seç' : 'Dosya seç'}</Button>
              <input ref={fileInput} type="file" hidden accept={ALLOWED_EXTENSIONS} aria-label="Dosya"
                onChange={(e) => { pickFile(e.target.files?.[0]); e.target.value = '' }} />
              <Typography variant="body2" color="text.secondary" sx={{ mt: 1, overflowWrap: 'anywhere' }}>
                {file ? `${file.name} (${fmtSize(file.size)})` : 'PDF, görsel, Word, Excel, PowerPoint veya TXT; en fazla 10 MB.'}
              </Typography>
              {(fileError || (!file && fe.files) || getFieldErrors(save.error).files) && (
                <Alert severity="error" sx={{ mt: 1 }}>{fileError ?? fe.files}</Alert>
              )}
            </>
          )}
        </Box>
        <TextField className="full" required label="Başlık" value={title} onChange={(e) => setTitle(e.target.value)}
          error={!!fe.title} helperText={fe.title} slotProps={{ htmlInput: { maxLength: 200 } }} />
        <TextField select required label="Kategori" value={options.some((c) => c.id === categoryId) ? categoryId : ''} onChange={(e) => setCategoryId(e.target.value)}
          error={!!fe.categoryId} helperText={fe.categoryId}>
          {options.map((c) => <MenuItem key={c.id} value={c.id}>{c.name}</MenuItem>)}
        </TextField>
        <TextField required type="date" label="Belge tarihi" value={documentDate} onChange={(e) => setDocumentDate(e.target.value)}
          error={!!fe.documentDate} helperText={fe.documentDate} slotProps={{ inputLabel: { shrink: true } }} />
        <TextField className="full" multiline minRows={2} label="Açıklama (isteğe bağlı)" value={description} onChange={(e) => setDescription(e.target.value)}
          error={!!fe.description} helperText={fe.description} slotProps={{ htmlInput: { maxLength: 2000 } }} />
        <Box className="full">
          <Typography variant="caption" color="text.secondary" component="p" sx={{ mb: 0.5 }}>Kimler görebilir</Typography>
          <ToggleButtonGroup exclusive size="small" color="primary" value={visibility} aria-label="Kimler görebilir"
            onChange={(_, v: DocumentVisibility | null) => v && setVisibility(v)}>
            {documentVisibilities.map((v) => <ToggleButton key={v} value={v} sx={{ px: 2 }}>{documentVisibilityLabels[v]}</ToggleButton>)}
          </ToggleButtonGroup>
          <Typography variant="body2" color="text.secondary" sx={{ mt: 1 }}>
            {visibility === 'Residents' ? 'Sitedeki bütün sakinler ve görevliler görebilir.' : 'Yalnızca yönetici ve muhasebeci görebilir.'}
          </Typography>
        </Box>
      </FormGrid>
    </FormDialog>
  )
}
