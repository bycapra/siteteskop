import type { ManagementType, ResidencyType, SiteRole, UnitType } from '../api/types'

export const roleLabels: Record<SiteRole | 'SuperAdmin', string> = {
  SuperAdmin: 'Sistem Yöneticisi',
  SiteManager: 'Site Yöneticisi',
  Accountant: 'Muhasebeci',
  Staff: 'Personel',
  Owner: 'Kat Maliki',
  Tenant: 'Kiracı',
}

export const managementTypeLabels: Record<ManagementType, string> = {
  Apartment: 'Apartman',
  Complex: 'Site (Yerleşke)',
  BusinessCenter: 'İş Merkezi',
  Mixed: 'Karma',
}

export const unitTypeLabels: Record<UnitType, string> = {
  Apartment: 'Daire',
  Shop: 'Dükkan',
  Office: 'Ofis',
  Storage: 'Depo',
  Parking: 'Otopark',
  Other: 'Diğer',
}

export const siteRoles: SiteRole[] = ['SiteManager', 'Accountant', 'Staff', 'Owner', 'Tenant']
export const managementTypes: ManagementType[] = ['Apartment', 'Complex', 'BusinessCenter', 'Mixed']
export const unitTypes: UnitType[] = ['Apartment', 'Shop', 'Office', 'Storage', 'Parking', 'Other']

export const fmtDate = (iso: string | null) =>
  iso ? new Date(iso).toLocaleDateString('tr-TR', { day: '2-digit', month: 'short', year: 'numeric' }) : '—'
export const fmtNumber = (n: number, digits = 0) =>
  n.toLocaleString('tr-TR', { maximumFractionDigits: digits })

export const residencyLabels: Record<ResidencyType, string> = { Owner: 'Malik', Tenant: 'Kiracı' }
export const residencyTypes: ResidencyType[] = ['Owner', 'Tenant']

/** "2026-01-15" (tarih) -> "15 Oca 2026"; saat dilimi kayması olmaması için elle ayrıştırılır. */
export const fmtDay = (d: string | null) => {
  if (!d) return '—'
  const [y, m, day] = d.split('-').map(Number)
  return new Date(y, m - 1, day).toLocaleDateString('tr-TR', { day: '2-digit', month: 'short', year: 'numeric' })
}
export const todayIso = () => {
  const n = new Date()
  return `${n.getFullYear()}-${String(n.getMonth() + 1).padStart(2, '0')}-${String(n.getDate()).padStart(2, '0')}`
}
