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
