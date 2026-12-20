import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import { Alert, Box, FormControlLabel, InputAdornment, MenuItem, Stack, Switch, TextField, Typography } from '@mui/material'
import SearchIcon from '@mui/icons-material/Search'
import WalletIcon from '@mui/icons-material/AccountBalanceWalletOutlined'
import WarningIcon from '@mui/icons-material/WarningAmberOutlined'
import TrendingUpIcon from '@mui/icons-material/TrendingUpOutlined'
import SavingsIcon from '@mui/icons-material/SavingsOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Block, LedgerSummary, PagedResult, UnitBalance } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { StatCard } from '../../shared/ui/StatCard'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDay, fmtMoney, unitTypeLabels } from '../../shared/i18n/tr'

export function BalanceText({ value }: { value: number }) {
  if (value === 0) return <Typography component="span" color="text.secondary">—</Typography>
  return value > 0
    ? <Typography component="span" sx={{ fontWeight: 700, color: 'error.main' }}>{fmtMoney(value)}</Typography>
    : <Typography component="span" sx={{ fontWeight: 700, color: 'success.main' }}>Avans {fmtMoney(-value)}</Typography>
}

/** Daire carileri: bölüm bakiyeleri, vadesi geçmiş borç ve işleyen gecikme tazminatı. */
export function LedgerPage() {
  const { activeSite } = useSite()
  const siteId = activeSite?.id
  const nav = useNavigate()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [blockId, setBlockId] = useState('')
  const [onlyDebtors, setOnlyDebtors] = useState(false)
  const [sort, setSort] = useState<'unit' | 'debt'>('unit')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 50 })
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  const summary = useQuery({
    queryKey: ['ledger', siteId, 'summary'],
    queryFn: async () => (await api.get<LedgerSummary>('/api/ledger/summary')).data,
    enabled: !!siteId,
  })
  const blocks = useQuery({
    queryKey: ['blocks', siteId],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: !!siteId,
  })
  const q = useQuery({
    queryKey: ['ledger', siteId, 'units', { debounced, blockId, onlyDebtors, sort, ...paging }],
    queryFn: async () => (await api.get<PagedResult<UnitBalance>>('/api/ledger/units', {
      params: { search: debounced || undefined, blockId: blockId || undefined, onlyDebtors, sort, page: paging.page + 1, pageSize: paging.pageSize },
    })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })

  const s = summary.data
  const columns: GridColDef<UnitBalance>[] = [
    { field: 'unit', headerName: 'Bölüm', flex: 1, minWidth: 140, sortable: false,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%' }}>
          <Typography sx={{ fontWeight: 600 }} noWrap>{p.row.blockName} / {p.row.unitNumber}</Typography>
          <Typography variant="caption" color="text.secondary">{unitTypeLabels[p.row.unitType] ?? p.row.unitType} · {p.row.floor}. kat</Typography>
        </Stack>
      ) },
    { field: 'balance', headerName: 'Bakiye', width: 170, type: 'number', renderCell: (p) => <BalanceText value={p.row.balance} /> },
    { field: 'overduePrincipal', headerName: 'Vadesi geçmiş', width: 140, type: 'number', valueFormatter: (v: number) => (v ? fmtMoney(v) : '—') },
    { field: 'lateFeeDue', headerName: 'İşleyen tazminat', width: 145, type: 'number', valueFormatter: (v: number) => (v ? fmtMoney(v) : '—'),
      cellClassName: (p) => (Number(p.value) > 0 ? 'fee' : '') },
    { field: 'lastPaymentDate', headerName: 'Son ödeme', width: 120, valueFormatter: (v: string | null) => fmtDay(v) },
  ]

  return (
    <>
      <PageHeader help="06-tahsilat-ve-daire-carileri#daire-carileri" title="Daire Carileri" subtitle={activeSite?.name} />

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', sm: '1fr 1fr', lg: 'repeat(4, 1fr)' }, mb: 3 }}>
        <StatCard label="Açık borç" icon={<WalletIcon />} loading={summary.isLoading}
          value={s ? fmtMoney(s.openPrincipal) : '—'} hint={s ? `${s.debtorCount} borçlu bölüm` : undefined} />
        <StatCard label="Vadesi geçmiş" icon={<WarningIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.overduePrincipal) : '—'}
          hint={s && s.lateFeeDue > 0 ? `+ ${fmtMoney(s.lateFeeDue)} işleyen tazminat` : undefined} />
        <StatCard label="Bu ay tahsilat" icon={<TrendingUpIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.collectedThisMonth) : '—'} />
        <StatCard label="Avans" icon={<SavingsIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.advance) : '—'} />
      </Box>

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2, alignItems: { md: 'center' } }}>
        <TextField placeholder="Bölüm ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }} sx={{ maxWidth: { md: 260 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Bölüm ara' } }} />
        <TextField select label="Blok" value={blockId} onChange={(e) => { setBlockId(e.target.value); resetPage() }} sx={{ minWidth: 160 }}>
          <MenuItem value="">Tümü</MenuItem>
          {(blocks.data ?? []).map((b) => <MenuItem key={b.id} value={b.id}>{b.name}</MenuItem>)}
        </TextField>
        <TextField select label="Sıralama" value={sort} onChange={(e) => { setSort(e.target.value as 'unit' | 'debt'); resetPage() }} sx={{ minWidth: 180 }}>
          <MenuItem value="unit">Blok / numara</MenuItem>
          <MenuItem value="debt">En çok borçlu önce</MenuItem>
        </TextField>
        <FormControlLabel control={<Switch checked={onlyDebtors} onChange={(e) => { setOnlyDebtors(e.target.checked); resetPage() }} />} label="Yalnızca borçlular" />
      </Stack>
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
        <DataGrid rows={q.data?.items ?? []} columns={columns} getRowId={(r) => r.unitId} loading={q.isLoading || q.isFetching}
          rowCount={q.data?.totalCount ?? 0} paginationMode="server" paginationModel={paging} onPaginationModelChange={setPaging}
          pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter disableColumnSorting autoHeight rowHeight={56}
          onRowClick={(p) => nav(`/cari/${p.id}`)}
          localeText={trTR.components.MuiDataGrid.defaultProps.localeText}
          slots={{ noRowsOverlay: () => <EmptyState icon={<WalletIcon />} title="Bölüm bulunamadı" text="Filtreleri değiştirin." /> }}
          sx={{ '& .MuiDataGrid-row': { cursor: 'pointer' }, '& .MuiDataGrid-row:hover': { bgcolor: '#F4F8FF' }, '& .MuiDataGrid-cell:focus': { outline: 'none' }, '& .fee': { color: 'warning.dark' } }} />
      </Box>
    </>
  )
}
