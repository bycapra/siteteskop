import { useMemo, useState } from 'react'
import { keepPreviousData, useQuery } from '@tanstack/react-query'
import {
  Alert, Box, Button, Card, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Stack, TextField, ToggleButton, ToggleButtonGroup, Typography, useMediaQuery, useTheme,
} from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import type { Assembly, AssemblyAgendaItem, AssemblyManagement, AssemblyResult, AssemblyVotePreview, AssemblyVotesInput, VoteChoice } from '../../shared/api/types'
import { assemblyResultLabels, decisionTypeHints, voteChoiceLabels, voteChoices } from '../../shared/i18n/tr'
import { useDebounced } from '../../shared/ui/useDebounced'
import { assembliesUrl, matchesOwner, ownerName, ownerUnits, tallyText, useAssemblyChange } from './queries'

interface Props { assembly: Assembly; management: AssemblyManagement; item: AssemblyAgendaItem; index: number; onClose: () => void }
interface Mark { choice: VoteChoice; reason: string }

/** Oy girişi: katılanların hepsi "Kabul" başlar, yalnız farklı oy verenler işaretlenir. Sonucu sunucu önerir, yönetici onaylar. */
export function VoteDialog({ assembly, management: m, item, index, onClose }: Props) {
  const theme = useTheme()
  const small = useMediaQuery(theme.breakpoints.down('sm'), { noSsr: true })
  const isInfo = item.decisionType === 'Info'
  const live = useMemo(() => m.rounds.find((r) => r.round === assembly.round)?.attendance.map((a) => a.ownerId) ?? [], [m.rounds, assembly.round])
  // Pencere açıkken biri gelir ya da ayrılırsa liste kendiliğinden değişmez: yeni gelen fark edilmeden "Kabul" sayılmasın.
  const [attending, setAttending] = useState(live)
  const [marks, setMarks] = useState<Record<string, Mark>>(() => Object.fromEntries((item.votes ?? []).map((v) => [v.ownerId, { choice: v.choice, reason: v.reason ?? '' }])))
  const [fresh, setFresh] = useState<ReadonlySet<string>>(() => new Set(item.votes?.length ? live.filter((id) => !item.votes!.some((v) => v.ownerId === id)) : []))
  const [search, setSearch] = useState('')
  const [decisionText, setDecisionText] = useState(item.decisionText ?? '')
  // Boşsa öneri izlenir. Kayıtlı sonuç öneriden farklıysa seçim korunur.
  const [picked, setPicked] = useState<AssemblyResult | null>(item.saved && item.result !== item.suggested ? item.result : null)
  const [note, setNote] = useState(item.resultNote ?? '')
  const attendanceChanged = !isInfo && (live.length !== attending.length || live.some((id) => !attending.includes(id)))

  const mark = (id: string): Mark => marks[id] ?? { choice: 'Yes', reason: '' }
  const setMark = (id: string, change: Partial<Mark>) => setMarks((all) => ({ ...all, [id]: { ...(all[id] ?? { choice: 'Yes', reason: '' }), ...change } }))
  const ballot = attending.map((id) => ({ ownerId: id, choice: mark(id).choice }))
  const debounced = useDebounced(JSON.stringify(ballot), 250)
  const url = `${assembliesUrl}/${assembly.id}/agenda/${item.id}`
  const preview = useQuery({
    queryKey: ['assembly-vote-preview', item.id, debounced],
    queryFn: async () => (await api.post<AssemblyVotePreview>(`${url}/preview`, { votes: JSON.parse(debounced) })).data,
    enabled: !isInfo && attending.length > 0 && !attendanceChanged,
    placeholderData: keepPreviousData,
    retry: false,
  })
  // İşaret değişip yeni öneri gelmeden kaydedilirse ekrandaki öneri eskidir.
  const settled = isInfo || (debounced === JSON.stringify(ballot) && !preview.isPlaceholderData && preview.isSuccess)
  const suggested = preview.data?.suggested ?? null
  const result = picked ?? suggested
  const differs = !!suggested && !!result && suggested !== result

  const save = useAssemblyChange<void>(assembly.id, () => {
    const input: AssemblyVotesInput = {
      votes: isInfo ? [] : attending.map((id) => ({ ownerId: id, choice: mark(id).choice, reason: mark(id).choice === 'No' ? mark(id).reason.trim() || null : null })),
      decisionText: decisionText.trim() || null, result: isInfo ? null : result, resultNote: isInfo || !differs ? null : note.trim() || null,
    }
    return api.put<Assembly>(`${url}/votes`, input)
  }, onClose)
  const fields = getFieldErrors(save.error)
  const owners = m.owners.filter((o) => attending.includes(o.id))
  const ready = isInfo || (settled && !attendanceChanged && !!result && (!differs || !!note.trim()))

  return (
    <Dialog open onClose={save.isPending ? undefined : onClose} maxWidth="md" fullWidth fullScreen={small}>
      <DialogTitle sx={{ overflowWrap: 'anywhere' }}>{index + 1}. {item.title}</DialogTitle>
      <DialogContent dividers>
        <Stack spacing={2}>
          {save.error && !fields.resultNote && <Alert severity="error" role="alert">{getErrorMessage(save.error)}</Alert>}
          {attendanceChanged && <Alert severity="warning" action={<Button color="inherit" size="small" onClick={() => {
            setFresh(new Set([...fresh, ...live.filter((id) => !attending.includes(id))]))
            setAttending(live)
            save.reset()
          }}>Güncelle</Button>}>Katılım bu arada değişti. Listeyi güncelleyip yeni gelenlerin oyunu denetleyin.</Alert>}

          {!isInfo && <>
            <Typography variant="body2" color="textSecondary">{decisionTypeHints[item.decisionType]} Katılanların hepsi “Kabul” ile başlar; yalnız farklı oy verenleri işaretleyin.</Typography>
            {owners.length > 8 && <TextField size="small" label="Malik ya da bölüm ara" value={search} onChange={(e) => setSearch(e.target.value)} />}
            <Stack component="ul" spacing={1} sx={{ m: 0, p: 0, listStyle: 'none' }}>
              {owners.filter((o) => matchesOwner(o, search)).map((o) => {
                const { choice, reason } = mark(o.id)
                return (
                  <Card key={o.id} component="li" variant="outlined" sx={{ p: 1.5, ...(choice !== 'Yes' && { bgcolor: '#F4F8FF' }) }}>
                    <Box sx={{ display: 'grid', gap: 1, alignItems: 'center', gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'minmax(0, 1fr) 400px' } }}>
                      <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
                        <Typography component="div" variant="body2" sx={{ fontWeight: 600 }}>{ownerName(o)} {fresh.has(o.id) && <Chip size="small" color="warning" label="Yeni katıldı" />}</Typography>
                        <Typography variant="caption" color="textSecondary">{ownerUnits(o)} · {o.votes} oy</Typography>
                      </Box>
                      <ToggleButtonGroup exclusive fullWidth size="small" color="primary" value={choice} aria-label={`${ownerName(o)} oyu`}
                        onChange={(_, v: VoteChoice | null) => v && setMark(o.id, { choice: v })} sx={{ '& .MuiToggleButton-root': { minHeight: 44, px: 0.5, lineHeight: 1.2 } }}>
                        {voteChoices.map((c) => <ToggleButton key={c} value={c}>{voteChoiceLabels[c]}</ToggleButton>)}
                      </ToggleButtonGroup>
                      {choice === 'No' && <TextField size="small" label="Karşı oy nedeni" value={reason} onChange={(e) => setMark(o.id, { reason: e.target.value })}
                        sx={{ gridColumn: '1 / -1' }} slotProps={{ htmlInput: { maxLength: 1000 } }} />}
                    </Box>
                  </Card>
                )
              })}
            </Stack>
          </>}

          <TextField multiline minRows={2} label={isInfo ? 'Tutanağa yazılacak not' : 'Karar metni'} value={decisionText} onChange={(e) => setDecisionText(e.target.value)}
            helperText={isInfo ? undefined : 'Toplantı tamamlanınca sitenin bütün üyeleri görür; kişi adı yazmayın.'} slotProps={{ htmlInput: { maxLength: 4000 } }} />

          {!isInfo && <Box>
            {preview.error && !attendanceChanged && <Alert severity="error" sx={{ mb: 1 }}>{getErrorMessage(preview.error)}</Alert>}
            {preview.data && <Typography sx={{ mb: 1, fontWeight: 600 }} role="status">{tallyText(preview.data.tally)}</Typography>}
            <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 1.5 }}>
              <Typography variant="subtitle2" id="assembly-result">Sonuç</Typography>
              <ToggleButtonGroup exclusive size="small" color="primary" value={result} aria-labelledby="assembly-result"
                onChange={(_, v: AssemblyResult | null) => v && setPicked(v === suggested ? null : v)}>
                {(['Accepted', 'Rejected'] as const).map((r) => <ToggleButton key={r} value={r} sx={{ px: 2, minHeight: 44 }}>{assemblyResultLabels[r]}</ToggleButton>)}
              </ToggleButtonGroup>
              <Typography variant="body2" color="textSecondary">
                {!preview.data ? '' : suggested ? `Önerilen: ${assemblyResultLabels[suggested]}` : 'Arsa payı eksik olduğu için sonuç önerilemiyor; kendiniz seçin.'}
              </Typography>
            </Stack>
            {differs && <TextField fullWidth required size="small" sx={{ mt: 1.5 }} label="Önerilenden farklı sonucun nedeni" value={note} onChange={(e) => setNote(e.target.value)}
              error={!!fields.resultNote} helperText={fields.resultNote ?? 'Tutanağa yazılır.'} slotProps={{ htmlInput: { maxLength: 1000 } }} />}
          </Box>}
        </Stack>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}>
        <Button color="inherit" onClick={onClose} disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!ready || save.isPending} onClick={() => save.mutate()}>{save.isPending ? 'Kaydediliyor…' : 'Kaydet'}</Button>
      </DialogActions>
    </Dialog>
  )
}
