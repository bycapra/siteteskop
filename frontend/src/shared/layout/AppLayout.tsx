import { useState, type ReactNode } from 'react'
import { NavLink, Outlet, useLocation, useNavigate } from 'react-router-dom'
import {
  AppBar, Avatar, Box, Chip, Divider, Drawer, IconButton, List, ListItemButton, ListItemIcon, ListItemText,
  ListSubheader, Menu, MenuItem, Select, Stack, Toolbar, Typography, useMediaQuery, useTheme,
} from '@mui/material'
import MenuIcon from '@mui/icons-material/Menu'
import AssessmentIcon from '@mui/icons-material/AssessmentOutlined'
import DashboardOutlined from '@mui/icons-material/SpaceDashboardOutlined'
import ApartmentIcon from '@mui/icons-material/ApartmentOutlined'
import DomainIcon from '@mui/icons-material/DomainOutlined'
import MeetingRoomIcon from '@mui/icons-material/MeetingRoomOutlined'
import GroupsIcon from '@mui/icons-material/GroupsOutlined'
import ManageAccountsIcon from '@mui/icons-material/ManageAccountsOutlined'
import LogoutIcon from '@mui/icons-material/LogoutOutlined'
import ReceiptLongIcon from '@mui/icons-material/ReceiptLongOutlined'
import PaymentsIcon from '@mui/icons-material/PaymentsOutlined'
import WalletIcon from '@mui/icons-material/AccountBalanceWalletOutlined'
import BankIcon from '@mui/icons-material/AccountBalanceOutlined'
import SwapVertIcon from '@mui/icons-material/SwapVertOutlined'
import CampaignIcon from '@mui/icons-material/CampaignOutlined'
import MenuBookIcon from '@mui/icons-material/MenuBookOutlined'
import EventIcon from '@mui/icons-material/EventAvailableOutlined'
import BuildIcon from '@mui/icons-material/BuildOutlined'
import TaskIcon from '@mui/icons-material/TaskAltOutlined'
import FolderIcon from '@mui/icons-material/FolderOutlined'
import { useUnreadAnnouncements } from '../../modules/announcements/queries'
import { useMaintenanceSummary } from '../../modules/maintenance/queries'
import { useWorkTaskSummary } from '../../modules/work-tasks/queries'
import { NAVY } from '../../app/theme'
import { useAuth } from '../auth/AuthContext'
import { useSite } from '../site/SiteContext'
import { roleLabels } from '../i18n/tr'

const DRAWER = 264

interface NavItem { to: string; label: string; icon: ReactNode; show: (s: ReturnType<typeof useSite>) => boolean; badge?: 'announcements' | 'maintenance' | 'workTasks' }

const mainNav: NavItem[] = [
  { to: '/', label: 'Genel Bakış', icon: <DashboardOutlined />, show: () => true },
  { to: '/duyurular', label: 'Duyurular', icon: <CampaignIcon />, show: (s) => !!s.activeSite, badge: 'announcements' },
  { to: '/belgeler', label: 'Belgeler', icon: <FolderIcon />, show: (s) => !!s.activeSite },
  { to: '/talepler', label: 'Arıza & Talepler', icon: <BuildIcon />, show: (s) => !!s.activeSite, badge: 'maintenance' },
  { to: '/gorevler', label: 'Görevler', icon: <TaskIcon />, show: (s) => s.isStaff, badge: 'workTasks' },
  { to: '/rezervasyonlar', label: 'Rezervasyonlar', icon: <EventIcon />, show: (s) => !!s.activeSite },
  { to: '/bloklar', label: 'Bloklar', icon: <DomainIcon />, show: (s) => s.isStaff },
  { to: '/birimler', label: 'Bağımsız Bölümler', icon: <MeetingRoomIcon />, show: (s) => s.isStaff },
  { to: '/uyeler', label: 'Sakinler & Üyeler', icon: <GroupsIcon />, show: (s) => s.isStaff },
  { to: '/tahakkuklar', label: 'Aidat & Tahakkuk', icon: <ReceiptLongIcon />, show: (s) => s.isFinance },
  { to: '/tahsilatlar', label: 'Tahsilatlar', icon: <PaymentsIcon />, show: (s) => s.isFinance },
  { to: '/cari', label: 'Daire Carileri', icon: <WalletIcon />, show: (s) => s.isFinance },
  { to: '/gelir-gider', label: 'Gelir & Gider', icon: <SwapVertIcon />, show: (s) => s.isFinance },
  { to: '/kasa-banka', label: 'Kasa & Banka', icon: <BankIcon />, show: (s) => s.isFinance },
  { to: '/raporlar', label: 'Raporlar', icon: <AssessmentIcon />, show: (s) => s.isFinance },
]
const helpNav: NavItem[] = [
  { to: '/yardim', label: 'Kullanım Kılavuzu', icon: <MenuBookIcon />, show: () => true },
]
const adminNav: NavItem[] = [
  { to: '/siteler', label: 'Siteler', icon: <ApartmentIcon />, show: (s) => s.isSuperAdmin || s.canManage },
  { to: '/kullanicilar', label: 'Kullanıcılar', icon: <ManageAccountsIcon />, show: (s) => s.isSuperAdmin },
]

function Brand() {
  return (
    <Stack direction="row" spacing={1.5} sx={{ alignItems: 'center', px: 2.5, height: 72 }}>
      <Box sx={{ width: 36, height: 36, borderRadius: 2.5, display: 'grid', placeItems: 'center', background: 'linear-gradient(135deg,#3B82F6,#1D4ED8)', color: '#fff' }}>
        <ApartmentIcon fontSize="small" />
      </Box>
      <Typography variant="h6" sx={{ color: '#fff', letterSpacing: '-0.02em' }}>Siteteskop</Typography>
    </Stack>
  )
}

function NavSection({ title, items, onNavigate }: { title?: string; items: NavItem[]; onNavigate: () => void }) {
  const site = useSite()
  const unread = useUnreadAnnouncements()
  const maintenance = useMaintenanceSummary()
  // Yönetim kadrosuna yeni (açık) talepler, sakine onayını bekleyen talepleri.
  const maintenanceBadge = site.isStaff ? maintenance.data?.open : maintenance.data?.awaitingMyConfirmation
  const workTasks = useWorkTaskSummary()
  const workTasksBadge = workTasks.data?.openForMe
  const visible = items.filter((i) => i.show(site))
  if (!visible.length) return null
  return (
    <List
      component="nav"
      aria-label={title ?? 'Menü'}
      subheader={title ? <ListSubheader sx={{ bgcolor: 'transparent', color: 'rgba(255,255,255,.5)', lineHeight: '32px', fontSize: 12, fontWeight: 700, letterSpacing: '.08em', textTransform: 'uppercase' }}>{title}</ListSubheader> : undefined}
      sx={{ px: 1.5, py: 0.5 }}
    >
      {visible.map((i) => (
        <ListItemButton
          key={i.to}
          component={NavLink}
          to={i.to}
          end={i.to === '/'}
          onClick={onNavigate}
          sx={{
            borderRadius: 2.5, mb: 0.5, minHeight: 44, color: 'rgba(255,255,255,.72)',
            transition: 'background-color .2s, color .2s',
            '& .MuiListItemIcon-root': { color: 'inherit', minWidth: 40 },
            '&:hover': { bgcolor: 'rgba(255,255,255,.07)', color: '#fff' },
            '&.active': { bgcolor: 'rgba(59,130,246,.22)', color: '#fff', boxShadow: 'inset 3px 0 0 #60A5FA' },
          }}
        >
          <ListItemIcon>{i.icon}</ListItemIcon>
          <ListItemText primary={i.label} slotProps={{ primary: { sx: { fontWeight: 600, fontSize: 14.5 } } }} />
          {i.badge === 'announcements' && !!unread.data && (
            <Chip size="small" label={unread.data > 99 ? '99+' : unread.data} aria-label={`${unread.data} okunmamış duyuru`}
              sx={{ height: 20, minWidth: 24, fontSize: 11.5, fontWeight: 700, bgcolor: '#3B82F6', color: '#fff' }} />
          )}
          {i.badge === 'maintenance' && !!maintenanceBadge && (
            <Chip size="small" label={maintenanceBadge > 99 ? '99+' : maintenanceBadge}
              aria-label={site.isStaff ? `${maintenanceBadge} açık talep` : `${maintenanceBadge} talep onayınızı bekliyor`}
              sx={{ height: 20, minWidth: 24, fontSize: 11.5, fontWeight: 700, bgcolor: site.isStaff ? '#3B82F6' : '#059669', color: '#fff' }} />
          )}
          {i.badge === 'workTasks' && !!workTasksBadge && (
            <Chip size="small" label={workTasksBadge > 99 ? '99+' : workTasksBadge} aria-label={`${workTasksBadge} bekleyen ya da gecikmiş görev`}
              sx={{ height: 20, minWidth: 24, fontSize: 11.5, fontWeight: 700, bgcolor: '#3B82F6', color: '#fff' }} />
          )}
        </ListItemButton>
      ))}
    </List>
  )
}

export function AppLayout() {
  const theme = useTheme()
  const desktop = useMediaQuery(theme.breakpoints.up('md'))
  const [open, setOpen] = useState(false)
  const [anchor, setAnchor] = useState<HTMLElement | null>(null)
  const { user, logout } = useAuth()
  const site = useSite()
  const nav = useNavigate()
  useLocation()

  const initials = (user?.fullName ?? '?').split(' ').map((p) => p[0]).slice(0, 2).join('').toUpperCase()
  const roleText = site.isSuperAdmin ? roleLabels.SuperAdmin : site.role ? roleLabels[site.role] : ''

  const drawer = (
    <Box sx={{ height: '100%', display: 'flex', flexDirection: 'column', background: `linear-gradient(180deg, ${NAVY} 0%, #0F2A66 100%)` }}>
      <Brand />
      <Divider sx={{ borderColor: 'rgba(255,255,255,.08)' }} />
      <Box sx={{ flex: 1, overflowY: 'auto', py: 1 }}>
        <NavSection items={mainNav} onNavigate={() => setOpen(false)} />
        <NavSection title="Yönetim" items={adminNav} onNavigate={() => setOpen(false)} />
        <NavSection title="Yardım" items={helpNav} onNavigate={() => setOpen(false)} />
      </Box>
      <Box sx={{ p: 2, color: 'rgba(255,255,255,.45)', fontSize: 12 }}>© Siteteskop</Box>
    </Box>
  )

  return (
    <Box sx={{ display: 'flex', minHeight: '100%' }}>
      <Box component="aside" className="no-print" sx={{ width: { md: DRAWER }, flexShrink: 0 }}>
        <Drawer
          variant={desktop ? 'permanent' : 'temporary'}
          open={desktop || open}
          onClose={() => setOpen(false)}
          ModalProps={{ keepMounted: true }}
          slotProps={{ paper: { sx: { width: DRAWER, border: 0 } } }}
        >
          {drawer}
        </Drawer>
      </Box>

      <Box sx={{ flex: 1, minWidth: 0, display: 'flex', flexDirection: 'column' }}>
        <AppBar position="sticky" elevation={0} color="inherit" className="no-print" sx={{ bgcolor: 'rgba(255,255,255,.85)', backdropFilter: 'blur(10px)', borderBottom: '1px solid', borderColor: 'divider' }}>
          <Toolbar sx={{ gap: 1.5, minHeight: 72 }}>
            {!desktop && (
              <IconButton edge="start" aria-label="Menüyü aç" onClick={() => setOpen(true)}><MenuIcon /></IconButton>
            )}
            {site.sites.length > 0 ? (
              <Select
                size="small"
                value={site.activeSite?.id ?? ''}
                onChange={(e) => site.setActiveSiteId(e.target.value)}
                inputProps={{ 'aria-label': 'Aktif site' }}
                startAdornment={<ApartmentIcon fontSize="small" sx={{ mr: 1, color: 'primary.main' }} />}
                sx={{ minWidth: { xs: 140, sm: 260 }, maxWidth: 320, fontWeight: 600, bgcolor: '#F4F7FD' }}
              >
                {site.sites.map((s) => <MenuItem key={s.id} value={s.id}>{s.name}</MenuItem>)}
              </Select>
            ) : (
              <Typography color="text.secondary">Henüz bir siteye üye değilsiniz</Typography>
            )}
            <Box sx={{ flex: 1 }} />
            {roleText && <Chip label={roleText} size="small" color="primary" variant="outlined" sx={{ display: { xs: 'none', sm: 'inline-flex' } }} />}
            <IconButton aria-label="Hesap menüsü" onClick={(e) => setAnchor(e.currentTarget)} sx={{ p: 0.5 }}>
              <Avatar sx={{ width: 38, height: 38, bgcolor: 'primary.main', fontSize: 14, fontWeight: 700 }}>{initials}</Avatar>
            </IconButton>
            <Menu anchorEl={anchor} open={!!anchor} onClose={() => setAnchor(null)} slotProps={{ paper: { sx: { minWidth: 220, mt: 1 } } }}>
              <Box sx={{ px: 2, py: 1 }}>
                <Typography sx={{ fontWeight: 700 }}>{user?.fullName}</Typography>
                <Typography variant="body2" color="text.secondary">{user?.email}</Typography>
              </Box>
              <Divider />
              <MenuItem onClick={async () => { setAnchor(null); await logout(); nav('/giris') }} sx={{ py: 1.25, gap: 1.5 }}>
                <LogoutIcon fontSize="small" /> Çıkış yap
              </MenuItem>
            </Menu>
          </Toolbar>
        </AppBar>

        <Box component="main" sx={{ p: { xs: 2, sm: 3, lg: 4 }, maxWidth: 1400, width: '100%', mx: 'auto' }}>
          <Outlet />
        </Box>
      </Box>
    </Box>
  )
}
