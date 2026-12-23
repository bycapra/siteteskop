import { useState } from 'react'
import { useSearchParams } from 'react-router-dom'
import { useQuery } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Box, Button, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined'
import CategoryIcon from '@mui/icons-material/CategoryOutlined'
import TrendingUpIcon from '@mui/icons-material/TrendingUpOutlined'
import TrendingDownIcon from '@mui/icons-material/TrendingDownOutlined'
import BalanceIcon from '@mui/icons-material/BalanceOutlined'
import ReceiptIcon from '@mui/icons-material/ReceiptLongOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { CashEntry, CashEntryKind, CashEntryPage, CashEntryStatus } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { StatCard } from '../../shared/ui/StatCard'
import { useDebounced } from '../../shared/ui/useDebounced'
import { cashEntryKindLabels, cashEntryStatusLabels, fmtDay, fmtMoney } from '../../shared/i18n/tr'
import { CashEntryFormDialog } from './CashEntryFormDialog'
import { CashEntryDetailDialog, CashEntryStatusChip } from './CashEntryDetailDialog'
import { CategoriesDialog } from './CategoriesDialog'
import { useCashAccounts, useCashCategories } from './queries'

const statuses: CashEntryStatus[] = ['Active', 'Reversed', 'Reversal']

/** Giderler ve aidat dışı gelirler; filtrelere göre toplamlar. */
export function CashEntriesPage() {
  const { activeSite } = useSite()
  const siteId = activeSite?.id
  const [params] = useSearchParams()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [kind, setKind] = useState<CashEntryKind | ''>('')
  const [accountId, setAccountId] = useState(params.get('hesap') ?? '')
  const [categoryId, setCategoryId] = useState('')
  const [status, setStatus] = useState<CashEntryStatus | ''>('')
  const [from, setFrom] = useState('')
  const [to, setTo] = useState('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formKind, setFormKind] = useState<CashEntryKind | null>(null)
  const [detailId, setDetailId] = useState<string | null>(null)
  const [categoriesOpen, setCategoriesOpen] = useState(false)
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  const accounts = useCashAccounts()
  const categories = useCashCategories(kind || undefined)
  const q = useQuery({
    queryKey: ['cash', siteId, 'entries', { debounced, kind, accountId, categoryId, status, from, to, ...paging }],
    queryFn: async () => (await api.get<CashEntryPage>('/api/cash-entries', {
      params: {
        search: debounced || undefined, kind: kind || undefined, accountId: accountId || undefined, categoryId: categoryId || undefined,
        status: status || undefined, from: from || undefined, to: to || undefined, page: paging.page + 1, pageSize: paging.pageSize,
      },
    })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })
  const t = q.data?.totals

  const signedAmount = (r: CashEntry) => {
    const signed = r.kind === 'Expense' ? -r.amount : r.amount
    return <Typography component="span" sx={{ fontWeight: 600, color: signed < 0 ? 'error.main' : 'success.main' }}>{fmtMoney(signed)}</Typography>
  }

  const columns: GridColDef<CashEntry>[] = [
    { field: 'date', headerName: 'Tarih', width: 115, valueFormatter: (v: string) => fmtDay(v) },
    { field: 'description', headerName: 'Açıklama', flex: 1.4, minWidth: 200,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%', opacity: p.row.status === 'Active' ? 1 : 0.7 }}>
          <Typography sx={{ fontWeight: 600 }} noWrap>{p.row.description}</Typography>
          {(p.row.counterparty || p.row.reversalReason) && (
            <Typography variant="caption" color="textSecondary" noWrap>{p.row.reversalReason ? `Gerekçe: ${p.row.reversalReason}` : p.row.counterparty}</Typography>
          )}
        </Stack>
      ) },
    { field: 'categoryName', headerName: 'Kategori', width: 150 },
    { field: 'accountName', headerName: 'Hesap', width: 140 },
    { field: 'amount', headerName: 'Tutar', width: 140, type: 'number',
      renderCell: (p) => signedAmount(p.row) },
    { field: 'status', headerName: 'Durum', width: 125, renderCell: (p) => <CashEntryStatusChip status={p.value as CashEntryStatus} /> },
    { field: 'actions', headerName: '', width: 60, sortable: false, disableColumnMenu: true,
      renderCell: (p) => <Tooltip title="Detay"><IconButton size="small" aria-label="Kayıt detayı" onClick={() => setDetailId(p.row.id)}><VisibilityIcon fontSize="small" /></IconButton></Tooltip> },
  ]

  const card = (r: CashEntry): CardContent => ({
    title: r.description,
    subtitle: r.reversalReason ? `Gerekçe: ${r.reversalReason}` : r.counterparty,
    value: signedAmount(r),
    details: [['Tarih', fmtDay(r.date)], ['Hesap', r.accountName], ['Kategori', r.categoryName]],
    chips: r.status !== 'Active' && <CashEntryStatusChip status={r.status} />,
    muted: r.status !== 'Active',
  })

  return (
    <>
      <PageHeader help="07-kasa-banka-gelir-gider#gelir--gider" title="Gelir & Gider" subtitle={activeSite?.name}
        actions={
          <Stack direction="row" spacing={1} sx={{ flexWrap: 'wrap' }}>
            <Button startIcon={<CategoryIcon />} onClick={() => setCategoriesOpen(true)}>Kategoriler</Button>
            <Button variant="outlined" startIcon={<AddIcon />} onClick={() => setFormKind('Income')}>Gelir</Button>
            <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormKind('Expense')}>Gider</Button>
          </Stack>
        } />

      <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr 1fr', sm: 'repeat(3, 1fr)' }, mb: 3, '& > :last-child': { gridColumn: { xs: '1 / -1', sm: 'auto' } } }}>
        <StatCard label="Gelir (aidat dışı)" icon={<TrendingUpIcon />} loading={q.isLoading} value={t ? fmtMoney(t.income) : '—'} />
        <StatCard label="Gider" icon={<TrendingDownIcon />} loading={q.isLoading} value={t ? fmtMoney(t.expense) : '—'} />
        <StatCard label="Net" icon={<BalanceIcon />} loading={q.isLoading} value={t ? fmtMoney(t.net) : '—'} hint="Filtrelere göre; tahsilatlar hariç" />
      </Box>

      <FilterBar>
        <TextField className="search" placeholder="Açıklama, tedarikçi, belge no…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Kayıt ara' } }} />
        <TextField select label="Tür" value={kind} onChange={(e) => { setKind(e.target.value as CashEntryKind | ''); setCategoryId(''); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {(['Expense', 'Income'] as const).map((k) => <MenuItem key={k} value={k}>{cashEntryKindLabels[k]}</MenuItem>)}
        </TextField>
        <TextField select label="Hesap" value={accountId} onChange={(e) => { setAccountId(e.target.value); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {(accounts.data ?? []).map((a) => <MenuItem key={a.id} value={a.id}>{a.name}</MenuItem>)}
        </TextField>
        <TextField select label="Kategori" value={categoryId} onChange={(e) => { setCategoryId(e.target.value); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {(categories.data ?? []).map((c) => <MenuItem key={c.id} value={c.id}>{kind ? c.name : `${c.name} (${cashEntryKindLabels[c.kind].toLowerCase()})`}</MenuItem>)}
        </TextField>
        <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as CashEntryStatus | ''); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {statuses.map((s) => <MenuItem key={s} value={s}>{cashEntryStatusLabels[s]}</MenuItem>)}
        </TextField>
        <TextField type="date" label="Başlangıç" value={from} onChange={(e) => { setFrom(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} />
        <TextField type="date" label="Bitiş" value={to} onChange={(e) => { setTo(e.target.value); resetPage() }} slotProps={{ inputLabel: { shrink: true } }} />
      </FilterBar>
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      <DataList rows={q.data?.items ?? []} columns={columns} loading={q.isLoading || q.isFetching}
        rowCount={q.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} disableColumnSorting
        onRowDoubleClick={(p) => setDetailId(String(p.id))} onOpen={(r) => setDetailId(r.id)} card={card}
        empty={<EmptyState icon={<ReceiptIcon />} title="Kayıt bulunamadı" text="Filtreleri değiştirin veya yeni gider/gelir kaydedin." />} />

      <CashEntryFormDialog open={!!formKind} initialKind={formKind ?? 'Expense'} onClose={() => setFormKind(null)} onCreated={(e) => setDetailId(e.id)} />
      <CashEntryDetailDialog id={detailId} onClose={() => setDetailId(null)} onOpen={setDetailId} />
      <CategoriesDialog open={categoriesOpen} onClose={() => setCategoriesOpen(false)} />
    </>
  )
}
