# Siteteskop

Apartman ve site yönetimleri için çoklu site (SaaS) destekli yönetim uygulaması.

| Klasör       | İçerik                                                    |
|--------------|-----------------------------------------------------------|
| `backend/`   | .NET 10 Web API + PostgreSQL — bkz. [backend/README.md](backend/README.md) |
| `frontend/`  | React + TypeScript + MUI — bkz. [frontend/README.md](frontend/README.md) |
| `kullanim_kilavuzu/` | Son kullanıcı kılavuzu — bkz. [kullanim_kilavuzu/README.md](kullanim_kilavuzu/README.md) |

Frontend ve backend bağımsız projelerdir; yalnızca HTTP API (`/api/...`) üzerinden konuşurlar.

## Hızlı başlangıç

```bash
docker compose up -d                 # PostgreSQL
cd backend/src/Siteteskop.Api
dotnet run                           # http://localhost:5080/scalar
```

## Docker ile tüm uygulama

```bash
cp .env.example .env     # JWT_KEY, POSTGRES_PASSWORD, ADMIN_EMAIL, ADMIN_PASSWORD değerlerini doldurun
docker compose -f docker-compose.full.yml up -d --build
```

Arayüz `http://localhost:8080` (`WEB_PORT` ile değişir); API aynı adresin `/api` yolundan sunulur
(nginx proxy). Veritabanı migration'ları açılışta uygulanır, ilk SuperAdmin `.env`'deki bilgilerle oluşturulur.
Veri `siteteskop-full_pgdata` hacminde tutulur (geliştirme compose'undan ayrıdır). Durdurmak: `docker compose -f docker-compose.full.yml down` (`-v` veriyi de siler).

## Yol haritası

- **Faz 1:** ✅ Yetki + Site yapısı · Sakinler · Aidat/Tahakkuk · Tahsilat/Cari · Gider & Kasa/Banka · Duyurular · Dashboard
- **Faz 2:** ✅ Arıza/Talep · Rezervasyon · Personel/Görev · Belge arşivi · Raporlar
- **Faz 3:** ✅ Anket · ✅ Genel kurul · Ziyaretçi/Kargo · Sayaç paylaştırma
- **Faz 4** (ayrıca iş gerektirenler): SMS/e-posta/push · Online ödeme · Sakin mobil
