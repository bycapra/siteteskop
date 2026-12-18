import type { ResidencyType, SiteRole } from '../../shared/api/types'

/** Bölüm ilişkisinin varsayılanı: Kiracı rolü → Kiracı, diğer tüm roller → Malik. */
export const relationForRole = (role: SiteRole): ResidencyType => (role === 'Tenant' ? 'Tenant' : 'Owner')
