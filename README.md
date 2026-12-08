# Siteteskop

Apartman ve site yönetimleri için çoklu site (SaaS) destekli yönetim uygulaması.

| Klasör       | İçerik                                                    |
|--------------|-----------------------------------------------------------|
| `backend/`   | .NET 10 Web API + PostgreSQL — bkz. [backend/README.md](backend/README.md) |
| `frontend/`  | React + TypeScript + MUI (yakında)                        |

Frontend ve backend bağımsız projelerdir; yalnızca HTTP API (`/api/...`) üzerinden konuşurlar.

## Hızlı başlangıç

```bash
docker compose up -d                 # PostgreSQL
cd backend/src/Siteteskop.Api
dotnet run                           # http://localhost:5080/scalar
```

## Yol haritası

- **Faz 1:** ✅ Yetki + Site yapısı · Sakinler · Aidat/Tahakkuk · Tahsilat/Cari · Gider & Kasa/Banka · Duyurular · Dashboard
- **Faz 2:** Arıza/Talep · Rezervasyon · Personel/Görev · Belge arşivi · Raporlar
- **Faz 3:** Online ödeme · SMS/e-posta/push · Anket/Genel kurul · Ziyaretçi/Kargo · Sayaç paylaştırma · Sakin mobil
