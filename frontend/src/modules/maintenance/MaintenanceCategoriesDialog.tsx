import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import {
  Alert, Box, Button, Chip, Dialog, DialogActions, DialogContent, DialogTitle, IconButton, List, ListItem, ListItemText, Stack, Switch,
  TextField, Tooltip,
} from '@mui/material'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import AddIcon from '@mui/icons-material/Add'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import type { MaintenanceCategory } from '../../shared/api/types'
import { invalidateMaintenance, useMaintenanceCategories } from './queries'

/** Arıza/talep kategorileri: ekle, pasife al, kullanılmamışsa sil. */
export function MaintenanceCategoriesDialog({ open, onClose }: { open: boolean; onClose: () => void }) {
  const qc = useQueryClient()
  const [name, setName] = useState('')
  const categories = useMaintenanceCategories(open)
  const invalidate = () => void invalidateMaintenance(qc)

  const create = useMutation({
    mutationFn: async () => api.post('/api/maintenance-categories', { name: name.trim(), isActive: true, sortOrder: 1000 }),
    onSuccess: () => { invalidate(); setName('') },
  })
  const toggle = useMutation({
    mutationFn: async (c: MaintenanceCategory) =>
      api.put(`/api/maintenance-categories/${c.id}`, { name: c.name, isActive: !c.isActive, sortOrder: c.sortOrder }),
    onSuccess: invalidate,
  })
  const remove = useMutation({ mutationFn: async (id: string) => api.delete(`/api/maintenance-categories/${id}`), onSuccess: invalidate })
  const error = create.error ?? toggle.error ?? remove.error

  return (
    <Dialog open={open} onClose={onClose} maxWidth="xs" fullWidth>
      <DialogTitle>Talep kategorileri</DialogTitle>
      <DialogContent dividers>
        {error && <Alert severity="error" sx={{ mb: 1.5 }} onClose={() => { create.reset(); toggle.reset(); remove.reset() }}>{getErrorMessage(error)}</Alert>}
        <Stack direction="row" spacing={1} sx={{ mb: 1 }} component="form" onSubmit={(e) => { e.preventDefault(); if (name.trim()) create.mutate() }}>
          <TextField size="small" fullWidth label="Yeni kategori" value={name} onChange={(e) => setName(e.target.value)} slotProps={{ htmlInput: { maxLength: 100 } }} />
          <Button type="submit" variant="outlined" startIcon={<AddIcon />} disabled={!name.trim() || create.isPending}>Ekle</Button>
        </Stack>
        <Box sx={{ maxHeight: 380, overflow: 'auto' }}>
          <List dense>
            {(categories.data ?? []).map((c) => (
              <ListItem key={c.id} secondaryAction={
                <Stack direction="row" sx={{ alignItems: 'center' }}>
                  <Tooltip title={c.isActive ? 'Pasife al' : 'Aktif et'}>
                    <Switch size="small" checked={c.isActive} onChange={() => toggle.mutate(c)} slotProps={{ input: { 'aria-label': `${c.name} aktif` } }} />
                  </Tooltip>
                  {!c.inUse && <Tooltip title="Sil"><IconButton size="small" aria-label={`${c.name} sil`} onClick={() => remove.mutate(c.id)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}
                </Stack>
              }>
                <ListItemText primary={c.name} sx={{ opacity: c.isActive ? 1 : 0.55 }}
                  secondary={c.inUse ? <Chip component="span" size="small" variant="outlined" label="Kullanılıyor" sx={{ height: 18, fontSize: 11 }} /> : null} />
              </ListItem>
            ))}
          </List>
        </Box>
      </DialogContent>
      <DialogActions sx={{ px: 3, py: 2 }}><Button onClick={onClose} color="inherit">Kapat</Button></DialogActions>
    </Dialog>
  )
}
