import {
  Alert, Box, Card, Chip, LinearProgress, Stack, Table, TableBody, TableCell, TableContainer, TableHead, TableRow, Typography,
} from '@mui/material'
import HomeIcon from '@mui/icons-material/HomeOutlined'
import { EmptyState } from '../../shared/ui/EmptyState'
import { fmtDay, fmtMoney, residencyLabels } from '../../shared/i18n/tr'
import type { MyUnitLedger } from '../../shared/api/types'
import { useMyLedger } from './queries'
import { StatementButton } from '../reports/StatementButton'

function Figure({ label, value, color }: { label: string; value: string; color?: string }) {
  return (
    <Box>
      <Typography variant="body2" color="text.secondary">{label}</Typography>
      <Typography variant="h6" sx={{ color }}>{value}</Typography>
    </Box>
  )
}

function UnitCard({ item }: { item: MyUnitLedger }) {
  const { unit, openItems } = item
  const balance = unit.balance > 0
    ? { label: 'Borç', value: fmtMoney(unit.balance), color: 'error.main' }
    : unit.balance < 0 ? { label: 'Avans', value: fmtMoney(-unit.balance), color: 'success.main' }
      : { label: 'Bakiye', value: 'Borç yok', color: 'success.main' }

  return (
    <Card sx={{ p: 3 }}>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'center', mb: 2 }}>
        <Typography variant="h6">{unit.blockName} / {unit.unitNumber}</Typography>
        <Chip size="small" label={residencyLabels[item.relation]} />
        <Box sx={{ flexGrow: 1 }} />
        <StatementButton size="small" url={`/api/reports/my-statement/${unit.unitId}`} />
      </Stack>
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', md: 'repeat(4, 1fr)' }, mb: 2 }}>
        <Figure {...balance} />
        <Figure label="Bugün ödenecek" value={fmtMoney(item.dueNow)} color={item.dueNow > 0 ? 'error.main' : undefined} />
        <Figure label="Vadesi geçmiş" value={fmtMoney(unit.overduePrincipal)} />
        <Figure label="Gecikme tazminatı" value={fmtMoney(unit.lateFeeDue)} />
      </Box>
      {openItems.length === 0 ? (
        <Typography color="text.secondary">Açık borcunuz yok.</Typography>
      ) : (
        <TableContainer>
          <Table size="small">
            <TableHead>
              <TableRow>
                <TableCell>Borç</TableCell>
                <TableCell>Son ödeme</TableCell>
                <TableCell align="right">Kalan</TableCell>
                <TableCell align="right">Gecikme</TableCell>
                <TableCell align="right">Tazminat</TableCell>
              </TableRow>
            </TableHead>
            <TableBody>
              {openItems.map((o) => (
                <TableRow key={o.accrualLineId}>
                  <TableCell>{o.title}</TableCell>
                  <TableCell>{fmtDay(o.dueDate)}</TableCell>
                  <TableCell align="right">{fmtMoney(o.remaining)}</TableCell>
                  <TableCell align="right" sx={{ color: o.daysOverdue > 0 ? 'error.main' : undefined }}>
                    {o.daysOverdue > 0 ? `${o.daysOverdue} gün` : '—'}
                  </TableCell>
                  <TableCell align="right">{o.lateFeeDue > 0 ? fmtMoney(o.lateFeeDue) : '—'}</TableCell>
                </TableRow>
              ))}
            </TableBody>
          </Table>
        </TableContainer>
      )}
    </Card>
  )
}

/** Kat maliki ve kiracı: halen oturduğu bölümlerin bakiyesi ve açık borçları. */
export function MyLedger() {
  const mine = useMyLedger()
  if (mine.isLoading) return <Card sx={{ p: 3 }}><LinearProgress /></Card>
  if (mine.isError) return <Alert severity="error">Borç bilgileri yüklenemedi.</Alert>
  if (!mine.data?.length)
    return (
      <Card>
        <EmptyState icon={<HomeIcon />} title="Size bağlı bir bağımsız bölüm yok"
          text="Borç bilgilerinizi görebilmeniz için site yönetiminin sizi oturduğunuz bölüme bağlaması gerekir." />
      </Card>
    )
  return (
    <Stack spacing={2}>
      {mine.data.map((item) => <UnitCard key={item.unit.unitId} item={item} />)}
      <Typography variant="caption" color="text.secondary">
        Tutarlar {fmtDay(mine.data[0].asOf)} itibarıyladır. Ödemeleriniz site yönetimi tarafından kaydedildikçe burada görünür.
      </Typography>
    </Stack>
  )
}
