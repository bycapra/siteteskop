import { useState } from 'react'
import {
  Alert, Autocomplete, Box, Card, InputAdornment, LinearProgress, Stack, TextField, ToggleButton, ToggleButtonGroup, Typography,
} from '@mui/material'
import SearchIcon from '@mui/icons-material/Search'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Assembly, AssemblyAttendance, AssemblyManagement, AssemblyOwner, AssemblyRound, AttendanceKind } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FormDialog } from '../../shared/ui/FormDialog'
import { QuorumChip } from './AssemblyChips'
import { ShareAlert } from './OwnersTab'
import { assembliesUrl, matchesOwner, ownerName, ownerUnits, useAssemblyChange } from './queries'

interface Change { ownerId: string; kind: AttendanceKind | null; proxyOwnerId?: string; proxyName?: string }

const percent = (n: number) => n.toLocaleString('tr-TR', { maximumFractionDigits: 2 })

/** Katılım: her dokunuş hemen kaydedilir, yeter sayı canlı görünür. Eski tur yalnız okunur. */
export function AttendanceTab({ assembly, management: m }: { assembly: Assembly; management: AssemblyManagement }) {
  const { canManage } = useSite()
  const [round, setRound] = useState(assembly.round)
  const [search, setSearch] = useState('')
  const [proxyFor, setProxyFor] = useState<AssemblyOwner | null>(null)
  const change = useAssemblyChange<Change>(assembly.id, (c) => api.put<Assembly>(`${assembliesUrl}/${assembly.id}/attendance`, { changes: [c] }))
  const shown = m.rounds.find((r) => r.round === round) ?? m.rounds[0]
  const editable = canManage && assembly.status === 'Open' && shown.round === assembly.round
  const byOwner = new Map(shown.attendance.map((a) => [a.ownerId, a]))
  const names = new Map(m.owners.map((o) => [o.id, ownerName(o)]))
  const anySaved = assembly.agenda.some((i) => i.saved && i.decisionType !== 'Info')

  return (
    <Stack spacing={2}>
      {m.rounds.length > 1 && (
        <ToggleButtonGroup exclusive size="small" color="primary" value={shown.round} aria-label="Toplantı turu" onChange={(_, v: number | null) => v && setRound(v)}>
          <ToggleButton value={1} sx={{ px: 2 }}>İlk toplantı</ToggleButton>
          <ToggleButton value={2} sx={{ px: 2 }}>İkinci toplantı</ToggleButton>
        </ToggleButtonGroup>
      )}
      <RoundSummary round={shown} management={m} />
      <ShareAlert management={m} />
      {editable && anySaved && <Alert severity="info">Oyları kaydedilmiş madde var. Katılan malikler değişirse bu maddeleri yeniden kaydetmeniz gerekir.</Alert>}
      {change.error && <Alert severity="error" onClose={() => change.reset()}>{getErrorMessage(change.error)}</Alert>}
      <TextField size="small" label="Malik ya da bölüm ara" value={search} onChange={(e) => setSearch(e.target.value)} sx={{ maxWidth: { sm: 360 } }}
        slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> } }} />
      <Box sx={{ height: 4 }}>{change.isPending && <LinearProgress aria-label="Kaydediliyor" />}</Box>
      <Box component="ul" sx={{ m: 0, p: 0, listStyle: 'none', display: 'grid', gap: 1.5, gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'repeat(2, minmax(0, 1fr))' } }}>
        {m.owners.filter((o) => matchesOwner(o, search)).map((o) => {
          const a = byOwner.get(o.id)
          return (
            <Card key={o.id} component="li" sx={{ p: 2 }}>
              <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start' }}>
                <Box sx={{ flex: 1, minWidth: 0, overflowWrap: 'anywhere' }}>
                  <Typography sx={{ fontWeight: 600 }}>{ownerName(o)}</Typography>
                  <Typography variant="body2" color="textSecondary">{ownerUnits(o)}</Typography>
                </Box>
                <Typography variant="body2" sx={{ whiteSpace: 'nowrap' }}>{o.votes} oy</Typography>
              </Stack>
              {editable ? (o.name ? (
                <ToggleButtonGroup exclusive fullWidth size="small" color="primary" sx={{ mt: 1.5, '& .MuiToggleButton-root': { minHeight: 44 } }} disabled={change.isPending}
                  value={a?.kind ?? 'None'} aria-label={`${o.name} katılımı`}
                  onChange={(_, v: AttendanceKind | 'None' | null) => {
                    // Seçili "Vekille"ye yeniden dokunmak vekili değiştirmek içindir.
                    if (v === 'ByProxy' || (v === null && a?.kind === 'ByProxy')) setProxyFor(o)
                    else if (v) change.mutate({ ownerId: o.id, kind: v === 'None' ? null : v })
                  }}>
                  <ToggleButton value="None">Yok</ToggleButton>
                  <ToggleButton value="InPerson">Kendisi</ToggleButton>
                  <ToggleButton value="ByProxy">Vekille</ToggleButton>
                </ToggleButtonGroup>
              ) : <Typography variant="body2" color="textSecondary" sx={{ mt: 1.5 }}>Katılımı işaretlemek için “Malikler” sekmesinde adını yazın.</Typography>)
                : <Typography variant="body2" sx={{ mt: 1 }} color={a ? undefined : 'textSecondary'}>{a ? (a.kind === 'InPerson' ? 'Kendisi katıldı' : 'Vekille katıldı') : 'Katılmadı'}</Typography>}
              {a?.kind === 'ByProxy' && <Typography variant="body2" sx={{ mt: 1, overflowWrap: 'anywhere' }}>Vekili: <b>{a.proxyOwnerId ? names.get(a.proxyOwnerId) : a.proxyName}</b></Typography>}
            </Card>
          )
        })}
      </Box>
      {proxyFor && <ProxyDialog assembly={assembly} owner={proxyFor} current={byOwner.get(proxyFor.id)}
        present={m.owners.filter((o) => o.id !== proxyFor.id && byOwner.get(o.id)?.kind === 'InPerson')} onClose={() => setProxyFor(null)} />}
    </Stack>
  )
}

export function RoundSummary({ round: r, management: m }: { round: AssemblyRound; management: AssemblyManagement }) {
  return (
    <Card sx={{ p: 2 }}>
      <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', columnGap: 3, rowGap: 1 }} role="status">
        <QuorumChip quorum={r.quorum} />
        <Typography variant="body2">Malik: <b>{r.owners} / {m.totalOwners}</b></Typography>
        <Typography variant="body2">Oy: <b>{r.votes} / {m.totalVotes}</b></Typography>
        <Typography variant="body2">Arsa payı: <b>{r.landSharePercent === null || m.landShare === null ? 'hesaplanamıyor' : `%${percent(r.landSharePercent)} (${r.landShare})`}</b></Typography>
      </Stack>
      {r.quorum === 'NotMet' && <Typography variant="body2" color="textSecondary" sx={{ mt: 1 }}>İlk toplantı için maliklerin sayıca ve arsa payınca yarısından fazlası gerekir.</Typography>}
    </Card>
  )
}

function ProxyDialog({ assembly, owner, current, present, onClose }: {
  assembly: Assembly; owner: AssemblyOwner; current?: AssemblyAttendance; present: AssemblyOwner[]; onClose: () => void
}) {
  const [value, setValue] = useState<AssemblyOwner | string | null>(() => present.find((o) => o.id === current?.proxyOwnerId) ?? current?.proxyName ?? null)
  const save = useAssemblyChange<Change>(assembly.id, (c) => api.put<Assembly>(`${assembliesUrl}/${assembly.id}/attendance`, { changes: [c] }), onClose)
  const filled = typeof value === 'string' ? !!value.trim() : !!value
  return (
    <FormDialog open maxWidth="xs" title={`${owner.name} vekili`} submitting={save.isPending} error={save.error ? getErrorMessage(save.error) : null} onClose={onClose}
      onSubmit={() => filled && save.mutate({ ownerId: owner.id, kind: 'ByProxy', ...(typeof value === 'string' ? { proxyName: value.trim() } : { proxyOwnerId: value!.id }) })}>
      <Autocomplete freeSolo options={present} value={value} getOptionKey={(o) => (typeof o === 'string' ? o : o.id)}
        getOptionLabel={(o) => (typeof o === 'string' ? o : `${o.name} (${ownerUnits(o)})`)}
        onChange={(_, v) => setValue(v)} onInputChange={(_, text, reason) => { if (reason === 'input') setValue(text) }}
        renderInput={(params) => <TextField {...params} required autoFocus label="Vekil" helperText="Toplantıdaki bir maliki seçin ya da vekilin adını yazın." />} />
      <Typography variant="body2" color="textSecondary" sx={{ mt: 2 }}>
        Yazılı vekâletnameyi alın. Bir kişi 40 ve daha az bölümlü sitede en çok iki malike, daha büyük sitede oyların en çok %5’i kadar vekil olabilir.
      </Typography>
    </FormDialog>
  )
}
