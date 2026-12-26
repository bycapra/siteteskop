import type {
  AssemblyEventKind, AssemblyKind, AssemblyResult, AssemblyStatus, DecisionType, QuorumState, VoteChoice,
  AccrualKind, AccrualStatus, AllocationKind, AmountBasis, AnnouncementImportance, AnnouncementStatus, CashAccountType, MaintenanceEventKind, MaintenancePriority, MaintenanceStatus, CashEntryKind, CashEntryStatus, DistributionMethod, LedgerEntryType, ManagementType, PaymentMethod,
  DocumentVisibility, PaymentStatus, PollAudience, PollStatus, ResidencyType, SiteRole, UnitType, OccurrenceStatus, ScheduleFrequency, WorkTaskKind,
} from '../api/types'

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
/** Site saatiyle bugün (YYYY-MM-DD): Türkiye UTC+3, yaz saati yok; sunucunun SiteClock'u ile aynı gün. */
export const todayIso = () => new Date(Date.now() + 3 * 60 * 60 * 1000).toISOString().slice(0, 10)

// ---------- Aidat / tahakkuk ----------

export const accrualKindLabels: Record<AccrualKind, string> = { Dues: 'Aidat', Extra: 'Ek ödeme', Other: 'Diğer' }
export const accrualKinds: AccrualKind[] = ['Dues', 'Extra', 'Other']
export const methodLabels: Record<DistributionMethod, string> = {
  Equal: 'Eşit', GrossArea: 'Brüt m²', NetArea: 'Net m²', LandShare: 'Arsa payı',
}
export const methods: DistributionMethod[] = ['Equal', 'GrossArea', 'NetArea', 'LandShare']
export const basisLabels: Record<AmountBasis, string> = { Total: 'Toplam tutar', PerUnit: 'Birim tutar' }
export const accrualStatusLabels: Record<AccrualStatus, string> = { Active: 'Geçerli', Reversed: 'İptal edildi', Reversal: 'İptal kaydı' }
export const monthNames = ['Ocak', 'Şubat', 'Mart', 'Nisan', 'Mayıs', 'Haziran', 'Temmuz', 'Ağustos', 'Eylül', 'Ekim', 'Kasım', 'Aralık']

/** Para: 1.234,56 ₺ */
export const fmtMoney = (n: number) =>
  n.toLocaleString('tr-TR', { style: 'currency', currency: 'TRY', minimumFractionDigits: 2, maximumFractionDigits: 2 })
export const fmtPeriod = (year: number | null, month: number | null) =>
  year && month ? `${monthNames[month - 1]} ${year}` : '—'

// ---------- Tahsilat / cari ----------

export const paymentMethodLabels: Record<PaymentMethod, string> = {
  Cash: 'Nakit', BankTransfer: 'Havale/EFT', CreditCard: 'Kredi kartı', Other: 'Diğer',
}
export const paymentMethods: PaymentMethod[] = ['Cash', 'BankTransfer', 'CreditCard', 'Other']
export const paymentStatusLabels: Record<PaymentStatus, string> = { Active: 'Geçerli', Reversed: 'İptal edildi', Reversal: 'İptal kaydı' }
export const allocationKindLabels: Record<AllocationKind, string> = {
  Principal: 'Anapara', LateFee: 'Gecikme tazminatı', LateFeeWaiver: 'Vazgeçilen tazminat',
}
export const ledgerEntryTypeLabels: Record<LedgerEntryType, string> = {
  Accrual: 'Tahakkuk', AccrualReversal: 'Tahakkuk iptali', LateFee: 'Gecikme tazminatı', Payment: 'Tahsilat', PaymentReversal: 'Tahsilat iptali',
}

// ---------- Kasa / banka, gelir / gider ----------

export const cashAccountTypeLabels: Record<CashAccountType, string> = { Cash: 'Kasa', Bank: 'Banka' }
export const cashEntryKindLabels: Record<CashEntryKind, string> = { Expense: 'Gider', Income: 'Gelir' }
export const cashEntryStatusLabels: Record<CashEntryStatus, string> = { Active: 'Geçerli', Reversed: 'İptal edildi', Reversal: 'İptal kaydı' }

/** IBAN'ı 4'lü gruplar: TR33 0006 1005 ... */
export const fmtIban = (iban: string | null) => (iban ? iban.replace(/(.{4})/g, '$1 ').trim() : '—')

// ---------- Duyurular ----------

export const importanceLabels: Record<AnnouncementImportance, string> = { Normal: 'Normal', Important: 'Önemli', Urgent: 'Acil' }
export const importances: AnnouncementImportance[] = ['Normal', 'Important', 'Urgent']
export const announcementStatusLabels: Record<AnnouncementStatus, string> = {
  Published: 'Yayında', Scheduled: 'Zamanlanmış', Expired: 'Süresi doldu',
}

/** ISO zaman -> "20 Ara 2026 14:30" */
export const fmtDateTime = (iso: string | null) =>
  iso ? new Date(iso).toLocaleString('tr-TR', { day: '2-digit', month: 'short', year: 'numeric', hour: '2-digit', minute: '2-digit' }) : '—'

/** Dosya boyutu: 1,2 MB */
export const fmtSize = (bytes: number) =>
  bytes < 1024 ? `${bytes} B` : bytes < 1024 * 1024 ? `${fmtNumber(bytes / 1024, 0)} KB` : `${fmtNumber(bytes / 1024 / 1024, 1)} MB`

// ---------- Arıza / talep ----------

// ---------- Görevler ----------

export const occurrenceStatusLabels: Record<OccurrenceStatus, string> = {
  Pending: 'Bekliyor', Done: 'Yapıldı', Late: 'Geç yapıldı', Skipped: 'Atlandı', Missed: 'Kaçırıldı', Overdue: 'Gecikmiş', Cancelled: 'İptal',
}
export const occurrenceStatuses: OccurrenceStatus[] = ['Done', 'Late', 'Skipped', 'Missed', 'Cancelled']
export const workTaskKindLabels: Record<WorkTaskKind, string> = {
  Calendar: 'Takvime bağlı', Interval: 'Aralığa bağlı', OneOff: 'Tek seferlik',
}
export const workTaskKinds: WorkTaskKind[] = ['Calendar', 'Interval', 'OneOff']
export const frequencyLabels: Record<ScheduleFrequency, string> = { Daily: 'Her gün', Weekly: 'Haftanın günleri', Monthly: 'Ayın günü' }
/** 1 = Pazartesi … 7 = Pazar. */
export const weekdayShort = ['', 'Pzt', 'Sal', 'Çar', 'Per', 'Cum', 'Cmt', 'Paz']
export const weekdayLong = ['', 'Pazartesi', 'Salı', 'Çarşamba', 'Perşembe', 'Cuma', 'Cumartesi', 'Pazar']

export const maintenanceStatusLabels: Record<MaintenanceStatus, string> = {
  Open: 'Açık', InProgress: 'İşlemde', Resolved: 'Çözüldü', Closed: 'Kapandı', Cancelled: 'İptal edildi',
}
export const maintenanceStatuses: MaintenanceStatus[] = ['Open', 'InProgress', 'Resolved', 'Closed', 'Cancelled']
export const maintenancePriorityLabels: Record<MaintenancePriority, string> = { Low: 'Düşük', Normal: 'Normal', High: 'Yüksek', Urgent: 'Acil' }
export const maintenancePriorities: MaintenancePriority[] = ['Low', 'Normal', 'High', 'Urgent']
export const maintenanceEventKindLabels: Record<MaintenanceEventKind, string> = {
  Comment: 'Yorum', InternalNote: 'İç not', StatusChange: 'Durum değişikliği', Assignment: 'Atama',
  ExpenseLinked: 'Gider bağlandı', ExpenseUnlinked: 'Gider bağlantısı kaldırıldı',
}

// ---------- Belgeler ----------

export const documentVisibilityLabels: Record<DocumentVisibility, string> = { Management: 'Sadece yönetim', Residents: 'Sakinlere açık' }
export const documentVisibilities: DocumentVisibility[] = ['Management', 'Residents']

// ---------- Anketler ----------

export const pollAudienceLabels: Record<PollAudience, string> = { Residents: 'Tüm sakinler', Owners: 'Yalnız malikler' }
export const pollAudiences: PollAudience[] = ['Residents', 'Owners']
export const pollStatusLabels: Record<PollStatus, string> = { Draft: 'Taslak', Open: 'Açık', Ended: 'Bitti', Cancelled: 'İptal' }
export const pollStatuses: PollStatus[] = ['Open', 'Ended', 'Draft', 'Cancelled']

// ---------- Genel kurul ----------

export const assemblyKindLabels: Record<AssemblyKind, string> = { Ordinary: 'Olağan', Extraordinary: 'Olağanüstü' }
export const assemblyKinds: AssemblyKind[] = ['Ordinary', 'Extraordinary']
export const assemblyStatusLabels: Record<AssemblyStatus, string> = {
  Draft: 'Taslak', Called: 'Çağrı yapıldı', Open: 'Toplantı açık', Completed: 'Tamamlandı', Cancelled: 'İptal',
}
export const assemblyStatuses: AssemblyStatus[] = ['Called', 'Open', 'Completed', 'Draft', 'Cancelled']
export const decisionTypeLabels: Record<DecisionType, string> = {
  Info: 'Bilgi (karar yok)', Ordinary: 'Olağan', Majority: 'Sayı ve arsa payı çoğunluğu', FourFifths: 'Beşte dört', Unanimous: 'Oybirliği',
}
export const decisionTypes: DecisionType[] = ['Ordinary', 'Majority', 'FourFifths', 'Unanimous', 'Info']
export const decisionTypeHints: Record<DecisionType, string> = {
  Info: 'Açılış, bilgilendirme gibi oylanmayan madde.',
  Ordinary: 'Katılan oyların yarısından fazlası (işletme projesi, aidat gibi).',
  Majority: 'Bütün maliklerin sayıca ve arsa payınca yarısından fazlası (yönetici ve denetçi seçimi, ortak yerde yenilik).',
  FourFifths: 'Bütün maliklerin en az beşte dördü (yönetim planı değişikliği).',
  Unanimous: 'Bütün malikler.',
}
export const voteChoiceLabels: Record<VoteChoice, string> = { Yes: 'Kabul', No: 'Ret', Abstain: 'Çekimser', Excluded: 'Oya katılamaz' }
export const voteChoices: VoteChoice[] = ['Yes', 'No', 'Abstain', 'Excluded']
export const assemblyResultLabels: Record<AssemblyResult, string> = { Accepted: 'Kabul edildi', Rejected: 'Reddedildi' }
export const quorumLabels: Record<QuorumState, string> = {
  Met: 'Yeter sayı var', NotMet: 'Yeter sayı yok', Unknown: 'Yeter sayı hesaplanamıyor', NotRequired: 'Yeter sayı aranmaz',
}
export const assemblyEventLabels: Record<AssemblyEventKind, string> = {
  Called: 'Çağrı yapıldı', Started: 'Toplantı başladı', Adjourned: 'İkinci toplantıya bırakıldı', Completed: 'Tamamlandı', Reopened: 'Düzeltmeye açıldı', Cancelled: 'İptal edildi',
}
