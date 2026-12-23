import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel, type GridRowSelectionModel } from '@mui/x-data-grid'
import { Alert, Badge, Button, Card, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import SearchIcon from '@mui/icons-material/Search'
import GroupsIcon from '@mui/icons-material/GroupsOutlined'
import MeetingRoomIcon from '@mui/icons-material/MeetingRoomOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Block, PagedResult, Resident, Unit, UnitType } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { fmtNumber, unitTypeLabels, unitTypes } from '../../shared/i18n/tr'
import { UnitFormDialog } from './UnitFormDialog'
import { useDebounced } from '../../shared/ui/useDebounced'
import { BulkBar, useBulkDelete } from '../../shared/ui/BulkBar'
import { ResidentsDialog, type ResidentsTarget } from './ResidentsDialog'

export function UnitsPage() {
  const qc = useQueryClient()
  const { activeSite, canManage } = useSite()
  const siteId = activeSite?.id
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [blockId, setBlockId] = useState('')
  const [type, setType] = useState<UnitType | ''>('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<Unit | null>(null)
  const [deleting, setDeleting] = useState<Unit | null>(null)
  const [residentsOf, setResidentsOf] = useState<ResidentsTarget | null>(null)
  const [selection, setSelection] = useState<GridRowSelectionModel>({ type: 'include', ids: new Set() })
  const selectedIds = [...selection.ids].map(String)
  const clearSelection = () => setSelection({ type: 'include', ids: new Set() })
  const bulk = useBulkDelete({ url: '/api/units/bulk-delete', invalidate: ['units', 'blocks', 'residents'], onDone: clearSelection })

  const blocks = useQuery({
    queryKey: ['blocks', siteId],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: !!siteId,
  })
  const units = useQuery({
    queryKey: ['units', siteId, { debounced, blockId, type, ...paging }],
    queryFn: async () => (await api.get<PagedResult<Unit>>('/api/units', {
      params: { search: debounced || undefined, blockId: blockId || undefined, type: type || undefined, page: paging.page + 1, pageSize: paging.pageSize },
    })).data,
    enabled: !!siteId,
    placeholderData: (prev) => prev,
  })
  const activeResidents = useQuery({
    queryKey: ['residents', siteId, 'active'],
    queryFn: async () => (await api.get<Resident[]>('/api/residents')).data,
    enabled: !!siteId,
  })
  const residentsByUnit = new Map<string, Resident[]>()
  activeResidents.data?.forEach((r) => residentsByUnit.set(r.unitId, [...(residentsByUnit.get(r.unitId) ?? []), r]))

  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/units/${id}`),
    onSuccess: () => { ['units', 'blocks', 'residents'].forEach((k) => void qc.invalidateQueries({ queryKey: [k] })); setDeleting(null) },
  })

  const landShare = (r: Unit) => (r.landShareNumerator && r.landShareDenominator ? `${r.landShareNumerator}/${r.landShareDenominator}` : null)
  const residentNames = (r: Unit) => (residentsByUnit.get(r.id) ?? []).map((x) => x.fullName).join(', ')
  const actions = (r: Unit) => {
    const count = residentsByUnit.get(r.id)?.length ?? 0
    return (
      <Stack direction="row" sx={{ alignItems: 'center' }}>
        {canManage && <>
          <Tooltip title="Düzenle"><IconButton size="small" aria-label={`${r.number} düzenle`} onClick={() => { setEditing(r); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
          <Tooltip title="Sil"><IconButton size="small" color="error" aria-label={`${r.number} sil`} onClick={() => setDeleting(r)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
        </>}
        <Tooltip title={count ? `${count} sakin — listeyi gör` : 'Sakinleri gör'}>
          <IconButton size="small" color="primary" aria-label={`${r.number} sakinlerini göster`} onClick={() => setResidentsOf({ kind: 'unit', unit: r })}>
            <Badge badgeContent={count} color="primary" max={9}><GroupsIcon fontSize="small" /></Badge>
          </IconButton>
        </Tooltip>
      </Stack>
    )
  }

  const columns: GridColDef<Unit>[] = [
    { field: 'blockName', headerName: 'Blok', width: 130 },
    { field: 'number', headerName: 'No', width: 90, renderCell: (p) => <b>{p.value}</b> },
    { field: 'floor', headerName: 'Kat', width: 80, type: 'number', headerAlign: 'left', align: 'left' },
    { field: 'type', headerName: 'Tür', width: 120, renderCell: (p) => <Chip size="small" variant="outlined" color="primary" label={unitTypeLabels[p.value as UnitType]} /> },
    { field: 'roomCount', headerName: 'Oda', width: 90, valueFormatter: (v: string | null) => v ?? '—' },
    { field: 'grossArea', headerName: 'Brüt m²', width: 110, valueFormatter: (v: number | null) => (v == null ? '—' : fmtNumber(v, 2)) },
    { field: 'netArea', headerName: 'Net m²', width: 110, valueFormatter: (v: number | null) => (v == null ? '—' : fmtNumber(v, 2)) },
    { field: 'landShare', headerName: 'Arsa payı', width: 120, sortable: false,
      valueGetter: (_v, r) => landShare(r) ?? '—' },
    { field: 'residents', headerName: 'Sakinler', flex: 1, minWidth: 200, sortable: false,
      valueGetter: (_v, r) => residentNames(r) || '—' },
  ]
  columns.push({
    field: 'actions', headerName: '', width: canManage ? 150 : 70, sortable: false, filterable: false, disableColumnMenu: true,
    renderCell: (p) => actions(p.row),
  })

  const noBlocks = blocks.isSuccess && blocks.data.length === 0
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  const card = (r: Unit): CardContent => ({
    title: `${r.blockName} / ${r.number}`,
    subtitle: [unitTypeLabels[r.type], `${r.floor}. kat`, r.roomCount].filter(Boolean).join(' · '),
    details: [
      ['Brüt / net m²', (r.grossArea != null || r.netArea != null) && [r.grossArea, r.netArea].map((v) => (v == null ? '—' : fmtNumber(v, 2))).join(' / ')],
      ['Arsa payı', landShare(r)],
      ['Sakinler', residentNames(r), 'wide'],
    ],
    actions: actions(r),
  })

  return (
    <>
      <PageHeader help="03-bloklar-ve-bagimsiz-bolumler#bağımsız-bölümler" title="Bağımsız Bölümler" subtitle={activeSite?.name}
        actions={canManage && !noBlocks && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni birim</Button>} />

      {noBlocks ? (
        <Card><EmptyState icon={<MeetingRoomIcon />} title="Önce bir blok ekleyin" text="Bağımsız bölümler bir bloğa bağlıdır. “Bloklar” sayfasından blok oluşturabilirsiniz." /></Card>
      ) : (
        <>
          <FilterBar>
            <TextField className="search" placeholder="No veya not ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Birim ara' } }} />
            <TextField select label="Blok" value={blockId} onChange={(e) => { setBlockId(e.target.value); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {blocks.data?.map((b) => <MenuItem key={b.id} value={b.id}>{b.name}</MenuItem>)}
            </TextField>
            <TextField select label="Tür" value={type} onChange={(e) => { setType(e.target.value as UnitType | ''); resetPage() }}>
              <MenuItem value="">Tümü</MenuItem>
              {unitTypes.map((t) => <MenuItem key={t} value={t}>{unitTypeLabels[t]}</MenuItem>)}
            </TextField>
          </FilterBar>
          {units.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(units.error)}</Alert>}
          {del.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(del.error)}</Alert>}
          {canManage && <BulkBar count={selectedIds.length} noun="bağımsız bölüm" loading={bulk.isPending} error={bulk.error} onClear={clearSelection}
            confirmText={`${selectedIds.length} bağımsız bölüm ve bunlara bağlı sakin kayıtları silinecek. Bu işlem geri alınamaz.`}
            onConfirm={() => bulk.mutate(selectedIds)} />}
          <DataList rows={units.data?.items ?? []} columns={columns} loading={units.isLoading || units.isFetching} rowHeight={52}
            rowCount={units.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} keepNonExistentRowsSelected
            selection={canManage ? { model: selection, onChange: setSelection } : undefined} card={card}
            empty={<EmptyState icon={<MeetingRoomIcon />} title="Bağımsız bölüm bulunamadı" text="Filtreleri değiştirin veya yeni birim ekleyin." />} />
        </>
      )}

      <UnitFormDialog open={formOpen} unit={editing} blocks={blocks.data ?? []} defaultBlockId={blockId} onClose={() => setFormOpen(false)} />
      <ResidentsDialog target={residentsOf} onClose={() => setResidentsOf(null)} />
      <ConfirmDialog open={!!deleting} title="Bağımsız bölümü sil" text={`${deleting?.blockName} / ${deleting?.number} silinecek.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
    </>
  )
}
