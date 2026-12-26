# Siteteskop — Backend

.NET 10 Web API · PostgreSQL · EF Core · ASP.NET Identity + JWT · modüler monolit.

## Gereksinimler

- .NET SDK 10
- Docker (PostgreSQL ve integration testleri için)

## Çalıştırma

```bash
# 1) Kök klasörde veritabanını başlat
docker compose up -d

# 2) API'yi çalıştır (Development: migration + seed otomatik)
cd backend/src/Siteteskop.Api
dotnet run
```

- API: http://localhost:5080
- API dokümantasyonu (Scalar): http://localhost:5080/scalar
- Varsayılan geliştirme yöneticisi: `admin@siteteskop.local` / `Admin12345`
  (`appsettings.Development.json` → `Seed:SuperAdmin`)

## Testler

```bash
cd backend
dotnet test
```

Testler Testcontainers ile geçici bir PostgreSQL container'ı açar; Docker çalışıyor olmalı.

## Proje yapısı

```
src/
  Siteteskop.Api/          Giriş noktası: Program.cs, modül listesi, migration'lar
  Siteteskop.Shared/       Ortak çekirdek: BaseEntity, AppDbContext, multi-tenancy, yetki, hata modeli, rapor çizimi (PDF/Excel)
  Modules/
    Identity/              Giriş, token, kullanıcılar, site üyelikleri
    Sites/                 Siteler, bloklar, bağımsız bölümler, sakinler
    Dues/                  Aidat/tahakkuk, tahsilat, daire carisi
    Treasury/              Kasa/banka, gelir/gider
    Announcements/         Duyurular (hedef, zamanlama, ekler, okundu takibi)
    Reservations/          Ortak alanlar ve saatlik rezervasyonlar
    Maintenance/           Arıza/talepler (durum akışı, atama, yazışma, ekler, gider bağlama)
    WorkTasks/             Görevler (takvime/aralığa bağlı ve tek seferlik işler, işaretleme, geçmiş)
    Documents/             Belge arşivi (kategoriler, belge başına görünürlük, tek dosya)
    Governance/            Anketler (bölüm başına bir oy) ve genel kurul (malik listesi, yeter sayı, oylar, tutanak)
tests/
  Siteteskop.IntegrationTests/
```

Her modül `Domain / Application / Infrastructure / Endpoints` klasörlerine ayrılır ve
`IModule` arayüzünü uygulayan bir sınıfla kendini kaydeder.

### Yeni modül eklemek

1. `src/Modules/<Ad>` altında class library oluştur, `Siteteskop.Shared`'a referans ver.
2. `IModule` uygulayan `<Ad>Module` sınıfını yaz (servisler + endpoint'ler).
3. Entity konfigürasyonlarını `IEntityTypeConfiguration<T>` olarak modül içinde tanımla (otomatik taranır).
4. `Program.cs` içindeki `modules` dizisine ekle, Api projesine referans ver.
5. Migration oluştur:
   ```bash
   dotnet ef migrations add <Ad> -p src/Siteteskop.Api -s src/Siteteskop.Api -o Persistence/Migrations
   ```
   (`dotnet tool restore` ile yerel `dotnet-ef` aracı kurulur.)

## Temel kavramlar

### Çoklu site (multi-tenancy)

- Tenant = **Site**. Bir siteye ait her entity `ITenantEntity` (SiteId) uygular.
- İstemci aktif siteyi **`X-Site-Id`** başlığıyla gönderir. `TenantMiddleware`, kullanıcının o sitede
  üyeliği olduğunu doğrular; yoksa `403` döner.
- `AppDbContext`, `ITenantEntity` sorgularını otomatik olarak aktif siteye filtreler ve başka bir siteye
  ait kaydın yazılmasını engeller. Site seçmemiş SuperAdmin tüm siteleri görür.
- Dikkat: `IgnoreQueryFilters()` sorgudaki **tüm** filtreleri (soft delete dahil) kapatır; yalnızca
  ayrı ve bilinçli sorgularda kullanın.

### Roller ve yetki politikaları

| Politika         | Kimler                                              |
|------------------|-----------------------------------------------------|
| `SuperAdmin`     | Sistem yöneticisi                                   |
| `SiteManagement` | Aktif sitede `SiteManager` (+SuperAdmin)            |
| `SiteStaff`      | `SiteManager`, `Accountant`, `Staff` (+SuperAdmin)  |
| `SiteMember`     | Sitenin tüm üyeleri (`Owner`, `Tenant` dahil)       |

### Kimlik doğrulama

- `POST /api/auth/login` → access token (15 dk) + refresh token (7 gün).
- `POST /api/auth/refresh` refresh token'ı döndürür (rotation). İptal edilmiş bir token tekrar
  kullanılırsa kullanıcının tüm oturumları kapatılır.
- Giriş/refresh uç noktaları IP başına dakikada 10 istekle sınırlıdır (`RateLimiting:AuthPermitPerMinute`).

### Veri kuralları

- Silme işlemleri **soft delete**'tir (`is_deleted`); silinen kayıtlar sorgulardan otomatik düşer.
- `CreatedAt/By`, `UpdatedAt/By` alanları otomatik doldurulur.
- Hatalar RFC 7807 `application/problem+json` formatında, doğrulama hataları camelCase anahtarlarla döner.

## API özeti

| Uç nokta                              | Açıklama                                  | Site başlığı |
|---------------------------------------|-------------------------------------------|:------------:|
| `POST /api/auth/login, refresh, logout` | Oturum                                  |              |
| `GET /api/auth/me`                    | Kullanıcı + site üyelikleri               |              |
| `/api/users`                          | Kullanıcı yönetimi (SuperAdmin)           |              |
| `/api/sites`                          | Siteler                                   |              |
| `/api/members`                        | Aktif sitenin üyeleri                     | ✔            |
| `/api/blocks`                         | Bloklar                                   | ✔            |
| `POST /api/blocks/{id}/units/bulk`    | Toplu bağımsız bölüm oluşturma            | ✔            |
| `/api/units`, `GET /api/units/summary`| Bağımsız bölümler, arsa payı özeti        | ✔            |
| `/api/residents`                      | Sakin ↔ bağımsız bölüm (malik/kiracı) bağı; varsayılan yalnızca güncel sakinler (`includePast=true` geçmişi de getirir) | ✔ |
| `/api/accruals` (+ `preview`, `{id}/reverse`, `by-unit/{unitId}`) | Aidat/tahakkuk: değiştirilemez kayıtlar, iptal ters kayıtla | ✔ (SiteFinance) |
| `/api/payments` (+ `preview`, `{id}/reverse`) | Tahsilat: borçlara otomatik mahsup, gecikme tazminatı, avans; iptal ters kayıtla | ✔ (SiteFinance) |
| `GET /api/ledger/summary`, `/api/ledger/units` (+ `/{unitId}`) | Daire carisi: bakiye, açık borçlar, işleyen tazminat, hesap ekstresi | ✔ (SiteFinance) |
| `GET /api/ledger/monthly?months=12` | Son N ayın (1–24) aylık tahakkuk ve tahsilat toplamları (iptaller düşülmüş, boş aylar 0) | ✔ (SiteFinance) |
| `GET /api/ledger/mine` | Giriş yapan sakinin halen oturduğu bölümlerin bakiyesi, bugün ödenecek tutar ve açık borçları | ✔ (SiteMember) |
| `/api/cash-accounts`, `/api/cash-categories` | Kasa/banka hesapları (bakiyeli) ve gelir/gider kategorileri | ✔ (SiteFinance) |
| `/api/cash-entries` (+ `{id}/reverse`) | Gider ve aidat dışı gelir; iptal ters kayıtla | ✔ (SiteFinance) |
| `GET /api/cash-entries/monthly?months=12` | Son N ayın (1–24) aylık gelir ve gider toplamları | ✔ (SiteFinance) |
| `/api/announcements` (+ `unread-count`, `{id}/read`, `{id}/readers`, `{id}/attachments`) | Duyurular: herkes kendisine gidenleri okur; yayınlama/düzenleme ve okuyan listesi yönetim kadrosuna | ✔ (SiteMember / SiteStaff) |
| `/api/maintenance-requests` (+ `summary`, `unit-options`, `reporters`, `assignees`, `{id}/status`, `{id}/assignment`, `{id}/comments`, `{id}/attachments`, `{id}/expenses`) | Arıza/talepler: sakin kendi talepleri + ortak alan talepleri; yönetim kadrosu hepsi; atama, iptal ve gider bağlama yönetici/muhasebeci | ✔ (SiteMember / SiteStaff / SiteFinance) |
| `/api/common-areas` | GET takvim ve alanlar, POST yeni alan, PUT {id} düzenleme | ✔ (SiteMember, yazma SiteManagement) |
| `/api/reservations` | GET day?areaId=&date=, GET mine (sayfalı), POST, DELETE {id} | ✔ (SiteMember) |
| `/api/work-tasks` (+ `today`, `history`, `summary`, `assignees`, `{id}/deactivate`, `{id}/activate`, `{id}/records`, `{id}/records/{recordId}/attachments`) | Görevler: yönetim kadrosu görür; tanım ve atlama site yöneticisi; Yapıldı yönetici ve personel (muhasebeci 403) | ✔ (SiteStaff / SiteManagement) |
| `/api/documents` (+ `{id}/file`), `/api/document-categories` | Belge arşivi: `Management` belgelerini yönetici ve muhasebeci görür, diğer üyeler yalnızca `Residents` olanları (gizli belge 404); yükleme/düzenleme yönetici ve muhasebeci, silme yönetici | ✔ (SiteMember / SiteFinance / SiteManagement) |
| `/api/polls` (+ `pending-count`, `{id}/publish`, `{id}/end`, `{id}/close`, `{id}/cancel`, `{id}/votes/{unitId}`) | Anketler: oy hakkı güncel sakin kaydından, bölüm başına bir oy; seçenek sayıları yalnız anket bitince döner (yönetici dahil); hedef kitlede olmayana 404 | ✔ (SiteMember / SiteManagement) |
| `/api/assemblies` (+ `{id}/owners`, `{id}/owners/refresh`, `{id}/call`, `{id}/start`, `{id}/adjourn`, `{id}/complete`, `{id}/reopen`, `{id}/cancel`, `{id}/board`, `{id}/attendance`, `{id}/agenda/{itemId}/preview`, `{id}/agenda/{itemId}/votes`, `{id}/documents/{call,attendance,minutes}`) | Genel kurul: oylar salonda verilir, yönetici işler; yeter sayı ve sonuç KMK'ya göre hesaplanır; malikler çağrıdan sonra, diğer üyeler tamamlanınca görür (ad ve tek tek oy yalnız yönetici/muhasebeciye); belgeler PDF | ✔ (SiteMember / SiteManagement / SiteFinance) |
| `/api/maintenance-categories` | Arıza/talep kategorileri (ilk kullanımda hazır liste); yazma yönetici/muhasebeci | ✔ (SiteMember / SiteFinance) |
| `POST /api/{units,blocks,members,residents}/bulk-delete` | Toplu silme `{ "ids": [...] }` (en fazla 500, hep-ya-da-hiç) | ✔ (SiteManagement) |

**Telefon:** Kullanıcı/üye telefonu ve site telefonu isteğe bağlıdır; doluysa `(999) 999 99 99` biçiminde olmalıdır (aksi hâlde 400; alan `phoneNumber`, sitede `phone`). Boş değer null saklanır.

**Tahakkuk kuralları:** Borç bağımsız bölüme yazılır. Dağıtım eşit, brüt/net m² veya arsa payına göre; tutar toplam
(kuruşu kuruşuna paylaştırılır) ya da birim (bölüm/m² başına) olabilir. Aidatta aynı dönem için iptal edilmemiş ikinci
tahakkuk oluşturulamaz (409); birden çok ay tek istekte oluşturulabilir. Kayıtlar düzenlenemez ve silinemez; iptal,
ters işaretli yeni bir kayıttır ve gerekçe ister. Tahakkuku olan bölüm silinemez (409).

**Tahsilat ve cari kuralları:** Tahsilat bağımsız bölüme kaydedilir; ödeme tarihi ileri olamaz. Tutar önce işlemiş
gecikme tazminatına, sonra en eski vadeli borca mahsup edilir (TBK md. 100); artan kısım avanstır ve sonraki
tahakkuklara (o tahsilatın tarihi itibarıyla) otomatik mahsup edilir. Gecikme tazminatı (KMK md. 20) vadesi geçen
anaparaya aylık %5, gün bazında (ay = 30 gün) basit oranla anlık hesaplanır; tahsil edilen kısım kayda geçer.
`waiveLateFee: true` ödeme tarihine kadar işlemiş tazminattan vazgeçer. Makbuz numarası site içinde artar. Kayıtlar
değiştirilemez; tahsilat iptali eksi tutarlı, aynı tarihli ters kayıt ve mahsupların karşı kayıtlarını yazar (borçlar
yeniden açılır). Tahakkuk iptali o tahakkuka yapılmış mahsupları geri alır, para avansa döner. Cari bakiye =
tahakkuklar + tahsil edilen tazminat − tahsilatlar (artı: borç, eksi: avans). Tahsilatı olan bölüm silinemez (409).
Her tahsilat bir kasa/banka hesabına girer (`accountId`; boşsa sitenin varsayılan hesabı).

**Kasa/banka kuralları:** Site ilk kullanımda varsayılan "Kasa" hesabı ve hazır gelir/gider kategorileriyle başlar.
Hesap bakiyesi = tahsilatlar + gelirler − giderler; sıfırdan başlar, eksiye düşebilir. Sitede tek varsayılan hesap
vardır; varsayılan hesap pasife alınamaz ve silinemez. Hareketi olan hesap ve kullanılmış kategori silinemez (409),
pasife alınır; pasif hesaba/kategoriye kayıt yapılamaz (400). Gelir/gider kayıtları değiştirilemez; iptal eksi
tutarlı, aynı tarihli ters kayıttır.

**Duyuru kuralları:** Duyuru tüm siteye ya da seçili bloklara gider; blok duyurusunu yalnızca o blokta halen oturan
sakinler görür. Yayın tarihi ileri ise zamanlanmış, bitiş tarihi geçmişse süresi dolmuş sayılır; sakinler ikisini de
göremez (404). Sabit duyuru yayındayken en üstte durur. Ekler: duyuru başına en fazla 5, dosya başına 10 MB; PDF, görsel,
Word, Excel, PowerPoint, TXT. Okundu bilgisi `POST /api/announcements/{id}/read` ile tutulur; okuma sayıları ve okuyan
listesi yalnızca yönetim kadrosuna, kat maliki ve kiracılar üzerinden verilir.

**Ortak alan rezervasyonları** — Yönetici alanı `name`, `opens` (0–23), `closes` (1–24), `isActive` ile tanımlar.
Üye `areaId`, `date` ve `hour` ile kendisi için bir saat ayırır. Türkiye saatinde bugün dahil 30 gün içinde henüz
başlamamış saatler seçilebilir. Site bazlı işlem kilidi ve benzersiz indeks çifte kaydı önler (409). İptal için
başlangıçtan önce rezervasyon sahibi veya site yöneticisi olmak gerekir. Yalnız yöneticiler diğer üyelerin adını görebilir.
Devam eden veya yaklaşan rezervasyonu kapsam dışı bırakan alan değişiklikleri 409 döner.

**Arıza/talep kuralları:** Talep bir bağımsız bölüme (`unitId`) ya da ortak alana (boş) açılır; sitede artan bir numarası
olur. Sakin yalnızca halen oturduğu bölüm için açar (400 `unitId`); yönetim kadrosu herhangi bir bölüm için ve bir üye
adına (`reporterUserId`) açabilir. Sakin kendi taleplerini ve bütün ortak alan taleplerini görür (talep sahibinin adı
gizli); başkasının bölüm talebi 404. Durumlar Açık → İşlemde → Çözüldü → Kapandı, ayrıca İptal. Yönetim kadrosu
yürütür (Açık ⇄ İşlemde → Çözüldü; Çözüldü → İşlemde/Kapandı); iptal yönetici/muhasebeci (Açık/İşlemde). Talep sahibi
açık talebini geri çeker, çözülen talebi onaylar (Kapandı) ya da itiraz eder (Açık). İptal ve itirazda not zorunlu (400
`note`); izin verilmeyen geçiş 403/409. Çözüldü durumundaki talep 3 gün içinde yanıt gelmezse okunurken Kapandı sayılır
(arka plan işi yok). İzin verilen işlemler ayrıntıdaki `actions` alanındadır. İç not (`isInternal`) ve iç nota bağlı ekleri
sakinler görmez. Ekler: talep başına 10, dosya başına 10 MB (duyurularla aynı tür listesi). Gelir-Gider'deki gider kayıtları
talebe bağlanır (bir gider tek talebe; iptal kaydı bağlanamaz); masraf yalnızca yönetici/muhasebeciye gösterilir, iptal
edilmiş gider toplama katılmaz. Talebi olan bölüm silinemez (409).

**Görev kuralları:** Türler `Calendar` (`Daily`, `Weekly` + `weekdays` 1=Pzt…7=Paz, `Monthly` + `monthDay` 1–31; ayda o gün
yoksa son gün), `Interval` (`intervalDays` 1–365; sıradaki vade = son kaydın günü + aralık) ve `OneOff` (`dueDate`). İş
tarihleri saklanmaz, kural sürümlerinden (`work_task_schedules`, `[validFrom, validTo)`) hesaplanır; yalnızca kayıtlar
(`Done`/`Skipped`) saklanır. Kural ya da atanan değişikliği bugünden yeni sürüm açar (aynı gün ikinci değişiklik yerinde),
geçmiş değişmez. Takvimde günü geçen kayıtsız iş `Missed`, aralık/tek seferlikte vadesi geçen `Overdue`; geç işaretlenen
`Late`. Takvimde en çok 30 gün geri işaretlenir (ileri tarih, kurala uymayan gün 400 `date`; aynı iş 409). Atla notu zorunlu
(400 `note`). Geri alma: işaretleyen aynı gün, site yöneticisi her zaman (403). Pasif görev işaretlenemez (409); kaydı olan
görev silinemez (409). Ekler kayıt başına 5. Atanan kişi aktif SiteManager/Staff olmalı (400 `assigneeUserId`); üyeliği
biterse açık iş atanmamış sayılır, geçmiş günler eski atananın adıyla kalır. Geçmiş günü olan takvim görevinin türü
değiştirilemez (409). Özetteki `todayTotal`/`todayDone` yalnız bugün tarihli işleri sayar. Aralık/tek seferlikte istemcinin gönderdiği `date` sunucunun vadesinden farklıysa 409 (çift
işaretleme). `endDate` geçmişte olamaz (400; değişmeyen geçmiş bitiş kabul); geçmiş bitiş silinir/ileri alınırsa sürümler eski
bitişte kapanır, görev bugünden yeniden başlar. Pasiften açılan aralık görevi açıldığı günden önce gecikmiş sayılmaz.
Yazmalar site başına advisory lock altında.

**Raporlar** — `GET /api/reports/...` dosya döner; `?format=pdf` (varsayılan) veya `xlsx`. Finans rolleri:
`debtors` (bugün itibarıyla, ekrandaki borçlu listesiyle aynı; başka sitenin `blockId`'si 404), `unit-statement/{unitId}`, `collections`, `income-expense`
(`from`, `to` zorunlu; `from ≤ to`, `to` bugünden ileri değil, en çok 5 yıl; `accountId` isteğe bağlı). Sakin:
`my-statement/{unitId}` yalnızca halen oturduğu bölüm için (değilse 404); dönem giriş tarihinden başlar, öncesi devreden
bakiyedir; sakin listesinde yalnızca kendi adı yer alır. Excel'de başlık dondurma ve süzgeç yalnızca tek tablolu
raporlarda. CORS `Content-Disposition` başlığını açar (dosya adı için). Rapor her istekte yeniden üretilir, saklanmaz. PDF QuestPDF (Community lisansı), Excel ClosedXML ile üretilir;
fontlar derlemeye gömülüdür.

**Sakin kuralları:** Üye siteden çıkarıldığında (tekli veya toplu) güncel sakin kayıtları silinmez; aynı işlemde
bugünün tarihiyle (Türkiye saati) kapatılır ve geçmiş korunur. Kapalı bir kayıt, kullanıcı artık üye değilse
`PUT /api/residents/{id}` ile yeniden güncel yapılamaz (400).

## Üretim yapılandırması

`appsettings.json` bilerek boş değerler içerir. Üretimde ortam değişkenleriyle verin:

```
ConnectionStrings__Default=Host=...;Database=...;Username=...;Password=...
Jwt__Key=<en az 32 karakterlik rastgele anahtar>
Cors__AllowedOrigins__0=https://panel.ornek.com
Seed__SuperAdmin__Email=...   Seed__SuperAdmin__Password=...   (yalnızca ilk kurulumda)
Storage__LocalPath=/app/data/files   (yüklenen dosyalar; kalıcı bir diske/volume'a bağlayın)
```

Migration'lar üretimde `Database:MigrateOnStartup=true` ile veya `dotnet ef database update` ile uygulanabilir.
