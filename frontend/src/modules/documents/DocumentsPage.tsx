import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import { Alert, Box, Button, Chip, IconButton, InputAdornment, MenuItem, Stack, TextField, Tooltip, Typography } from '@mui/material'
import UploadIcon from '@mui/icons-material/UploadFileOutlined'
import DownloadIcon from '@mui/icons-material/FileDownloadOutlined'
import EditIcon from '@mui/icons-material/EditOutlined'
import DeleteIcon from '@mui/icons-material/DeleteOutlined'
import SearchIcon from '@mui/icons-material/Search'
import FolderIcon from '@mui/icons-material/FolderOutlined'
import { api } from '../../shared/api/client'
import { downloadFile } from '../../shared/api/download'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateDocuments } from '../../shared/api/invalidate'
import type { ArchiveDocument, DocumentVisibility } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { documentVisibilities, documentVisibilityLabels, fmtDay, fmtSize } from '../../shared/i18n/tr'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { EmptyState } from '../../shared/ui/EmptyState'
import { PageHeader } from '../../shared/ui/PageHeader'
import { useDebounced } from '../../shared/ui/useDebounced'
import { DocumentCategoriesDialog } from './DocumentCategoriesDialog'
import { DocumentFormDialog } from './DocumentFormDialog'
import { useDocumentCategories, useDocuments } from './queries'

/** Belge arşivi: herkes görebildiği belgeyi indirir; yönetici ve muhasebeci yükler ve düzenler, yönetici siler. */
export function DocumentsPage() {
  // Site değişince filtreler sıfırlansın (kategori kimlikleri siteye özeldir).
  const { activeSite } = useSite()
  return <Documents key={activeSite?.id} />
}

function Documents() {
  const qc = useQueryClient()
  const { activeSite, isFinance, canManage } = useSite()
  const [search, setSearch] = useState('')
  const debounced = useDebounced(search)
  const [categoryId, setCategoryId] = useState('')
  const [visibility, setVisibility] = useState<DocumentVisibility | ''>('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const [editing, setEditing] = useState<ArchiveDocument | null>(null)
  const [deleting, setDeleting] = useState<ArchiveDocument | null>(null)
  const [categoriesOpen, setCategoriesOpen] = useState(false)

  const documents = useDocuments({ search: debounced, categoryId, visibility, ...paging })
  const categories = useDocumentCategories()
  const download = useMutation({ mutationFn: (d: ArchiveDocument) => downloadFile(`/api/documents/${d.id}/file`, {}) })
  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/documents/${id}`),
    onSuccess: () => invalidateDocuments(qc),
    onSettled: () => setDeleting(null),
  })
  const error = documents.error ?? download.error ?? del.error
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))
  const filtered = !!(debounced || categoryId || visibility)

  const columns: GridColDef<ArchiveDocument>[] = [
    { field: 'title', headerName: 'Belge', flex: 1, minWidth: 240, sortable: false, renderCell: ({ row }) => (
      <Box sx={{ minWidth: 0, lineHeight: 1.35 }}>
        <Typography variant="body2" noWrap title={row.title} sx={{ fontWeight: 600 }}>{row.title}</Typography>
        <Typography variant="caption" color="text.secondary" noWrap component="p" title={row.description ?? row.fileName}>{row.description ?? row.fileName}</Typography>
      </Box>
    ) },
    { field: 'categoryName', headerName: 'Kategori', width: 160, sortable: false },
    { field: 'documentDate', headerName: 'Belge tarihi', width: 130, sortable: false, valueFormatter: (v: string) => fmtDay(v) },
    { field: 'size', headerName: 'Boyut', width: 100, sortable: false, valueFormatter: (v: number) => fmtSize(v) },
  ]
  if (isFinance) columns.push({ field: 'visibility', headerName: 'Kimler görebilir', width: 150, sortable: false, renderCell: ({ row }) => (
    <Chip size="small" variant="outlined" color={row.visibility === 'Residents' ? 'success' : 'default'} label={documentVisibilityLabels[row.visibility]} />
  ) })
  columns.push({ field: 'actions', headerName: '', width: canManage ? 140 : isFinance ? 100 : 60, sortable: false, disableColumnMenu: true, renderCell: ({ row }) => (
    <Stack direction="row" sx={{ alignItems: 'center' }}>
      <Tooltip title="İndir"><span><IconButton size="small" color="primary" aria-label={`${row.title} indir`} disabled={download.isPending}
        onClick={() => download.mutate(row)}><DownloadIcon fontSize="small" /></IconButton></span></Tooltip>
      {isFinance && <Tooltip title="Düzenle"><IconButton size="small" aria-label={`${row.title} düzenle`}
        onClick={() => { setEditing(row); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>}
      {canManage && <Tooltip title="Sil"><IconButton size="small" color="error" aria-label={`${row.title} sil`}
        onClick={() => setDeleting(row)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}
    </Stack>
  ) })

  return (
    <>
      <PageHeader help="14-belgeler" title="Belgeler" subtitle={activeSite?.name} actions={isFinance && <>
        <Button variant="outlined" onClick={() => setCategoriesOpen(true)}>Kategoriler</Button>
        <Button variant="contained" startIcon={<UploadIcon />} onClick={() => { setEditing(null); setFormOpen(true) }}>Belge yükle</Button>
      </>} />

      <Stack direction={{ xs: 'column', md: 'row' }} spacing={2} sx={{ mb: 2 }}>
        <TextField placeholder="Başlık, açıklama veya dosya adı ara…" value={search} onChange={(e) => { setSearch(e.target.value); resetPage() }} sx={{ maxWidth: { md: 360 } }}
          slotProps={{ input: { startAdornment: <InputAdornment position="start"><SearchIcon /></InputAdornment> }, htmlInput: { 'aria-label': 'Belge ara' } }} />
        <TextField select label="Kategori" value={categoryId} onChange={(e) => { setCategoryId(e.target.value); resetPage() }} sx={{ maxWidth: { md: 220 } }}>
          <MenuItem value="">Tümü</MenuItem>
          {(categories.data ?? []).map((c) => <MenuItem key={c.id} value={c.id}>{c.name}</MenuItem>)}
        </TextField>
        {isFinance && <TextField select label="Kimler görebilir" value={visibility} sx={{ maxWidth: { md: 200 } }}
          onChange={(e) => { setVisibility(e.target.value as DocumentVisibility | ''); resetPage() }}>
          <MenuItem value="">Tümü</MenuItem>
          {documentVisibilities.map((v) => <MenuItem key={v} value={v}>{documentVisibilityLabels[v]}</MenuItem>)}
        </TextField>}
      </Stack>

      {error && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(error)}</Alert>}
      <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
        <DataGrid rows={documents.data?.items ?? []} columns={columns} loading={documents.isLoading || documents.isFetching}
          rowCount={documents.data?.totalCount ?? 0} paginationMode="server" paginationModel={paging} onPaginationModelChange={setPaging}
          pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter autoHeight rowHeight={60}
          localeText={trTR.components.MuiDataGrid.defaultProps.localeText}
          slots={{ noRowsOverlay: () => <EmptyState icon={<FolderIcon />} title={filtered ? 'Belge bulunamadı' : 'Henüz belge yok'}
            text={filtered ? 'Aramayı veya filtreleri değiştirin.' : isFinance ? '“Belge yükle” ile ilk belgeyi ekleyin.' : 'Yönetim bir belge paylaştığında burada görünür.'} /> }}
          sx={{ '--DataGrid-overlayHeight': '300px', '& .MuiDataGrid-cell': { display: 'flex', alignItems: 'center' }, '& .MuiDataGrid-cell:focus': { outline: 'none' } }} />
      </Box>

      {isFinance && formOpen && <DocumentFormDialog document={editing} onClose={() => setFormOpen(false)} />}
      {isFinance && <DocumentCategoriesDialog open={categoriesOpen} onClose={() => setCategoriesOpen(false)} />}
      <ConfirmDialog open={!!deleting} title="Belgeyi sil" text={`“${deleting?.title}” silinecek. Bu işlem geri alınamaz.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
    </>
  )
}
