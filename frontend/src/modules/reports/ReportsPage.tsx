import { useState } from 'react'
import dayjs from 'dayjs'
import { Box, Button, ButtonGroup, Card, MenuItem, Stack, TextField } from '@mui/material'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useSite } from '../../shared/site/SiteContext'
import { todayIso } from '../../shared/api/download'
import { useCashAccounts } from '../treasury/queries'
import { UnitAutocomplete, type UnitOption } from '../units/UnitAutocomplete'
import { ReportCard } from './ReportCard'

const ISO = 'YYYY-MM-DD'

const presets: { label: string; range: () => [string, string] }[] = [
  { label: 'Bu ay', range: () => [dayjs(todayIso()).startOf('month').format(ISO), todayIso()] },
  {
    label: 'Geçen ay',
    range: () => {
      const m = dayjs(todayIso()).subtract(1, 'month')
      return [m.startOf('month').format(ISO), m.endOf('month').format(ISO)]
    },
  },
  { label: 'Bu yıl', range: () => [dayjs(todayIso()).startOf('year').format(ISO), todayIso()] },
  {
    label: 'Geçen yıl',
    range: () => {
      const y = dayjs(todayIso()).subtract(1, 'year')
      return [y.startOf('year').format(ISO), y.endOf('year').format(ISO)]
    },
  },
]

/** Raporlar: dönem seçilir, her rapor PDF ya da Excel olarak indirilir (finans rolleri). */
export function ReportsPage() {
  const { activeSite } = useSite()
  const [[from, to], setRange] = useState<[string, string]>(presets[0].range)
  const [accountId, setAccountId] = useState('')
  const [unit, setUnit] = useState<UnitOption | null>(null)
  const accounts = useCashAccounts()

  const period = { from: from || undefined, to: to || undefined }
  const withAccount = { ...period, accountId: accountId || undefined }

  return (
    <>
      <PageHeader help="12-raporlar" title="Raporlar" subtitle={activeSite?.name} />

      <Card sx={{ p: 2, mb: 3 }}>
        <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ alignItems: { md: 'center' } }}>
          <TextField type="date" label="Başlangıç" value={from} onChange={(e) => setRange([e.target.value, to])}
            slotProps={{ inputLabel: { shrink: true }, htmlInput: { max: to || todayIso() } }} sx={{ maxWidth: { md: 170 } }} />
          <TextField type="date" label="Bitiş" value={to} onChange={(e) => setRange([from, e.target.value])}
            slotProps={{ inputLabel: { shrink: true }, htmlInput: { max: todayIso() } }} sx={{ maxWidth: { md: 170 } }} />
          <ButtonGroup variant="outlined" size="small" sx={{ flexShrink: 0, '& .MuiButton-root': { whiteSpace: 'nowrap' } }}>
            {presets.map((p) => <Button key={p.label} onClick={() => setRange(p.range())}>{p.label}</Button>)}
          </ButtonGroup>
          <TextField select label="Hesap" value={accountId} onChange={(e) => setAccountId(e.target.value)} sx={{ minWidth: 200 }}
            slotProps={{ inputLabel: { shrink: true }, select: { displayEmpty: true } }}>
            <MenuItem value="">Tüm hesaplar</MenuItem>
            {(accounts.data ?? []).map((a) => <MenuItem key={a.id} value={a.id}>{a.name}</MenuItem>)}
          </TextField>
        </Stack>
      </Card>

      <Box sx={{ display: 'grid', gap: 3, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr' } }}>
        <ReportCard title="Gelir-gider tablosu"
          description="Dönemin aidat tahsilatları, diğer gelirleri ve giderleri kategori kırılımlı; net sonuç ve yönetici/denetçi imza alanı."
          url="/api/reports/income-expense" params={withAccount} />
        <ReportCard title="Borçlu listesi"
          description="Bugün itibarıyla borcu olan bölümler, en çok borçlu önce. Dönem ve hesap seçimi bu raporu etkilemez."
          url="/api/reports/debtors" params={{}} />
        <ReportCard title="Bölüm hesap ekstresi"
          description="Seçilen bölümün devreden bakiyesi, dönem hareketleri ve bugün itibarıyla açık kalemleri."
          url={unit ? `/api/reports/unit-statement/${unit.id}` : ''} params={period}
          disabledReason={unit ? undefined : 'Önce bir bağımsız bölüm seçin.'}>
          <UnitAutocomplete value={unit} onChange={setUnit} />
        </ReportCard>
        <ReportCard title="Tahsilat dökümü"
          description="Dönemin tahsilatları makbuz numarasıyla; iptaller işaretli, toplam net."
          url="/api/reports/collections" params={withAccount} />
      </Box>
    </>
  )
}
