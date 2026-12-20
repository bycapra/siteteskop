import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Card, Chip, IconButton, InputAdornment, Skeleton, Stack, TextField, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import SearchIcon from '@mui/icons-material/Search'
import ApartmentIcon from '@mui/icons-material/ApartmentOutlined'
import PlaceIcon from '@mui/icons-material/PlaceOutlined'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Site } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { managementTypeLabels } from '../../shared/i18n/tr'
import { SiteFormDialog } from './SiteFormDialog'

export function SitesPage() {
  const qc = useQueryClient()
  const { isSuperAdmin, setActiveSiteId, activeSite } = useSite()
  const [search, setSearch] = useState('')
  const [editing, setEditing] = useState<Site | null>(null)
  const [formOpen, setFormOpen] = useState(false)
  const [deleting, setDeleting] = useState<Site | null>(null)

  const q = useQuery({
    queryKey: ['sites', 'list', search],
    queryFn: async () => (await api.get<Site[]>('/api/sites', { params: { search: search || undefined } })).data,
  })

  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/sites/${id}`),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['sites'] }); setDeleting(null) },
  })

  return (
    <>
      <PageHeader help="02-siteler" title="Siteler" subtitle="Yönettiğiniz site ve apartmanlar"
        actions={isSuperAdmin && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni site</Button>} />

      <TextField placeholder="Site ara…" value={search} onChange={(e) => setSearch(e.target.value)} sx={{ maxWidth: 360, mb: 3 }}
        slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Site ara' } }} />

      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}

      {q.isLoading ? (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr', xl: 'repeat(3,1fr)' } }}>
          {[0, 1, 2].map((i) => <Skeleton key={i} variant="rounded" height={190} />)}
        </Box>
      ) : q.data?.length === 0 ? (
        <Card><EmptyState icon={<ApartmentIcon />} title="Site bulunamadı" text={isSuperAdmin ? 'İlk sitenizi oluşturarak başlayın.' : undefined} /></Card>
      ) : (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr', xl: 'repeat(3,1fr)' } }}>
          {q.data?.map((s) => (
            <Card key={s.id} sx={{ p: 2.5, display: 'flex', flexDirection: 'column', gap: 1.5, transition: 'box-shadow .2s, border-color .2s', '&:hover': { borderColor: 'primary.light', boxShadow: '0 8px 24px rgba(37,99,235,.10)' } }}>
              <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'flex-start' }}>
                <Box sx={{ minWidth: 0 }}>
                  <Typography variant="h6" noWrap>{s.name}</Typography>
                  <Typography variant="body2" color="text.secondary" sx={{ display: 'flex', alignItems: 'center', gap: 0.5 }}>
                    <PlaceIcon sx={{ fontSize: 16 }} />{[s.district, s.city].filter(Boolean).join(', ') || 'Konum girilmemiş'}
                  </Typography>
                </Box>
                <Stack direction="row" spacing={0.5}>
                  <Tooltip title="Düzenle"><IconButton aria-label={`${s.name} düzenle`} onClick={() => { setEditing(s); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
                  {isSuperAdmin && <Tooltip title="Sil"><IconButton aria-label={`${s.name} sil`} color="error" onClick={() => setDeleting(s)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}
                </Stack>
              </Stack>
              <Stack direction="row" sx={{ gap: 1, flexWrap: 'wrap' }}>
                <Chip size="small" label={managementTypeLabels[s.managementType]} color="primary" variant="outlined" />
                <Chip size="small" label={s.isActive ? 'Aktif' : 'Pasif'} color={s.isActive ? 'success' : 'default'} />
                {activeSite?.id === s.id && <Chip size="small" label="Seçili" color="primary" />}
              </Stack>
              <Stack direction="row" spacing={4} sx={{ mt: 'auto', pt: 1 }}>
                <Box><Typography variant="h5">{s.blockCount}</Typography><Typography variant="caption" color="text.secondary">Blok</Typography></Box>
                <Box><Typography variant="h5">{s.unitCount}</Typography><Typography variant="caption" color="text.secondary">Bağımsız bölüm</Typography></Box>
                {s.isActive && activeSite?.id !== s.id && (
                  <Button size="small" sx={{ ml: 'auto', alignSelf: 'flex-end' }} onClick={() => setActiveSiteId(s.id)}>Bu siteye geç</Button>
                )}
              </Stack>
            </Card>
          ))}
        </Box>
      )}

      <SiteFormDialog open={formOpen} site={editing} canDeactivate={isSuperAdmin} onClose={() => setFormOpen(false)} />
      <ConfirmDialog open={!!deleting} title="Siteyi sil" text={`“${deleting?.name}” sitesi silinecek. Bu işlem geri alınamaz.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
      {del.isError && <Alert severity="error" sx={{ mt: 2 }}>{getErrorMessage(del.error)}</Alert>}
    </>
  )
}
