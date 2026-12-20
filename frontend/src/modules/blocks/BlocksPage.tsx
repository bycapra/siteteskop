import { useState } from 'react'
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query'
import { Alert, Box, Button, Card, Checkbox, FormControlLabel, IconButton, Skeleton, Stack, Tooltip, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import EditIcon from '@mui/icons-material/EditOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import DomainIcon from '@mui/icons-material/DomainOutlined'
import LayersIcon from '@mui/icons-material/LayersOutlined'
import PlaylistAddIcon from '@mui/icons-material/PlaylistAdd'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { Block } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { EmptyState } from '../../shared/ui/EmptyState'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { BulkBar, useBulkDelete } from '../../shared/ui/BulkBar'
import { BlockFormDialog } from './BlockFormDialog'
import { BulkUnitsDialog } from './BulkUnitsDialog'

export function BlocksPage() {
  const qc = useQueryClient()
  const { activeSite, canManage } = useSite()
  const siteId = activeSite?.id
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<Block | null>(null)
  const [bulk, setBulk] = useState<Block | null>(null)
  const [deleting, setDeleting] = useState<Block | null>(null)
  const [selected, setSelected] = useState<Set<string>>(new Set())
  const bulkDel = useBulkDelete({ url: '/api/blocks/bulk-delete', invalidate: ['blocks'], onDone: () => setSelected(new Set()) })
  const toggle = (id: string) => setSelected((prev) => { const n = new Set(prev); if (n.has(id)) n.delete(id); else n.add(id); return n })

  const q = useQuery({
    queryKey: ['blocks', siteId],
    queryFn: async () => (await api.get<Block[]>('/api/blocks')).data,
    enabled: !!siteId,
  })
  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/blocks/${id}`),
    onSuccess: () => { void qc.invalidateQueries({ queryKey: ['blocks'] }); void qc.invalidateQueries({ queryKey: ['units'] }); setDeleting(null) },
  })

  return (
    <>
      <PageHeader help="03-bloklar-ve-bagimsiz-bolumler#bloklar" title="Bloklar" subtitle={activeSite?.name}
        actions={canManage && <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Yeni blok</Button>} />
      {canManage && (q.data?.length ?? 0) > 0 && (
        <FormControlLabel sx={{ mb: 1 }} label="Tümünü seç"
          control={<Checkbox checked={selected.size > 0 && selected.size === q.data?.length} indeterminate={selected.size > 0 && selected.size < (q.data?.length ?? 0)}
            onChange={(e) => setSelected(e.target.checked ? new Set(q.data?.map((b) => b.id)) : new Set())} />} />
      )}
      {canManage && <BulkBar count={selected.size} noun="blok" loading={bulkDel.isPending} error={bulkDel.error} onClear={() => setSelected(new Set())}
        confirmText={`${selected.size} blok silinecek. İçinde bağımsız bölüm olan bloklar silinemez; böyle bir blok seçiliyse hiçbiri silinmez.`}
        onConfirm={() => bulkDel.mutate([...selected])} />}
      {q.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(q.error)}</Alert>}
      {del.isError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(del.error)}</Alert>}

      {q.isLoading ? (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr', xl: 'repeat(3,1fr)' } }}>
          {[0, 1, 2].map((i) => <Skeleton key={i} variant="rounded" height={170} />)}
        </Box>
      ) : q.data?.length === 0 ? (
        <Card><EmptyState icon={<DomainIcon />} title="Henüz blok yok" text="Önce bir blok ekleyin, ardından bağımsız bölümlerini toplu oluşturun."
          action={canManage ? <Button variant="contained" startIcon={<AddIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Blok ekle</Button> : undefined} /></Card>
      ) : (
        <Box sx={{ display: 'grid', gap: 2, gridTemplateColumns: { xs: '1fr', md: '1fr 1fr', xl: 'repeat(3,1fr)' } }}>
          {q.data?.map((b) => (
            <Card key={b.id} sx={{ p: 2.5, ...(selected.has(b.id) && { borderColor: 'primary.main', bgcolor: '#F4F8FF' }), display: 'flex', flexDirection: 'column', gap: 1.5, transition: 'box-shadow .2s, border-color .2s', '&:hover': { borderColor: 'primary.light', boxShadow: '0 8px 24px rgba(37,99,235,.10)' } }}>
              <Stack direction="row" sx={{ justifyContent: 'space-between', alignItems: 'flex-start' }}>
                <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', minWidth: 0 }}>
                  {canManage && <Checkbox checked={selected.has(b.id)} onChange={() => toggle(b.id)} slotProps={{ input: { 'aria-label': `${b.name} seç` } }} sx={{ ml: -1 }} />}
                  <Box sx={{ width: 44, height: 44, borderRadius: 3, display: 'grid', placeItems: 'center', color: 'primary.main', background: 'linear-gradient(135deg,#E8F0FE,#D6E4FF)', flexShrink: 0 }}><DomainIcon /></Box>
                  <Box sx={{ minWidth: 0 }}>
                    <Typography variant="h6" noWrap>{b.name}</Typography>
                    <Typography variant="body2" color="text.secondary" sx={{ display: 'flex', alignItems: 'center', gap: 0.5 }}>
                      <LayersIcon sx={{ fontSize: 16 }} />{b.floorCount ? `${b.floorCount} kat` : 'Kat sayısı yok'}
                    </Typography>
                  </Box>
                </Stack>
                {canManage && (
                  <Stack direction="row" spacing={0.5}>
                    <Tooltip title="Düzenle"><IconButton aria-label={`${b.name} düzenle`} onClick={() => { setEditing(b); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>
                    <Tooltip title="Sil"><IconButton aria-label={`${b.name} sil`} color="error" onClick={() => setDeleting(b)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>
                  </Stack>
                )}
              </Stack>
              {b.description && <Typography variant="body2" color="text.secondary">{b.description}</Typography>}
              <Stack direction="row" sx={{ mt: 'auto', pt: 1, alignItems: 'flex-end', justifyContent: 'space-between' }}>
                <Box><Typography variant="h5">{b.unitCount}</Typography><Typography variant="caption" color="text.secondary">Bağımsız bölüm</Typography></Box>
                {canManage && <Button size="small" startIcon={<PlaylistAddIcon />} onClick={() => setBulk(b)}>Toplu birim ekle</Button>}
              </Stack>
            </Card>
          ))}
        </Box>
      )}

      <BlockFormDialog open={formOpen} block={editing} onClose={() => setFormOpen(false)} />
      <BulkUnitsDialog open={!!bulk} block={bulk} onClose={() => setBulk(null)} />
      <ConfirmDialog open={!!deleting} title="Bloğu sil" text={`“${deleting?.name}” bloğu silinecek.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
    </>
  )
}
