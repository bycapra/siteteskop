import { useQuery } from '@tanstack/react-query'
import { Alert, Box, Card, LinearProgress, Stack, Typography } from '@mui/material'
import MeetingRoomIcon from '@mui/icons-material/MeetingRoomOutlined'
import DomainIcon from '@mui/icons-material/DomainOutlined'
import GroupsIcon from '@mui/icons-material/GroupsOutlined'
import SquareFootIcon from '@mui/icons-material/SquareFootOutlined'
import CheckCircleIcon from '@mui/icons-material/CheckCircleOutlined'
import WarningIcon from '@mui/icons-material/WarningAmberOutlined'
import ApartmentIcon from '@mui/icons-material/ApartmentOutlined'
import { api } from '../../shared/api/client'
import type { Block, Member, UnitSummary } from '../../shared/api/types'
import { useAuth } from '../../shared/auth/AuthContext'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { StatCard } from '../../shared/ui/StatCard'
import { EmptyState } from '../../shared/ui/EmptyState'
import { fmtNumber, unitTypeLabels } from '../../shared/i18n/tr'
import type { UnitType } from '../../shared/api/types'
import { LatestAnnouncements } from '../announcements/LatestAnnouncements'
import { MaintenanceWidget } from '../maintenance/MaintenanceWidget'
import { WorkTasksWidget } from '../work-tasks/WorkTasksWidget'
import { FinanceOverview } from './FinanceOverview'
import { MyLedger } from './MyLedger'

export function DashboardPage() {
  const { user } = useAuth()
  const { activeSite, isStaff, isFinance, loading } = useSite()
  const siteId = activeSite?.id

  const summary = useQuery({
    queryKey: ['units', 'summary', siteId],
    queryFn: async () => (await api.get<UnitSummary>('/api/units/summary')).data,
    enabled: !!siteId && isStaff,
  })
  const blocks = useQuery({
    queryKey: ['blocks', siteId],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: !!siteId && isStaff,
  })
  const members = useQuery({
    queryKey: ['members', siteId, 'all'],
    queryFn: async () => (await api.get<Member[]>('/api/members')).data,
    enabled: !!siteId && isStaff,
  })

  const firstName = user?.fullName.split(' ')[0]

  if (!loading && !activeSite)
    return (
      <>
        <PageHeader help="01-baslarken#genel-bakış-sayfası" title={`Merhaba, ${firstName}`} />
        <Card><EmptyState icon={<ApartmentIcon />} title="Seçili site yok" text={user?.isSuperAdmin ? 'Başlamak için “Siteler” sayfasından bir site oluşturun.' : 'Bir siteye üye olduğunuzda burada özetini göreceksiniz.'} /></Card>
      </>
    )

  const s = summary.data
  const types = s ? (Object.entries(s.byType) as [UnitType, number][]).sort((a, b) => b[1] - a[1]) : []

  return (
    <>
      <PageHeader help="01-baslarken#genel-bakış-sayfası" title={`Merhaba, ${firstName}`} subtitle={activeSite ? `${activeSite.name} — genel durum` : undefined} />

      {!isStaff ? (
        <Stack spacing={3}>
          <MyLedger />
          <MaintenanceWidget />
          <LatestAnnouncements limit={6} />
        </Stack>
      ) : (
        <Stack spacing={3}>
          {isFinance && <FinanceOverview />}
          <WorkTasksWidget />
          <MaintenanceWidget />
          {isFinance && <Typography variant="h6" sx={{ pt: 1 }}>Site yapısı</Typography>}
          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(4, 1fr)' } }}>
            <StatCard label="Bağımsız bölüm" value={fmtNumber(s?.totalUnits ?? 0)} icon={<MeetingRoomIcon />} loading={summary.isLoading} />
            <StatCard label="Blok" value={fmtNumber(blocks.data?.length ?? 0)} icon={<DomainIcon />} loading={blocks.isLoading} />
            <StatCard label="Üye / sakin" value={fmtNumber(members.data?.length ?? 0)} icon={<GroupsIcon />} loading={members.isLoading} />
            <StatCard label="Toplam brüt alan" value={`${fmtNumber(s?.totalGrossArea ?? 0, 1)} m²`} hint={`Net: ${fmtNumber(s?.totalNetArea ?? 0, 1)} m²`} icon={<SquareFootIcon />} loading={summary.isLoading} />
          </Box>

          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', lg: '3fr 2fr' } }}>
            <Card sx={{ p: 3 }}>
              <Typography variant="h6" sx={{ mb: 2 }}>Birim dağılımı</Typography>
              {summary.isLoading ? <LinearProgress /> : types.length === 0 ? (
                <Typography color="text.secondary">Henüz bağımsız bölüm eklenmemiş.</Typography>
              ) : (
                <Stack spacing={2}>
                  {types.map(([t, n]) => (
                    <Box key={t}>
                      <Stack direction="row" sx={{ justifyContent: 'space-between', mb: 0.5 }}>
                        <Typography sx={{ fontWeight: 600 }}>{unitTypeLabels[t]}</Typography>
                        <Typography color="text.secondary">{fmtNumber(n)} (%{fmtNumber((n / (s?.totalUnits || 1)) * 100)})</Typography>
                      </Stack>
                      <LinearProgress variant="determinate" value={(n / (s?.totalUnits || 1)) * 100} sx={{ height: 10, borderRadius: 5, bgcolor: '#E8F0FE' }} />
                    </Box>
                  ))}
                </Stack>
              )}
            </Card>

            <Card sx={{ p: 3 }}>
              <Typography variant="h6" sx={{ mb: 2 }}>Arsa payı kontrolü</Typography>
              {summary.isLoading ? <LinearProgress /> : s && (
                <Stack spacing={1.5}>
                  <Alert severity={s.landShare.isConsistent ? 'success' : 'warning'} icon={s.landShare.isConsistent ? <CheckCircleIcon /> : <WarningIcon />}>
                    {s.landShare.isConsistent ? 'Arsa payları tutarlı (toplam 1).' : (s.landShare.warning ?? 'Arsa payları tutarsız.')}
                  </Alert>
                  <Typography variant="body2" color="text.secondary">
                    Payı girilmiş: <b>{s.landShare.unitsWithShare}</b> · Eksik: <b>{s.landShare.unitsWithoutShare}</b>
                  </Typography>
                  <Typography variant="body2" color="text.secondary">Toplam pay: <b>{fmtNumber(s.landShare.total, 4)}</b></Typography>
                  <Typography variant="caption" color="text.secondary">Aidat dağıtımı için her bağımsız bölümün arsa payı eksiksiz girilmelidir.</Typography>
                </Stack>
              )}
            </Card>
          </Box>

          <LatestAnnouncements />
        </Stack>
      )}
    </>
  )
}
