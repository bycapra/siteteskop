import { CountTile } from '../../shared/ui/CountTile'
import { Link as RouterLink, useNavigate } from 'react-router-dom'
import { Box, Button, Card, Stack, Typography } from '@mui/material'
import TaskIcon from '@mui/icons-material/TaskAltOutlined'
import { useWorkTaskSummary } from './queries'

/** Genel bakış: bugün yapılan / toplam, bu hafta kaçırılan, gecikmiş. */
export function WorkTasksWidget() {
  const nav = useNavigate()
  const s = useWorkTaskSummary().data
  const go = () => nav('/gorevler')
  return (
    <Card sx={{ p: 3 }}>
      <Stack direction="row" sx={{ alignItems: 'center', justifyContent: 'space-between', mb: 2 }}>
        <Stack direction="row" spacing={1} sx={{ alignItems: 'center' }}>
          <TaskIcon color="primary" />
          <Typography variant="h6">Görevler</Typography>
        </Stack>
        <Button component={RouterLink} to="/gorevler" size="small">Bugün</Button>
      </Stack>
      <Box sx={{ display: 'grid', gap: 1.5, gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(3, 1fr)' } }}>
        <CountTile label="Bugün yapıldı" value={s ? `${s.todayDone}/${s.todayTotal}` : undefined} color="success.main" onClick={go} />
        <CountTile label="Bu hafta kaçırıldı" value={s?.missedThisWeek} color="error.main" onClick={go} />
        <CountTile label="Gecikmiş" value={s?.overdue} color="warning.main" onClick={go} />
      </Box>
    </Card>
  )
}
