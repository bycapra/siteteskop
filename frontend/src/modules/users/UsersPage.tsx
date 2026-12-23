import { useState } from 'react'
import { useQuery } from '@tanstack/react-query'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Avatar, Button, Chip, IconButton, InputAdornment, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import SearchIcon from '@mui/icons-material/Search'
import ManageAccountsIcon from '@mui/icons-material/ManageAccountsOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { PagedResult, User } from '../../shared/api/types'
import { useAuth } from '../../shared/auth/AuthContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { displayPhone } from '../../shared/ui/phone'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { useDebounced } from '../../shared/ui/useDebounced'
import { fmtDate } from '../../shared/i18n/tr'
import { UserFormDialog } from './UserFormDialog'

export function UsersPage() {
  const { user: me } = useAuth()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<User | null>(null)

  const q = useQuery({
    queryKey: ['users', { debounced, ...paging }],
    queryFn: async () => (await api.get<PagedResult<User>>('/api/users', { params: { search: debounced || undefined, page: paging.page + 1, pageSize: paging.pageSize } })).data,
    placeholderData: (p) => p,
  })

  const roleChip = (r: User) => r.isSuperAdmin
    ? <Chip size="small" color="primary" label="Sistem yöneticisi" /> : <Chip size="small" variant="outlined" label="Kullanıcı" />
  const activeChip = (r: User) => <Chip size="small" color={r.isActive ? 'success' : 'default'} label={r.isActive ? 'Aktif' : 'Pasif'} />
  const actions = (r: User) => (
    <Tooltip title="Düzenle"><IconButton size="small" aria-label={`${r.fullName} düzenle`} onClick={() => { setEditing(r); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
  )

  const columns: GridColDef<User>[] = [
    { field: 'fullName', headerName: 'Ad soyad', flex: 1, minWidth: 220,
      renderCell: (p) => (
        <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', height: '100%' }}>
          <Avatar sx={{ width: 32, height: 32, fontSize: 13, bgcolor: '#DBEAFE', color: 'primary.dark', fontWeight: 700 }}>{p.value?.[0]?.toUpperCase()}</Avatar>
          <Typography noWrap sx={{ fontWeight: 600 }}>{p.value}</Typography>
        </Stack>
      ) },
    { field: 'email', headerName: 'E-posta', flex: 1, minWidth: 220 },
    { field: 'phoneNumber', headerName: 'Telefon', width: 150, valueFormatter: (v: string | null) => displayPhone(v) },
    { field: 'isSuperAdmin', headerName: 'Yetki', width: 160, renderCell: (p) => roleChip(p.row) },
    { field: 'isActive', headerName: 'Durum', width: 100, renderCell: (p) => activeChip(p.row) },
    { field: 'lastLoginAt', headerName: 'Son giriş', width: 130, valueFormatter: (v: string | null) => fmtDate(v) },
    { field: 'actions', headerName: '', width: 70, sortable: false, disableColumnMenu: true,
      renderCell: (p) => actions(p.row) },
  ]

  const card = (r: User): CardContent => ({
    title: r.fullName,
    subtitle: r.email,
    details: [['Telefon', r.phoneNumber && displayPhone(r.phoneNumber), 'wide'], ['Son giriş', r.lastLoginAt && fmtDate(r.lastLoginAt)]],
    chips: <>{roleChip(r)}{activeChip(r)}</>,
    actions: actions(r),
  })

  return (
    <>
      <PageHeader help="08-kullanicilar" title="Kullanıcılar" subtitle="Sistemdeki tüm kullanıcılar"
        actions={<Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni kullanıcı</Button>} />
      <TextField placeholder="Ad veya e-posta ara…" value={search} onChange={(e) => { setSearch(e.target.value); setPaging((p) => ({ ...p, page: 0 })) }} sx={{ maxWidth: 360, mb: 2 }}
        slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Kullanıcı ara' } }} />
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      <DataList rows={q.data?.items ?? []} columns={columns} loading={q.isLoading || q.isFetching}
        rowCount={q.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} card={card}
        empty={<EmptyState icon={<ManageAccountsIcon />} title="Kullanıcı bulunamadı" />} />
      <UserFormDialog open={formOpen} user={editing} selfId={me?.id} onClose={() => setFormOpen(false)} />
    </>
  )
}
