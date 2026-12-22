import type { WorkTaskKind, WorkTaskSchedule } from '../../shared/api/types'
import { fmtDay, weekdayLong } from '../../shared/i18n/tr'

function joinTr(parts: string[]) {
  return parts.length <= 1 ? parts.join('') : `${parts.slice(0, -1).join(', ')} ve ${parts[parts.length - 1]}`
}

/** Kuralın Türkçe özeti: "Her gün", "Her Pazartesi ve Perşembe", "Her ayın 31. günü", ... */
export function scheduleText(s: WorkTaskSchedule, kind: WorkTaskKind): string {
  if (kind === 'Interval') return `Son yapılıştan ${s.intervalDays} gün sonra`
  if (kind === 'OneOff') return `Son gün ${fmtDay(s.dueDate)}`
  if (s.frequency === 'Daily') return 'Her gün'
  if (s.frequency === 'Weekly') return s.weekdays.length === 7 ? 'Her gün' : `Her ${joinTr(s.weekdays.map((d) => weekdayLong[d]))}`
  if (s.monthDay != null) return s.monthDay >= 29 ? `Her ayın ${s.monthDay}. günü (ayda yoksa son günü)` : `Her ayın ${s.monthDay}. günü`
  return ''
}
