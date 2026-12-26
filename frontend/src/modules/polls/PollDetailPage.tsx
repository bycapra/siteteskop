import { useId, useState } from 'react'
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Card, FormControl, FormControlLabel, FormLabel, Radio, RadioGroup, Skeleton, Stack, TextField, Typography } from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import { invalidatePolls } from '../../shared/api/invalidate'
import type { MyPollUnit, Poll } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtDateTime, pollAudienceLabels } from '../../shared/i18n/tr'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { FormDialog } from '../../shared/ui/FormDialog'
import { PageHeader } from '../../shared/ui/PageHeader'
import { fromLocalInput, toLocalInput } from '../announcements/queries'
import { PollFormDialog } from './PollFormDialog'
import { PollResults } from './PollResults'
import { PollStatusChip } from './PollStatusChip'
import { PUBLISH_WARNING, pollsUrl, turnoutText, usePoll } from './queries'

type Action = 'publish' | 'close' | 'cancel' | 'delete'

const confirmTexts: Record<Action, { title: string; text: string; label: string }> = {
  publish: { title: 'Anketi yayınla', text: PUBLISH_WARNING, label: 'Yayınla' },
  close: { title: 'Anketi şimdi bitir', text: 'Oylama hemen kapanır ve sonuç görünür. Anket yeniden açılamaz.', label: 'Şimdi bitir' },
  cancel: { title: 'Anketi iptal et', text: 'Oylama kapanır ve sonuç kimseye gösterilmez. Bu işlem geri alınamaz.', label: 'İptal et' },
  delete: { title: 'Taslağı sil', text: 'Taslak anket silinecek. Bu işlem geri alınamaz.', label: 'Sil' },
}

export function PollDetailPage() {
  const { id } = useParams()
  const poll = usePoll(id)
  return (
    <>
      <Button component={RouterLink} to="/anketler" startIcon={<ArrowBackIcon />} color="inherit" sx={{ mb: 1 }}>Anketler</Button>
      {poll.error && !poll.data && <Alert severity="error">{getErrorMessage(poll.error)}</Alert>}
      {poll.isLoading && <Skeleton variant="rounded" height={280} />}
      {poll.data && <Detail key={poll.data.id} poll={poll.data} />}
    </>
  )
}

function Detail({ poll }: { poll: Poll }) {
  const qc = useQueryClient()
  const navigate = useNavigate()
  const { canManage } = useSite()
  // Son işlem kapanırken de tutulur: pencere kaybolurken metni ve düğmesi değişmesin.
  const [confirm, setConfirm] = useState<{ action: Action; open: boolean }>({ action: 'publish', open: false })
  const ask = (a: Action) => setConfirm({ action: a, open: true })
  const closeConfirm = () => setConfirm((c) => ({ ...c, open: false }))
  const [editing, setEditing] = useState(false)
  const [extending, setExtending] = useState(false)
  const action = useMutation({
    mutationFn: async (a: Action) => {
      if (a === 'delete') await api.delete(`${pollsUrl}/${poll.id}`)
      else await api.post(`${pollsUrl}/${poll.id}/${a}`)
    },
    onSuccess: (_, a) => { if (a === 'delete') navigate('/anketler', { replace: true }) },
    onSettled: () => { closeConfirm(); invalidatePolls(qc) },
  })
  const confirmText = confirmTexts[confirm.action]
  const open = poll.status === 'Open'
  const draft = poll.status === 'Draft'

  return (
    <>
      <PageHeader title={poll.question} help="15-anketler" actions={canManage && (draft ? <>
        <Button color="error" onClick={() => ask('delete')}>Sil</Button>
        <Button variant="outlined" onClick={() => setEditing(true)}>Düzenle</Button>
        <Button variant="contained" onClick={() => ask('publish')}>Yayınla</Button>
      </> : open && <>
        <Button color="error" onClick={() => ask('cancel')}>İptal et</Button>
        <Button variant="outlined" onClick={() => setExtending(true)}>Süreyi uzat</Button>
        <Button variant="outlined" onClick={() => ask('close')}>Şimdi bitir</Button>
      </>)} />
      {action.error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => action.reset()}>{getErrorMessage(action.error)}</Alert>}

      <Stack spacing={2.5} sx={{ maxWidth: 760 }}>
        <Card sx={{ p: 2.5 }}>
          <Stack direction="row" spacing={2} sx={{ alignItems: 'center', flexWrap: 'wrap', rowGap: 1 }}>
            <PollStatusChip status={poll.status} />
            <Typography variant="body2">Katılım: <b>{turnoutText(poll)}</b></Typography>
            <Typography variant="body2" color="textSecondary">Kimler oy verebilir: {pollAudienceLabels[poll.audience]}</Typography>
            <Typography variant="body2" color="textSecondary">
              {poll.endedAt ? `Bitti: ${fmtDateTime(poll.endedAt)}` : `Bitiş: ${fmtDateTime(poll.endsAt)}`}
            </Typography>
          </Stack>
          {poll.description && <Typography sx={{ mt: 2, whiteSpace: 'pre-line', overflowWrap: 'anywhere' }}>{poll.description}</Typography>}
        </Card>

        {poll.status === 'Ended' && <Card sx={{ p: 2.5 }}>
          <Typography variant="h6" component="h2" sx={{ mb: 2 }}>Sonuç</Typography>
          <PollResults poll={poll} />
        </Card>}
        {poll.status === 'Cancelled' && <Alert severity="info">Bu anket iptal edildi, sonucu gösterilmez.</Alert>}

        {open && <>
          {poll.myUnits.length > 0 && <Alert severity="info">
            Oy daire adına verilir. Aynı dairede oy hakkı olan herkes bu seçimi görür ve bitişe kadar değiştirebilir; son seçim geçerlidir.
          </Alert>}
          {poll.myUnits.map((u) => <VoteCard key={u.unitId} poll={poll} unit={u} />)}
          <Typography variant="body2" color="textSecondary">Sonuçlar anket bitince görünür.</Typography>
        </>}
        {/* Taslakta herkes, açıkken oy hakkı olmayan yönetici seçenekleri düz liste olarak görür. */}
        {(draft || poll.status === 'Cancelled' || (open && poll.myUnits.length === 0)) && <Card sx={{ p: 2.5 }}>
          <Typography variant="h6" component="h2">Seçenekler</Typography>
          <Box component="ul" sx={{ mb: 0, pl: 3 }}>
            {poll.options.map((o) => <Typography component="li" key={o.id} sx={{ overflowWrap: 'anywhere' }}>{o.text}</Typography>)}
          </Box>
        </Card>}
      </Stack>

      {editing && <PollFormDialog poll={poll} onClose={() => setEditing(false)} onSaved={() => setEditing(false)} />}
      {extending && <ExtendDialog poll={poll} onClose={() => setExtending(false)} />}
      <ConfirmDialog open={confirm.open} title={confirmText.title} text={confirmText.text} confirmLabel={confirmText.label}
        confirmColor={confirm.action === 'publish' || confirm.action === 'close' ? 'primary' : 'error'} loading={action.isPending}
        onConfirm={() => confirm.open && action.mutate(confirm.action)} onClose={closeConfirm} />
    </>
  )
}

function VoteCard({ poll, unit }: { poll: Poll; unit: MyPollUnit }) {
  const qc = useQueryClient()
  // Boşsa dairenin kayıtlı seçimi gösterilir; başkası oyu değiştirirse yenilenen veri görünür.
  const [choice, setChoice] = useState<string | null>(null)
  const { activeSite } = useSite()
  const labelId = useId()
  const vote = useMutation({
    mutationFn: async (optionId: string) => (await api.put<Poll>(`${pollsUrl}/${poll.id}/votes/${unit.unitId}`, { optionId })).data,
    // Yanıt güncel anketi taşır: yenileme başarısız olsa da kaydedilen oy ekranda görünür.
    onSuccess: (updated) => {
      qc.setQueryData(['polls', activeSite?.id, 'detail', poll.id], updated)
      setChoice(null)
      invalidatePolls(qc)
    },
    // Anket bu arada bitmiş ya da iptal edilmiş olabilir: güncel hali gösterilsin.
    onError: () => invalidatePolls(qc),
  })
  const selected = choice ?? unit.optionId
  const name = `${unit.blockName} / ${unit.unitNumber}`
  const saved = poll.options.find((o) => o.id === unit.optionId)
  return (
    <Card component="form" sx={{ p: 2.5 }} onSubmit={(e) => { e.preventDefault(); if (selected) vote.mutate(selected) }}>
      <FormControl disabled={vote.isPending} sx={{ width: '100%' }}>
        <FormLabel id={labelId} sx={{ typography: 'subtitle1', fontWeight: 700, color: 'text.primary' }}>{name}</FormLabel>
        <RadioGroup aria-labelledby={labelId} value={selected ?? ''} onChange={(e) => setChoice(e.target.value)} sx={{ my: 1 }}>
          {poll.options.map((o) => (
            <FormControlLabel key={o.id} value={o.id} control={<Radio />} label={o.text} sx={{ overflowWrap: 'anywhere', '& .MuiFormControlLabel-label': { minWidth: 0 } }} />
          ))}
        </RadioGroup>
      </FormControl>
      {vote.error && <Alert severity="error" sx={{ mb: 1.5 }}>{getErrorMessage(vote.error)}</Alert>}
      <Stack direction="row" spacing={2} sx={{ alignItems: 'center', flexWrap: 'wrap', rowGap: 1 }}>
        <Button type="submit" variant="contained" disabled={!selected || selected === unit.optionId || vote.isPending}>
          {unit.voted ? 'Oyu değiştir' : 'Oy ver'}
        </Button>
        <Typography variant="body2" color="textSecondary" role="status" sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
          {saved ? `Kayıtlı oy: ${saved.text}`
            : unit.voted ? 'Bu daire oy verdi. Oy, siz daireye bağlanmadan önce verildiği için seçim gösterilmez.' : 'Bu daire henüz oy vermedi.'}
        </Typography>
      </Stack>
    </Card>
  )
}

function ExtendDialog({ poll, onClose }: { poll: Poll; onClose: () => void }) {
  const qc = useQueryClient()
  const [endsAt, setEndsAt] = useState(() => toLocalInput(poll.endsAt))
  const save = useMutation({
    mutationFn: () => api.put(`${pollsUrl}/${poll.id}/end`, { endsAt: fromLocalInput(endsAt) }),
    onSuccess: onClose,
    onSettled: () => invalidatePolls(qc),
  })
  const field = getFieldErrors(save.error).endsAt
  return (
    <FormDialog open title="Süreyi uzat" maxWidth="xs" submitting={save.isPending} error={save.error && !field ? getErrorMessage(save.error) : null}
      onClose={onClose} onSubmit={() => endsAt && save.mutate()}>
      <TextField fullWidth required type="datetime-local" label="Bitiş zamanı" value={endsAt} onChange={(e) => setEndsAt(e.target.value)}
        slotProps={{ inputLabel: { shrink: true } }} error={!!field} helperText={field ?? `Şu anki bitiş: ${fmtDateTime(poll.endsAt)}`} />
    </FormDialog>
  )
}
