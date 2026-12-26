import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Card, IconButton, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import UpIcon from '@mui/icons-material/ArrowUpward'
import DownIcon from '@mui/icons-material/ArrowDownward'
import { api } from '../../shared/api/client'
import { getErrorMessage, getFieldErrors } from '../../shared/api/errors'
import { invalidateAssemblies } from '../../shared/api/invalidate'
import type { Assembly, AssemblyInput, AssemblyKind, DecisionType } from '../../shared/api/types'
import { assemblyKindLabels, assemblyKinds, decisionTypeHints, decisionTypeLabels, decisionTypes } from '../../shared/i18n/tr'
import { FormDialog, FormGrid } from '../../shared/ui/FormDialog'
import { fromLocalInput, toLocalInput } from '../announcements/queries'
import { SHORT_NOTICE, assembliesUrl, isShortNotice } from './queries'

interface AgendaRow { key: number; title: string; description: string; decisionType: DecisionType }

let nextKey = 0
const row = (title = '', decisionType: DecisionType = 'Ordinary', description = ''): AgendaRow => ({ key: nextKey++, title, description, decisionType })

/** `datetime-local` değerine gün ekler; saat aynı kalır. */
const addDays = (local: string, days: number) => {
  if (!local) return ''
  const d = new Date(local)
  d.setDate(d.getDate() + days)
  return toLocalInput(d.toISOString())
}
const defaultFirst = () => {
  const d = new Date()
  d.setHours(19, 0, 0, 0)
  return addDays(toLocalInput(d.toISOString()), 21)
}

interface Props { assembly: Assembly | null; onClose: () => void; onSaved: (id: string) => void }

export function AssemblyFormDialog({ assembly, onClose, onSaved }: Props) {
  const qc = useQueryClient()
  const [kind, setKind] = useState<AssemblyKind>(assembly?.kind ?? 'Ordinary')
  const [title, setTitle] = useState(assembly?.title ?? '')
  const [location, setLocation] = useState(assembly?.location ?? '')
  const [firstAt, setFirstAt] = useState(() => (assembly ? toLocalInput(assembly.firstAt) : defaultFirst()))
  // Elle değiştirilene kadar ilk toplantıdan 7 gün sonrası önerilir.
  const [secondAt, setSecondAt] = useState<string | null>(() => (assembly ? toLocalInput(assembly.secondAt) : null))
  const [secondLocation, setSecondLocation] = useState(assembly?.secondLocation ?? '')
  const [agenda, setAgenda] = useState<AgendaRow[]>(() =>
    assembly ? assembly.agenda.map((i) => row(i.title, i.decisionType, i.description ?? '')) : [row('Açılış ve divan seçimi', 'Info'), row()])
  const second = secondAt ?? addDays(firstAt, 7)

  const save = useMutation({
    mutationFn: async () => {
      const input: AssemblyInput = {
        kind, title: title.trim(), location: location.trim(), firstAt: fromLocalInput(firstAt)!, secondAt: fromLocalInput(second)!,
        secondLocation: secondLocation.trim() || null,
        agenda: agenda.map((i) => ({ title: i.title.trim(), description: i.description.trim() || null, decisionType: i.decisionType })),
      }
      return (assembly ? await api.put<Assembly>(`${assembliesUrl}/${assembly.id}`, input) : await api.post<Assembly>(assembliesUrl, input)).data.id
    },
    onSuccess: onSaved,
    onSettled: () => invalidateAssemblies(qc),
  })
  const fields = getFieldErrors(save.error)
  const own = ['title', 'location', 'secondLocation', 'firstAt', 'secondAt']
  const general = save.error && !Object.keys(fields).some((f) => own.includes(f)) ? getErrorMessage(save.error) : null
  const complete = !!title.trim() && !!location.trim() && !!firstAt && !!second && agenda.every((i) => i.title.trim())

  const patch = (key: number, change: Partial<AgendaRow>) => setAgenda((all) => all.map((i) => (i.key === key ? { ...i, ...change } : i)))
  const move = (from: number, to: number) => setAgenda((all) => {
    const next = [...all]
    next.splice(to, 0, ...next.splice(from, 1))
    return next
  })

  return (
    <FormDialog open maxWidth="md" title={assembly ? 'Toplantıyı düzenle' : 'Yeni toplantı'} submitting={save.isPending} error={general}
      submitLabel={assembly ? 'Kaydet' : 'Taslak olarak kaydet'} onClose={onClose} onSubmit={() => (complete ? save.mutate() : undefined)}>
      {assembly?.status === 'Called' && <Alert severity="warning" sx={{ mb: 2 }}>
        Çağrı yapıldı. Tarihi, yeri ya da gündemi değiştirirseniz çağrıyı maliklere yeniden tebliğ etmeniz gerekebilir.
      </Alert>}
      <FormGrid>
        <TextField className="full" required autoFocus label="Başlık" placeholder="2027 yılı olağan genel kurulu" value={title} onChange={(e) => setTitle(e.target.value)}
          error={!!fields.title} helperText={fields.title} slotProps={{ htmlInput: { maxLength: 200 } }} />
        <TextField select label="Tür" value={kind} onChange={(e) => setKind(e.target.value as AssemblyKind)}>
          {assemblyKinds.map((k) => <MenuItem key={k} value={k}>{assemblyKindLabels[k]}</MenuItem>)}
        </TextField>
        <TextField required label="Toplantı yeri" value={location} onChange={(e) => setLocation(e.target.value)}
          error={!!fields.location} helperText={fields.location} slotProps={{ htmlInput: { maxLength: 300 } }} />
        <TextField required type="datetime-local" label="İlk toplantı" value={firstAt} onChange={(e) => setFirstAt(e.target.value)}
          slotProps={{ inputLabel: { shrink: true } }} error={!!fields.firstAt} helperText={fields.firstAt} />
        <TextField required type="datetime-local" label="İkinci toplantı" value={second} onChange={(e) => setSecondAt(e.target.value)}
          slotProps={{ inputLabel: { shrink: true } }} error={!!fields.secondAt} helperText={fields.secondAt ?? 'İlk toplantıdan 7–15 gün sonra. Yeter sayı sağlanamazsa yapılır.'} />
        <TextField className="full" label="İkinci toplantının yeri (farklıysa)" value={secondLocation} onChange={(e) => setSecondLocation(e.target.value)}
          error={!!fields.secondLocation} helperText={fields.secondLocation} slotProps={{ htmlInput: { maxLength: 300 } }} />
      </FormGrid>
      {!assembly?.calledAt && firstAt && isShortNotice(fromLocalInput(firstAt)!) && <Alert severity="warning" sx={{ mt: 2 }}>{SHORT_NOTICE}</Alert>}

      <Typography variant="subtitle1" component="h3" sx={{ mt: 3, mb: 1, fontWeight: 700 }}>Gündem</Typography>
      <Stack spacing={1.5}>
        {agenda.map((item, i) => (
          <Card key={item.key} variant="outlined" sx={{ p: 2 }}>
            <Stack direction="row" spacing={0.5} sx={{ alignItems: 'center', mb: 1.5 }}>
              <Typography variant="subtitle2" sx={{ flex: 1 }}>{i + 1}. madde</Typography>
              <Tooltip title="Yukarı taşı"><span><IconButton size="small" aria-label={`${i + 1}. maddeyi yukarı taşı`} disabled={i === 0} onClick={() => move(i, i - 1)}><UpIcon fontSize="small" /></IconButton></span></Tooltip>
              <Tooltip title="Aşağı taşı"><span><IconButton size="small" aria-label={`${i + 1}. maddeyi aşağı taşı`} disabled={i === agenda.length - 1} onClick={() => move(i, i + 1)}><DownIcon fontSize="small" /></IconButton></span></Tooltip>
              <Tooltip title="Maddeyi çıkar"><IconButton size="small" aria-label={`${i + 1}. maddeyi çıkar`} onClick={() => setAgenda((all) => all.filter((x) => x.key !== item.key))}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
            </Stack>
            <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'minmax(0, 3fr) minmax(0, 2fr)' } }}>
              <TextField required size="small" label="Madde" value={item.title} onChange={(e) => patch(item.key, { title: e.target.value })} slotProps={{ htmlInput: { maxLength: 300 } }} />
              <TextField select size="small" label="Karar türü" value={item.decisionType} helperText={decisionTypeHints[item.decisionType]}
                onChange={(e) => patch(item.key, { decisionType: e.target.value as DecisionType })}>
                {decisionTypes.map((t) => <MenuItem key={t} value={t}>{decisionTypeLabels[t]}</MenuItem>)}
              </TextField>
              <TextField size="small" multiline label="Açıklama (isteğe bağlı)" value={item.description} onChange={(e) => patch(item.key, { description: e.target.value })}
                sx={{ gridColumn: '1 / -1' }} slotProps={{ htmlInput: { maxLength: 2000 } }} />
            </Box>
          </Card>
        ))}
      </Stack>
      <Button size="small" startIcon={<AddIcon />} sx={{ mt: 1.5 }} disabled={agenda.length >= 50} onClick={() => setAgenda((all) => [...all, row()])}>Madde ekle</Button>
      {!complete && <Typography variant="body2" color="textSecondary" sx={{ mt: 2 }}>Kaydetmek için başlığı, yeri, tarihleri ve bütün madde adlarını doldurun.</Typography>}
    </FormDialog>
  )
}
