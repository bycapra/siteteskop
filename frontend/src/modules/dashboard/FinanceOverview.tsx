import { useState } from 'react'
import { Link as RouterLink, useNavigate } from 'react-router-dom'
import {
  Box, Button, Card, LinearProgress, List, ListItemButton, ListItemText, Stack, Typography,
} from '@mui/material'
import AccountBalanceWalletIcon from '@mui/icons-material/AccountBalanceWalletOutlined'
import ReportIcon from '@mui/icons-material/ReportProblemOutlined'
import PaymentsIcon from '@mui/icons-material/PaymentsOutlined'
import SavingsIcon from '@mui/icons-material/SavingsOutlined'
import { StatCard } from '../../shared/ui/StatCard'
import { fmtDay, fmtMoney, fmtNumber } from '../../shared/i18n/tr'
import { useCashAccounts } from '../treasury/queries'
import { MonthlyChart } from './MonthlyChart'
import { loadPeriod, savePeriod, useFinanceOverview, type Period } from './queries'

interface Movement { key: string; date: string; createdAt: string; text: string; sub: string; amount: number; to: string }

/** Yönetici ve muhasebeci için: özet kartları, aylık grafik, en borçlu daireler, son hareketler. */
export function FinanceOverview() {
  const [period, setPeriod] = useState<Period>(loadPeriod)
  const { summary, ledgerMonths, cashMonths, debtors, payments, entries } = useFinanceOverview(period)
  const accounts = useCashAccounts()
  const navigate = useNavigate()

  const s = summary.data
  const active = (accounts.data ?? []).filter((a) => a.isActive)
  const cashTotal = active.reduce((sum, a) => sum + a.balance, 0)

  const movements: Movement[] = [
    ...(payments.data ?? []).map((p) => ({
      key: `p-${p.id}`, date: p.paymentDate, createdAt: p.createdAt, amount: p.amount, to: `/cari/${p.unitId}`,
      text: `${p.reversalOfId ? 'Tahsilat iptali' : 'Tahsilat'} · ${p.blockName} / ${p.unitNumber}`,
      sub: p.receiptNo ? `Makbuz #${p.receiptNo} · ${p.accountName}` : p.accountName,
    })),
    ...(entries.data ?? []).map((e) => ({
      key: `e-${e.id}`, date: e.date, createdAt: e.createdAt, to: '/gelir-gider',
      amount: e.kind === 'Expense' ? -e.amount : e.amount,
      text: `${e.reversalOfId ? 'İptal: ' : ''}${e.description}`,
      sub: `${e.kind === 'Expense' ? 'Gider' : 'Gelir'} · ${e.categoryName} · ${e.accountName}`,
    })),
  ].sort((a, b) => b.date.localeCompare(a.date) || b.createdAt.localeCompare(a.createdAt)).slice(0, 6)

  const changePeriod = (p: Period) => { setPeriod(p); savePeriod(p) }

  return (
    <Stack spacing={3}>
      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', lg: 'repeat(4, 1fr)' } }}>
        <StatCard label="Açık borç" value={fmtMoney(s?.openPrincipal ?? 0)} icon={<AccountBalanceWalletIcon />} loading={summary.isLoading}
          hint={s ? `${fmtNumber(s.debtorCount)} borçlu bölüm` : undefined} />
        <StatCard label="Vadesi geçmiş" value={fmtMoney(s?.overduePrincipal ?? 0)} icon={<ReportIcon />} loading={summary.isLoading}
          hint={s && s.lateFeeDue > 0 ? `İşleyen tazminat: ${fmtMoney(s.lateFeeDue)}` : undefined} />
        <StatCard label="Bu ay tahsilat" value={fmtMoney(s?.collectedThisMonth ?? 0)} icon={<PaymentsIcon />} loading={summary.isLoading} />
        <StatCard label="Kasa ve banka" value={fmtMoney(cashTotal)} icon={<SavingsIcon />} loading={accounts.isLoading}
          hint={accounts.data ? `${fmtNumber(active.length)} aktif hesap${cashTotal < 0 ? ' · eksi bakiye' : ''}` : undefined} />
      </Box>

      <MonthlyChart ledger={ledgerMonths.data} cash={cashMonths.data} loading={ledgerMonths.isLoading || cashMonths.isLoading}
        period={period} onPeriod={changePeriod} />

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', lg: '1fr 1fr' } }}>
        <Card sx={{ p: 3 }}>
          <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'center', mb: 1 }}>
            <Typography variant="h6">En borçlu daireler</Typography>
            <Button component={RouterLink} to="/cari" size="small">Tümü</Button>
          </Stack>
          {debtors.isLoading ? <LinearProgress /> : !debtors.data?.length ? (
            <Typography color="textSecondary">Borçlu bölüm yok.</Typography>
          ) : (
            <List disablePadding>
              {debtors.data.map((u) => (
                <ListItemButton key={u.unitId} onClick={() => navigate(`/cari/${u.unitId}`)} sx={{ borderRadius: '10px', px: 1, mx: -1 }}>
                  <ListItemText primary={`${u.blockName} / ${u.unitNumber}`}
                    secondary={u.overduePrincipal > 0 ? `Vadesi geçmiş: ${fmtMoney(u.overduePrincipal)}` : 'Vadesi geçmiş borç yok'} />
                  <Typography sx={{ fontWeight: 700, whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums', color: 'error.main' }}>{fmtMoney(u.balance + u.lateFeeDue)}</Typography>
                </ListItemButton>
              ))}
            </List>
          )}
        </Card>

        <Card sx={{ p: 3 }}>
          <Typography variant="h6" sx={{ mb: 1, minHeight: 40, display: 'flex', alignItems: 'center' }}>Son hareketler</Typography>
          {payments.isLoading || entries.isLoading ? <LinearProgress /> : movements.length === 0 ? (
            <Typography color="textSecondary">Henüz tahsilat ya da gider/gelir kaydı yok.</Typography>
          ) : (
            <List disablePadding>
              {movements.map((m) => (
                <ListItemButton key={m.key} onClick={() => navigate(m.to)} sx={{ borderRadius: '10px', px: 1, mx: -1 }}>
                  <ListItemText primary={m.text} secondary={`${fmtDay(m.date)} · ${m.sub}`}
                    slotProps={{ primary: { noWrap: true }, secondary: { noWrap: true } }} sx={{ minWidth: 0, mr: 1 }} />
                  <Typography sx={{ fontWeight: 700, whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums', color: m.amount < 0 ? 'error.main' : 'success.main' }}>
                    {m.amount > 0 ? '+' : ''}{fmtMoney(m.amount)}
                  </Typography>
                </ListItemButton>
              ))}
            </List>
          )}
        </Card>
      </Box>
    </Stack>
  )
}
