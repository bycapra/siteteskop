import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Autocomplete, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, Divider, IconButton,
  List, ListItem, ListItemText, MenuItem, Skeleton, Stack, TextField, Tooltip, Typography,
} from '@mui/material'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import LogoutIcon from '@mui/icons-material/ExitToAppOutlined'
import EditIcon from '@mui/icons-material/EditOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Member, Resident, ResidencyType, Unit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { UnitAutocomplete, type UnitOption } from './UnitAutocomplete'
import { relationForRole } from '../members/relation'
import { fmtDay, residencyLabels, residencyTypes, todayIso } from '../../shared/i18n/tr'

export type ResidentsTarget =
  | { kind: 'unit'; unit: Unit }
  | { kind: 'member'; member: Member }

interface MemberOption { userId: string; label: string; role: Member['role'] }
interface EditDraft { id: string; type: ResidencyType; moveIn: string; moveOut: string }

/** Bir bağımsız bölümün sakinlerini veya bir üyenin oturduğu bölümleri yönetir. */
export function ResidentsDialog({ target, onClose }: { target: ResidentsTarget | null; onClose: () => void }) {
  const qc = useQueryClient()
  const { activeSite, canManage } = useSite()
  const siteId = activeSite?.id
  const isUnit = target?.kind === 'unit'
  const targetId = target ? (target.kind === 'unit' ? target.unit.id : target.member.userId) : ''

  const [type, setType] = useState<ResidencyType>('Owner')
  const [typeFor, setTypeFor] = useState<string | null>(null)
  // Üye için açıldığında ilişkinin varsayılanı üyenin rolüdür (render sırasında, efekt olmadan).
  if (target && targetId !== typeFor) {
    setTypeFor(targetId)
    setType(target.kind === 'member' ? relationForRole(target.member.role) : 'Owner')
  }
  const [moveIn, setMoveIn] = useState('')
  const [memberPick, setMemberPick] = useState<MemberOption | null>(null)
  const [unitPick, setUnitPick] = useState<UnitOption | null>(null)
  const [draft, setDraft] = useState<EditDraft | null>(null)

  const residents = useQuery({
    queryKey: ['residents', siteId, 'target', targetId],
    queryFn: async () => (await api.get<Resident[]>('/api/residents', {
      params: { [isUnit ? 'unitId' : 'userId']: targetId, includePast: true },
    })).data,
    enabled: !!target && !!siteId,
  })

  const members = useQuery({
    queryKey: ['members', siteId, 'picker'],
    queryFn: async () => (await api.get<Member[]>('/api/members')).data,
    enabled: isUnit && canManage,
  })
  const current = new Set((residents.data ?? []).filter((r) => !r.moveOutDate).map((r) => (isUnit ? r.userId : r.unitId)))
  const memberOptions: MemberOption[] = (members.data ?? [])
    .filter((m) => !current.has(m.userId))
    .map((m) => ({ userId: m.userId, label: `${m.fullName} (${m.email})`, role: m.role }))
  const refresh = () => { void qc.invalidateQueries({ queryKey: ['residents'] }) }

  const add = useMutation({
    mutationFn: () => api.post('/api/residents', {
      unitId: isUnit ? targetId : unitPick!.id,
      userId: isUnit ? memberPick!.userId : targetId,
      type,
      moveInDate: moveIn || null,
    }),
    onSuccess: () => { refresh(); setMemberPick(null); setUnitPick(null); setMoveIn('') },
  })
  const moveOut = useMutation({
    mutationFn: (r: Resident) => api.put(`/api/residents/${r.id}`, { type: r.type, moveInDate: r.moveInDate, moveOutDate: todayIso() }),
    onSuccess: refresh,
  })
  const save = useMutation({
    mutationFn: (d: EditDraft) => api.put(`/api/residents/${d.id}`, { type: d.type, moveInDate: d.moveIn || null, moveOutDate: d.moveOut || null }),
    onSuccess: () => { refresh(); setDraft(null) },
  })
  const remove = useMutation({ mutationFn: (id: string) => api.delete(`/api/residents/${id}`), onSuccess: refresh })
  const close = () => { setDraft(null); add.reset(); moveOut.reset(); save.reset(); remove.reset(); onClose() }

  const title = !target ? '' : isUnit
    ? `Sakinler — ${target.unit.blockName} / ${target.unit.number}`
    : `Oturduğu bölümler — ${target.member.fullName}`
  const canAdd = isUnit ? !!memberPick : !!unitPick
  const error = add.error ?? moveOut.error ?? save.error ?? remove.error

  return (
    <Dialog open={!!target} onClose={close} maxWidth="sm" fullWidth>
      <DialogTitle>{title}</DialogTitle>
      <DialogContent dividers>
        {error != null && <Alert severity="error" sx={{ mb: 2 }} role="alert">{getErrorMessage(error)}</Alert>}

        {residents.isLoading ? <Skeleton variant="rounded" height={72} /> : residents.data?.length === 0 ? (
          <Typography color="text.secondary" sx={{ py: 1 }}>
            {isUnit ? 'Bu bağımsız bölümde kayıtlı sakin yok.' : 'Bu üye henüz bir bağımsız bölüme bağlanmamış.'}
          </Typography>
        ) : (
          <List disablePadding>
            {residents.data?.map((r) => draft?.id === r.id ? (
              <ListItem key={r.id} disableGutters divider sx={{ display: 'block', py: 1.5 }}>
                <Typography sx={{ fontWeight: 700, mb: 1.5 }}>{isUnit ? r.fullName : `${r.blockName} / ${r.unitNumber}`}</Typography>
                <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr 1fr' } }}>
                  <TextField select size="small" label="İlişki" value={draft.type} onChange={(e) => setDraft({ ...draft, type: e.target.value as ResidencyType })}>
                    {residencyTypes.map((t) => <MenuItem key={t} value={t}>{residencyLabels[t]}</MenuItem>)}
                  </TextField>
                  <TextField size="small" label="Giriş tarihi" type="date" value={draft.moveIn} onChange={(e) => setDraft({ ...draft, moveIn: e.target.value })} slotProps={{ inputLabel: { shrink: true } }} />
                  <TextField size="small" label="Çıkış tarihi" type="date" value={draft.moveOut} onChange={(e) => setDraft({ ...draft, moveOut: e.target.value })}
                    helperText="Boş bırakılırsa halen oturuyor" slotProps={{ inputLabel: { shrink: true } }} />
                </Box>
                <Stack direction="row" spacing={1} sx={{ mt: 1.5 }}>
                  <Button size="small" variant="contained" disabled={save.isPending} onClick={() => save.mutate(draft)}>{save.isPending ? 'Kaydediliyor…' : 'Kaydet'}</Button>
                  <Button size="small" color="inherit" onClick={() => { setDraft(null); save.reset() }}>Vazgeç</Button>
                </Stack>
              </ListItem>
            ) : (
              <ListItem key={r.id} disableGutters divider
                secondaryAction={canManage && (
                  <Stack direction="row">
                    {!r.moveOutDate && (
                      <Tooltip title="Taşındı olarak işaretle (bugün)">
                        <IconButton aria-label="Taşındı olarak işaretle" onClick={() => moveOut.mutate(r)}><LogoutIcon fontSize="small" /></IconButton>
                      </Tooltip>
                    )}
                    <Tooltip title="Düzenle">
                      <IconButton aria-label="Kaydı düzenle" onClick={() => { save.reset(); setDraft({ id: r.id, type: r.type, moveIn: r.moveInDate ?? '', moveOut: r.moveOutDate ?? '' }) }}><EditIcon fontSize="small" /></IconButton>
                    </Tooltip>
                    <Tooltip title="Kaydı sil">
                      <IconButton aria-label="Kaydı sil" color="error" onClick={() => remove.mutate(r.id)}><DeleteIcon fontSize="small" /></IconButton>
                    </Tooltip>
                  </Stack>
                )}
                sx={{ pr: canManage ? 16 : 0, opacity: r.moveOutDate ? 0.65 : 1 }}>
                <ListItemText
                  primary={<Stack direction="row" spacing={1} sx={{ alignItems: 'center', flexWrap: 'wrap' }}>
                    <b>{isUnit ? r.fullName : `${r.blockName} / ${r.unitNumber}`}</b>
                    <Chip size="small" variant="outlined" color="primary" label={residencyLabels[r.type]} />
                    {r.moveOutDate && <Chip size="small" label="Eski sakin" />}
                  </Stack>}
                  secondary={`${isUnit ? r.email + ' · ' : ''}${r.moveInDate ? fmtDay(r.moveInDate) : 'Giriş tarihi yok'} → ${r.moveOutDate ? fmtDay(r.moveOutDate) : 'halen'}`} />
              </ListItem>
            ))}
          </List>
        )}

        {canManage && (
          <Box component="form" noValidate sx={{ mt: 3 }} onSubmit={(e) => { e.preventDefault(); if (canAdd) add.mutate() }}>
            <Divider sx={{ mb: 2 }} />
            <Typography variant="subtitle1" sx={{ fontWeight: 700, mb: 1.5 }}>{isUnit ? 'Sakin ekle' : 'Bölüme bağla'}</Typography>
            <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr' }, '& .full-row': { gridColumn: '1 / -1' } }}>
              {isUnit ? (
                <Autocomplete sx={{ gridColumn: '1 / -1' }} options={memberOptions} value={memberPick} loading={members.isLoading}
                  onChange={(_, v) => { setMemberPick(v); if (v) setType(relationForRole(v.role)) }} isOptionEqualToValue={(a, b) => a.userId === b.userId}
                  noOptionsText="Uygun üye yok. Önce “Sakinler & Üyeler” sayfasından üye ekleyin."
                  renderInput={(p) => <TextField {...p} label="Üye" />} />
              ) : (
                <UnitAutocomplete className="full-row" value={unitPick} onChange={setUnitPick} excludeIds={current} />
              )}
              <TextField select label="İlişki" value={type} onChange={(e) => setType(e.target.value as ResidencyType)}>
                {residencyTypes.map((t) => <MenuItem key={t} value={t}>{residencyLabels[t]}</MenuItem>)}
              </TextField>
              <TextField label="Giriş tarihi (ops.)" type="date" value={moveIn} onChange={(e) => setMoveIn(e.target.value)} slotProps={{ inputLabel: { shrink: true } }} />
            </Box>
            <Button type="submit" variant="contained" sx={{ mt: 2 }} disabled={!canAdd || add.isPending}>{add.isPending ? 'Ekleniyor…' : 'Ekle'}</Button>
          </Box>
        )}
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}><Button onClick={close} color="inherit">Kapat</Button></DialogActions>
    </Dialog>
  )
}
