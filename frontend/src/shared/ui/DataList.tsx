import { useEffect, useRef, type ReactNode } from 'react'
import {
  DataGrid, type DataGridProps, type GridPaginationModel, type GridRowId, type GridRowSelectionModel, type GridValidRowModel,
} from '@mui/x-data-grid'
import { trTR } from '@mui/x-data-grid/locales'
import {
  Box, ButtonBase, Card, Checkbox, FormControlLabel, LinearProgress, Stack, TablePagination, Typography, useMediaQuery, useTheme,
} from '@mui/material'

/** Telefonda bir kaydın kartı. Boş (null/undefined/false) alanlar hiç çizilmez. */
export interface CardContent {
  title: string
  subtitle?: ReactNode
  /** Sağ üstte duran asıl değer, ör. tutar. */
  value?: ReactNode
  chips?: ReactNode
  /** Etiket–değer çiftleri, üçlü sütunlarda. `wide`: uzun metin, tam satır. */
  details?: [label: string, value: ReactNode, wide?: 'wide'][]
  actions?: ReactNode
  /** İptal edilmiş kayıt gibi geri planda kalması gerekenler. */
  muted?: boolean
}

interface Selection<R> {
  model: GridRowSelectionModel
  onChange: (model: GridRowSelectionModel) => void
  canSelect?: (row: R) => boolean
}

interface Props<R extends GridValidRowModel> extends Omit<DataGridProps<R>, 'rows' | 'paginationModel' | 'onPaginationModelChange'
  | 'checkboxSelection' | 'rowSelectionModel' | 'onRowSelectionModelChange' | 'isRowSelectable' | 'rowSelection'> {
  rows: R[]
  paging: GridPaginationModel
  onPagingChange: (model: GridPaginationModel) => void
  card: (row: R) => CardContent
  empty: ReactNode
  /** Karta dokununca çalışır. Tablodaki karşılığını sayfa `onRowClick` / `onRowDoubleClick` ile verir. */
  onOpen?: (row: R) => void
  selection?: Selection<R>
}

/** Geniş ekranda tablo, `md` altında kart listesi. Sayfalama ve seçim iki görünümde ortaktır. */
export function DataList<R extends GridValidRowModel>({ card, empty, onOpen, selection, paging, onPagingChange, ...grid }: Props<R>) {
  const theme = useTheme()
  const small = useMediaQuery(theme.breakpoints.down('md'), { noSsr: true })
  if (small)
    return (
      <CardList rows={grid.rows} rowCount={grid.paginationMode === 'server' ? grid.rowCount ?? 0 : undefined} loading={!!grid.loading}
        getId={(r) => grid.getRowId?.(r) ?? (r.id as GridRowId)} {...{ card, empty, onOpen, selection, paging, onPagingChange }} />
    )
  return (
    <Box sx={{ bgcolor: 'background.paper', borderRadius: '14px' }}>
      <DataGrid pageSizeOptions={[25, 50, 100]} disableRowSelectionOnClick disableColumnFilter autoHeight rowHeight={56}
        localeText={trTR.components.MuiDataGrid.defaultProps.localeText} slots={{ noRowsOverlay: () => empty }}
        {...grid} paginationModel={paging} onPaginationModelChange={onPagingChange}
        {...(selection && {
          checkboxSelection: true, rowSelectionModel: selection.model, onRowSelectionModelChange: selection.onChange,
          isRowSelectable: (p: { row: R }) => selection.canSelect?.(p.row) ?? true,
        })} />
    </Box>
  )
}

interface CardListProps<R> {
  rows: R[]
  /** Yalnızca sunucu sayfalamasında verilir; yoksa `rows` burada sayfalanır. */
  rowCount: number | undefined
  loading: boolean
  getId: (row: R) => GridRowId
  card: (row: R) => CardContent
  empty: ReactNode
  onOpen?: (row: R) => void
  selection?: Selection<R>
  paging: GridPaginationModel
  onPagingChange: (model: GridPaginationModel) => void
}

function CardList<R>({ rows, rowCount, loading, getId, card, empty, onOpen, selection, paging, onPagingChange }: CardListProps<R>) {
  const top = useRef<HTMLDivElement>(null)
  const total = rowCount ?? rows.length
  const lastPage = Math.max(0, Math.ceil(total / paging.pageSize) - 1)
  const page = Math.min(paging.page, lastPage)
  const visible = rowCount === undefined ? rows.slice(page * paging.pageSize, (page + 1) * paging.pageSize) : rows

  // Son sayfadaki kayıtlar silinince boş sayfada kalınmasın.
  useEffect(() => {
    if (!loading && paging.page > lastPage) onPagingChange({ ...paging, page: lastPage })
  }, [loading, paging, lastPage, onPagingChange])

  const model = selection?.model
  const isSelected = (id: GridRowId) => !!model && model.ids.has(id) === (model.type === 'include')
  const setSelected = (ids: GridRowId[], on: boolean) => {
    if (!selection) return
    const next = new Set(selection.model.ids)
    ids.forEach((id) => (on === (selection.model.type === 'include') ? next.add(id) : next.delete(id)))
    selection.onChange({ type: selection.model.type, ids: next })
  }
  const selectable = selection ? visible.filter((r) => selection.canSelect?.(r) ?? true).map(getId) : []
  const selectedCount = selectable.filter(isSelected).length

  return (
    <Box ref={top} sx={{ scrollMarginTop: 80 }} aria-busy={loading}>
      <Box sx={{ height: 4, mb: 0.5 }}>{loading && <LinearProgress aria-label="Yükleniyor" />}</Box>
      {!loading && visible.length === 0 && empty && <Card>{empty}</Card>}
      {selectable.length > 0 && (
        <FormControlLabel sx={{ ml: 0.5, mb: 0.5 }} label="Bu sayfadakileri seç"
          control={<Checkbox checked={selectedCount === selectable.length} indeterminate={selectedCount > 0 && selectedCount < selectable.length}
            onChange={(e) => setSelected(selectable, e.target.checked)} />} />
      )}
      <Box component="ul" sx={{ m: 0, p: 0, listStyle: 'none', display: 'grid', gap: 1.5, gridTemplateColumns: { xs: 'minmax(0, 1fr)', sm: 'repeat(2, minmax(0, 1fr))' } }}>
        {visible.map((row) => {
          const id = getId(row)
          return (
            <RecordCard key={id} content={card(row)} onOpen={onOpen && (() => onOpen(row))} selected={isSelected(id)}
              onSelect={selectable.includes(id) ? (on) => setSelected([id], on) : undefined} />
          )
        })}
      </Box>
      {total > paging.pageSize && (
        <TablePagination component="div" count={total} page={page} rowsPerPage={paging.pageSize} rowsPerPageOptions={[]}
          onPageChange={(_, next) => { onPagingChange({ ...paging, page: next }); top.current?.scrollIntoView() }}
          getItemAriaLabel={(type) => (type === 'next' ? 'Sonraki sayfa' : 'Önceki sayfa')}
          labelDisplayedRows={({ from, to, count }) => `${from}–${to} / ${count}`} />
      )}
    </Box>
  )
}

function RecordCard({ content: c, onOpen, selected, onSelect }: {
  content: CardContent; onOpen?: () => void; selected: boolean; onSelect?: (on: boolean) => void
}) {
  const details = (c.details ?? []).filter(([, v]) => v != null && v !== false && v !== '')
  return (
    <Card component="li" sx={{ position: 'relative', p: 2, display: 'flex', flexDirection: 'column', ...(selected && { borderColor: 'primary.main', bgcolor: '#F4F8FF' }) }}>
      <Stack direction="row" spacing={1} sx={{ alignItems: 'flex-start' }}>
        {onSelect && (
          <Checkbox checked={selected} onChange={(e) => onSelect(e.target.checked)} slotProps={{ input: { 'aria-label': `${c.title} seç` } }}
            sx={{ m: -1, mr: 0, zIndex: 1 }} />
        )}
        <Box sx={{ flex: 1, minWidth: 0, overflowWrap: 'anywhere', opacity: c.muted ? 0.7 : 1 }}>
          {/* Düğmenin ::after katmanı kartı kaplar: kartın her yeri dokunulur, ekran okuyucu tek düğme görür. */}
          {onOpen ? (
            <ButtonBase onClick={onOpen} disableRipple sx={{
              typography: 'body1', fontWeight: 600, textAlign: 'left', position: 'static', overflowWrap: 'anywhere',
              '&::after': { content: '""', position: 'absolute', inset: 0, borderRadius: 'inherit' },
              '&.Mui-focusVisible::after': { outline: '2px solid', outlineColor: 'primary.main', outlineOffset: -2 },
              '&:active::after': { bgcolor: 'action.hover' },
            }}>{c.title}</ButtonBase>
          ) : <Typography sx={{ fontWeight: 600 }}>{c.title}</Typography>}
          {c.subtitle && <Typography variant="body2" color="textSecondary" component="div">{c.subtitle}</Typography>}
        </Box>
        {c.value != null && <Typography component="div" sx={{ fontWeight: 700, whiteSpace: 'nowrap', textAlign: 'right' }}>{c.value}</Typography>}
      </Stack>
      {details.length > 0 && (
        <Box component="dl" sx={{ m: 0, mt: 1.5, display: 'grid', gridTemplateColumns: 'repeat(3, minmax(0, 1fr))', columnGap: 1.5, rowGap: 1 }}>
          {details.map(([label, value, wide]) => (
            <Box key={label} sx={{ minWidth: 0, gridColumn: wide && '1 / -1' }}>
              <Typography component="dt" variant="caption" color="textSecondary">{label}</Typography>
              <Typography component="dd" variant="body2" sx={{ m: 0, overflowWrap: 'anywhere' }}>{value}</Typography>
            </Box>
          ))}
        </Box>
      )}
      {(c.chips || c.actions) && (
        <Stack direction="row" spacing={1} sx={{ mt: 'auto', pt: 1.5, alignItems: 'center' }}>
          <Stack direction="row" spacing={1} sx={{ flex: 1, flexWrap: 'wrap' }}>{c.chips}</Stack>
          {/* Simge düğmeleri parmakla rahat basılacak boyda (44 px). */}
          {c.actions && <Box sx={{ zIndex: 1, flexShrink: 0, mr: -1, my: -1, '& .MuiIconButton-root': { p: 1.5 } }}>{c.actions}</Box>}
        </Stack>
      )}
    </Card>
  )
}
