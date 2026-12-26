import type { QueryClient } from '@tanstack/react-query'

/**
 * Tahakkuk veya tahsilat değişince birbirine bağlı tüm finans sorgularını yeniler: avans yeni tahakkuklara mahsup
 * edildiği için tahakkuk işlemi tahsilat tutarlarını, tahsilat işlemi cari ve kasa/banka bakiyelerini değiştirir.
 */
export function invalidateLedger(qc: QueryClient) {
  void qc.invalidateQueries({ queryKey: ['accruals'] })
  void qc.invalidateQueries({ queryKey: ['payments'] })
  void qc.invalidateQueries({ queryKey: ['ledger'] })
  void qc.invalidateQueries({ queryKey: ['cash'] })
}

/** Görev listesi, Bugün, Geçmiş, özet ve ayrıntıyı yeniler (menü rozeti ve genel bakış kartı dahil). */
export function invalidateWorkTasks(qc: QueryClient) {
  void qc.invalidateQueries({ queryKey: ['workTasks'] })
}

/** Belge listesini ve kategorilerini yeniler (kategorinin "Kullanılıyor" bilgisi belgelere bağlıdır). */
export function invalidateDocuments(qc: QueryClient) {
  void qc.invalidateQueries({ queryKey: ['documents'] })
}

/** Anket listesini, ayrıntısını ve menü rozetini yeniler. */
export function invalidatePolls(qc: QueryClient) {
  void qc.invalidateQueries({ queryKey: ['polls'] })
}

/** Genel kurul listesini ve ayrıntısını yeniler. */
export function invalidateAssemblies(qc: QueryClient) {
  void qc.invalidateQueries({ queryKey: ['assemblies'] })
}
