import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { isAxiosError } from 'axios'
import {
  Alert, Box, Button, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, Stack, TextField, ToggleButton, ToggleButtonGroup, Tooltip, Typography,
} from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import { invalidatePolls } from '../../shared/api/invalidate'
import type { Poll, PollAudience, PollInput } from '../../shared/api/types'
import { pollAudienceLabels, pollAudiences } from '../../shared/i18n/tr'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { fromLocalInput, toLocalInput } from '../announcements/queries'
import { PUBLISH_WARNING, pollsUrl } from './queries'

const MIN_OPTIONS = 2
const MAX_OPTIONS = 10

/** Sunucudan (ya da önündeki vekilden) kesin yanıt gelmedi: istek işlenmiş olabilir. */
const outcomeUnknown = (e: unknown) => isAxiosError(e) && (!e.response || e.response.status >= 500)

/** Anket artık taslak değil mi? Öğrenilemezse hayır sayılır, asıl hata gösterilir. */
const isPublished = async (id: string) => {
  try {
    return (await api.get<Poll>(`${pollsUrl}/${id}`)).data.status !== 'Draft'
  } catch {
    return false
  }
}

interface Props { poll: Poll | null; onClose: () => void; onSaved: (id: string) => void }

/** Yeni anket ya da taslak düzenleme. Yayınlama iki adımdır: önce taslak kaydedilir, sonra yayınlanır. */
export function PollFormDialog({ poll, onClose, onSaved }: Props) {
  const qc = useQueryClient()
  // Taslak kaydedilip yayın adımı başarısız olursa ikinci deneme yeni anket açmasın.
  const [savedId, setSavedId] = useState(poll?.id)
  // Yayın isteğinin yanıtı kaybolduysa anket yayınlanmış olabilir; ikinci denemenin 409'u buna göre yorumlanır.
  const [publishUnknown, setPublishUnknown] = useState(false)
  const [question, setQuestion] = useState(poll?.question ?? '')
  const [description, setDescription] = useState(poll?.description ?? '')
  const [options, setOptions] = useState(poll?.options.map((o) => o.text) ?? ['', ''])
  const [audience, setAudience] = useState<PollAudience>(poll?.audience ?? 'Residents')
  const [endsAt, setEndsAt] = useState(() => toLocalInput(poll?.endsAt ?? new Date(Date.now() + 7 * 86_400_000).toISOString()))
  const [confirming, setConfirming] = useState(false)

  const publishPoll = async (id: string) => {
    try {
      await api.post(`${pollsUrl}/${id}/publish`)
    } catch (e) {
      if (outcomeUnknown(e)) setPublishUnknown(true)
      throw e
    }
  }

  const save = useMutation({
    mutationFn: async (publish: boolean) => {
      const input: PollInput = {
        question: question.trim(), description: description.trim() || null, audience, endsAt: fromLocalInput(endsAt)!, options: options.map((o) => o.trim()),
      }
      try {
        const { id } = savedId
          ? (await api.put<Poll>(`${pollsUrl}/${savedId}`, input)).data
          : (await api.post<Poll>(pollsUrl, input)).data
        setSavedId(id)
        if (publish) await publishPoll(id)
        return id
      } catch (e) {
        if (publish && publishUnknown && savedId && isAxiosError(e) && e.response?.status === 409 && await isPublished(savedId)) return savedId
        throw e
      }
    },
    onSuccess: (id) => onSaved(id),
    onSettled: () => { setConfirming(false); invalidatePolls(qc) },
  })

  const fields = getFieldErrors(save.error)
  const general = save.error && Object.keys(fields).length === 0 ? getErrorMessage(save.error) : null
  const complete = !!question.trim() && !!endsAt && options.every((o) => o.trim())
  const setOption = (i: number, text: string) => setOptions((all) => all.map((o, j) => (j === i ? text : o)))

  return (
    <Dialog open onClose={save.isPending ? undefined : onClose} maxWidth="sm" fullWidth>
      <DialogTitle>{poll ? 'Anketi düzenle' : 'Yeni anket'}</DialogTitle>
      <DialogContent dividers>
        {general && <Alert severity="error" sx={{ mb: 2 }} role="alert">{general}</Alert>}
        <Stack spacing={2.5}>
          <TextField required autoFocus label="Soru" value={question} onChange={(e) => setQuestion(e.target.value)}
            error={!!fields.question} helperText={fields.question} slotProps={{ htmlInput: { maxLength: 300 } }} />
          <TextField multiline minRows={2} label="Açıklama (isteğe bağlı)" value={description} onChange={(e) => setDescription(e.target.value)}
            error={!!fields.description} helperText={fields.description} slotProps={{ htmlInput: { maxLength: 4000 } }} />

          <Box>
            <Typography variant="subtitle2" sx={{ mb: 1 }}>Seçenekler</Typography>
            <Stack spacing={1.5}>
              {options.map((text, i) => (
                <Stack key={i} direction="row" spacing={1} sx={{ alignItems: 'center' }}>
                  <TextField fullWidth size="small" label={`${i + 1}. seçenek`} value={text} onChange={(e) => setOption(i, e.target.value)}
                    slotProps={{ htmlInput: { maxLength: 200 } }} />
                  {options.length > MIN_OPTIONS && (
                    <Tooltip title="Seçeneği çıkar"><IconButton aria-label={`${i + 1}. seçeneği çıkar`}
                      onClick={() => setOptions((all) => all.filter((_, j) => j !== i))}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
                  )}
                </Stack>
              ))}
            </Stack>
            {fields.options && <Typography variant="caption" color="error" component="p" sx={{ mt: 1 }}>{fields.options}</Typography>}
            <Button size="small" startIcon={<AddIcon />} sx={{ mt: 1 }} disabled={options.length >= MAX_OPTIONS}
              onClick={() => setOptions((all) => [...all, ''])}>Seçenek ekle</Button>
          </Box>

          <Box>
            <Typography variant="subtitle2" sx={{ mb: 1 }} id="poll-audience">Kimler oy verebilir</Typography>
            <ToggleButtonGroup exclusive size="small" color="primary" value={audience} aria-labelledby="poll-audience"
              onChange={(_, v: PollAudience | null) => v && setAudience(v)}>
              {pollAudiences.map((a) => <ToggleButton key={a} value={a} sx={{ px: 2 }}>{pollAudienceLabels[a]}</ToggleButton>)}
            </ToggleButtonGroup>
            <Typography variant="caption" color="textSecondary" component="p" sx={{ mt: 1 }}>
              Her dairenin bir oyu vardır. Sakini kayıtlı olmayan daire oy veremez.
            </Typography>
          </Box>

          <TextField required type="datetime-local" label="Bitiş zamanı" value={endsAt} onChange={(e) => setEndsAt(e.target.value)}
            slotProps={{ inputLabel: { shrink: true } }} error={!!fields.endsAt} helperText={fields.endsAt} />
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2, flexWrap: 'wrap', gap: 1 }}>
        <Button onClick={onClose} color="inherit" disabled={save.isPending}>Vazgeç</Button>
        <Button variant="outlined" disabled={!complete || save.isPending} onClick={() => save.mutate(false)}>Taslak olarak kaydet</Button>
        <Button variant="contained" disabled={!complete || save.isPending} onClick={() => setConfirming(true)}>Yayınla</Button>
      </DialogActions>
      <ConfirmDialog open={confirming} title="Anketi yayınla" text={PUBLISH_WARNING} confirmLabel="Yayınla" confirmColor="primary"
        loading={save.isPending} onConfirm={() => save.mutate(true)} onClose={() => setConfirming(false)} />
    </Dialog>
  )
}
