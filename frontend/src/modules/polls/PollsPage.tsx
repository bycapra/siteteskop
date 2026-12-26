import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { type GridColDef, type GridPaginationModel } from '@mui/x-data-grid'
import { Alert, Box, Button, Chip, MenuItem, Stack, TextField, Typography } from '@mui/material'
import AddIcon from '@mui/icons-material/Add'
import PollIcon from '@mui/icons-material/HowToVoteOutlined'
import { getErrorMessage } from '../../shared/api/errors'
import type { PollListItem, PollStatus } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { fmtDateTime, pollAudienceLabels, pollStatusLabels, pollStatuses } from '../../shared/i18n/tr'
import { DataList, type CardContent } from '../../shared/ui/DataList'
import { EmptyState } from '../../shared/ui/EmptyState'
import { FilterBar } from '../../shared/ui/FilterBar'
import { PageHeader } from '../../shared/ui/PageHeader'
import { PollFormDialog } from './PollFormDialog'
import { PollStatusChip } from './PollStatusChip'
import { turnoutText, usePolls } from './queries'

export function PollsPage() {
  // Site değişince filtre ve sayfa sıfırlansın.
  const { activeSite } = useSite()
  return <Polls key={activeSite?.id} />
}

function Polls() {
  const navigate = useNavigate()
  const { activeSite, canManage, isFinance } = useSite()
  const [status, setStatus] = useState<PollStatus | ''>('')
  const [paging, setPaging] = useState<GridPaginationModel>({ page: 0, pageSize: 25 })
  const [formOpen, setFormOpen] = useState(false)
  const polls = usePolls({ status, ...paging })
  const open = (row: PollListItem) => navigate(`/anketler/${row.id}`)

  const awaiting = (row: PollListItem) => row.awaitingMyVote && <Chip size="small" color="warning" label="Oyunuz bekleniyor" />
  const card = (row: PollListItem): CardContent => ({
    title: row.question,
    chips: <><PollStatusChip status={row.status} />{awaiting(row)}</>,
    details: [['Katılım', turnoutText(row)], ['Bitiş', fmtDateTime(row.endsAt)], ['Oy verenler', pollAudienceLabels[row.audience]]],
    muted: row.status === 'Cancelled',
  })
  const columns: GridColDef<PollListItem>[] = [
    { field: 'question', headerName: 'Soru', flex: 1, minWidth: 260, sortable: false, renderCell: ({ row }) => (
      <Box sx={{ minWidth: 0, whiteSpace: 'normal', overflowWrap: 'anywhere', lineHeight: 1.35 }}>
        <Typography variant="body2" sx={{ fontWeight: 600 }}>{row.question}</Typography>
      </Box>
    ) },
    { field: 'status', headerName: 'Durum', width: 230, sortable: false,
      renderCell: ({ row }) => <Stack direction="row" spacing={1}><PollStatusChip status={row.status} />{awaiting(row)}</Stack> },
    { field: 'audience', headerName: 'Kimler oy verebilir', width: 160, sortable: false, valueFormatter: (v: PollListItem['audience']) => pollAudienceLabels[v] },
    { field: 'endsAt', headerName: 'Bitiş', width: 170, sortable: false, valueFormatter: (v: string) => fmtDateTime(v) },
    { field: 'votedUnits', headerName: 'Katılım', width: 130, sortable: false, renderCell: ({ row }) => turnoutText(row) },
  ]
  const empty = (
    <EmptyState icon={<PollIcon />} title={status ? 'Anket bulunamadı' : 'Henüz anket yok'}
      text={status ? 'Durum filtresini değiştirin.' : canManage ? '“Yeni anket” ile ilk anketi hazırlayın.' : 'Yönetim oy verebileceğiniz bir anket açtığında burada görünür.'} />
  )

  return (
    <>
      <PageHeader help="15-anketler" title="Anketler" subtitle={activeSite?.name} actions={canManage &&
        <Button variant="contained" startIcon={<AddIcon />} onClick={() => setFormOpen(true)}>Yeni anket</Button>} />
      <FilterBar>
        <TextField select label="Durum" value={status} onChange={(e) => { setStatus(e.target.value as PollStatus | ''); setPaging((p) => ({ ...p, page: 0 })) }}>
          <MenuItem value="">Tümü</MenuItem>
          {pollStatuses.filter((s) => isFinance || s !== 'Draft').map((s) => <MenuItem key={s} value={s}>{pollStatusLabels[s]}</MenuItem>)}
        </TextField>
      </FilterBar>
      {polls.error && <Alert severity="error" sx={{ mb: 2 }}>{getErrorMessage(polls.error)}</Alert>}
      <DataList rows={polls.data?.items ?? []} columns={columns} loading={polls.isLoading || polls.isFetching}
        rowCount={polls.data?.totalCount ?? 0} paginationMode="server" paging={paging} onPagingChange={setPaging} getRowHeight={() => 'auto'}
        card={card} onOpen={open} onRowClick={({ row }) => open(row)} empty={polls.isError ? null : empty}
        sx={{ '--DataGrid-overlayHeight': '300px', '& .MuiDataGrid-row': { cursor: 'pointer' }, '& .MuiDataGrid-cell': { display: 'flex', alignItems: 'center', py: 1.25 } }} />
      {formOpen && <PollFormDialog poll={null} onClose={() => setFormOpen(false)} onSaved={(id) => navigate(`/anketler/${id}`)} />}
    </>
  )
}
