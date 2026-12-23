import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Box, Button, Card, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined'
import PaymentsIcon from '@mui/icons-material/PaymentsOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { PagedResult, Payment, PaymentMethod, PaymentStatus, Unit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDay, fmtMoney, paymentMethodLabels, paymentMethods, paymentStatusLabels } from '../../shared/i18n/tr'
import { PaymentFormDialog } from './PaymentFormDialog'
import { PaymentDetailDialog } from './PaymentDetailDialog'
import { PaymentStatusChip } from './PaymentStatusChip'

const statuses: PaymentStatus[] = ['Active', 'Reversed', 'Reversal']

export function PaymentsPage() {
  const { activeSite } = useSite()
  const siteId = activeSite?.id
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [method, setMethod] = useState<PaymentMethod | ''>('')
  const [status, setStatus] = useState<PaymentStatus | ''>('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [detailId, setDetailId] = useState<string | null>(null)
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  const q = useQuery({
    queryKey: ['payments', siteId, { debounced, method, status, from, to, ...paging }],
    queryFn: async () => (await api.get<PagedResult<Payment>>('/api/payments', {
      params: {
        search: debounced || undefined, method: method || undefined, status: status || undefined, from: from || undefined, to: to || undefined,
        page: paging.page + 1, pageSize: paging.pageSize,
      },
    })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })
  const unitCount = useQuery({
    queryKey: ['units', siteId, 'count'],
    queryFn: async () => (await api.get<PagedResult<Unit>>('/api/units', { params: { pageSize: 1 } })).data.totalCount,
    enabled: !!siteId,
  })
  const noUnits = unitCount.isSuccess && unitCount.data === 0

  const money = (field: keyof Payment, headerName: string, width = 125): GridColDef<Payment> => ({
    field, headerName, width, type: 'number', valueFormatter: (v: number) => (v ? fmtMoney(v) : '—'),
    cellClassName: (p) => (Number(p.value) < 0 ? 'negative' : ''),
  })

  const columns: GridColDef<Payment>[] = [
    { field: 'receiptNo', headerName: 'Makbuz', width: 90, valueFormatter: (v: number | null) => (v ? `#${v}` : '—') },
    { field: 'paymentDate', headerName: 'Tarih', width: 115, valueFormatter: (v: string) => fmtDay(v) },
    { field: 'unit', headerName: 'Bölüm', flex: 1, minWidth: 140, sortable: false,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%', opacity: p.row.status === 'Active' ? 1 : 0.7 }}>
          <Typography sx={{ fontWeight: 600 }} noWrap>{p.row.blockName} / {p.row.unitNumber}</Typography>
          {(p.row.payerName || p.row.reversalReason) && (
            <Typography variant="caption" color="textSecondary" noWrap>{p.row.reversalReason ? `Gerekçe: ${p.row.reversalReason}` : p.row.payerName}</Typography>
          )}
        </Stack>
      ) },
    { field: 'method', headerName: 'Yöntem / hesap', width: 150, sortable: false,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%' }}>
          <Typography variant="body2" noWrap>{paymentMethodLabels[p.row.method]}</Typography>
          <Typography variant="caption" color="textSecondary" noWrap>{p.row.accountName}</Typography>
        </Stack>
      ) },
    money('amount', 'Tutar', 135),
    money('principalAmount', 'Anapara'),
    money('lateFeeAmount', 'Tazminat', 115),
    money('advanceAmount', 'Avans', 115),
    { field: 'status', headerName: 'Durum', width: 125, renderCell: (p) => <PaymentStatusChip status={p.value as PaymentStatus} /> },
    { field: 'actions', headerName: '', width: 60, sortable: false, disableColumnMenu: true,
      renderCell: (p) => <Tooltip title="Detay"><IconButton size="small" aria-label="Tahsilat detayı" onClick={() => setDetailId(p.row.id)}><VisibilityIcon fontSize="small" /></IconButton></Tooltip> },
  ]

  const card = (r: Payment): CardContent => ({
    title: `${r.blockName} / ${r.unitNumber}`,
    subtitle: r.reversalReason ? `Gerekçe: ${r.reversalReason}` : r.payerName,
    value: <Box component="span" sx={{ color: r.amount < 0 ? 'warning.dark' : undefined }}>{fmtMoney(r.amount)}</Box>,
    details: [
      ['Tarih', fmtDay(r.paymentDate)],
      ['Makbuz', r.receiptNo && `#${r.receiptNo}`],
      ['Yöntem / hesap', `${paymentMethodLabels[r.method]} · ${r.accountName}`],
      // Anapara çoğunlukla tutarın aynısıdır; yalnızca ayrıştığında yazılır.
      ['Anapara', r.principalAmount !== 0 && r.principalAmount !== r.amount && fmtMoney(r.principalAmount)],
      ['Tazminat', r.lateFeeAmount !== 0 && fmtMoney(r.lateFeeAmount)],
      ['Avans', r.advanceAmount !== 0 && fmtMoney(r.advanceAmount)],
    ],
    chips: r.status !== 'Active' && <PaymentStatusChip status={r.status} />,
    muted: r.status !== 'Active',
  })

  return (
    <>
      <PageHeader help="06-tahsilat-ve-daire-carileri" title="Tahsilatlar" subtitle={activeSite?.name}
        actions={!noUnits && <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni tahsilat</Button>} />

      {noUnits ? (
        <Card><EmptyState icon={<PaymentsIcon />} title="Önce bağımsız bölüm ekleyin" text="Tahsilatlar bağımsız bölümlere kaydedilir." /></Card>
      ) : (
        <>
          <FilterBar>
            <TextField className="search" placeholder="Bölüm, ödeyen, makbuz no…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Tahsilat ara' } }} />
            <TextField select label="Yöntem" value={method} onChange={(e) => { setMethod(e.target.value as PaymentMethod | ''); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {paymentMethods.map((m) => <MenuItem key={m} value={m}>{paymentMethodLabels[m]}</MenuItem>)}
            </TextField>
            <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as PaymentStatus | ''); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {statuses.map((s) => <MenuItem key={s} value={s}>{paymentStatusLabels[s]}</MenuItem>)}
            </TextField>
            <TextField type="date" label="Başlangıç" value={from} onChange={(e) => { setFrom(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} />
            <TextField type="date" label="Bitiş" value={to} onChange={(e) => { setTo(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} />
          </FilterBar>
          {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
          <DataList rows={q.data?.items ?? []} columns={columns} loading={q.isLoading || q.isFetching}
            rowCount={q.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} disableColumnSorting
            onRowDoubleClick={(p) => setDetailId(String(p.id))} onOpen={(r) => setDetailId(r.id)} card={card}
            empty={<EmptyState icon={<PaymentsIcon />} title="Tahsilat bulunamadı" text="Filtreleri değiştirin veya yeni tahsilat kaydedin." />}
            sx={{ '& .negative': { color: 'warning.dark' } }} />
        </>
      )}

      <PaymentFormDialog open={formOpen} onClose={() => setFormOpen(false)} onCreated={(p) => setDetailId(p.payment.id)} />
      <PaymentDetailDialog id={detailId} onClose={() => setDetailId(null)} onOpen={setDetailId} />
    </>
  )
}
