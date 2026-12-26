import { useState } from 'react'
import { Alert, Box, Button, Card, Stack, TextField, Typography } from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Assembly, AssemblyManagement } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { decisionTypeLabels } from '../../shared/i18n/tr'
import { FormDialog } from '../../shared/ui/FormDialog'
import { ResultChip } from './AssemblyChips'
import { VoteDialog } from './VoteDialog'
import { assembliesUrl, ownerName, tallyText, useAssemblyChange } from './queries'

/** Gündem ve kararlar. `management` yoksa (sakin, malik) yalnız karar, sonuç ve oy toplamları görünür. */
export function AgendaTab({ assembly, management: m }: { assembly: Assembly; management: AssemblyManagement | null }) {
  const { canManage } = useSite()
  const [voting, setVoting] = useState<string | null>(null)
  const [board, setBoard] = useState(false)
  const open = assembly.status === 'Open'
  const editable = canManage && open && !!m
  const round = m?.rounds.find((r) => r.round === assembly.round)
  const showResults = assembly.status === 'Completed' || (open && !!m)
  const votingIndex = assembly.agenda.findIndex((i) => i.id === voting)
  const names = new Map(m?.owners.map((o) => [o.id, ownerName(o)]))

  return (
    <Stack spacing={2} sx={{ maxWidth: 860 }}>
      {editable && round?.attendance.length === 0 && <Alert severity="info">Oyları girmeden önce “Katılım” sekmesinde gelen malikleri işaretleyin.</Alert>}
      {editable && round && round.attendance.length > 0 && round.quorum === 'NotMet' && <Alert severity="warning">Yeter sayı yok. İlk toplantıda bu katılımla karar alınamaz; toplantıyı ikinciye bırakın.</Alert>}
      {m && showResults && (
        <Card sx={{ p: 2 }}>
          <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', columnGap: 3, rowGap: 1 }}>
            <Typography variant="body2">Divan başkanı: <b>{m.chairName ?? '—'}</b></Typography>
            <Typography variant="body2" sx={{ flex: 1 }}>Kâtip: <b>{m.clerkName ?? '—'}</b></Typography>
            {editable && <Button size="small" onClick={() => setBoard(true)}>Divanı yaz</Button>}
          </Stack>
        </Card>
      )}
      {assembly.agenda.length === 0 && <Typography color="textSecondary">Gündem boş.</Typography>}
      {assembly.agenda.map((item, i) => {
        const dissent = item.votes?.filter((v) => v.choice === 'No') ?? []
        return (
          <Card key={item.id} sx={{ p: 2.5 }}>
            <Stack direction="row" sx={{ alignItems: 'flex-start', flexWrap: 'wrap', gap: 1 }}>
              <Box sx={{ flex: '1 1 240px', minWidth: 0, overflowWrap: 'anywhere' }}>
                <Typography variant="subtitle1" component="h2" sx={{ fontWeight: 700 }}>{i + 1}. {item.title}</Typography>
                <Typography variant="body2" color="textSecondary">{decisionTypeLabels[item.decisionType]}</Typography>
              </Box>
              {showResults && <ResultChip item={item} />}
            </Stack>
            {item.description && <Typography variant="body2" sx={{ mt: 1, whiteSpace: 'pre-line', overflowWrap: 'anywhere' }}>{item.description}</Typography>}
            {showResults && <Box sx={{ overflowWrap: 'anywhere' }}>
              {item.tally && <Typography variant="body2" sx={{ mt: 1 }}>{tallyText(item.tally)}</Typography>}
              {item.decisionText && <Typography sx={{ mt: 1, whiteSpace: 'pre-line' }}>{item.decisionText}</Typography>}
              {item.resultNote && <Typography variant="body2" color="textSecondary" sx={{ mt: 1 }}>Sonuç notu: {item.resultNote}</Typography>}
              {dissent.length > 0 && <Box sx={{ mt: 1 }}>
                <Typography variant="body2" sx={{ fontWeight: 600 }}>Karşı oylar</Typography>
                {dissent.map((v) => <Typography key={v.ownerId} variant="body2" color="textSecondary">{names.get(v.ownerId)}: {v.reason ?? 'neden belirtilmedi'}</Typography>)}
              </Box>}
            </Box>}
            {editable && <Button size="small" variant={item.saved || item.decisionType === 'Info' ? 'outlined' : 'contained'} sx={{ mt: 1.5 }}
              disabled={item.decisionType !== 'Info' && round?.attendance.length === 0} onClick={() => setVoting(item.id)}>
              {item.decisionType === 'Info' ? 'Not yaz' : item.saved ? 'Oyları düzelt' : 'Oyları gir'}
            </Button>}
          </Card>
        )
      })}
      {m && votingIndex >= 0 && <VoteDialog assembly={assembly} management={m} item={assembly.agenda[votingIndex]} index={votingIndex} onClose={() => setVoting(null)} />}
      {m && board && <BoardDialog assembly={assembly} management={m} onClose={() => setBoard(false)} />}
    </Stack>
  )
}

function BoardDialog({ assembly, management: m, onClose }: { assembly: Assembly; management: AssemblyManagement; onClose: () => void }) {
  const [chairName, setChair] = useState(m.chairName ?? '')
  const [clerkName, setClerk] = useState(m.clerkName ?? '')
  const save = useAssemblyChange<void>(assembly.id, () => api.put<Assembly>(`${assembliesUrl}/${assembly.id}/board`, { chairName, clerkName }), onClose)
  return (
    <FormDialog open maxWidth="xs" title="Divan" submitting={save.isPending} error={save.error ? getErrorMessage(save.error) : null} onClose={onClose} onSubmit={() => save.mutate()}>
      <Stack spacing={2}>
        <TextField autoFocus label="Divan başkanı" value={chairName} onChange={(e) => setChair(e.target.value)} slotProps={{ htmlInput: { maxLength: 200 } }} />
        <TextField label="Kâtip" value={clerkName} onChange={(e) => setClerk(e.target.value)} slotProps={{ htmlInput: { maxLength: 200 } }} />
      </Stack>
    </FormDialog>
  )
}
