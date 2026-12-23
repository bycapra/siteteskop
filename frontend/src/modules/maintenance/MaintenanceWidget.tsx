import { CountTile } from '../../shared/ui/CountTile'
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
          <CountTile label="Açık" value={s?.open} color="primary.main" onClick={() => nav('/talepler')} />
          <CountTile label="İşlemde" value={s?.inProgress} color="warning.main" onClick={() => nav('/talepler')} />
          <CountTile label="Acil (aktif)" value={s?.urgentActive} color="error.main" onClick={() => nav('/talepler')} />
          <CountTile label="Bana atanan" value={s?.assignedToMe} color="success.main" onClick={() => nav('/talepler')} />
        </Box>
      )}

      {latest.isLoading ? <Skeleton variant="rounded" height={120} /> : !latest.data?.length ? (
        <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', gap: 2, flexWrap: 'wrap' }}>
          <Typography color="textSecondary">{isStaff ? 'Bekleyen ya da süren talep yok.' : 'Açık bir talebiniz yok.'}</Typography>
          {!isStaff && <Button variant="outlined" onClick={() => nav('/talepler')}>Arıza / talep bildir</Button>}
        </Stack>
      ) : (
        <List disablePadding>
          {latest.data.map((r) => (
            <ListItemButton key={r.id} onClick={() => nav(`/talepler/${r.id}`)} sx={{ borderRadius: '10px', px: 1.5, mx: -1.5 }}>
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
