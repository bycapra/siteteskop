# Raporlar (PDF/Excel) — tasarım

Tarih: 2026-12-21 · Faz 2 · Durum: taslak (kullanıcı onayı bekliyor)

## Amaç ve neden

Site yöneticisi ve muhasebeci, finans verisini **resmi belge** olarak dışarı verebilmeli: sakine verilen hesap ekstresi,
genel kurulda okunan gelir-gider tablosu, denetçiye verilen borçlu/tahsilat dökümü. Veri sistemde zaten var (tahakkuk,
tahsilat, cari, gelir-gider); eksik olan, onu düzgün sayfalanmış, başlıklı, imzalanabilir bir PDF'e ve çalışılabilir bir
Excel'e dökmek.

**Başarı:** yönetici `/raporlar` sayfasından dönemi seçip dört raporun her birini tek tıkla PDF veya Excel olarak indirir;
PDF yazıcıdan çıktığında genel kurulda/denetçiye verilebilecek kalitededir (başlık, dönem, sayfa no, imza alanı, doğru
Türkçe karakterler, Türk para biçimi).

## Hedefler

- Dört rapor, her biri PDF + Excel:
  1. **Borçlu listesi** — bölüm (blok/no), sakin(ler), anapara, gecikme tazminatı, toplam; yalnızca borçlu bölümler,
     en çok borçlu önce; altta toplam satırı.
  2. **Bölüm hesap ekstresi** — tek bölüm, seçilen dönem: devreden bakiye, dönem hareketleri (tarih, açıklama, borç,
     alacak, bakiye), dönem sonu bakiye; altta bugün itibarıyla açık kalemler ve ödenmesi gereken tutar.
  3. **Gelir-gider tablosu** — seçilen dönem: gelirler (aidat/tahakkuk tahsilatları tek satır + aidat dışı gelirler
     kategori kırılımlı), giderler kategori kırılımlı, ara toplamlar, net sonuç (gelir − gider). PDF'in altında
     **Yönetici** ve **Denetçi** imza alanları (ad-soyad / imza / tarih boş çizgileri).
  4. **Tahsilat dökümü** — seçilen dönem: makbuz no, tarih, bölüm, ödeyen/açıklama, yöntem, hesap, tutar; iptal edilen
     tahsilat ve iptal kayıtları ayrı işaretli, toplam net.
- Her PDF'te: site adı (+ adres varsa), rapor adı, dönem (ör. "01.01.2027 – 31.03.2027"), oluşturma tarihi ve
  oluşturan kişi, sayfa numarası ("Sayfa 2 / 5"), sayfa kırılınca tekrar eden tablo başlığı.
- Tutarlar Türk biçiminde (`1.234,56 ₺`), tarihler `gg.aa.yyyy`. Excel'de tutarlar **sayı** hücresi (para biçimli),
  tarihler tarih hücresi; başlık satırı dondurulmuş, filtre açık.
- Sakin kendi bölümünün ekstresini (yalnız PDF yeterli; Excel de aynı uçtan gelirse sorun değil) panodaki "Borcum"
  kartından indirebilir.

## Hedef dışı

- Zamanlanmış/e-posta ile gönderilen raporlar, rapor arşivi (oluşan dosyalar saklanmaz; her istekte yeniden üretilir).
- Kullanıcının kendi rapor tasarlaması, logo yükleme, özel şablon.
- Tahakkuk listesi, arıza/rezervasyon raporları, bütçe karşılaştırması (sonraki sürümler).
- Geçmiş bir tarih itibarıyla borçlu listesi (borçlu listesi **bugün** itibarıyladır; gecikme tazminatı zaten
  bugüne göre hesaplanıyor).
- Hesaplar arası virman / açılış bakiyesi (Treasury'de yok; gelir-gider tablosu buna göre).

## Anti-hedefler (çalışsa bile başarısızlık sayılır)

- Ekranda görülen tutarla rapordaki tutarın farklı çıkması. Rapor, mevcut ekranlarla **aynı hesap kodunu** kullanmalı
  (`Allocator`/`LineState`, `CashEntryService` toplamları); ikinci bir hesaplama yazılmaz.
- Türkçe karakterlerin (ğ, ş, ı, İ, ç, ö, ü) PDF'te kutu/soru işareti çıkması — özellikle Docker imajında.
- Başka sitenin verisinin ya da yetkisiz bir rolün rapora erişebilmesi.
- PDF'in tarayıcıya/yazıcıya göre değişmesi (bu yüzden sunucuda üretiliyor).

## Kısıtlar

- Modüller birbirine başvurmaz; yalnız `Siteteskop.Shared`. .NET 10, Central Package Management, `dotnet build`
  0 uyarı (NuGet audit dahil).
- Kiracı izolasyonu: `X-Site-Id` başlığı, global filtre; her yeni uç için izolasyon testi.
- UI ve mesajlar Türkçe; kullanım kılavuzu aynı değişiklikte güncellenir.
- Docker `aspnet:10.0` (Debian) imajında sistem fontu yok.

## Yaklaşımlar

- **A) Sunucu üretir: QuestPDF + ClosedXML (seçildi).** Tutarlı sayfalama, tekrar eden tablo başlığı, gömülü font,
  yetki sunucuda, entegrasyon testiyle doğrulanabilir. Bedel: QuestPDF Community lisansı yıllık geliri 1M $ altındaki
  şirketler için ücretsiz; sınır aşılırsa ücretli lisans gerekir. ClosedXML MIT.
- **B) Sunucu üretir: PdfSharp/MigraDoc + ClosedXML.** Aynı mimari, PDF tarafı MIT; ama yerleşim API'si zahmetli,
  sayfalama/başlık tekrarı için daha çok kod, görsel kalite daha düşük.
- **C) Tarayıcı üretir: yazdırma görünümü + `exceljs`.** Yeni backend paketi yok; ama PDF'i kullanıcı yazdırma
  penceresinden kaydeder, kenar boşluğu/sayfalama tarayıcıya göre değişir. Resmi belge hedefine uymadığı için elendi.

Kullanıcı A'yı seçti ("Önerinle devam et", 2026-12-21).

## Kullanıcının kararları

- Raporlar resmi belge niteliğinde olacak (yukarıdaki PDF öğeleri, imza alanı).
- `/raporlar` sayfası finans rolleri için (SiteManager, Accountant, SuperAdmin); dönem seçici; her raporda
  **PDF indir** ve **Excel indir**.
- İlk sürüm: yukarıdaki dört rapor. Sakin kendi ekstresini indirebilir. Personel ve sakinler başkalarının finans
  raporunu göremez.
- Teknik: yaklaşım A. QuestPDF Community lisans koşulu kullanıcıya söylendi; risk kabul edildi.
- **Sakin ekstresi kapsamı (2026-12-21):** dönem en erken sakinin giriş tarihinden (`MoveInDate`) başlar; daha önceki
  her şey tek "Devreden bakiye" satırıdır. Malik ve kiracı ikisi de indirebilir. `from` giriş tarihinden önceyse
  sessizce giriş tarihine çekilir ve PDF'te gerçek dönem yazılır (400 değil — kurucu kararı). Aynı bölümde birden çok
  güncel kaydı varsa en eski giriş tarihi kullanılır. `MoveInDate` boşsa sınır yoktur (kayıt eski; kurucu kararı).

## Mimari (Claude'un önerisi — dokümanın onayıyla kesinleşir)

QuestPDF ve ClosedXML `Siteteskop.Shared`'a girer (modüller yalnız Shared'a başvurabildiği için; Claude'un kararı).

### Yerleşim: rapor, verinin sahibi modülde; çizim Shared'da

Ayrı bir "Reports" modülü, Dues ve Treasury'nin verisine Shared arayüzleriyle uzanmak zorunda kalır ve hesapları
(dağıtım, tazminat, avans) ikinci kez yazma riskini doğurur (anti-hedef). Bunun yerine:

- **`Siteteskop.Shared/Reports/`** — işten bağımsız belge modeli ve çiziciler:
  - `ReportDocument`: başlık bilgisi (site adı/adresi, rapor adı, dönem metni, oluşturma zamanı, oluşturan),
    bölümler listesi. Bölüm türleri: `ReportTable` (kolonlar: başlık, tür `Text|Money|Date|Integer`, hizalama,
    göreli genişlik; satırlar; isteğe bağlı toplam satırı; satır vurgusu ör. iptal edilmiş/üstü çizili ya da gri),
    `ReportKeyValues` (ör. "Devreden bakiye: …"), `ReportSignatures` (imza kutuları: unvan listesi), `ReportNote`.
  - `IReportRenderer` → `PdfReportRenderer` (QuestPDF; A4 dikey, gerekirse tablo başına yatay seçenek),
    `XlsxReportRenderer` (ClosedXML; her `ReportTable` bir sayfa ya da tek sayfada alt alta — kurucu kararı; başlık
    bilgileri en üst satırlarda).
  - `ReportFormat` (`Pdf|Xlsx`), `ReportFile(byte[] Content, string ContentType, string FileName)` ve endpoint
    yardımcısı `Results.File(...)` ile `Content-Disposition: attachment; filename*=UTF-8''…`.
  - Biçimlendirme: `tr-TR` kültürü sabit (sunucu kültürüne güvenme); para `1.234,56 ₺`, tarih `dd.MM.yyyy`.
  - Font: OFL lisanslı bir TTF ailesi (ör. **Inter** ya da **Noto Sans**; regular + bold yeter) Shared'a
    `EmbeddedResource` olarak eklenir, başlangıçta bir kez `FontManager.RegisterFont(...)`; QuestPDF'te
    `Settings.License = LicenseType.Community` ayarlanır. Lisans dosyası (OFL.txt) fontun yanına konur.
- **Dues** (`Application/DuesReports.cs` ya da benzeri) — borçlu listesi, bölüm ekstresi, tahsilat dökümü; mevcut
  `LedgerLoader`/`Allocator`/`LedgerService` ve `PaymentService` sorgularını kullanır, `ReportDocument` kurar.
- **Treasury** — gelir-gider tablosu. Aidat tahsilatlarının dönem toplamı Dues'tan gelir: Shared'daki
  `ICashMovementSource`'a dönem toplamı veren bir metot eklenir (ör.
  `Task<decimal> SumCollectedAsync(DateOnly from, DateOnly to, CancellationToken ct)`, iptaller düşülmüş net; Dues
  uygular). Gider/gelir kırılımı Treasury'nin kendi verisinden, iptaller düşülmüş net.
- Site adı/adresi: `ISiteDirectory`'ye başlık bilgisi dönen bir metot eklenir (Sites uygular) ya da mevcut
  `GetNamesAsync` + yeni adres alanları — kurucu kararı. Oluşturan: `ICurrentUser` adı.
- Sakin adları (borçlu listesi): `ISiteResidency.ListCurrentAsync()` + `ISiteMembershipResolver.ListMembersAsync`
  (ya da ad döndüren yeni hafif bir metot). Malik ve kiracı ayrı gösterilir (ör. "Ahmet Y. (malik), Ayşe K. (kiracı)").

### Uçlar

Hepsi `GET`, `?format=pdf|xlsx` (varsayılan `pdf`), dosya döner, `.WithTags("Reports")`:

| Uç | Sahibi | Policy | Parametreler |
|----|--------|--------|--------------|
| `/api/reports/debtors` | Dues | `SiteFinance` | `blockId?` |
| `/api/reports/unit-statement/{unitId}` | Dues | `SiteFinance` | `from`, `to` |
| `/api/reports/my-statement/{unitId}` | Dues | `SiteMember` | `from`, `to`; bölüm çağıranın **güncel** sakinliği değilse 404; dönem giriş tarihine çekilir |
| `/api/reports/collections` | Dues | `SiteFinance` | `from`, `to`, `accountId?`, `method?` |
| `/api/reports/income-expense` | Treasury | `SiteFinance` | `from`, `to`, `accountId?` |

- `from`/`to` zorunlu (borçlu listesi hariç), `from ≤ to`, aralık en çok **5 yıl** (kurucu kararı; aşırı büyük
  istekleri sınırlamak için), `to` bugünden ileri olamaz (400; sessizce kırpılmaz). Hatalar `AppValidationException`
  ile Türkçe.
- Dosya adı: `<rapor>-<site-kisa>-<donem>.pdf`, ASCII'ye indirgenmiş (ör. `gelir-gider-eyup-arzum-2027-01-01_2027-03-31.pdf`).
- `format` bilinmiyorsa 400.

### Rapor kuralları

- **Borçlu listesi:** ekrandaki `/api/ledger/units?onlyDebtors=true&sort=debt` ile birebir aynı küme ve sıra
  (`Balance > 0 || LateFeeDue > 0`, sıralama `Balance + LateFeeDue` azalan; `LedgerService.ListAsync`). Kolonlar:
  Blok, Bölüm, Sakin(ler), Vadesi geçmiş anapara, Toplam anapara, Gecikme tazminatı, Toplam borç
  (= `Balance + LateFeeDue`). Başlıkta "Bugün
  itibarıyla (gg.aa.yyyy)". Altta toplam ve borçlu bölüm sayısı. Gecikme tazminatı ekrandaki gibi KMK md. 20 notu ile.
- **Ekstre:** devreden bakiye = `from`'dan önceki tüm hareketlerin bakiyesi; dönem satırları mevcut `LedgerEntryDto`
  sırasıyla; dönem sonu bakiye. Açık kalemler bölümü `UnitLedgerDto.OpenItems` ile (bugün itibarıyla). Başlıkta bölüm
  (blok/no/tür) ve güncel malik/kiracı adları.
- **Gelir-gider:** dönem içi tarihe göre (tahsilat `PaymentDate`, gider/gelir `Date`); iptal kaydı aynı tarihli
  olduğundan net toplamlar doğal olarak doğru çıkar. Bir hesap seçilirse yalnız o hesap (tahsilatlar da
  `AccountId`'ye göre). Kategori sırası Treasury'deki `SortOrder`.
- **Tahsilat dökümü:** `PaymentDate` dönem içinde; iptal edilen tahsilat satırı "İptal edildi" işaretli, iptal kaydı
  eksi tutarla; toplam net.

### Ön yüz

- `frontend/src/modules/reports/` — `ReportsPage` (`/raporlar`), nav öğesi "Raporlar" (finans rolleri; rota koruması).
- Sayfa: üstte dönem seçici (başlangıç/bitiş + hızlı seçimler: Bu ay, Geçen ay, Bu yıl, Geçen yıl) ve isteğe bağlı
  hesap filtresi; altında dört rapor kartı (ad, bir cümle açıklama, **PDF indir** / **Excel indir**). Ekstre kartında
  bölüm seçici (otomatik tamamlama). Borçlu listesi kartında dönem değil "Bugün itibarıyla" yazar.
- İndirme: axios ile `responseType: 'blob'` (token + `X-Site-Id` eklenir), dosya adı `Content-Disposition`'dan,
  `URL.createObjectURL` ile kaydetme; indirirken düğmede yükleniyor durumu; hata blob'u JSON ProblemDetails olarak
  okunup mevcut hata gösterimine verilir.
- Kısa yollar: `/cari/:unitId` sayfasına **Ekstre indir**; `/gelir-gider` ve `/tahsilatlar` listelerine mevcut
  filtrelerin dönemiyle **PDF/Excel** düğmesi (kurucu kararı: zaman kalırsa; zorunlu değil). Panodaki sakin
  "Borcum" kartına **Ekstre indir (PDF)** — dönem: bu yılın başı → bugün.
- `PageHeader` `help` bağlantısı yeni kılavuz bölümüne.

### Docker / altyapı

- QuestPDF Linux'ta kendi yerel kütüphanesini (Skia) paketle getirir; `aspnet:10.0` (Debian, glibc) imajında
  çalıştığı container içinde doğrulanmalı. Gerekirse eksik sistem kütüphanesi (`libfontconfig1` vb.) Dockerfile'a.
- nginx: dosya yanıtları için ek ayar beklenmiyor; `Content-Disposition` aynı origin olduğu için okunabilir.
  Geliştirmede Vite proxy kullanıldığından CORS `exposedHeaders` gerekmez; yine de `Cors` ayarına
  `Content-Disposition` eklenmesi zararsız.

## Testler

- Entegrasyon (her uç): finans rolüyle 200 + doğru `Content-Type` + PDF imzası `%PDF` / XLSX zip imzası; XLSX
  ClosedXML ile açılıp hücre değerleri ve toplamlar ekrandaki uçlarla (`/api/ledger/units`, `/api/cash-entries` totals,
  `/api/payments`) karşılaştırılır (anti-hedef: tutarlar aynı olmalı).
- Yetki: Staff/Owner/Tenant → 403 (finans uçları); sakin `my-statement` yalnız kendi güncel bölümü, aksi 404;
  giriş tarihinden önceki hareketler satır olarak görünmez, devreden bakiyede toplanır.
- İzolasyon: A sitesinin kullanıcısı B sitesinin bölümü için ekstre → 404; başka siteye `X-Site-Id` → 403.
- Doğrulama: `from > to`, eksik tarih, bilinmeyen `format`, aralık sınırı → 400.
- Ekstre: devreden bakiye + dönem hareketleri = dönem sonu bakiye; iptalli tahsilat/tahakkuk içeren senaryo.
- Gelir-gider: iptal edilmiş gider ve iptal edilmiş tahsilat net toplama girmez; hesap filtresi.
- Türkçe karakter: PDF metninde "ğşıİçöü" geçiyor (ör. PDF metin çıkarımı ya da font gömüldüğünü doğrulayan basit
  kontrol — kurucu kararı); Docker'da elle bir kez kontrol.

## Dokümantasyon

- `kullanim_kilavuzu/`: yeni bölüm `NN-raporlar.md` (roller: `finans`; sakin ekstresi `herkes` ilgili bölümde/
  panoda), README içindekiler + modül durumu tabloları, `01-baslarken.md` rol tablosu, SSS (son numaralı bölüm,
  yeniden numaralanır), `sozluk.md` (ekstre, devreden bakiye).
- `AGENTS.md` (Shared/Reports, uçlar, yerleşim kuralı, font/lisans notu, yol haritasında ✅), `backend/README.md`,
  `frontend` AGENTS bölümü.

## Kurucuya bırakılanlar

- Shared/Reports belge modelinin tam şekli, PDF görsel ayrıntıları (renk, punto; tasarım paleti `#2563EB`, sade).
- Excel'de çok tablolu raporların sayfa düzeni.
- Site başlık bilgisinin Shared'a nasıl taşınacağı; sakin adlarının hangi arayüzle alınacağı.
- Liste sayfalarına kısa yol düğmeleri (isteğe bağlı).
- Paket sürümleri (QuestPDF ve ClosedXML'in net10.0 ile uyumlu, audit uyarısız son sürümleri).
