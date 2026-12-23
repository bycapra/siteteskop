import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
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
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { StatCard } from '../../shared/ui/StatCard'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDay, fmtMoney, unitTypeLabels } from '../../shared/i18n/tr'

export function BalanceText({ value }: { value: number }) {
  if (value === 0) return <Typography component="span" variant="inherit" color="textSecondary">—</Typography>
  return value > 0
    ? <Typography component="span" variant="inherit" sx={{ fontWeight: 700, color: 'error.main' }}>{fmtMoney(value)}</Typography>
    : <Typography component="span" variant="inherit" sx={{ fontWeight: 700, color: 'success.main' }}>Avans {fmtMoney(-value)}</Typography>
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
          <Typography variant="caption" color="textSecondary">{unitTypeLabels[p.row.unitType] ?? p.row.unitType} · {p.row.floor}. kat</Typography>
        </Stack>
      ) },
    { field: 'balance', headerName: 'Bakiye', width: 170, type: 'number', renderCell: (p) => <BalanceText value={p.row.balance} /> },
    { field: 'overduePrincipal', headerName: 'Vadesi geçmiş', width: 140, type: 'number', valueFormatter: (v: number) => (v ? fmtMoney(v) : '—') },
    { field: 'lateFeeDue', headerName: 'İşleyen tazminat', width: 145, type: 'number', valueFormatter: (v: number) => (v ? fmtMoney(v) : '—'),
      cellClassName: (p) => (Number(p.value) > 0 ? 'fee' : '') },
    { field: 'lastPaymentDate', headerName: 'Son ödeme', width: 120, valueFormatter: (v: string | null) => fmtDay(v) },
  ]

  const card = (r: UnitBalance): CardContent => ({
    title: `${r.blockName} / ${r.unitNumber}`,
    subtitle: `${unitTypeLabels[r.unitType] ?? r.unitType} · ${r.floor}. kat`,
    value: r.balance === 0 ? <Typography component="span" color="textSecondary">Borç yok</Typography> : <BalanceText value={r.balance} />,
    details: [
      ['Vadesi geçmiş', r.overduePrincipal > 0 && fmtMoney(r.overduePrincipal)],
      ['İşleyen tazminat', r.lateFeeDue > 0 && <Box component="span" sx={{ color: 'warning.dark' }}>{fmtMoney(r.lateFeeDue)}</Box>],
      ['Son ödeme', r.lastPaymentDate && fmtDay(r.lastPaymentDate)],
    ],
  })

  return (
    <>
      <PageHeader help="06-tahsilat-ve-daire-carileri#daire-carileri" title="Daire Carileri" subtitle={activeSite?.name} />

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', lg: 'repeat(4, 1fr)' }, mb: 3 }}>
        <StatCard label="Açık borç" icon={<WalletIcon />} loading={summary.isLoading}
          value={s ? fmtMoney(s.openPrincipal) : '—'} hint={s ? `${s.debtorCount} borçlu bölüm` : undefined} />
        <StatCard label="Vadesi geçmiş" icon={<WarningIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.overduePrincipal) : '—'}
          hint={s && s.lateFeeDue > 0 ? `+ ${fmtMoney(s.lateFeeDue)} işleyen tazminat` : undefined} />
        <StatCard label="Bu ay tahsilat" icon={<TrendingUpIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.collectedThisMonth) : '—'} />
        <StatCard label="Avans" icon={<SavingsIcon />} loading={summary.isLoading} value={s ? fmtMoney(s.advance) : '—'} />
      </Box>

      <FilterBar>
        <TextField className="search" placeholder="Bölüm ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Bölüm ara' } }} />
        <TextField select label="Blok" value={blockId} onChange={(e) => { setBlockId(e.target.value); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {(blocks.data ?? []).map((b) => <MenuItem key={b.id} value={b.id}>{b.name}</MenuItem>)}
        </TextField>
        <TextField select label="Sıralama" value={sort} onChange={(e) => { setSort(e.target.value as 'unit' | 'debt'); resetPage() }}>
          <MenuItem value="unit">Blok / numara</MenuItem>
          <MenuItem value="debt">En çok borçlu önce</MenuItem>
        </TextField>
        <FormControlLabel control={<Switch checked={onlyDebtors} onChange={(e) => { setOnlyDebtors(e.target.checked); resetPage() }} />} label="Yalnızca borçlular" />
      </FilterBar>
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      <DataList rows={q.data?.items ?? []} columns={columns} getRowId={(r) => r.unitId} loading={q.isLoading || q.isFetching}
        rowCount={q.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} disableColumnSorting
        onRowClick={(p) => nav(`/cari/${p.id}`)} onOpen={(r) => nav(`/cari/${r.unitId}`)} card={card}
        empty={<EmptyState icon={<WalletIcon />} title="Bölüm bulunamadı" text="Filtreleri değiştirin." />}
        sx={{ '& .MuiDataGrid-row': { cursor: 'pointer' }, '& .fee': { color: 'warning.dark' } }} />
    </>
  )
}
