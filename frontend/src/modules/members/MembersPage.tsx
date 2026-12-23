import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel, type GridRowSelectionModel } from '@mui/x-data-grid'
import { Alert, Box, Button, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip } from '@mui/material'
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
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { displayPhone } from '../../shared/ui/phone'
import { DataList, type CardContent } from '../../shared/ui/DataList'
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
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<Member | null>(null)
  const [removing, setRemoving] = useState<Member | null>(null)
  const [residentsOf, setResidentsOf] = useState<ResidentsTarget | null>(null)
  const [selection, setSelection] = useState<GridRowSelectionModel>({ type: 'include', ids: new Set() })
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))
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

  const unitsText = (m: Member) => (unitsByUser.get(m.userId) ?? []).map((r) => `${r.blockName} / ${r.unitNumber} (${residencyLabels[r.type]})`).join(', ')
  const roleChip = (m: Member) => <Chip size="small" color="primary" variant="outlined" label={roleLabels[m.role]} />
  const activeChip = (m: Member) => <Chip size="small" color={m.isActive ? 'success' : 'default'} label={m.isActive ? 'Aktif' : 'Pasif'} />
  const actions = (r: Member) => (
    <Stack direction="row" sx={{ alignItems: 'center', height: '100%' }}>
      <Tooltip title="Bağımsız bölümlere bağla"><IconButton size="small" aria-label={`${r.fullName} bağımsız bölümleri`} onClick={() => setResidentsOf({ kind: 'member', member: r })}><HomeWorkIcon fontSize="small" /></IconButton></Tooltip>
      {r.userId !== user?.id && <>
      <Tooltip title="Rolü değiştir"><IconButton size="small" aria-label={`${r.fullName} rolünü değiştir`} onClick={() => { setEditing(r); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
      <Tooltip title="Siteden çıkar"><IconButton size="small" color="error" aria-label={`${r.fullName} siteden çıkar`} onClick={() => setRemoving(r)}><PersonRemoveIcon fontSize="small" /></IconButton></Tooltip>
      </>}
    </Stack>
  )

  const columns: GridColDef<Member>[] = [
    { field: 'fullName', headerName: 'Ad soyad', flex: 1, minWidth: 170,
      renderCell: (p) => <Box component="span" title={p.value} sx={{ fontWeight: 600, overflow: 'hidden', textOverflow: 'ellipsis' }}>{p.value}</Box> },
    { field: 'email', headerName: 'E-posta', flex: 1, minWidth: 160 },
    { field: 'phoneNumber', headerName: 'Telefon', width: 140, valueFormatter: (v: string | null) => displayPhone(v) },
    { field: 'role', headerName: 'Rol', width: 115, renderCell: (p) => roleChip(p.row) },
    { field: 'units', headerName: 'Bağımsız bölüm', flex: 1, minWidth: 130, sortable: false,
      valueGetter: (_v, m) => unitsText(m) || '—' },
    { field: 'isActive', headerName: 'Durum', width: 75, renderCell: (p) => activeChip(p.row) },
    { field: 'createdAt', headerName: 'Eklenme', width: 105, valueFormatter: (v: string) => fmtDate(v) },
  ]
  if (canManage)
    columns.push({
      field: 'actions', headerName: '', width: 140, sortable: false, disableColumnMenu: true,
      renderCell: (p) => actions(p.row),
    })

  const card = (m: Member): CardContent => ({
    title: m.fullName,
    subtitle: m.email,
    details: [
      ['Bağımsız bölüm', unitsText(m), 'wide'],
      ['Telefon', m.phoneNumber && displayPhone(m.phoneNumber), 'wide'],
    ],
    chips: <>{roleChip(m)}{!m.isActive && activeChip(m)}</>,
    actions: canManage && actions(m),
  })

  return (
    <>
      <PageHeader help="04-sakinler-ve-uyeler" title="Sakinler & Üyeler" subtitle={activeSite?.name}
        actions={canManage && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Üye ekle</Button>} />
      <FilterBar>
        <TextField className="search" placeholder="Ad veya e-posta ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Üye ara' } }} />
        <TextField select label="Rol" value={role} onChange={(e) => { setRole(e.target.value as SiteRole | ''); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {siteRoles.map((r) => <MenuItem key={r} value={r}>{roleLabels[r]}</MenuItem>)}
        </TextField>
      </FilterBar>
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      {del.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(del.error)}</Alert>}
      {canManage && <BulkBar count={selectedIds.length} noun="üye" confirmLabel="Siteden çıkar" loading={bulk.isPending} error={bulk.error} onClear={clearSelection}
        confirmText={`${selectedIds.length} üye bu siteden çıkarılacak. Güncel sakinlik kayıtları bugünün tarihiyle kapatılır (geçmiş korunur). Kullanıcı hesapları silinmez.`} onConfirm={() => bulk.mutate(selectedIds)} />}
      <DataList rows={q.data ?? []} columns={columns} getRowId={(r) => r.membershipId} loading={q.isLoading} paging={paging} onPagingChange={setPaging}
        selection={canManage ? { model: selection, onChange: setSelection, canSelect: (m) => m.userId !== user?.id } : undefined} card={card}
        empty={<EmptyState icon={<GroupsIcon />} title="Üye bulunamadı" />} />
      <ResidentsDialog target={residentsOf} onClose={() => setResidentsOf(null)} />
      <MemberFormDialog open={formOpen} member={editing} onClose={() => setFormOpen(false)} />
      <ConfirmDialog open={!!removing} title="Üyeyi çıkar" confirmLabel="Çıkar" loading={del.isPending}
        text={`${removing?.fullName} bu siteden çıkarılacak.${removing && unitsByUser.has(removing.userId) ? ' Oturduğu bölümlerdeki sakinlik kaydı bugünün tarihiyle kapatılır (geçmiş korunur).' : ''} Kullanıcı hesabı silinmez.`}
        onConfirm={() => removing && del.mutate(removing.membershipId)} onClose={() => setRemoving(null)} />
    </>
  )
}
