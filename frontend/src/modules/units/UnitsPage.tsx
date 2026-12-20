import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridPaginationModel, type GridRowSelectionModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import { Alert, Badge, Box, Button, Card, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip } from '@mui/material'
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
import { PageHeader } from '../../shared/ui/PageHeader'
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

  const columns: GridColDef<Unit>[] = [
    { field: 'blockName', headerName: 'Blok', width: 130 },
    { field: 'number', headerName: 'No', width: 90, renderCell: (p) => <b>{p.value}</b> },
    { field: 'floor', headerName: 'Kat', width: 80, type: 'number', headerAlign: 'left', align: 'left' },
    { field: 'type', headerName: 'Tür', width: 120, renderCell: (p) => <Chip size="small" variant="outlined" color="primary" label={unitTypeLabels[p.value as UnitType]} /> },
    { field: 'roomCount', headerName: 'Oda', width: 90, valueFormatter: (v: string | null) => v ?? '—' },
    { field: 'grossArea', headerName: 'Brüt m²', width: 110, valueFormatter: (v: number | null) => (v == null ? '—' : fmtNumber(v, 2)) },
    { field: 'netArea', headerName: 'Net m²', width: 110, valueFormatter: (v: number | null) => (v == null ? '—' : fmtNumber(v, 2)) },
    { field: 'landShare', headerName: 'Arsa payı', width: 120, sortable: false,
      valueGetter: (_v, r) => (r.landShareNumerator && r.landShareDenominator ? `${r.landShareNumerator}/${r.landShareDenominator}` : '—') },
    { field: 'residents', headerName: 'Sakinler', flex: 1, minWidth: 200, sortable: false,
      valueGetter: (_v, r) => (residentsByUnit.get(r.id) ?? []).map((x) => x.fullName).join(', ') || '—' },
  ]
  columns.push({
    field: 'actions', headerName: '', width: canManage ? 150 : 70, sortable: false, filterable: false, disableColumnMenu: true,
    renderCell: (p) => {
      const count = residentsByUnit.get(p.row.id)?.length ?? 0
      return (
        <Stack direction="row" sx={{ alignItems: 'center' }}>
          {canManage && <>
            <Tooltip title="Düzenle"><IconButton size="small" aria-label={`${p.row.number} düzenle`} onClick={() => { setEditing(p.row); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
            <Tooltip title="Sil"><IconButton size="small" color="error" aria-label={`${p.row.number} sil`} onClick={() => setDeleting(p.row)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
          </>}
          <Tooltip title={count ? `${count} sakin — listeyi gör` : 'Sakinleri gör'}>
            <IconButton size="small" color="primary" aria-label={`${p.row.number} sakinlerini göster`} onClick={() => setResidentsOf({ kind: 'unit', unit: p.row })}>
              <Badge badgeContent={count} color="primary" max={9}><GroupsIcon fontSize="small" /></Badge>
            </IconButton>
          </Tooltip>
        </Stack>
      )
    },
  })

  const noBlocks = blocks.isSuccess && blocks.data.length === 0
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))

  return (
    <>
      <PageHeader help="03-bloklar-ve-bagimsiz-bolumler#bağımsız-bölümler" title="Bağımsız Bölümler" subtitle={activeSite?.name}
        actions={canManage && !noBlocks && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni birim</Button>} />

      {noBlocks ? (
        <Card><EmptyState icon={<MeetingRoomIcon />} title="Önce bir blok ekleyin" text="Bağımsız bölümler bir bloğa bağlıdır. “Bloklar” sayfasından blok oluşturabilirsiniz." /></Card>
      ) : (
        <>
          <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
            <TextField placeholder="No veya not ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }} sx={{ maxWidth: { md: 320 } }}
              slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Birim ara' } }} />
            <TextField select label="Blok" value={blockId} onChange={(e) => { setBlockId(e.target.value); resetPage() }} sx={{ maxWidth: { md: 200 } }}>
              <MenuItem value="">Tümü</MenuItem>
              {blocks.data?.map((b) => <MenuItem key={b.id} value={b.id}>{b.name}</MenuItem>)}
            </TextField>
            <TextField select label="Tür" value={type} onChange={(e) => { setType(e.target.value as UnitType | ''); resetPage() }} sx={{ maxWidth: { md: 200 } }}>
              <MenuItem value="">Tümü</MenuItem>
              {unitTypes.map((t) => <MenuItem key={t} value={t}>{unitTypeLabels[t]}</MenuItem>)}
            </TextField>
          </Stack>
          {units.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(units.error)}</Alert>}
          {del.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(del.error)}</Alert>}
          {canManage && <BulkBar count={selectedIds.length} noun="bağımsız bölüm" loading={bulk.isPending} error={bulk.error} onClear={clearSelection}
            confirmText={`${selectedIds.length} bağımsız bölüm ve bunlara bağlı sakin kayıtları silinecek. Bu işlem geri alınamaz.`}
            onConfirm={() => bulk.mutate(selectedIds)} />}
          <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
            <DataGrid checkboxSelection={canManage} rowSelectionModel={selection} onRowSelectionModelChange={setSelection} keepNonExistentRowsSelected
              rows={units.data?.items ?? []} columns={columns} loading={units.isLoading || units.isFetching}
              rowCount={units.data?.totalCount ?? 0} paginationMode="server" paginationModel={paging} onPaginationModelChange={setPaging}
              pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter autoHeight rowHeight={52}
              localeText={trTR.components.MuiDataGrid.defaultProps.localeText}
              slots={{ noRowsOverlay: () => <EmptyState icon={<MeetingRoomIcon />} title="Bağımsız bölüm bulunamadı" text="Filtreleri değiştirin veya yeni birim ekleyin." /> }}
              sx={{ '& .MuiDataGrid-row:hover': { bgcolor: '#F4F8FF' }, '& .MuiDataGrid-cell:focus': { outline: 'none' } }}
            />
          </Box>
        </>
      )}

      <UnitFormDialog open={formOpen} unit={editing} blocks={blocks.data ?? []} defaultBlockId={blockId} onClose={() => setFormOpen(false)} />
      <ResidentsDialog target={residentsOf} onClose={() => setResidentsOf(null)} />
      <ConfirmDialog open={!!deleting} title="Bağımsız bölümü sil" text={`${deleting?.blockName} / ${deleting?.number} silinecek.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
    </>
  )
}
