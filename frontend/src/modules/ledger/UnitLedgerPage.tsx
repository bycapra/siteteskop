import { useState, type ReactNode } from 'react'
import { Link as RouterLink, useParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import {
  Alert, Box, Button, ButtonBase, Card, Chip, Skeleton, Stack, Table, TableBody, TableCell, TableHead, TableRow, Typography,
  useMediaQuery, useTheme,
} from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import AddIcon from '@mui/icons-material/Add'
import WalletIcon from '@mui/icons-material/AccountBalanceWalletOutlined'
import WarningIcon from '@mui/icons-material/WarningAmberOutlined'
import GavelIcon from '@mui/icons-material/GavelOutlined'
import SavingsIcon from '@mui/icons-material/SavingsOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { LedgerEntry, UnitLedger } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { StatCard } from '../../shared/ui/StatCard'
import { fmtDay, fmtMoney, ledgerEntryTypeLabels, unitTypeLabels } from '../../shared/i18n/tr'
import { PaymentFormDialog } from '../payments/PaymentFormDialog'
import { PaymentDetailDialog } from '../payments/PaymentDetailDialog'
import { AccrualDetailDialog } from '../accruals/AccrualDetailDialog'
import { BalanceText } from './LedgerPage'
import { StatementButton } from '../reports/StatementButton'

const Rows = ({ children }: { children: ReactNode }) => <Box component="ul" sx={{ m: 0, p: 0, listStyle: 'none' }}>{children}</Box>

/** Telefonda tablo satırının karşılığı: solda ne olduğu, sağda tutarı. */
function Row({ title, lines, chip, value, note, onClick }: {
  title: string; lines: (string | false)[]; chip?: ReactNode; value: string; note?: ReactNode; onClick: () => void
}) {
  return (
    <Box component="li" sx={{ '& + &': { borderTop: 1, borderColor: 'divider' } }}>
      <ButtonBase onClick={onClick} sx={{ width: '100%', px: 2, py: 1.5, gap: 2, alignItems: 'flex-start', justifyContent: 'space-between', textAlign: 'left',
        '&.Mui-focusVisible': { outline: '2px solid', outlineColor: 'primary.main', outlineOffset: -2 } }}>
        <Box sx={{ minWidth: 0, overflowWrap: 'anywhere' }}>
          <Typography sx={{ fontWeight: 600 }}>{title}</Typography>
          {lines.filter(Boolean).map((l, i) => <Typography key={i} variant="body2" color="textSecondary">{l}</Typography>)}
          {chip && <Box sx={{ mt: 0.75 }}>{chip}</Box>}
        </Box>
        <Box sx={{ textAlign: 'right', whiteSpace: 'nowrap', fontVariantNumeric: 'tabular-nums' }}>
          <Typography sx={{ fontWeight: 700 }}>{value}</Typography>
          {note && <Typography variant="body2" color="textSecondary">{note}</Typography>}
        </Box>
      </ButtonBase>
    </Box>
  )
}

/** Tek bölümün carisi: özet, açık borçlar ve hesap ekstresi. */
export function UnitLedgerPage() {
  const { unitId } = useParams<{ unitId: string }>()
  const { activeSite } = useSite()
  const theme = useTheme()
  const small = useMediaQuery(theme.breakpoints.down('md'), { noSsr: true })
  const [payOpen, setPayOpen] = useState(false)
  const [paymentId, setPaymentId] = useState<string | null>(null)
  const [accrualId, setAccrualId] = useState<string | null>(null)

  const q = useQuery({
    queryKey: ['ledger', activeSite?.id, 'unit', unitId],
    queryFn: async () => (await api.get<UnitLedger>(`/api/ledger/units/${unitId}`)).data,
    enabled: !!activeSite && !!unitId,
  })
  const d = q.data
  const u = d?.unit
  const openEntry = (e: LedgerEntry) => (e.paymentId ? setPaymentId(e.paymentId) : e.accrualId && setAccrualId(e.accrualId))

  return (
    <>
      <Button component={RouterLink} to="/cari" startIcon={<ArrowBackIcon />} color="inherit" sx={{ mb: 1 }}>Daire carileri</Button>
      <PageHeader help="06-tahsilat-ve-daire-carileri#bölüm-carisi" title={u ? `${u.blockName} / ${u.unitNumber}` : 'Bölüm carisi'}
        subtitle={u ? `${unitTypeLabels[u.unitType] ?? u.unitType} · ${u.floor}. kat · ${fmtDay(d!.asOf)} itibarıyla` : activeSite?.name}
        actions={u && (
          <Stack direction="row" spacing={1}>
            <StatementButton url={`/api/reports/unit-statement/${u.unitId}`} />
            <Button variant="contained" startIcon={<AddIcon />} onClick={() => setPayOpen(true)}>Tahsilat al</Button>
          </Stack>
        )} />

      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      {q.isLoading && <Skeleton variant="rounded" height={320} />}

      {d && u && (
        <>
          <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', lg: 'repeat(4, 1fr)' }, mb: 3 }}>
            <StatCard label="Bakiye" icon={<WalletIcon />} value={<BalanceText value={u.balance} />} />
            <StatCard label="Vadesi geçmiş" icon={<WarningIcon />} value={fmtMoney(u.overduePrincipal)} />
            <StatCard label="Gecikme tazminatı" icon={<GavelIcon />} value={fmtMoney(u.lateFeeDue)} hint="KMK md. 20, aylık %5" />
            <StatCard label="Ödenecek" icon={<SavingsIcon />} value={fmtMoney(d.dueNow)}
              hint={u.advance > 0 ? `${fmtMoney(u.advance)} avans düşüldü` : undefined} />
          </Box>

          <Typography variant="h6" sx={{ mb: 1 }}>Açık borçlar</Typography>
          <Card sx={{ mb: 3, overflow: 'auto' }}>
            {d.openItems.length === 0 ? (
              <Typography color="textSecondary" sx={{ p: 2.5 }}>Açık borç yok.</Typography>
            ) : small ? (
              <Rows>
                {d.openItems.map((o) => (
                  <Row key={o.accrualLineId} onClick={() => setAccrualId(o.accrualId)} title={o.title}
                    lines={[`Son ödeme: ${fmtDay(o.dueDate)}`, o.paid > 0 && `${fmtMoney(o.amount)} borcun ${fmtMoney(o.paid)} kadarı ödendi`]}
                    chip={o.daysOverdue > 0 && <Chip size="small" color="warning" variant="outlined" label={`${o.daysOverdue} gün gecikti`} />}
                    value={fmtMoney(o.remaining)} note={o.lateFeeDue > 0 && `Tazminat ${fmtMoney(o.lateFeeDue)}`} />
                ))}
              </Rows>
            ) : (
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Borç</TableCell><TableCell>Son ödeme</TableCell>
                    <TableCell align="right">Tutar</TableCell><TableCell align="right">Ödenen</TableCell><TableCell align="right">Kalan</TableCell>
                    <TableCell align="right">Gecikme</TableCell><TableCell align="right">Tazminat</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {d.openItems.map((o) => (
                    <TableRow key={o.accrualLineId} hover sx={{ cursor: 'pointer' }} onClick={() => setAccrualId(o.accrualId)}>
                      <TableCell sx={{ fontWeight: 600 }}>{o.title}</TableCell>
                      <TableCell>{fmtDay(o.dueDate)}</TableCell>
                      <TableCell align="right">{fmtMoney(o.amount)}</TableCell>
                      <TableCell align="right">{o.paid ? fmtMoney(o.paid) : '—'}</TableCell>
                      <TableCell align="right" sx={{ fontWeight: 700 }}>{fmtMoney(o.remaining)}</TableCell>
                      <TableCell align="right">{o.daysOverdue > 0 ? <Chip size="small" color="warning" variant="outlined" label={`${o.daysOverdue} gün`} /> : '—'}</TableCell>
                      <TableCell align="right" sx={{ color: o.lateFeeDue > 0 ? 'warning.dark' : undefined }}>{o.lateFeeDue ? fmtMoney(o.lateFeeDue) : '—'}</TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Card>

          <Typography variant="h6" sx={{ mb: 1 }}>Hesap ekstresi</Typography>
          <Card sx={{ overflow: 'auto' }}>
            {d.entries.length === 0 ? (
              <Typography color="textSecondary" sx={{ p: 2.5 }}>Henüz hareket yok.</Typography>
            ) : small ? (
              <Rows>
                {d.entries.map((e, i) => (
                  <Row key={i} onClick={() => openEntry(e)} title={ledgerEntryTypeLabels[e.type]} lines={[e.description, fmtDay(e.date)]}
                    value={e.debit ? `Borç ${fmtMoney(e.debit)}` : `Alacak ${fmtMoney(e.credit)}`} note={<>Bakiye <BalanceText value={e.balance} /></>} />
                ))}
              </Rows>
            ) : (
              <Table size="small">
                <TableHead>
                  <TableRow>
                    <TableCell>Tarih</TableCell><TableCell>İşlem</TableCell><TableCell>Açıklama</TableCell>
                    <TableCell align="right">Borç</TableCell><TableCell align="right">Alacak</TableCell><TableCell align="right">Bakiye</TableCell>
                  </TableRow>
                </TableHead>
                <TableBody>
                  {d.entries.map((e, i) => (
                    <TableRow key={i} hover sx={{ cursor: 'pointer' }} onClick={() => openEntry(e)}>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{fmtDay(e.date)}</TableCell>
                      <TableCell sx={{ whiteSpace: 'nowrap' }}>{ledgerEntryTypeLabels[e.type]}</TableCell>
                      <TableCell>{e.description}</TableCell>
                      <TableCell align="right">{e.debit ? fmtMoney(e.debit) : ''}</TableCell>
                      <TableCell align="right">{e.credit ? fmtMoney(e.credit) : ''}</TableCell>
                      <TableCell align="right" sx={{ fontWeight: 600, whiteSpace: 'nowrap' }}><BalanceText value={e.balance} /></TableCell>
                    </TableRow>
                  ))}
                </TableBody>
              </Table>
            )}
          </Card>
        </>
      )}

      <PaymentFormDialog open={payOpen} unit={u ?? null} onClose={() => setPayOpen(false)} onCreated={(p) => setPaymentId(p.payment.id)} />
      <PaymentDetailDialog id={paymentId} onClose={() => setPaymentId(null)} onOpen={setPaymentId} />
      <AccrualDetailDialog id={accrualId} onClose={() => setAccrualId(null)} onOpen={setAccrualId} />
    </>
  )
}
