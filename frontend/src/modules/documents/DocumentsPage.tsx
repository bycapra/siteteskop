import { useState } from 'react'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { DataGrid, type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import {
  Alert, Box, Button, Card, Chip, IconButton, InputAdornment, LinearProgress, MenuItem, Stack, TablePagination, TextField, Tooltip, Typography,
  useMediaQuery, useTheme,
} from '@mui/material'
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
import { documentVisibilities, documentVisibilityLabels, fmtDate, fmtDay, fmtSize } from '../../shared/i18n/tr'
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
  const theme = useTheme()
  const small = useMediaQuery(theme.breakpoints.down('md'))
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
  const download = useMutation({
    mutationFn: (d: ArchiveDocument) => downloadFile(`/api/documents/${d.id}/file`, {}),
    // Belge bu arada gizlenmiş ya da silinmiş olabilir: liste güncellensin.
    onError: () => invalidateDocuments(qc),
  })
  const del = useMutation({
    mutationFn: (id: string) => api.delete(`/api/documents/${id}`),
    onSettled: () => { invalidateDocuments(qc); setDeleting(null) },
  })
  const loadError = documents.error ?? categories.error
  const actionError = download.error ?? del.error
  const resetPage = () => setPaging((p) => ({ ...p, page: 0 }))
  const filtered = !!(debounced || categoryId || visibility)

  const actions = (row: ArchiveDocument) => (
    <Stack direction="row" sx={{ alignItems: 'center', flexShrink: 0 }}>
      <Tooltip title="İndir"><span><IconButton size={small ? 'medium' : 'small'} color="primary" aria-label={`${row.title} indir`} disabled={download.isPending}
        onClick={() => download.mutate(row)}><DownloadIcon fontSize="small" /></IconButton></span></Tooltip>
      {isFinance && <Tooltip title="Düzenle"><IconButton size={small ? 'medium' : 'small'} aria-label={`${row.title} düzenle`}
        onClick={() => { setEditing(row); setFormOpen(true) }}><EditIcon fontSize="small" /></IconButton></Tooltip>}
      {canManage && <Tooltip title="Sil"><IconButton size={small ? 'medium' : 'small'} color="error" aria-label={`${row.title} sil`}
        onClick={() => setDeleting(row)}><DeleteIcon fontSize="small" /></IconButton></Tooltip>}
    </Stack>
  )
  const visibilityChip = (row: ArchiveDocument) => (
    <Chip size="small" variant="outlined" color={row.visibility === 'Residents' ? 'success' : 'default'} label={documentVisibilityLabels[row.visibility]} />
  )
  // Açıklama kısaltılmaz: ayrıntı ekranı yok, telefonda üzerine gelince çıkan ipucu da görünmez.
  const summary = (row: ArchiveDocument) => (
    <Box sx={{ minWidth: 0, flex: 1, lineHeight: 1.35, overflowWrap: 'anywhere', whiteSpace: 'normal' }}>
      <Typography variant="body2" sx={{ fontWeight: 600 }}>{row.title}</Typography>
      {row.description && <Typography variant="body2" sx={{ whiteSpace: 'pre-line' }}>{row.description}</Typography>}
      <Typography variant="caption" color="text.secondary" component="p">{row.fileName} · Yüklendi: {fmtDate(row.createdAt)}</Typography>
    </Box>
  )

  const columns: GridColDef<ArchiveDocument>[] = [
    { field: 'title', headerName: 'Belge', flex: 1, minWidth: 240, sortable: false, renderCell: ({ row }) => summary(row) },
    { field: 'categoryName', headerName: 'Kategori', width: 160, sortable: false },
    { field: 'documentDate', headerName: 'Belge tarihi', width: 130, sortable: false, valueFormatter: (v: string) => fmtDay(v) },
    { field: 'size', headerName: 'Boyut', width: 100, sortable: false, valueFormatter: (v: number) => fmtSize(v) },
  ]
  if (isFinance) columns.push({ field: 'visibility', headerName: 'Kimler görebilir', width: 150, sortable: false, renderCell: ({ row }) => visibilityChip(row) })
  columns.push({ field: 'actions', headerName: '', width: canManage ? 140 : isFinance ? 100 : 60, sortable: false, disableColumnMenu: true, renderCell: ({ row }) => actions(row) })

  const items = documents.data?.items ?? []
  const empty = (
    <EmptyState icon={<FolderIcon />} title={filtered ? 'Belge bulunamadı' : 'Henüz belge yok'}
      text={filtered ? 'Aramayı veya filtreleri değiştirin.' : isFinance ? '“Belge yükle” ile ilk belgeyi ekleyin.' : 'Yönetim bir belge paylaştığında burada görünür.'} />
  )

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

      {loadError && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(loadError)}</Alert>}
      {actionError && <Alert severity="error" sx={{ mb: 2 }} onClose={() => { download.reset(); del.reset() }}>{getErrorMessage(actionError)}</Alert>}
      {small ? (
        <>
          {documents.isLoading && <LinearProgress />}
          {documents.isSuccess && items.length === 0 && <Card>{empty}</Card>}
          <Stack spacing={1.5}>
            {items.map((row) => (
              <Card key={row.id} sx={{ p: 2 }}>
                <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start' }}>{summary(row)}{actions(row)}</Stack>
                <Stack direction="row" sx={{ mt: 1, gap: 1, flexWrap: 'wrap', alignItems: 'center' }}>
                  <Typography variant="caption" color="text.secondary">{row.categoryName} · Belge tarihi: {fmtDay(row.documentDate)} · {fmtSize(row.size)}</Typography>
                  {isFinance && visibilityChip(row)}
                </Stack>
              </Card>
            ))}
          </Stack>
          {(documents.data?.totalCount ?? 0) > paging.pageSize && (
            <TablePagination component="div" count={documents.data?.totalCount ?? 0} page={paging.page} rowsPerPage={paging.pageSize} rowsPerPageOptions={[]}
              onPageChange={(_, page) => setPaging((p) => ({ ...p, page }))} labelDisplayedRows={({ from, to, count }) => `${from}–${to} / ${count}`} />
          )}
        </>
      ) : (
        <Box sx={{ bgcolor: 'background.paper', borderRadius: 3 }}>
          <DataGrid rows={items} columns={columns} loading={documents.isLoading || documents.isFetching}
            rowCount={documents.data?.totalCount ?? 0} paginationMode="server" paginationModel={paging} onPaginationModelChange={setPaging}
            pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter autoHeight getRowHeight={() => 'auto'}
            localeText={trTR.components.MuiDataGrid.defaultProps.localeText} slots={{ noRowsOverlay: () => empty }}
            sx={{ '--DataGrid-overlayHeight': '300px', '& .MuiDataGrid-cell': { display: 'flex', alignItems: 'center', py: 1.25 }, '& .MuiDataGrid-cell:focus': { outline: 'none' } }} />
        </Box>
      )}

      {isFinance && formOpen && <DocumentFormDialog document={editing} onClose={() => setFormOpen(false)} />}
      {isFinance && <DocumentCategoriesDialog open={categoriesOpen} onClose={() => setCategoriesOpen(false)} />}
      <ConfirmDialog open={!!deleting} title="Belgeyi sil" text={`“${deleting?.title}” silinecek. Bu işlem geri alınamaz.`} loading={del.isPending}
        onConfirm={() => deleting && del.mutate(deleting.id)} onClose={() => setDeleting(null)} />
    </>
  )
}
