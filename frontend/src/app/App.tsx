import { QueryClient, QueryClientProvider } from '@tanstack/react-query'
import { BrowserRouter, Navigate, Outlet, Route, Routes } from 'react-router-dom'
import { CssBaseline, ThemeProvider } from '@mui/material'
import { theme } from './theme'
import { AuthProvider } from '../shared/auth/AuthContext'
import { ProtectedRoute } from '../shared/auth/ProtectedRoute'
import { SiteProvider, useSite } from '../shared/site/SiteContext'
import { AppLayout } from '../shared/layout/AppLayout'
import { LoginPage } from '../modules/auth/LoginPage'
import { DashboardPage } from '../modules/dashboard/DashboardPage'
import { SitesPage } from '../modules/sites/SitesPage'
import { BlocksPage } from '../modules/blocks/BlocksPage'
import { UnitsPage } from '../modules/units/UnitsPage'
import { MembersPage } from '../modules/members/MembersPage'
import { UsersPage } from '../modules/users/UsersPage'
import { AccrualsPage } from '../modules/accruals/AccrualsPage'
import { PaymentsPage } from '../modules/payments/PaymentsPage'
import { LedgerPage } from '../modules/ledger/LedgerPage'
import { UnitLedgerPage } from '../modules/ledger/UnitLedgerPage'
import { CashAccountsPage } from '../modules/treasury/CashAccountsPage'
import { CashEntriesPage } from '../modules/treasury/CashEntriesPage'
import { ReportsPage } from '../modules/reports/ReportsPage'
import { AnnouncementsPage } from '../modules/announcements/AnnouncementsPage'
import { DocumentsPage } from '../modules/documents/DocumentsPage'
import { PollsPage } from '../modules/polls/PollsPage'
import { PollDetailPage } from '../modules/polls/PollDetailPage'
import { AssembliesPage } from '../modules/assemblies/AssembliesPage'
import { AssemblyDetailPage } from '../modules/assemblies/AssemblyDetailPage'
import { ReservationsPage } from '../modules/reservations/ReservationsPage'
import { MaintenancePage } from '../modules/maintenance/MaintenancePage'
import { MaintenanceDetailPage } from '../modules/maintenance/MaintenanceDetailPage'
import { WorkTasksPage } from '../modules/work-tasks/WorkTasksPage'
import { WorkTaskDetailPage } from '../modules/work-tasks/WorkTaskDetailPage'
import { HelpPage } from '../modules/help/HelpPage'

const queryClient = new QueryClient({
  defaultOptions: { queries: { retry: 1, refetchOnWindowFocus: false, staleTime: 30_000 } },
})

/** Rol bazlı rota koruması. */
function RequireRole({ allow }: { allow: (s: ReturnType<typeof useSite>) => boolean }) {
  const site = useSite()
  if (site.loading) return null
  return allow(site) ? <Outlet /> : <Navigate to="/" replace />
}

export function App() {
  return (
    <ThemeProvider theme={theme}>
      <CssBaseline />
      <QueryClientProvider client={queryClient}>
        <BrowserRouter>
          <AuthProvider>
            <Routes>
              <Route path="/giris" element={<LoginPage />} />
              <Route element={<ProtectedRoute />}>
                <Route element={<SiteProvider><AppLayout /></SiteProvider>}>
                  <Route index element={<DashboardPage />} />
                  <Route path="duyurular" element={<AnnouncementsPage />} />
                  <Route path="belgeler" element={<DocumentsPage />} />
                  <Route path="anketler" element={<PollsPage />} />
                  <Route path="anketler/:id" element={<PollDetailPage />} />
                  <Route path="genel-kurul" element={<AssembliesPage />} />
                  <Route path="genel-kurul/:id" element={<AssemblyDetailPage />} />
                  <Route path="rezervasyonlar" element={<ReservationsPage />} />
                  <Route path="talepler" element={<MaintenancePage />} />
                  <Route path="talepler/:id" element={<MaintenanceDetailPage />} />
                  <Route path="yardim" element={<HelpPage />} />
                  <Route path="yardim/:slug" element={<HelpPage />} />
                  <Route element={<RequireRole allow={(s) => s.isStaff} />}>
                    <Route path="bloklar" element={<BlocksPage />} />
                    <Route path="birimler" element={<UnitsPage />} />
                    <Route path="uyeler" element={<MembersPage />} />
                    <Route path="gorevler" element={<WorkTasksPage />} />
                    <Route path="gorevler/:id" element={<WorkTaskDetailPage />} />
                  </Route>
                  <Route element={<RequireRole allow={(s) => s.isFinance} />}>
                    <Route path="tahakkuklar" element={<AccrualsPage />} />
                    <Route path="tahsilatlar" element={<PaymentsPage />} />
                    <Route path="cari" element={<LedgerPage />} />
                    <Route path="cari/:unitId" element={<UnitLedgerPage />} />
                    <Route path="kasa-banka" element={<CashAccountsPage />} />
                    <Route path="gelir-gider" element={<CashEntriesPage />} />
                    <Route path="raporlar" element={<ReportsPage />} />
                  </Route>
                  <Route element={<RequireRole allow={(s) => s.isSuperAdmin || s.canManage} />}>
                    <Route path="siteler" element={<SitesPage />} />
                  </Route>
                  <Route element={<RequireRole allow={(s) => s.isSuperAdmin} />}>
                    <Route path="kullanicilar" element={<UsersPage />} />
                  </Route>
                  <Route path="*" element={<Navigate to="/" replace />} />
                </Route>
              </Route>
            </Routes>
          </AuthProvider>
        </BrowserRouter>
      </QueryClientProvider>
    </ThemeProvider>
  )
}
