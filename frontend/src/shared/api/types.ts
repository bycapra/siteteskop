export type SiteRole = 'SiteManager' | 'Accountant' | 'Staff' | 'Owner' | 'Tenant'
export type ManagementType = 'Apartment' | 'Complex' | 'BusinessCenter' | 'Mixed'
export type UnitType = 'Apartment' | 'Shop' | 'Office' | 'Storage' | 'Parking' | 'Other'
export type UnitNumbering = 'Sequential' | 'FloorBased'

export interface AuthResponse {
  accessToken: string
  accessTokenExpiresAt: string
  refreshToken: string
  refreshTokenExpiresAt: string
}

export interface MembershipSummary { siteId: string; siteName: string; role: SiteRole }

export interface Me {
  id: string
  email: string
  fullName: string
  phoneNumber: string | null
  isSuperAdmin: boolean
  memberships: MembershipSummary[]
}

export interface PagedResult<T> { items: T[]; totalCount: number; page: number; pageSize: number }

export interface Site {
  id: string
  name: string
  managementType: ManagementType
  address: string | null
  city: string | null
  district: string | null
  taxOffice: string | null
  taxNumber: string | null
  iban: string | null
  phone: string | null
  email: string | null
  isActive: boolean
  blockCount: number
  unitCount: number
  createdAt: string
}
export type SiteRequest = Omit<Site, 'id' | 'blockCount' | 'unitCount' | 'createdAt'>

export interface Block { id: string; name: string; floorCount: number | null; description: string | null; unitCount: number }
export interface BlockRequest { name: string; floorCount: number | null; description: string | null }

export interface Unit {
  id: string
  blockId: string
  blockName: string
  number: string
  floor: number
  type: UnitType
  grossArea: number | null
  netArea: number | null
  landShareNumerator: number | null
  landShareDenominator: number | null
  roomCount: string | null
  notes: string | null
}
export type UnitRequest = Omit<Unit, 'id' | 'blockName'>

export interface BulkUnitsRequest {
  fromFloor: number
  toFloor: number
  unitsPerFloor: number
  numbering: UnitNumbering
  startNumber: number | null
  type: UnitType
  grossArea: number | null
  netArea: number | null
  roomCount: string | null
}

export interface UnitSummary {
  totalUnits: number
  byType: Partial<Record<UnitType, number>>
  totalGrossArea: number
  totalNetArea: number
  landShare: {
    unitsWithShare: number
    unitsWithoutShare: number
    denominators: number[]
    total: number
    isConsistent: boolean
    warning: string | null
  }
}

export interface Member {
  membershipId: string
  userId: string
  email: string
  fullName: string
  phoneNumber: string | null
  role: SiteRole
  isActive: boolean
  createdAt: string
}

export interface AddMemberRequest {
  email: string
  role: SiteRole
  fullName?: string | null
  phoneNumber?: string | null
  password?: string | null
}

export interface User {
  id: string
  email: string
  fullName: string
  phoneNumber: string | null
  isActive: boolean
  isSuperAdmin: boolean
  createdAt: string
  lastLoginAt: string | null
}

export type ResidencyType = 'Owner' | 'Tenant'

export interface Resident {
  id: string
  unitId: string
  blockId: string
  blockName: string
  unitNumber: string
  floor: number
  userId: string
  fullName: string
  email: string
  phoneNumber: string | null
  type: ResidencyType
  moveInDate: string | null
  moveOutDate: string | null
}

// ---------- Aidat / tahakkuk ----------
export type AccrualKind = 'Dues' | 'Extra' | 'Other'
export type DistributionMethod = 'Equal' | 'GrossArea' | 'NetArea' | 'LandShare'
export type AmountBasis = 'Total' | 'PerUnit'
export type AccrualStatus = 'Active' | 'Reversed' | 'Reversal'

export interface AccrualRequest {
  kind: AccrualKind
  title: string | null
  description: string | null
  periodYear: number | null
  periodMonth: number | null
  accrualDate: string
  dueDate: string
  method: DistributionMethod
  basis: AmountBasis
  amount: number
  unitTypes: UnitType[]
  blockIds: string[]
  monthCount: number
}

export interface AccrualLine {
  unitId: string
  blockId: string
  blockName: string
  unitNumber: string
  floor: number
  unitType: UnitType
  weight: number
  amount: number
}

export interface AccrualPreview {
  titles: string[]
  monthCount: number
  unitCount: number
  amountPerPeriod: number
  grandTotal: number
  lines: AccrualLine[]
}

export interface Accrual {
  id: string
  kind: AccrualKind
  title: string
  description: string | null
  periodYear: number | null
  periodMonth: number | null
  accrualDate: string
  dueDate: string
  method: DistributionMethod
  basis: AmountBasis
  inputAmount: number
  totalAmount: number
  unitCount: number
  unitTypes: UnitType[]
  blockIds: string[]
  status: AccrualStatus
  reversalOfId: string | null
  reversedById: string | null
  reversalReason: string | null
  createdAt: string
  createdByName: string | null
}

export interface AccrualDetail { accrual: Accrual; lines: AccrualLine[] }

// ---------- Tahsilat / cari ----------
export type PaymentMethod = 'Cash' | 'BankTransfer' | 'CreditCard' | 'Other'
export type PaymentStatus = 'Active' | 'Reversed' | 'Reversal'
export type AllocationKind = 'Principal' | 'LateFee' | 'LateFeeWaiver'

export interface PaymentRequest {
  unitId: string
  paymentDate: string
  amount: number
  method: PaymentMethod
  payerName: string | null
  reference: string | null
  description: string | null
  waiveLateFee: boolean
  accountId: string | null
}

export interface Allocation {
  accrualLineId: string
  accrualId: string
  title: string
  dueDate: string
  kind: AllocationKind
  amount: number
}

export interface PaymentPreview {
  unitId: string
  amount: number
  openPrincipalBefore: number
  lateFeeDueBefore: number
  principalAmount: number
  lateFeeAmount: number
  waivedAmount: number
  advanceAmount: number
  openPrincipalAfter: number
  allocations: Allocation[]
}

export interface Payment {
  id: string
  receiptNo: number | null
  unitId: string
  blockName: string
  unitNumber: string
  paymentDate: string
  amount: number
  method: PaymentMethod
  accountId: string
  accountName: string
  payerName: string | null
  reference: string | null
  description: string | null
  principalAmount: number
  lateFeeAmount: number
  waivedAmount: number
  advanceAmount: number
  status: PaymentStatus
  reversalOfId: string | null
  reversedById: string | null
  reversalReason: string | null
  createdAt: string
  createdByName: string | null
}

export interface PaymentDetail { payment: Payment; allocations: Allocation[] }

export interface UnitBalance {
  unitId: string
  blockId: string
  blockName: string
  unitNumber: string
  floor: number
  unitType: UnitType
  /** Artı: borç, eksi: alacak (avans). */
  balance: number
  openPrincipal: number
  overduePrincipal: number
  lateFeeDue: number
  advance: number
  lastPaymentDate: string | null
}

export interface LedgerSummary {
  unitCount: number
  debtorCount: number
  openPrincipal: number
  overduePrincipal: number
  lateFeeDue: number
  advance: number
  collectedThisMonth: number
}

export type LedgerEntryType = 'Accrual' | 'AccrualReversal' | 'LateFee' | 'Payment' | 'PaymentReversal'

export interface LedgerEntry {
  date: string
  type: LedgerEntryType
  description: string
  debit: number
  credit: number
  balance: number
  accrualId: string | null
  paymentId: string | null
}

export interface OpenItem {
  accrualLineId: string
  accrualId: string
  title: string
  kind: AccrualKind
  accrualDate: string
  dueDate: string
  amount: number
  paid: number
  remaining: number
  daysOverdue: number
  lateFeeDue: number
}

export interface UnitLedger {
  unit: UnitBalance
  asOf: string
  dueNow: number
  openItems: OpenItem[]
  entries: LedgerEntry[]
}

// ---------- Kasa / banka, gelir / gider ----------
export type CashAccountType = 'Cash' | 'Bank'
export type CashEntryKind = 'Expense' | 'Income'
export type CashEntryStatus = 'Active' | 'Reversed' | 'Reversal'

export interface CashAccountRequest {
  name: string
  type: CashAccountType
  bankName: string | null
  iban: string | null
  isActive: boolean
  isDefault: boolean
}

export interface CashAccount {
  id: string
  name: string
  type: CashAccountType
  bankName: string | null
  iban: string | null
  isActive: boolean
  isDefault: boolean
  /** Tahsilatlar + gelirler - giderler */
  balance: number
  paymentsTotal: number
  incomeTotal: number
  expenseTotal: number
}

export interface CashCategoryRequest { kind: CashEntryKind; name: string; isActive: boolean; sortOrder: number }
export interface CashCategory { id: string; kind: CashEntryKind; name: string; isActive: boolean; sortOrder: number; inUse: boolean }

export interface CashEntryRequest {
  kind: CashEntryKind
  date: string
  accountId: string
  categoryId: string
  amount: number
  description: string
  counterparty: string | null
  documentNo: string | null
}

export interface CashEntry {
  id: string
  kind: CashEntryKind
  date: string
  accountId: string
  accountName: string
  categoryId: string
  categoryName: string
  amount: number
  description: string
  counterparty: string | null
  documentNo: string | null
  status: CashEntryStatus
  reversalOfId: string | null
  reversedById: string | null
  reversalReason: string | null
  createdAt: string
  createdByName: string | null
}

export interface CashEntryTotals { income: number; expense: number; net: number }
export interface CashEntryPage extends PagedResult<CashEntry> { totals: CashEntryTotals }

// ---------- Duyurular ----------

export type AnnouncementImportance = 'Normal' | 'Important' | 'Urgent'
export type AnnouncementStatus = 'Published' | 'Scheduled' | 'Expired'

export interface AnnouncementRequest {
  title: string
  body: string
  importance: AnnouncementImportance
  isPinned: boolean
  publishAt: string | null
  expiresAt: string | null
  blockIds: string[]
}

export interface BlockRef { id: string; name: string }
export interface AnnouncementAttachment { id: string; fileName: string; contentType: string; size: number }

export interface AnnouncementListItem {
  id: string
  title: string
  excerpt: string
  importance: AnnouncementImportance
  isPinned: boolean
  publishAt: string
  expiresAt: string | null
  status: AnnouncementStatus
  blocks: BlockRef[]
  attachmentCount: number
  isRead: boolean
  /** Yalnızca yönetim kadrosuna dolu gelir. */
  readCount: number | null
  audienceCount: number | null
  authorName: string | null
  createdAt: string
}

export interface AnnouncementDetail extends Omit<AnnouncementListItem, 'excerpt' | 'attachmentCount'> {
  body: string
  attachments: AnnouncementAttachment[]
  updatedAt: string | null
}

export interface AnnouncementReader {
  userId: string
  fullName: string
  email: string
  role: SiteRole
  units: string[]
  readAt: string | null
}

// ---------- Genel bakış ----------
/** Bir ayın tahakkuk ve tahsilat toplamı (iptaller düşülmüş). month: ayın ilk günü (yyyy-MM-dd). */
export interface LedgerMonth { month: string; accrued: number; collected: number }
/** Bir ayın aidat dışı gelir ve gider toplamı (iptaller düşülmüş). */
export interface CashMonth { month: string; income: number; expense: number }
/** Sakinin halen oturduğu bir bölümün carisi. */
export interface MyUnitLedger {
  unit: UnitBalance
  relation: ResidencyType
  asOf: string
  dueNow: number
  openItems: OpenItem[]
}

// ---------- Arıza / talep ----------

export type MaintenancePriority = 'Low' | 'Normal' | 'High' | 'Urgent'
export type MaintenanceStatus = 'Open' | 'InProgress' | 'Resolved' | 'Closed' | 'Cancelled'
export type MaintenanceScope = 'Unit' | 'Common'
export type MaintenanceEventKind = 'Comment' | 'InternalNote' | 'StatusChange' | 'Assignment' | 'ExpenseLinked' | 'ExpenseUnlinked'

export interface MaintenanceRequestInput {
  title: string
  description: string
  categoryId: string
  priority: MaintenancePriority
  /** Boş: ortak alan. */
  unitId: string | null
  location: string | null
  /** Yalnızca yönetim, açarken: bir sakin adına. */
  reporterUserId?: string | null
}

export interface MaintenanceUnitRef { id: string; blockName: string; number: string }

export interface MaintenanceListItem {
  id: string
  number: number
  title: string
  categoryId: string
  categoryName: string
  priority: MaintenancePriority
  /** Türetilmiş: "Çözüldü" 3 gün sonra "Kapandı" olur. */
  status: MaintenanceStatus
  unit: MaintenanceUnitRef | null
  location: string | null
  isMine: boolean
  /** Yalnızca yönetim kadrosuna dolu gelir. */
  reporterName: string | null
  assigneeUserId: string | null
  assigneeName: string | null
  contractor: string | null
  commentCount: number
  attachmentCount: number
  createdAt: string
  updatedAt: string | null
  resolvedAt: string | null
  autoCloseAt: string | null
  closedAt: string | null
}

export interface MaintenanceAttachment { id: string; fileName: string; contentType: string; size: number; eventId: string | null; isMine: boolean }

export interface MaintenanceEvent {
  id: string
  kind: MaintenanceEventKind
  body: string | null
  fromStatus: MaintenanceStatus | null
  toStatus: MaintenanceStatus | null
  assigneeName: string | null
  authorName: string | null
  byStaff: boolean
  isMine: boolean
  /** Süre dolunca kendiliğinden kapanma. */
  isAuto: boolean
  at: string
  attachments: MaintenanceAttachment[]
}

export interface MaintenanceExpense {
  cashEntryId: string
  date: string
  amount: number
  description: string
  categoryName: string
  accountName: string
  counterparty: string | null
  isReversed: boolean
}

export interface MaintenanceActions {
  transitions: MaintenanceStatus[]
  canEdit: boolean
  canComment: boolean
  canAddInternalNote: boolean
  canAttach: boolean
  canAssign: boolean
  canLinkExpense: boolean
}

export interface MaintenanceDetail extends Omit<MaintenanceListItem, 'commentCount' | 'attachmentCount'> {
  description: string
  reporterUserId: string | null
  cancelledAt: string | null
  attachments: MaintenanceAttachment[]
  events: MaintenanceEvent[]
  /** Yalnızca yönetici/muhasebeciye dolu gelir. */
  expenses: MaintenanceExpense[] | null
  totalCost: number | null
  actions: MaintenanceActions
}

export interface MaintenanceSummary {
  open: number
  inProgress: number
  resolved: number
  closed: number
  cancelled: number
  urgentActive: number
  assignedToMe: number
  unassigned: number
  awaitingMyConfirmation: number
}

export interface MaintenanceAssignee { userId: string; fullName: string; role: SiteRole }
export interface MaintenanceReporter { userId: string; fullName: string; role: SiteRole; unitIds: string[] }
export interface MaintenanceUnitOption { id: string; blockName: string; number: string; isMine: boolean }
export interface MaintenanceCategory { id: string; name: string; isActive: boolean; sortOrder: number; inUse: boolean }

// ---------- Görevler (work tasks) ----------

export type WorkTaskKind = 'Calendar' | 'Interval' | 'OneOff'
export type ScheduleFrequency = 'Daily' | 'Weekly' | 'Monthly'
export type WorkTaskRecordKind = 'Done' | 'Skipped'
export type OccurrenceStatus = 'Pending' | 'Done' | 'Late' | 'Skipped' | 'Missed' | 'Overdue' | 'Cancelled'

/** Kural sürümü; validTo hariçtir. weekdays 1 = Pazartesi … 7 = Pazar. */
export interface WorkTaskSchedule {
  validFrom: string; validTo: string | null; assigneeUserId: string | null; frequency: ScheduleFrequency | null
  weekdays: number[]; monthDay: number | null; intervalDays: number | null; dueDate: string | null
}
export interface WorkTask {
  id: string; title: string; description: string | null; location: string | null; kind: WorkTaskKind; isActive: boolean
  endDate: string | null; schedule: WorkTaskSchedule; assigneeName: string | null; nextDate: string | null
  nextStatus: OccurrenceStatus | null; hasRecords: boolean
}
export interface WorkTaskAttachment { id: string; fileName: string; contentType: string; size: number }
export interface WorkTaskRecord {
  id: string; occurrenceDate: string; kind: WorkTaskRecordKind; doneOn: string; byUserId: string; byName: string
  note: string | null; attachments: WorkTaskAttachment[]
}
export interface Occurrence {
  taskId: string; title: string; location: string | null; kind: WorkTaskKind; date: string; status: OccurrenceStatus
  daysOverdue: number; assigneeUserId: string | null; assigneeName: string | null; record: WorkTaskRecord | null; canUndo: boolean
}
export interface WorkTaskDetail { task: WorkTask; versions: WorkTaskSchedule[]; recent: Occurrence[] }
export interface WorkTaskToday { date: string; items: Occurrence[] }
export interface WorkTaskHistory extends PagedResult<Occurrence> { counts: { done: number; late: number; skipped: number; missed: number } }
export interface WorkTaskSummary { todayTotal: number; todayDone: number; missedThisWeek: number; overdue: number; openForMe: number }
export interface WorkTaskAssignee { userId: string; fullName: string; role: SiteRole }
export interface WorkTaskInput {
  title: string; description: string | null; location: string | null; kind: WorkTaskKind; frequency: ScheduleFrequency | null
  weekdays: number[] | null; monthDay: number | null; intervalDays: number | null; dueDate: string | null
  startDate: string | null; endDate: string | null; assigneeUserId: string | null
}

// ---------- Belgeler (belge arşivi) ----------

export type DocumentVisibility = 'Management' | 'Residents'
export interface DocumentCategory { id: string; name: string; isActive: boolean; sortOrder: number; inUse: boolean }
export interface ArchiveDocument {
  id: string; title: string; categoryId: string; categoryName: string; documentDate: string; description: string | null
  visibility: DocumentVisibility; fileName: string; contentType: string; size: number; createdAt: string
}
export interface DocumentInput {
  title: string; categoryId: string; documentDate: string; description: string | null; visibility: DocumentVisibility
}

// ---------- Anketler ----------

export type PollAudience = 'Owners' | 'Residents'
export type PollStatus = 'Draft' | 'Open' | 'Ended' | 'Cancelled'
export interface PollListItem {
  id: string; question: string; audience: PollAudience; status: PollStatus; endsAt: string; publishedAt: string | null
  votedUnits: number; eligibleUnits: number; awaitingMyVote: boolean
}
/** `votes` ve `percent` yalnızca biten ankette doludur. */
export interface PollOption { id: string; text: string; votes: number | null; percent: number | null }
/** Oy, kullanıcı daireye bağlanmadan önce verildiyse `voted` doğru, `optionId` boştur. */
export interface MyPollUnit { unitId: string; blockName: string; unitNumber: string; voted: boolean; optionId: string | null }
export interface Poll {
  id: string; question: string; description: string | null; audience: PollAudience; status: PollStatus; endsAt: string
  publishedAt: string | null; endedAt: string | null; votedUnits: number; eligibleUnits: number; options: PollOption[]; myUnits: MyPollUnit[]
}
export interface PollInput { question: string; description: string | null; audience: PollAudience; endsAt: string; options: string[] }

// ---------- Genel kurul ----------

export type AssemblyKind = 'Ordinary' | 'Extraordinary'
export type AssemblyStatus = 'Draft' | 'Called' | 'Open' | 'Completed' | 'Cancelled'
export type DecisionType = 'Info' | 'Ordinary' | 'Majority' | 'FourFifths' | 'Unanimous'
export type AttendanceKind = 'InPerson' | 'ByProxy'
export type VoteChoice = 'Yes' | 'No' | 'Abstain' | 'Excluded'
export type AssemblyResult = 'Accepted' | 'Rejected'
export type QuorumState = 'Met' | 'NotMet' | 'Unknown' | 'NotRequired'
export type AssemblyEventKind = 'Called' | 'Started' | 'Adjourned' | 'Completed' | 'Reopened' | 'Cancelled'
export interface AssemblyListItem {
  id: string; kind: AssemblyKind; title: string; status: AssemblyStatus; round: number; meetingAt: string; location: string; agendaCount: number
}
/** Oy sayıları (malik değil). */
export interface AssemblyTally { yes: number; no: number; abstain: number; excluded: number }
export interface AssemblyVotePreview { tally: AssemblyTally; suggested: AssemblyResult | null }
export interface AssemblyVote { ownerId: string; choice: VoteChoice; reason: string | null }
/** `result` dolu ama `saved` yanlışsa katılım değişmiştir, madde yeniden kaydedilmelidir. `votes` yalnız yönetime döner. */
export interface AssemblyAgendaItem {
  id: string; title: string; description: string | null; decisionType: DecisionType; decisionText: string | null; result: AssemblyResult | null
  tally: AssemblyTally | null; saved: boolean; resultNote: string | null; suggested: AssemblyResult | null; votes: AssemblyVote[] | null
}
export interface AssemblyUnit { unitId: string; blockName: string; unitNumber: string; landShare: string | null; isManual: boolean }
/** `name` boşsa malik bilinmiyor; `isRegistered` ise ad sakin kaydından gelir. */
export interface AssemblyOwner { id: string; name: string | null; isRegistered: boolean; votes: number; landShare: string | null; units: AssemblyUnit[] }
export interface AssemblyAttendance { ownerId: string; kind: AttendanceKind; proxyOwnerId: string | null; proxyName: string | null }
export interface AssemblyRound {
  round: number; owners: number; votes: number; landShare: string | null; landSharePercent: number | null; quorum: QuorumState; attendance: AssemblyAttendance[]
}
export interface AssemblyEvent { kind: AssemblyEventKind; note: string | null; byName: string | null; at: string }
export interface AssemblyManagement {
  chairName: string | null; clerkName: string | null; totalOwners: number; totalVotes: number; landShare: string | null; landShareIsWhole: boolean | null
  unitsMissingShare: string[]; rosterOutdated: boolean; canAdjourn: boolean; owners: AssemblyOwner[]; rounds: AssemblyRound[]; events: AssemblyEvent[]
}
/** `management` yalnız yönetim ve muhasebeye döner. */
export interface Assembly {
  id: string; kind: AssemblyKind; title: string; location: string; firstAt: string; secondAt: string; secondLocation: string | null
  status: AssemblyStatus; round: number; calledAt: string | null; completedAt: string | null; cancelledAt: string | null
  agenda: AssemblyAgendaItem[]; management: AssemblyManagement | null
}
export interface AssemblyInput {
  kind: AssemblyKind; title: string; location: string; firstAt: string; secondAt: string; secondLocation: string | null
  agenda: { title: string; description: string | null; decisionType: DecisionType }[]
}
export interface AssemblyVotesInput {
  votes: AssemblyVote[]; decisionText: string | null; result: AssemblyResult | null; resultNote: string | null
}
