import { useState } from 'react'
import { Tab, Tabs } from '@mui/material'
import { useSite } from '../../shared/site/SiteContext'
import { PageHeader } from '../../shared/ui/PageHeader'
import { TodayTab } from './TodayTab'
import { TasksTab } from './TasksTab'
import { HistoryTab } from './HistoryTab'

type View = 'today' | 'tasks' | 'history'

/** Görevler: Bugün (herkes), Görevler (site yöneticisi), Geçmiş. Yönetimin iç takibi; sakinler görmez. */
export function WorkTasksPage() {
  const { canManage } = useSite()
  const [view, setView] = useState<View>('today')
  return (
    <>
      <PageHeader help="13-gorevler" title="Görevler" subtitle="Tekrar eden ve tek seferlik işlerin takibi" />
      <Tabs value={view} onChange={(_, v: View) => setView(v)} sx={{ mb: 3, borderBottom: 1, borderColor: 'divider' }}>
        <Tab value="today" label="Bugün" />
        {canManage && <Tab value="tasks" label="Görevler" />}
        <Tab value="history" label="Geçmiş" />
      </Tabs>
      {view === 'today' && <TodayTab />}
      {view === 'tasks' && canManage && <TasksTab />}
      {view === 'history' && <HistoryTab />}
    </>
  )
}
