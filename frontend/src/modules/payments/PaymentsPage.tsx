import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import { Alert, Box, Button, Card, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined'
import PaymentsIcon from '@mui/icons-material/PaymentsOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { PagedResult, Payment, PaymentMethod, PaymentStatus, Unit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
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
            <Typography variant="caption" color="text.secondary" noWrap>{p.row.reversalReason ? `Gerekçe: ${p.row.reversalReason}` : p.row.payerName}</Typography>
          )}
        </Stack>
      ) },
    { field: 'method', headerName: 'Yöntem / hesap', width: 150, sortable: false,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%' }}>
          <Typography variant="body2" noWrap>{paymentMethodLabels[p.row.method]}</Typography>
          <Typography variant="caption" color="text.secondary" noWrap>{p.row.accountName}</Typography>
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

  return (
    <>
      <PageHeader help="06-tahsilat-ve-daire-carileri" title="Tahsilatlar" subtitle={activeSite?.name}
        actions={!noUnits && <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni tahsilat</Button>} />

      {noUnits ? (
        <Card><EmptyState icon={<PaymentsIcon />} title="Önce bağımsız bölüm ekleyin" text="Tahsilatlar bağımsız bölümlere kaydedilir." /></Card>
      ) : (
        <>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
            <TextField placeholder="Bölüm, ödeyen, makbuz no…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }} sx={{ maxWidth: { md: 280 } }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Tahsilat ara' } }} />
            <TextField select label="Yöntem" value={method} onChange={(e) => { setMethod(e.target.value as PaymentMethod | ''); resetPage() }} sx={{ maxWidth: { md: 160 } }}>
              <MenuItem value="">Tümü</MenuItem>
              {paymentMethods.map((m) => <MenuItem key={m} value={m}>{paymentMethodLabels[m]}</MenuItem>)}
            </TextField>
            <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as PaymentStatus | ''); resetPage() }} sx={{ maxWidth: { md: 160 } }}>
              <MenuItem value="">Tümü</MenuItem>
              {statuses.map((s) => <MenuItem key={s} value={s}>{paymentStatusLabels[s]}</MenuItem>)}
            </TextField>
            <TextField type="date" label="Başlangıç" value={from} onChange={(e) => { setFrom(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} sx={{ maxWidth: { md: 170 } }} />
            <TextField type="date" label="Bitiş" value={to} onChange={(e) => { setTo(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} sx={{ maxWidth: { md: 170 } }} />
          </Stack>
          {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
          <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
            <DataGrid rows={q.data?.items ?? []} columns={columns} loading={q.isLoading || q.isFetching}
              rowCount={q.data?.totalCount ?? 0} paginationMode="server" paginationModel={paging} onPaginationModelChange={setPaging}
              pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter disableColumnSorting autoHeight rowHeight={56}
              onRowDoubleClick={(p) => setDetailId(String(p.id))}
              localeText={trTR.components.MuiDataGrid.defaultProps.localeText}
              slots={{ noRowsOverlay: () => <EmptyState icon={<PaymentsIcon />} title="Tahsilat bulunamadı" text="Filtreleri değiştirin veya yeni tahsilat kaydedin." /> }}
              sx={{ '& .MuiDataGrid-row:hover': { bgcolor: '#F4F8FF' }, '& .MuiDataGrid-cell:focus': { outline: 'none' }, '& .negative': { color: 'warning.dark' } }} />
          </Box>
        </>
      )}

      <PaymentFormDialog open={formOpen} onClose={() => setFormOpen(false)} onCreated={(p) => setDetailId(p.payment.id)} />
      <PaymentDetailDialog id={detailId} onClose={() => setDetailId(null)} onOpen={setDetailId} />
    </>
  )
}
