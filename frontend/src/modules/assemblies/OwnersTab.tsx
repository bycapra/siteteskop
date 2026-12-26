import { useState } from 'react'
import { Alert, Autocomplete, Box, Button, Card, Chip, InputAdornment, Stack, TextField, Typography } from '@mui/material'
import SearchIcon from '@mui/icons-material/Search'
import RefreshIcon from '@mui/icons-material/Refresh'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Assembly, AssemblyManagement, AssemblyOwner, AssemblyUnit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FormDialog } from '../../shared/ui/FormDialog'
import { assembliesUrl, matchesOwner, ownerName, ownerUnits, useAssemblyChange } from './queries'

/** Malik listesi: başlayana kadar yenilenir, kaydı olmayan bölümlerin maliki elle yazılır. */
export function OwnersTab({ assembly, management: m }: { assembly: Assembly; management: AssemblyManagement }) {
  const { canManage } = useSite()
  const [search, setSearch] = useState('')
  const [editing, setEditing] = useState<{ unit: AssemblyUnit; owner: AssemblyOwner } | null>(null)
  const refresh = useAssemblyChange<void>(assembly.id, () => api.post<Assembly>(`${assembliesUrl}/${assembly.id}/owners/refresh`))
  const preparing = assembly.status === 'Draft' || assembly.status === 'Called'
  const unknown = m.owners.filter((o) => !o.name).length
  const canEdit = (o: AssemblyOwner, u: AssemblyUnit) => canManage && (preparing ? !o.isRegistered || u.isManual : assembly.status === 'Open' && !o.name)

  return (
    <Stack spacing={2}>
      <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', gap: 2 }}>
        <TextField size="small" label="Malik ya da bölüm ara" value={search} onChange={(e) => setSearch(e.target.value)} sx={{ flex: '1 1 240px', maxWidth: 360 }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon fontSize="small" /></InputAdornment> } }} />
        <Typography variant="body2" color="textSecondary" sx={{ flex: 1 }}>{m.totalOwners} malik, {m.totalVotes} oy</Typography>
        {canManage && preparing && <Button variant={m.rosterOutdated ? 'contained' : 'outlined'} startIcon={<RefreshIcon />} disabled={refresh.isPending} onClick={() => refresh.mutate()}>Kayıtlardan yenile</Button>}
      </Stack>
      {refresh.error && <Alert severity="error">{getErrorMessage(refresh.error)}</Alert>}
      {m.rosterOutdated && <Alert severity="warning">Sakin ya da bölüm kayıtları bu liste kurulduktan sonra değişti. Toplantı başlamadan listeyi yenileyin.</Alert>}
      {unknown > 0 && <Alert severity="info">
        {unknown} bölümün maliki kayıtlı değil. Her biri ayrı malik sayılır; adı yazılmadan toplantıya katıldı olarak işaretlenemez.
      </Alert>}
      <ShareAlert management={m} />

      <Box component="ul" sx={{ m: 0, p: 0, listStyle: 'none', display: 'grid', gap: 1.5, gridTemplateColumns: { xs: 'minmax(0, 1fr)', md: 'repeat(2, minmax(0, 1fr))' } }}>
        {m.owners.filter((o) => matchesOwner(o, search)).map((o) => (
          <Card key={o.id} component="li" sx={{ p: 2 }}>
            <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start' }}>
              <Typography sx={{ flex: 1, minWidth: 0, fontWeight: 600, overflowWrap: 'anywhere' }} color={o.name ? undefined : 'textSecondary'}>{ownerName(o)}</Typography>
              <Typography variant="body2" sx={{ whiteSpace: 'nowrap' }}>{o.votes} oy</Typography>
            </Stack>
            {o.units.map((u) => (
              <Stack key={u.unitId} direction="row" spacing={1} sx={{ alignItems: 'center', mt: 0.75, minHeight: 32 }}>
                <Typography variant="body2" sx={{ flex: 1, minWidth: 0, overflowWrap: 'anywhere' }}>
                  {u.blockName} / {u.unitNumber} · <Box component="span" sx={{ color: u.landShare ? 'text.secondary' : 'warning.main' }}>{u.landShare ? `arsa payı ${u.landShare}` : 'arsa payı eksik'}</Box>
                </Typography>
                {u.isManual && <Chip size="small" label="Elle girildi" />}
                {canEdit(o, u) && <Button size="small" onClick={() => setEditing({ unit: u, owner: o })}>{o.name ? 'Değiştir' : 'Maliki yaz'}</Button>}
              </Stack>
            ))}
          </Card>
        ))}
      </Box>
      {editing && <OwnerDialog assembly={assembly} owners={preparing ? m.owners : []} {...editing} onClose={() => setEditing(null)} />}
    </Stack>
  )
}

/** Arsa payı eksikse ya da toplamı tutmuyorsa hesabın ne ölçüde güvenilir olduğunu söyler. */
export function ShareAlert({ management: m }: { management: AssemblyManagement }) {
  if (m.unitsMissingShare.length > 0) {
    const shown = m.unitsMissingShare.slice(0, 10).join(', ')
    const rest = m.unitsMissingShare.length - 10
    return <Alert severity="warning">Arsa payı eksik olduğu için arsa payına bağlı sonuçlar hesaplanamıyor. Eksik bölümler: {shown}{rest > 0 && ` ve ${rest} bölüm daha`}.</Alert>
  }
  if (m.landShareIsWhole === false) return <Alert severity="warning">Arsa payları 1'e tamamlanmıyor (toplam {m.landShare}). Hesap bu toplam üzerinden yapılır; bölüm bilgilerini denetleyin.</Alert>
  return null
}

function OwnerDialog({ assembly, owners, unit, owner, onClose }: { assembly: Assembly; owners: AssemblyOwner[]; unit: AssemblyUnit; owner: AssemblyOwner; onClose: () => void }) {
  const [value, setValue] = useState<AssemblyOwner | string | null>(owner.name && (owner.isRegistered || owner.units.length > 1) ? owner : owner.name)
  const options = owners.filter((o) => o.name && (o.id !== owner.id || o.isRegistered || o.units.length > 1))
  const save = useAssemblyChange<void>(assembly.id, () => api.put<Assembly>(`${assembliesUrl}/${assembly.id}/owners`, {
    units: [{ unitId: unit.unitId, ownerId: typeof value === 'object' ? value?.id : undefined, name: typeof value === 'string' ? value.trim() || undefined : undefined }],
  }), onClose)
  return (
    <FormDialog open maxWidth="xs" title={`${unit.blockName} / ${unit.unitNumber} maliki`} submitting={save.isPending}
      error={save.error ? getErrorMessage(save.error) : null} onClose={onClose} onSubmit={() => save.mutate()}>
      <Autocomplete freeSolo options={options} value={value} getOptionKey={(o) => (typeof o === 'string' ? o : o.id)}
        getOptionLabel={(o) => (typeof o === 'string' ? o : `${o.name} (${ownerUnits(o)})`)}
        onChange={(_, v) => setValue(v)}
        // Seçilen malikin yazısı değiştirilirse artık yeni bir addır.
        onInputChange={(_, text, reason) => { if (reason === 'input') setValue(text) }}
        renderInput={(params) => <TextField {...params} autoFocus label="Malikin adı"
          helperText={options.length > 0 ? 'Aynı kişinin başka bölümü varsa listeden seçin; oyları birlikte hesaplanır.' : 'Tapudaki ad soyad'} />} />
    </FormDialog>
  )
}
