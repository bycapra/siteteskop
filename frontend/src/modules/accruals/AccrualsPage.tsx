import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Box, Button, Card, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import SearchIcon from '@mui/icons-material/Search'
import VisibilityIcon from '@mui/icons-material/VisibilityOutlined'
import ReceiptLongIcon from '@mui/icons-material/ReceiptLongOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Accrual, AccrualKind, AccrualStatus, PagedResult, Unit } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { accrualKindLabels, accrualKinds, accrualStatusLabels, fmtDay, fmtMoney, fmtPeriod, methodLabels } from '../../shared/i18n/tr'
import { AccrualFormDialog } from './AccrualFormDialog'
import { AccrualDetailDialog } from './AccrualDetailDialog'
import { AccrualStatusChip } from './AccrualStatusChip'

const statuses: AccrualStatus[] = ['Active', 'Reversed', 'Reversal']
const thisYear = new Date().getFullYear()

export function AccrualsPage() {
  const { activeSite } = useSite()
  const siteId = activeSite?.id
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [kind, setKind] = useState<AccrualKind | ''>('')
  const [year, setYear] = useState<number | ''>('')
  const [status, setStatus] = useState<AccrualStatus | ''>('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [detailId, setDetailId] = useState<string | null>(null)
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  const q = useQuery({
    queryKey: ['accruals', siteId, { debounced, kind, year, status, ...paging }],
    queryFn: async () => (await api.get<PagedResult<Accrual>>('/api/accruals', {
      params: { search: debounced || undefined, kind: kind || undefined, year: year || undefined, status: status || undefined, page: paging.page + 1, pageSize: paging.pageSize },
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

  const columns: GridColDef<Accrual>[] = [
    { field: 'title', headerName: 'Başlık', flex: 1.4, minWidth: 200,
      renderCell: (p) => (
        <Stack sx={{ justifyContent: 'center', height: '100%', opacity: p.row.status === 'Active' ? 1 : 0.7 }}>
          <Typography sx={{ fontWeight: 600 }} noWrap>{p.row.title}</Typography>
          {p.row.reversalReason && <Typography variant="caption" color="textSecondary" noWrap>Gerekçe: {p.row.reversalReason}</Typography>}
        </Stack>
      ) },
    { field: 'kind', headerName: 'Tür', width: 105, renderCell: (p) => <Chip size="small" variant="outlined" color="primary" label={accrualKindLabels[p.value as AccrualKind]} /> },
    { field: 'period', headerName: 'Dönem', width: 125, sortable: false, valueGetter: (_v, r) => fmtPeriod(r.periodYear, r.periodMonth) },
    { field: 'dueDate', headerName: 'Son ödeme', width: 120, valueFormatter: (v: string) => fmtDay(v) },
    { field: 'method', headerName: 'Dağıtım', width: 105, valueFormatter: (v: Accrual['method']) => methodLabels[v] },
    { field: 'unitCount', headerName: 'Bölüm', width: 80, type: 'number' },
    { field: 'totalAmount', headerName: 'Toplam', width: 140, type: 'number', valueFormatter: (v: number) => fmtMoney(v),
      cellClassName: (p) => (Number(p.value) < 0 ? 'negative' : '') },
    { field: 'status', headerName: 'Durum', width: 125, renderCell: (p) => <AccrualStatusChip status={p.value as AccrualStatus} /> },
    { field: 'actions', headerName: '', width: 60, sortable: false, disableColumnMenu: true,
      renderCell: (p) => <Tooltip title="Detay"><IconButton size="small" aria-label={`${p.row.title} detayı`} onClick={() => setDetailId(p.row.id)}><VisibilityIcon fontSize="small" /></IconButton></Tooltip> },
  ]

  const card = (r: Accrual): CardContent => ({
    title: r.title,
    subtitle: r.reversalReason && `Gerekçe: ${r.reversalReason}`,
    value: <Box component="span" sx={{ color: r.totalAmount < 0 ? 'warning.dark' : undefined }}>{fmtMoney(r.totalAmount)}</Box>,
    details: [
      ['Son ödeme', fmtDay(r.dueDate)],
      ['Dönem', r.periodYear && fmtPeriod(r.periodYear, r.periodMonth)],
      ['Dağıtım', `${methodLabels[r.method]} · ${r.unitCount} bölüm`],
    ],
    chips: <>
      <Chip size="small" variant="outlined" color="primary" label={accrualKindLabels[r.kind]} />
      {r.status !== 'Active' && <AccrualStatusChip status={r.status} />}
    </>,
    muted: r.status !== 'Active',
  })

  return (
    <>
      <PageHeader help="05-aidat-ve-tahakkuk" title="Aidat & Tahakkuk" subtitle={activeSite?.name}
        actions={!noUnits && <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni tahakkuk</Button>} />

      {noUnits ? (
        <Card><EmptyState icon={<ReceiptLongIcon />} title="Önce bağımsız bölüm ekleyin" text="Tahakkuklar bağımsız bölümlere yazılır. “Bloklar” veya “Bağımsız Bölümler” sayfasından bölüm oluşturabilirsiniz." /></Card>
      ) : (
        <>
          <FilterBar>
            <TextField className="search" placeholder="Başlık ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Tahakkuk ara' } }} />
            <TextField select label="Tür" value={kind} onChange={(e) => { setKind(e.target.value as AccrualKind | ''); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {accrualKinds.map((k) => <MenuItem key={k} value={k}>{accrualKindLabels[k]}</MenuItem>)}
            </TextField>
            <TextField select label="Yıl" value={year} onChange={(e) => { setYear(e.target.value === '' ? '' : Number(e.target.value)); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {Array.from({ length: 6 }, (_, i) => thisYear + 1 - i).map((y) => <MenuItem key={y} value={y}>{y}</MenuItem>)}
            </TextField>
            <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as AccrualStatus | ''); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {statuses.map((s) => <MenuItem key={s} value={s}>{accrualStatusLabels[s]}</MenuItem>)}
            </TextField>
          </FilterBar>
          {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
          <DataList rows={q.data?.items ?? []} columns={columns} loading={q.isLoading || q.isFetching}
            rowCount={q.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} disableColumnSorting
            onRowDoubleClick={(p) => setDetailId(String(p.id))} onOpen={(r) => setDetailId(r.id)} card={card}
            empty={<EmptyState icon={<ReceiptLongIcon />} title="Tahakkuk bulunamadı" text="Filtreleri değiştirin veya yeni tahakkuk oluşturun." />}
            sx={{ '& .negative': { color: 'warning.dark' } }} />
        </>
      )}

      <AccrualFormDialog open={formOpen} onClose={() => setFormOpen(false)} />
      <AccrualDetailDialog id={detailId} onClose={() => setDetailId(null)} onOpen={setDetailId} />
    </>
  )
}
