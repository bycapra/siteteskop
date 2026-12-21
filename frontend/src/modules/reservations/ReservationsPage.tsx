import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import dayjs from 'dayjs'
import {
  Alert, Box, Button, Card, Dialog, DialogActions, DialogContent, DialogTitle, MenuItem, Pagination,
  Skeleton, Stack, TextField, Typography,
} from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { AreaDialog } from './AreaDialog'
import { bookingsUrl, interval, useCalendar, useDay, useMine, type Area, type Booking } from './queries'

type Action = { kind: 'book'; areaId: string; areaName: string; date: string; hour: number }
  | ({ kind: 'cancel'; member?: string | null } & Booking)

const dateLabel = (iso: string) => dayjs(iso).toDate().toLocaleDateString('tr-TR', { weekday: 'long', month: 'long', day: 'numeric' })

export function ReservationsPage() {
  const { activeSite, canManage } = useSite()
  return activeSite && <Calendar key={activeSite.id} siteId={activeSite.id} manager={canManage} />
}

function Calendar({ siteId, manager }: { siteId: string; manager: boolean }) {
  const qc = useQueryClient()
  const [selected, select] = useState('')
  const [chosenDate, chooseDate] = useState('')
  const [editing, edit] = useState<Area | null | undefined>()
  const [action, confirm] = useState<Action | null>(null)
  const [page, setPage] = useState(1)
  const [notice, setNotice] = useState('')
  const calendar = useCalendar(siteId)
  const { today = '', lastDate = '', areas = [] } = calendar.data ?? {}
  const area = areas.find(a => a.id === selected) ?? areas.find(a => a.isActive) ?? areas[0]
  const date = chosenDate >= today && chosenDate <= lastDate ? chosenDate : today
  const day = useDay(siteId, area?.isActive ? area.id : undefined, date)
  const mine = useMine(siteId, page)
  const refresh = () => qc.invalidateQueries({ queryKey: ['reservations', siteId] })
  const change = useMutation({
    mutationFn: async (input: Action) => {
      if (input.kind === 'cancel') await api.delete(bookingsUrl + '/' + input.id)
      else await api.post(bookingsUrl, { areaId: input.areaId, date: input.date, hour: input.hour })
    },
    onSuccess: (_, input) => {
      setPage(1)
      setNotice(input.kind === 'book' ? 'Rezervasyonunuz kesinleşti.' : 'Rezervasyon iptal edildi.')
      confirm(null)
    },
    onSettled: refresh,
  })
  function ask(input: Action) {
    setNotice('')
    change.reset()
    confirm(input)
  }
  const error = calendar.error || day.error || mine.error
  return (
    <>
      <PageHeader title="Rezervasyonlar" help="11-rezervasyonlar"
        subtitle="Ortak alanlar için birer saatlik rezervasyon yapabilirsiniz. Saatler Türkiye saatidir."
        actions={manager && <Button variant="contained" startIcon={<AddIcon />} onClick={() => edit(null)}>Yeni ortak alan</Button>} />
      {error && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(error)}</Alert>}
      {notice && <Alert severity="success" onClose={() => setNotice('')} sx={{ mb: 2 }}>{notice}</Alert>}
      <Box sx={{ display: 'grid', gridTemplateColumns: { xs: '1fr', lg: 'minmax(0, 2fr) minmax(300px, 1fr)' }, gap: 3, alignItems: 'start' }}>
        <Card sx={{ p: 3, minWidth: 0 }}>
          <Stack spacing={2.5}>
            <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between' }}>
              <Typography variant="h6">Günlük takvim</Typography>
              {manager && area && <Button onClick={() => edit(area)}>Alanı düzenle</Button>}
            </Stack>
            {calendar.isLoading && <Skeleton height={72} />}
            {calendar.isSuccess && !area && <Alert severity="info">{manager
              ? 'Takvimi açmak için Yeni ortak alan ile bir alan ekleyin.' : 'Şu anda rezervasyona açık bir ortak alan yok.'}</Alert>}
            {area && <>
              <Stack direction={{ xs: 'column', sm: 'row' }} spacing={2}>
                <TextField select fullWidth label="Ortak alan" value={area.id} onChange={e => select(e.target.value)}>
                  {areas.map(a => <MenuItem key={a.id} value={a.id}>{a.name}{!a.isActive && ' (Kapalı)'}</MenuItem>)}
                </TextField>
                <TextField select fullWidth label="Tarih" value={date} onChange={e => chooseDate(e.target.value)}>
                  {Array.from({ length: dayjs(lastDate).diff(today, 'day') + 1 }, (_, i) => {
                    const d = dayjs(today).add(i, 'day').format('YYYY-MM-DD')
                    return <MenuItem key={d} value={d}>{i === 0 ? 'Bugün · ' : ''}{dateLabel(d)}</MenuItem>
                  })}
                </TextField>
              </Stack>
              {!area.isActive && <Alert severity="info">Bu alan rezervasyona kapalı.</Alert>}
              {day.isLoading && <Skeleton height={100} />}
              {day.data?.length === 0 && <Alert severity="info">Bugün için kalan saat yok. Başka bir tarih seçin.</Alert>}
              <Box sx={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(145px, 1fr))', gap: 1.5 }}>
                {day.data?.map(slot => (
                  <Button key={slot.hour} variant={slot.mine ? 'contained' : 'outlined'}
                    disabled={slot.taken && !slot.reservationId}
                    sx={{ flexDirection: 'column', py: 1.5, overflowWrap: 'anywhere', textTransform: 'none' }}
                    onClick={() => ask(slot.reservationId
                      ? { kind: 'cancel', id: slot.reservationId, areaName: area.name, date, hour: slot.hour, member: slot.memberName }
                      : { kind: 'book', areaId: area.id, areaName: area.name, date, hour: slot.hour })}>
                    {interval(slot.hour)}
                    <Typography variant="caption">{slot.mine ? 'Sizin · İptal et' : slot.taken
                      ? slot.reservationId ? (slot.memberName ?? 'Dolu') + ' · İptal et' : 'Dolu' : 'Uygun'}</Typography>
                  </Button>
                ))}
              </Box>
            </>}
          </Stack>
        </Card>
        <Card sx={{ p: 3, minWidth: 0 }}>
          <Typography variant="h6" sx={{ mb: 2 }}>Rezervasyonlarım</Typography>
          {mine.isLoading && <Skeleton height={60} />}
          {mine.data?.totalCount === 0 && <Typography color="text.secondary">Yaklaşan rezervasyonunuz yok.</Typography>}
          {mine.data?.items.map(b => (
            <Stack key={b.id} direction="row" sx={{ alignItems: 'center', py: 1.5, borderTop: 1, borderColor: 'divider' }}>
              <Box sx={{ flex: 1, overflowWrap: 'anywhere' }}>
                <Typography sx={{ fontWeight: 700 }}>{b.areaName}</Typography>
                <Typography variant="body2" color="text.secondary">{dateLabel(b.date)}<br />{interval(b.hour)}</Typography>
              </Box>
              <Button color="error" onClick={() => ask({ kind: 'cancel', ...b })}>İptal et</Button>
            </Stack>
          ))}
          {mine.data && (page > 1 || mine.data.totalCount > 5) &&
            <Pagination size="small" count={Math.max(page, Math.ceil(mine.data.totalCount / 5))} page={page} onChange={(_, p) => setPage(p)} />}
        </Card>
      </Box>
      {editing !== undefined && manager && <AreaDialog area={editing} close={() => edit(undefined)} saved={a => {
        edit(undefined)
        select(a.id)
        setNotice('Ortak alan kaydedildi.')
        void refresh()
      }} />}
      {action && <Dialog open fullWidth maxWidth="xs" onClose={() => !change.isPending && confirm(null)}>
        <DialogTitle>{action.kind === 'book' ? 'Rezervasyonu onaylayın' : 'Rezervasyon iptal edilsin mi?'}</DialogTitle>
        <DialogContent>
          <Typography sx={{ fontWeight: 700 }}>{action.areaName}</Typography>
          <Typography>{dateLabel(action.date)} · {interval(action.hour)}</Typography>
          {action.kind === 'cancel' && action.member && <Typography>{action.member}</Typography>}
          {change.error && <Alert severity="error" sx={{ mt: 2 }}>{getErrorMessage(change.error)}</Alert>}
        </DialogContent>
        <DialogActions>
          <Button disabled={change.isPending} onClick={() => confirm(null)}>Vazgeç</Button>
          <Button variant="contained" color={action.kind === 'book' ? 'primary' : 'error'}
            disabled={change.isPending || change.isError} onClick={() => change.mutate(action)}>
            {action.kind === 'book' ? 'Rezervasyon yap' : 'Rezervasyonu iptal et'}
          </Button>
        </DialogActions>
      </Dialog>}
    </>
  )
}
