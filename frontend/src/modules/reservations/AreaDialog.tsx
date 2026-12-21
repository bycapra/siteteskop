import { useState } from 'react'
import { useMutation } from '@tanstack/react-query'
import { Alert, Button, Dialog, DialogActions, DialogContent, DialogTitle, FormControlLabel, MenuItem, Stack, Switch, TextField } from '@mui/material'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { areasUrl, time, type Area } from './queries'

export function AreaDialog({ area, close, saved }: { area: Area | null; close: () => void; saved: (result: Area) => void }) {
  const [name, setName] = useState(area?.name ?? '')
  const [opens, setOpens] = useState(area?.opens ?? 9)
  const [closes, setCloses] = useState(area?.closes ?? 21)
  const [isActive, setActive] = useState(area?.isActive ?? true)
  const save = useMutation({
    mutationFn: async () => {
      const data = { name: name.trim(), opens, closes, isActive }
      return (area ? await api.put<Area>(areasUrl + '/' + area.id, data) : await api.post<Area>(areasUrl, data)).data
    },
    onSuccess: saved,
  })
  return (
    <Dialog open onClose={save.isPending ? undefined : close} fullWidth maxWidth="xs">
      <DialogTitle>{area ? 'Alanı düzenle' : 'Yeni ortak alan'}</DialogTitle>
      <DialogContent>
        <Stack spacing={2} sx={{ pt: 1 }}>
          {save.error && <Alert severity="error">{getErrorMessage(save.error)}</Alert>}
          <TextField label="Alan adı" required autoFocus value={name} onChange={e => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 100 } }} />
          <Stack direction="row" spacing={2}>
            <TextField fullWidth select label="Açılış" value={opens} onChange={e => setOpens(Number(e.target.value))}>
              {Array.from({ length: 24 }, (_, i) => <MenuItem key={i} value={i}>{time(i)}</MenuItem>)}
            </TextField>
            <TextField fullWidth select label="Kapanış" value={closes} onChange={e => setCloses(Number(e.target.value))}>
              {Array.from({ length: 24 }, (_, i) => <MenuItem key={i} value={i + 1}>{time(i + 1)}</MenuItem>)}
            </TextField>
          </Stack>
          {closes <= opens && <Alert severity="warning">Kapanış saati açılıştan sonra olmalıdır.</Alert>}
          <FormControlLabel control={<Switch checked={isActive} onChange={e => setActive(e.target.checked)} />} label="Rezervasyona açık" />
        </Stack>
      </DialogContent>
      <DialogActions>
        <Button onClick={close} disabled={save.isPending}>Vazgeç</Button>
        <Button variant="contained" disabled={!name.trim() || closes <= opens || save.isPending} onClick={() => save.mutate()}>Kaydet</Button>
      </DialogActions>
    </Dialog>
  )
}
