import { useState } from 'react'
import { Link as RouterLink, useNavigate, useParams } from 'react-router-dom'
import { useMutation, useQueryClient } from '@tanstack/react-query'
import { Alert, Button, Card, Skeleton, Stack, Tab, Tabs, TextField, Typography } from '@mui/material'
import ArrowBackIcon from '@mui/icons-material/ArrowBack'
import { api } from '../../shared/api/client'
import { getErrorMessage } from '../../shared/api/errors'
import { invalidateAssemblies } from '../../shared/api/invalidate'
import type { Assembly, AssemblyEvent } from '../../shared/api/types'
import { useSite } from '../../shared/site/SiteContext'
import { assemblyEventLabels, assemblyKindLabels, fmtDateTime } from '../../shared/i18n/tr'
import { ConfirmDialog } from '../../shared/ui/ConfirmDialog'
import { FormDialog } from '../../shared/ui/FormDialog'
import { PageHeader } from '../../shared/ui/PageHeader'
import { AgendaTab } from './AgendaTab'
import { AssemblyFormDialog } from './AssemblyFormDialog'
import { AssemblyStatusChip } from './AssemblyChips'
import { AttendanceTab } from './AttendanceTab'
import { DocumentsButton } from './DocumentsButton'
import { OwnersTab } from './OwnersTab'
import { CALL_NOTICE, SHORT_NOTICE, assembliesUrl, isShortNotice, useAssembly, useAssemblyChange } from './queries'

type Action = 'delete' | 'call' | 'start' | 'adjourn' | 'complete'
type ReasonAction = 'cancel' | 'reopen'
type View = 'gundem' | 'malikler' | 'katilim' | 'gecmis'

export function AssemblyDetailPage() {
  const { id } = useParams()
  const assembly = useAssembly(id)
  return (
    <>
      <Button component={RouterLink} to="/genel-kurul" startIcon={<ArrowBackIcon />} color="inherit" sx={{ mb: 1 }}>Genel Kurul</Button>
      {assembly.error && !assembly.data && <Alert severity="error">{getErrorMessage(assembly.error)}</Alert>}
      {assembly.isLoading && <Skeleton variant="rounded" height={320} />}
      {assembly.data && <Detail key={assembly.data.id} assembly={assembly.data} />}
    </>
  )
}

function confirmText(a: Assembly, action: Action): { title: string; text: string; label: string } {
  const m = a.management
  const unknown = m?.owners.filter((o) => !o.name).length ?? 0
  switch (action) {
    case 'delete': return { title: 'Taslağı sil', text: 'Taslak toplantı, gündemi ve malik listesiyle silinecek. Bu işlem geri alınamaz.', label: 'Sil' }
    case 'call': return {
      title: 'Çağrı yap', label: 'Çağrı yap',
      text: `Malikler toplantıyı ve gündemi görecek. ${CALL_NOTICE}${isShortNotice(a.firstAt) ? ` ${SHORT_NOTICE}` : ''}`,
    }
    case 'start': return {
      title: 'Toplantıyı başlat', label: 'Toplantıyı başlat',
      text: `Malik listesi, tarih ve gündem artık değiştirilemez. Bu işlem geri alınamaz.${m?.rosterOutdated ? ' Dikkat: malik listesi güncel kayıtlardan farklı, önce “Malikler” sekmesinden yenileyin.' : ''}${unknown ? ` ${unknown} bölümün maliki yazılmamış.` : ''}`,
    }
    case 'adjourn': return {
      title: 'İkinci toplantıya bırak', label: 'İkinci toplantıya bırak',
      text: `İlk toplantının katılımı saklanır, ikinci toplantı boş katılımla başlar (${fmtDateTime(a.secondAt)}). İlk toplantıda girilen oylar silinir. Bu işlem geri alınamaz.`,
    }
    case 'complete': return { title: 'Toplantıyı tamamla', label: 'Tamamla', text: 'Karar metinleri, sonuçlar ve oy toplamları sitenin bütün üyelerine açılır. Malik adları ve kimin ne oy verdiği gösterilmez.' }
  }
}

function Detail({ assembly: a }: { assembly: Assembly }) {
  const qc = useQueryClient()
  const navigate = useNavigate()
  const { canManage } = useSite()
  const m = a.management
  const rounds = m?.rounds ?? []
  const [view, setView] = useState<View>(a.status === 'Open' && rounds.at(-1)?.attendance.length === 0 ? 'katilim' : 'gundem')
  const [editing, setEditing] = useState(false)
  const [reasonFor, setReasonFor] = useState<ReasonAction | null>(null)
  // Pencere kapanırken metni değişmesin diye son işlem tutulur.
  const [confirm, setConfirm] = useState<{ action: Action; open: boolean }>({ action: 'call', open: false })
  const ask = (action: Action) => { change.reset(); setConfirm({ action, open: true }) }
  const closeConfirm = () => setConfirm((c) => ({ ...c, open: false }))
  const change = useAssemblyChange<Exclude<Action, 'delete'>>(a.id, (action) => api.post<Assembly>(`${assembliesUrl}/${a.id}/${action}`))
  const remove = useMutation({
    mutationFn: () => api.delete(`${assembliesUrl}/${a.id}`),
    onSuccess: () => { navigate('/genel-kurul', { replace: true }); invalidateAssemblies(qc) },
    onSettled: closeConfirm,
  })
  const run = (action: Action) => {
    if (action === 'delete') remove.mutate()
    else change.mutate(action, {
      onSuccess: () => { if (action === 'start' || action === 'adjourn') setView('katilim') },
      onSettled: closeConfirm,
    })
  }
  const text = confirmText(a, confirm.action)
  const error = change.error ?? remove.error
  const pending = a.agenda.some((i) => i.decisionType !== 'Info' && !i.saved)
  const second = a.secondLocation ?? a.location
  // Sekme durumla birlikte kaybolabilir (ör. katılım yalnız başlamış toplantıda vardır).
  const tab: View = (view === 'katilim' && rounds.length === 0) || (view === 'gecmis' && !m?.events.length) ? 'gundem' : view

  return (
    <>
      <PageHeader title={a.title} help="16-genel-kurul" actions={(canManage || m) && <>
        {canManage && a.status === 'Draft' && <Button color="error" onClick={() => ask('delete')}>Sil</Button>}
        {canManage && (a.status === 'Called' || (a.status === 'Open' && !a.completedAt)) && <Button color="error" onClick={() => setReasonFor('cancel')}>İptal et</Button>}
        {canManage && (a.status === 'Draft' || a.status === 'Called') && <Button variant="outlined" onClick={() => setEditing(true)}>Düzenle</Button>}
        {canManage && a.status === 'Completed' && <Button variant="outlined" onClick={() => setReasonFor('reopen')}>Düzeltmeye aç</Button>}
        {m && a.calledAt && <DocumentsButton assembly={a} />}
        {canManage && m?.canAdjourn && <Button variant="outlined" onClick={() => ask('adjourn')}>İkinci toplantıya bırak</Button>}
        {canManage && a.status === 'Draft' && <Button variant="contained" onClick={() => ask('call')}>Çağrı yap</Button>}
        {canManage && a.status === 'Called' && <Button variant="contained" onClick={() => ask('start')}>Toplantıyı başlat</Button>}
        {canManage && a.status === 'Open' && <Button variant="contained" disabled={pending} onClick={() => ask('complete')}>Tamamla</Button>}
      </>} />
      {error && <Alert severity="error" sx={{ mb: 2 }} onClose={() => { change.reset(); remove.reset() }}>{getErrorMessage(error)}</Alert>}

      <Card sx={{ p: 2.5, mb: 2.5 }}>
        <Stack direction="row" sx={{ alignItems: 'center', flexWrap: 'wrap', columnGap: 2, rowGap: 1 }}>
          <AssemblyStatusChip status={a.status} />
          <Typography variant="body2" color="textSecondary">{assemblyKindLabels[a.kind]} genel kurul</Typography>
        </Stack>
        <Typography sx={{ mt: 1.5, overflowWrap: 'anywhere' }}><b>İlk toplantı:</b> {fmtDateTime(a.firstAt)}, {a.location}</Typography>
        <Typography sx={{ mt: 0.5, overflowWrap: 'anywhere' }}><b>İkinci toplantı:</b> {fmtDateTime(a.secondAt)}, {second}</Typography>
        <Typography variant="body2" color="textSecondary" sx={{ mt: 0.5 }}>
          {a.round === 2 ? 'İlk toplantıda yeter sayı sağlanamadı; ikinci toplantıya geçildi.' : 'İkinci toplantı, ilkinde yeter sayı sağlanamazsa yapılır.'}
        </Typography>
        {a.status === 'Called' && <Alert severity="info" sx={{ mt: 2 }}>{m ? CALL_NOTICE : 'Bu sayfa bilgi içindir, yasal çağrı yerine geçmez. Oylar toplantıda verilir.'}</Alert>}
        {m && a.status === 'Called' && a.calledAt && isShortNotice(a.firstAt, a.calledAt) && <Alert severity="warning" sx={{ mt: 1.5 }}>Çağrı ile ilk toplantı arasında 15 günden az var.</Alert>}
        {a.status === 'Open' && a.completedAt && <Alert severity="warning" sx={{ mt: 2 }}>{m ? 'Toplantı düzeltmeye açık. Yeniden tamamlanana kadar kararlar üyelere görünmez.' : 'Kararlar düzeltiliyor; tamamlanınca burada görünür.'}</Alert>}
      </Card>

      {m && <Tabs value={tab} onChange={(_, v: View) => setView(v)} variant="scrollable" allowScrollButtonsMobile sx={{ mb: 2.5, borderBottom: 1, borderColor: 'divider' }}>
        <Tab value="gundem" label="Gündem" />
        <Tab value="malikler" label="Malikler" />
        {rounds.length > 0 && <Tab value="katilim" label="Katılım" />}
        {m.events.length > 0 && <Tab value="gecmis" label="Geçmiş" />}
      </Tabs>}
      {tab === 'gundem' && <AgendaTab assembly={a} management={m} />}
      {m && tab === 'malikler' && <OwnersTab assembly={a} management={m} />}
      {m && tab === 'katilim' && <AttendanceTab key={a.round} assembly={a} management={m} />}
      {m && tab === 'gecmis' && <History events={m.events} />}

      {editing && <AssemblyFormDialog assembly={a} onClose={() => setEditing(false)} onSaved={() => setEditing(false)} />}
      {reasonFor && <ReasonDialog assembly={a} action={reasonFor} onClose={() => setReasonFor(null)} />}
      <ConfirmDialog open={confirm.open} title={text.title} text={text.text} confirmLabel={text.label} confirmColor={confirm.action === 'delete' ? 'error' : 'primary'}
        loading={change.isPending || remove.isPending} onConfirm={() => confirm.open && run(confirm.action)} onClose={closeConfirm} />
    </>
  )
}

function History({ events }: { events: AssemblyEvent[] }) {
  return (
    <Stack component="ol" spacing={1.5} sx={{ m: 0, p: 0, listStyle: 'none', maxWidth: 760 }}>
      {events.map((e) => (
        <Card key={e.at} component="li" sx={{ p: 2, overflowWrap: 'anywhere' }}>
          <Typography sx={{ fontWeight: 600 }}>{assemblyEventLabels[e.kind]}</Typography>
          <Typography variant="body2" color="textSecondary">{fmtDateTime(e.at)}{e.byName && ` · ${e.byName}`}</Typography>
          {e.note && <Typography variant="body2" sx={{ mt: 0.5, whiteSpace: 'pre-line' }}>{e.note}</Typography>}
        </Card>
      ))}
    </Stack>
  )
}

function ReasonDialog({ assembly, action, onClose }: { assembly: Assembly; action: ReasonAction; onClose: () => void }) {
  const [reason, setReason] = useState('')
  const save = useAssemblyChange<void>(assembly.id, () => api.post<Assembly>(`${assembliesUrl}/${assembly.id}/${action}`, { reason: reason.trim() }), onClose)
  const cancel = action === 'cancel'
  return (
    <FormDialog open maxWidth="xs" title={cancel ? 'Toplantıyı iptal et' : 'Düzeltmeye aç'} submitLabel={cancel ? 'İptal et' : 'Düzeltmeye aç'} submitting={save.isPending}
      error={save.error ? getErrorMessage(save.error) : null} onClose={onClose} onSubmit={() => reason.trim() && save.mutate()}>
      <Typography sx={{ mb: 2 }}>
        {cancel ? 'Malikler toplantıyı “İptal” olarak görür. Bu işlem geri alınamaz.' : 'Kararlar, toplantı yeniden tamamlanana kadar üyelerden gizlenir. Gerekçe geçmişte kalır.'}
      </Typography>
      <TextField fullWidth required autoFocus multiline minRows={2} label="Gerekçe" value={reason} onChange={(e) => setReason(e.target.value)} slotProps={{ htmlInput: { maxLength: 1000 } }} />
    </FormDialog>
  )
}
