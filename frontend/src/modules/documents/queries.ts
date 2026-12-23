import { useQuery } from '@tanstack/react-query'
import { api } from '../../shared/api/client'
import { useSite } from '../../shared/site/SiteContext'
import type { ArchiveDocument, DocumentCategory, DocumentVisibility, PagedResult } from '../../shared/api/types'

export interface DocumentFilters { search: string; categoryId: string; visibility: DocumentVisibility | ''; page: number; pageSize: number }

/** Kullanıcının görebildiği belgeler, belge tarihine göre yeni önce. */
export function useDocuments({ search, categoryId, visibility, page, pageSize }: DocumentFilters) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['documents', activeSite?.id, 'list', { search, categoryId, visibility, page, pageSize }],
    queryFn: async () => (await api.get<PagedResult<ArchiveDocument>>('/api/documents', {
      params: { search: search || undefined, categoryId: categoryId || undefined, visibility: visibility || undefined, page: page + 1, pageSize },
    })).data,
    enabled: !!activeSite,
    // Sayfa/filtre değişirken eski satırlar kalsın; ama başka sitenin belgeleri asla gösterilmesin.
    placeholderData: (prev, q) => (q?.queryKey[1] === activeSite?.id ? prev : undefined),
  })
}

/** Kategoriler: yönetici ve muhasebeciye hepsi, diğerlerine yalnızca görebildikleri belgesi olanlar. */
export function useDocumentCategories(enabled = true) {
  const { activeSite } = useSite()
  return useQuery({
    queryKey: ['documents', activeSite?.id, 'categories'],
    queryFn: async () => (await api.get<DocumentCategory[]>('/api/document-categories')).data,
    enabled: enabled && !!activeSite,
  })
}

export const ALLOWED_EXTENSIONS = '.pdf,.jpg,.jpeg,.png,.webp,.gif,.txt,.doc,.docx,.xls,.xlsx,.ppt,.pptx'
export const MAX_FILE_BYTES = 10 * 1024 * 1024

/** Dosyayı sunucuya göndermeden denetler; sorun yoksa null. */
export function checkFile(file: File): string | null {
  const ext = /\.[^.]+$/.exec(file.name)?.[0].toLowerCase() ?? ''
  if (!ALLOWED_EXTENSIONS.split(',').includes(ext)) return `"${file.name}" desteklenmeyen bir dosya türü.`
  if (file.size === 0) return `"${file.name}" boş bir dosya.`
  if (file.size > MAX_FILE_BYTES) return `"${file.name}" 10 MB sınırını aşıyor.`
  return null
}
