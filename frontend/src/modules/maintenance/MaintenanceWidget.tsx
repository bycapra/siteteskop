import { Link as RouterLink, useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { Box, Button, Card, List, ListItemButton, ListItemText, Skeleton, Stack, Typography } from '@mui/material'
import BuildIcon from '@mui/icons-material/BuildOutlined'
import { api } from '../../shared/api/client'
import type { MaintenanceListItem, PagedResult } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtDate } from '../../shared/i18n/tr'
import { MaintenanceStatusChip, PriorityChip } from './MaintenanceChips'
import { placeText, useMaintenanceSummary } from './queries'

function Count({ label, value, color, onClick }: { label: string; value: number | undefined; color: string; onClick: () => void }) {
  return (
    <Box component="button" type="button" onClick={onClick}
      sx={{ textAlign: 'left', p: 1.5, borderRadius: 2.5, border: 1, borderColor: 'divider', bgcolor: '#fff', cursor: 'pointer', font: 'inherit',
        '&:hover': { borderColor: color } }}>
      <Typography variant="h5" sx={{ fontWeight: 800, color, fontVariantNumeric: 'tabular-nums' }}>{value ?? '–'}</Typography>
      <Typography variant="body2" color="text.secondary">{label}</Typography>
    </Box>
  )
}

/** Genel bakış: yönetime talep sayıları + en yeni aktif talepler, sakine kendi aktif talepleri. */
export function MaintenanceWidget() {
  const nav = useNavigate()
  const { activeSite, isStaff } = useSite()
  const summary = useMaintenanceSummary()
  const latest = useQuery({
    queryKey: ['maintenance', activeSite?.id, 'list', 'widget', isStaff],
    queryFn: async () => (await api.get<PagedResult<MaintenanceListItem>>('/api/maintenance-requests', {
      params: { activeOnly: true, mine: isStaff ? undefined : true, pageSize: 5 },
    })).data.items,
    enabled: !!activeSite,
  })
  const s = summary.data

  return (
    <Card sx={{ p: 3 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 2 }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
          <BuildIcon color="primary" />
          <Typography variant="h6">{isStaff ? 'Arıza & talepler' : 'Taleplerim'}</Typography>
        </Stack>
        <Button component={RouterLink} to="/talepler" size="small">Tümü</Button>
      </Stack>

      {isStaff && (
        <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, mb: 2 }}>
          <Count label="Açık" value={s?.open} color="#2563EB" onClick={() => nav('/talepler')} />
          <Count label="İşlemde" value={s?.inProgress} color="#D97706" onClick={() => nav('/talepler')} />
          <Count label="Acil (aktif)" value={s?.urgentActive} color="#DC2626" onClick={() => nav('/talepler')} />
          <Count label="Bana atanan" value={s?.assignedToMe} color="#059669" onClick={() => nav('/talepler')} />
        </Box>
      )}

      {latest.isLoading ? <Skeleton variant="rounded" height={120} /> : !latest.data?.length ? (
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', gap: 2, flexWrap: 'wrap' }}>
          <Typography color="text.secondary">{isStaff ? 'Bekleyen ya da süren talep yok.' : 'Açık bir talebiniz yok.'}</Typography>
          {!isStaff && <Button variant="outlined" onClick={() => nav('/talepler')}>Arıza / talep bildir</Button>}
        </Stack>
      ) : (
        <List disablePadding>
          {latest.data.map((r) => (
            <ListItemButton key={r.id} onClick={() => nav(`/talepler/${r.id}`)} sx={{ borderRadius: 2, px: 1.5 }}>
              <ListItemText primary={`#${r.number} ${r.title}`} secondary={`${placeText(r.unit, r.location)} · ${fmtDate(r.createdAt)}`}
                slotProps={{ primary: { sx: { fontWeight: 600 } } }} />
              <Stack direction="row" spacing={1}>
                <PriorityChip priority={r.priority} />
                <MaintenanceStatusChip status={r.status} />
              </Stack>
            </ListItemButton>
          ))}
        </List>
      )}
    </Card>
  )
}
