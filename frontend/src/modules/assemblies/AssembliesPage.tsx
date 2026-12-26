import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Box, Button, MenuItem, TextField, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import AssemblyIcon from '@mui/icons-material/GavelOutlined'
import { getErrorMessage } from '../../shared/api/errors'
import type { AssemblyListItem, AssemblyStatus } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { assemblyKindLabels, assemblyStatusLabels, assemblyStatuses, fmtDateTime } from '../../shared/i18n/tr'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { AssemblyFormDialog } from './AssemblyFormDialog'
import { AssemblyStatusChip } from './AssemblyChips'
import { useAssemblies } from './queries'

export function AssembliesPage() {
  // Site değişince filtre ve sayfa sıfırlansın.
  const { activeSite } = useSite()
  return <Assemblies key={activeSite?.id} />
}

const when = (row: AssemblyListItem) => `${fmtDateTime(row.meetingAt)}${row.round === 2 ? ' (ikinci toplantı)' : ''}`

function Assemblies() {
  const navigate = useNavigate()
  const { activeSite, canManage, isFinance } = useSite()
  const [status, setStatus] = useState<AssemblyStatus | ''>('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const assemblies = useAssemblies({ status, ...paging })
  const open = (row: AssemblyListItem) => navigate(`/genel-kurul/${row.id}`)

  const card = (row: AssemblyListItem): CardContent => ({
    title: row.title,
    chips: <AssemblyStatusChip status={row.status} />,
    details: [['Tür', assemblyKindLabels[row.kind]], ['Gündem', `${row.agendaCount} madde`], ['Tarih', when(row)], ['Yer', row.location, 'wide']],
    muted: row.status === 'Cancelled',
  })
  const columns: GridColDef<AssemblyListItem>[] = [
    { field: 'title', headerName: 'Toplantı', flex: 1, minWidth: 240, sortable: false, renderCell: ({ row }) => (
      <Box sx={{ minWidth: 0, whiteSpace: 'normal', overflowWrap: 'anywhere', lineHeight: 1.35 }}>
        <Typography variant="body2" sx={{ fontWeight: 600 }}>{row.title}</Typography>
      </Box>
    ) },
    { field: 'status', headerName: 'Durum', width: 150, sortable: false, renderCell: ({ row }) => <AssemblyStatusChip status={row.status} /> },
    { field: 'kind', headerName: 'Tür', width: 120, sortable: false, valueFormatter: (v: AssemblyListItem['kind']) => assemblyKindLabels[v] },
    { field: 'meetingAt', headerName: 'Tarih', width: 250, sortable: false, renderCell: ({ row }) => when(row) },
    { field: 'location', headerName: 'Yer', flex: 0.6, minWidth: 160, sortable: false },
    { field: 'agendaCount', headerName: 'Gündem', width: 110, sortable: false, valueFormatter: (v: number) => `${v} madde` },
  ]
  const empty = (
    <EmptyState icon={<AssemblyIcon />} title={status ? 'Toplantı bulunamadı' : 'Henüz genel kurul yok'}
      text={status ? 'Durum filtresini değiştirin.' : canManage ? '“Yeni toplantı” ile ilk genel kurulu hazırlayın.'
        : 'Malikler çağrısı yapılan toplantıları, bütün üyeler tamamlanan toplantıların kararlarını burada görür.'} />
  )

  return (
    <>
      <PageHeader help="16-genel-kurul" title="Genel Kurul" subtitle={activeSite?.name} actions={canManage &&
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni toplantı</Button>} />
      <FilterBar>
        <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as AssemblyStatus | ''); setPaging((p) => ({ ...p, page: 0 })) }}>
          <MenuItem value="">Tümü</MenuItem>
          {assemblyStatuses.filter((s) => isFinance || s !== 'Draft').map((s) => <MenuItem key={s} value={s}>{assemblyStatusLabels[s]}</MenuItem>)}
        </TextField>
      </FilterBar>
      {assemblies.error && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(assemblies.error)}</Alert>}
      <DataList rows={assemblies.data?.items ?? []} columns={columns} loading={assemblies.isLoading || assemblies.isFetching}
        rowCount={assemblies.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} getRowHeight={() => 'auto'}
        card={card} onOpen={open} onRowClick={({ row }) => open(row)} empty={assemblies.isError ? null : empty}
        sx={{ '--DataGrid-overlayHeight': '300px', '& .MuiDataGrid-row': { cursor: 'pointer' }, '& .MuiDataGrid-cell': { display: 'flex', alignItems: 'center', py: 1.25 } }} />
      {formOpen && <AssemblyFormDialog assembly={null} onClose={() => setFormOpen(false)} onSaved={(id) => navigate(`/genel-kurul/${id}`)} />}
    </>
  )
}
