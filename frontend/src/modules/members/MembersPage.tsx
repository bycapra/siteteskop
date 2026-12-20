import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridRowSelectionModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import { Alert, Avatar, Box, Button, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import PersonRemoveIcon from '@mui/icons-material/PersonRemoveOutlined'
import SearchIcon from '@mui/icons-material/Search'
import GroupsIcon from '@mui/icons-material/GroupsOutlined'
import HomeWorkIcon from '@mui/icons-material/HomeWorkOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Member, Resident, SiteRole } from '../../shared/api/types'
import { useAuth } from '../../shared/auth/AuthContext'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { displayPhone } from '../../shared/ui/phone'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { useDebounced } from '../../shared/ui/useDebounced'
import { BulkBar, useBulkDelete } from '../../shared/ui/BulkBar'
import { ResidentsDialog, type ResidentsTarget } from '../units/ResidentsDialog'
import { fmtDate, residencyLabels, roleLabels, siteRoles } from '../../shared/i18n/tr'
import { MemberFormDialog } from './MemberFormDialog'

export function MembersPage() {
  const qc = useQueryClient()
  const { user } = useAuth()
  const { activeSite, canManage } = useSite()
  const siteId = activeSite?.id
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [role, setRole] = useState<SiteRole | ''>('')
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<Member | null>(null)
  const [removing, setRemoving] = useState<Member | null>(null)
  const [residentsOf, setResidentsOf] = useState<ResidentsTarget | null>(null)
  const [selection, setSelection] = useState<GridRowSelectionModel>({ type: 'include', ids: new Set() })
  const selectedIds = [...selection.ids].map(String)
  const clearSelection = () => setSelection({ type: 'include', ids: new Set() })
  const bulk = useBulkDelete({ url: '/api/members/bulk-delete', invalidate: ['members', 'residents'], onDone: clearSelection })

  const q = useQuery({
    queryKey: ['members', siteId, { debounced, role }],
    queryFn: async () => (await api.get<Member[]>('/api/members', { params: { search: debounced || undefined, role: role || undefined } })).data,
    enabled: !!siteId,
    placeholderData: (p) => p,
  })
  const activeResidents = useQuery({
    queryKey: ['residents', siteId, 'active'],
    queryFn: async () => (await api.get<Resident[]>('/api/residents')).data,
    enabled: !!siteId,
  })
  const unitsByUser = new Map<string, Resident[]>()
  activeResidents.data?.forEach((r) => unitsByUser.set(r.userId, [...(unitsByUser.get(r.userId) ?? []), r]))

  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/members/${id}`),
    onSuccess: () => { ['members', 'residents'].forEach((k) => void qc.invalidateQueries({ queryKey: [k] })); setRemoving(null) },
    onError: () => setRemoving(null),
  })

  const columns: GridColDef<Member>[] = [
    { field: 'fullName', headerName: 'Ad soyad', flex: 1, minWidth: 160,
      renderCell: (p) => (
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', height: '100%' }}>
          <Avatar sx={{ width: 32, height: 32, fontSize: 13, bgcolor: '#DBEAFE', color: 'primary.dark', fontWeight: 700 }}>{p.value?.[0]?.toUpperCase()}</Avatar>
          <Typography sx={{ fontWeight: 600 }}>{p.value}</Typography>
        </Stack>
      ) },
    { field: 'email', headerName: 'E-posta', flex: 1, minWidth: 170 },
    { field: 'phoneNumber', headerName: 'Telefon', width: 140, valueFormatter: (v: string | null) => displayPhone(v) },
    { field: 'role', headerName: 'Rol', width: 120, renderCell: (p) => <Chip size="small" color="primary" variant="outlined" label={roleLabels[p.value as SiteRole]} /> },
    { field: 'units', headerName: 'Bağımsız bölüm', flex: 1, minWidth: 150, sortable: false,
      valueGetter: (_v, m) => (unitsByUser.get(m.userId) ?? []).map((r) => `${r.blockName} / ${r.unitNumber} (${residencyLabels[r.type]})`).join(', ') || '—' },
    { field: 'isActive', headerName: 'Durum', width: 90, renderCell: (p) => <Chip size="small" color={p.value ? 'success' : 'default'} label={p.value ? 'Aktif' : 'Pasif'} /> },
    { field: 'createdAt', headerName: 'Eklenme', width: 110, valueFormatter: (v: string) => fmtDate(v) },
  ]
  if (canManage)
    columns.push({
      field: 'actions', headerName: '', width: 130, sortable: false, disableColumnMenu: true,
      renderCell: (p) => (
        <Stack direction="row">
          <Tooltip title="Bağımsız bölümlere bağla"><IconButton size="small" aria-label={`${p.row.fullName} bağımsız bölümleri`} onClick={() => setResidentsOf({ kind: 'member', member: p.row })}><HomeWorkIcon fontSize="small" /></IconButton></Tooltip>
          {p.row.userId !== user?.id && <>
          <Tooltip title="Rolü değiştir"><IconButton size="small" aria-label={`${p.row.fullName} rolünü değiştir`} onClick={() => { setEditing(p.row); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
          <Tooltip title="Siteden çıkar"><IconButton size="small" color="error" aria-label={`${p.row.fullName} siteden çıkar`} onClick={() => setRemoving(p.row)}><PersonRemoveIcon fontSize="small" /></IconButton></Tooltip>
          </>}
        </Stack>
      ),
    })

  return (
    <>
      <PageHeader help="04-sakinler-ve-uyeler" title="Sakinler & Üyeler" subtitle={activeSite?.name}
        actions={canManage && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Üye ekle</Button>} />
      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField placeholder="Ad veya e-posta ara…" value={search} onChange={(e) => setSearch(e.target.value)} sx={{ maxWidth: { md: 320 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Üye ara' } }} />
        <TextField select label="Rol" value={role} onChange={(e) => setRole(e.target.value as SiteRole | '')} sx={{ maxWidth: { md: 220 } }}>
          <MenuItem value="">Tümü</MenuItem>
          {siteRoles.map((r) => <MenuItem key={r} value={r}>{roleLabels[r]}</MenuItem>)}
        </TextField>
      </Stack>
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      {del.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(del.error)}</Alert>}
      {canManage && <BulkBar count={selectedIds.length} noun="üye" confirmLabel="Siteden çıkar" loading={bulk.isPending} error={bulk.error} onClear={clearSelection}
        confirmText={`${selectedIds.length} üye bu siteden çıkarılacak. Güncel sakinlik kayıtları bugünün tarihiyle kapatılır (geçmiş korunur). Kullanıcı hesapları silinmez.`} onConfirm={() => bulk.mutate(selectedIds)} />}
      <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
        <DataGrid checkboxSelection={canManage} rowSelectionModel={selection} onRowSelectionModelChange={setSelection}
          isRowSelectable={(p) => p.row.userId !== user?.id} rows={q.data ?? []} getRowId={(r) => r.membershipId} columns={columns} loading={q.isLoading} autoHeight rowHeight={56}
          disableRowSelectionOnClick disableColumnFilter pageSizeOptions={[25, 50, 100]} initialState={{ pagination: { paginationModel: { pageSize: 25 } } }}
          localeText={trTR.components.MuiDataGrid.defaultProps.localeText}
          slots={{ noRowsOverlay: () => <EmptyState icon={<GroupsIcon />} title="Üye bulunamadı" /> }}
          sx={{ '& .MuiDataGrid-row:hover': { bgcolor: '#F4F8FF' }, '& .MuiDataGrid-cell:focus': { outline: 'none' } }} />
      </Box>
      <ResidentsDialog target={residentsOf} onClose={() => setResidentsOf(null)} />
      <MemberFormDialog open={formOpen} member={editing} onClose={() => setFormOpen(false)} />
      <ConfirmDialog open={!!removing} title="Üyeyi çıkar" confirmLabel="Çıkar" loading={del.isPending}
        text={`${removing?.fullName} bu siteden çıkarılacak.${removing && unitsByUser.has(removing.userId) ? ' Oturduğu bölümlerdeki sakinlik kaydı bugünün tarihiyle kapatılır (geçmiş korunur).' : ''} Kullanıcı hesabı silinmez.`}
        onConfirm={() => removing && del.mutate(removing.membershipId)} onClose={() => setRemoving(null)} />
    </>
  )
}
