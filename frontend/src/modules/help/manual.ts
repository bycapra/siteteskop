import type { SiteState } from '../../shared/site/SiteContext'

/** Kılavuz bölümünü kimlerin göreceği (Markdown ön bilgisindeki `roller`). */
export type ManualAudience = 'herkes' | 'yonetim' | 'finans' | 'site-yoneticisi' | 'sistem'

export interface ManualSection { id: string; title: string; level: number; text: string }

export interface ManualChapter {
  /** Dosya adı uzantısız, ör. "05-aidat-ve-tahakkuk"; adres: /yardim/<slug> */
  slug: string
  title: string
  number: number | null
  audience: ManualAudience[]
  /** Ön bilgi ve "İçindekiler" geri bağlantısı çıkarılmış Markdown. */
  body: string
  sections: ManualSection[]
}

// Derleme sırasında depo kökündeki kullanim_kilavuzu/*.md dosyaları metin olarak gömülür.
const files = import.meta.glob('@kilavuz/*.md', { query: '?raw', import: 'default', eager: true }) as Record<string, string>

/** GitHub ile aynı başlık kimliği: küçük harf, noktalama silinir, boşluk "-" olur ("Kasa & Banka" -> "kasa--banka"). */
export function headingId(text: string) {
  return text.trim().toLowerCase().replace(/[^\p{L}\p{N}\s-]/gu, '').replace(/\s/g, '-')
}

/** Markdown satır içi işaretlerini kaldırır (arama ve başlık metni için). */
const plain = (md: string) => md.replace(/!?\[([^\]]*)\]\([^)]*\)/g, '$1').replace(/[*_`>|]/g, '').replace(/\s+/g, ' ').trim()

function parse(path: string, raw: string): ManualChapter {
  const slug = path.split('/').pop()!.replace(/\.md$/, '')
  let body = raw.replace(/\r\n/g, '\n')
  const meta: Record<string, string> = {}
  const fm = /^---\n([\s\S]*?)\n---\n/.exec(body)
  if (fm) {
    for (const line of fm[1].split('\n')) {
      const i = line.indexOf(':')
      if (i > 0) meta[line.slice(0, i).trim()] = line.slice(i + 1).trim()
    }
    body = body.slice(fm[0].length)
  }
  body = body.replace(/^\[← İçindekiler\]\(README\.md\)\n/m, '').trim()

  const sections: ManualSection[] = []
  let current: ManualSection | null = null
  let inCode = false
  for (const line of body.split('\n')) {
    if (line.startsWith('```')) inCode = !inCode
    const h = !inCode && /^(#{1,3})\s+(.*)$/.exec(line)
    if (h) {
      current = { id: headingId(plain(h[2])), title: plain(h[2]), level: h[1].length, text: '' }
      sections.push(current)
    } else if (current) {
      current.text += ' ' + line
    }
  }
  for (const s of sections) s.text = plain(s.text)

  const num = /^(\d+)-/.exec(slug)
  return {
    slug,
    title: meta.baslik ?? sections[0]?.title ?? slug,
    number: num ? Number(num[1]) : null,
    audience: (meta.roller ?? 'herkes').split(',').map((r) => r.trim() as ManualAudience),
    body,
    sections,
  }
}

/** README dışındaki bölümler: önce numaralılar sırayla, sonra numarasızlar (sözlük). */
export const chapters: ManualChapter[] = Object.entries(files)
  .filter(([p]) => !p.endsWith('/README.md'))
  .map(([p, raw]) => parse(p, raw))
  .sort((a, b) => (a.number ?? 999) - (b.number ?? 999) || a.title.localeCompare(b.title, 'tr'))

export function canSee(chapter: ManualChapter, s: Pick<SiteState, 'isSuperAdmin' | 'canManage' | 'isStaff' | 'isFinance'>) {
  if (s.isSuperAdmin) return true
  return chapter.audience.some((a) =>
    a === 'herkes' || (a === 'yonetim' && s.isStaff) || (a === 'finans' && s.isFinance) || (a === 'site-yoneticisi' && s.canManage))
}

export interface SearchHit { chapter: ManualChapter; section: ManualSection; snippet: string }

/** Başlık ve metinde arar; başlık eşleşmeleri önce gelir. */
export function search(list: ManualChapter[], query: string, limit = 30): SearchHit[] {
  const q = query.trim().toLocaleLowerCase('tr-TR')
  if (q.length < 2) return []
  const hits: (SearchHit & { score: number })[] = []
  for (const chapter of list) {
    for (const section of chapter.sections) {
      const title = section.title.toLocaleLowerCase('tr-TR')
      const text = section.text.toLocaleLowerCase('tr-TR')
      const inTitle = title.includes(q)
      const at = text.indexOf(q)
      if (!inTitle && at < 0) continue
      const start = Math.max(0, at - 60)
      const snippet = at < 0 ? section.text.slice(0, 140) : (start > 0 ? '…' : '') + section.text.slice(start, at + q.length + 80) + '…'
      hits.push({ chapter, section, snippet, score: inTitle ? 0 : 1 })
    }
  }
  return hits.sort((a, b) => a.score - b.score).slice(0, limit)
}

/** Word kılavuzunun yayınlandığı adres (Docker derlemesi üretir; geliştirmede `npm run kilavuz:docx`). */
export const DOCX_URL = '/kilavuz/Siteteskop-Kullanim-Kilavuzu.docx'

/** "05-aidat.md#detay" -> "/yardim/05-aidat#detay"; "README.md" -> "/yardim". Dış bağlantılar olduğu gibi kalır. */
export function manualHref(href: string): { to: string; external: boolean } {
  if (/^[a-z]+:/i.test(href)) return { to: href, external: true }
  if (href.startsWith('#')) return { to: href, external: false }
  const m = /^(?:\.\/)?([\w-]+)\.md(#.*)?$/.exec(href)
  if (m) return { to: m[1] === 'README' ? '/yardim' : `/yardim/${m[1]}${m[2] ?? ''}`, external: false }
  return { to: href, external: false }
}
