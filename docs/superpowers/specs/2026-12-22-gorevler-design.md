# Görev yönetimi (personel/görevler) — tasarım

Tarih: 2026-12-22 · Faz 2 · Durum: taslak (kullanıcı onayı bekliyor)

## Amaç ve neden

Sitede düzenli yapılması gereken işler var: merdiven temizliği, bahçe sulama, havuz klor ölçümü, jeneratör kontrolü,
filtre değişimi. Bugün bunlar görevlinin aklında ya da bir defterde duruyor; yönetici bir işin yapılıp yapılmadığını,
hangi günlerin atlandığını göremiyor. Arıza/talep modülü sakinden gelen tek seferlik işleri kapsıyor; bu modül
**yönetimin planladığı, tekrar eden işleri** kapsar.

Takip **yönetimin iç takibidir** (kullanıcı kararı): yönetici ve görevliler görür, sakin görmez.

**Başarı:** yönetici bir kez "her Pazartesi ve Perşembe merdiven temizliği, Ahmet" tanımlar; görevli her gün
**Bugün** listesinde işlerini görüp telefondan **Yapıldı** der (isteğe bağlı not/fotoğraf); yönetici kaçırılan ve geciken
işleri tek ekranda görür ve "bu ay 8 temizlikten 6'sı yapıldı" sorusunun cevabını geçmişten alır.

## Hedefler

- Üç görev türü (kullanıcı kararı):
  1. **Takvime bağlı:** her gün, haftanın seçili günleri ya da ayın belirli günü. Her tarih ayrı bir iştir; günü
     geçen ve yapılmayan tarih **kaçırıldı** sayılır.
  2. **Aralığa bağlı:** "son yapılıştan N gün sonra". Geç kalınırsa **gecikmiş** görünür; kaçırılan sayısı tutulmaz.
  3. **Tek seferlik:** bitiş tarihi olan iş; geçerse **gecikmiş**, yapılınca biter.
- Görev **isteğe bağlı** bir kişiye atanır (kullanıcı kararı). Atanmamış görev bütün görevlilerin listesinde çıkar.
  Atanmış görevi başka bir görevli de işaretleyebilir; işaretleyenin adı kaydedilir.
- **Yapıldı** kaydına not ve en çok 5 fotoğraf/dosya eklenebilir (isteğe bağlı).
- Geçmiş bir tarihin işi sonradan işaretlenebilir; kayıt **geç yapıldı** olarak görünür, gerçek yapılış tarihi tutulur.
- Yönetici bir tarihi notla **atlandı** yapabilir (bayram, havuz kapalı); o tarih kaçırılan sayılmaz.
- Ekranlar `/gorevler`: **Bugün**, **Görevler** (tanımlar), **Geçmiş**. Menüde rozet, genel bakışta özet kart.

## Hedef dışı (ilk sürüm)

- Bildirim (SMS/e-posta/push) — Faz 3.
- Görev içinde kontrol listesi (alt maddeler), saat bazlı planlama (yalnız gün vardır).
- Sakine görünürlük; denetim/genel kurul raporu (PDF) — sonra Raporlar'a eklenebilir.
- Personel kartı, maaş, izin takibi (seçilmeyen B seçeneği; maaş zaten Gelir-Gider'de gider olarak girilir).
- Görevden arıza talebi açma ya da gider bağlama.

## Anti-hedefler (çalışsa bile başarısızlık sayılır)

- Kural değiştirilince geçmişin değişmesi (dün "kaçırıldı" olan gün bugün kaybolursa ya da yeni gün eklenirse takip
  güvenilmez olur).
- Görevlinin telefonda işini 2 dokunuştan fazla adımla işaretlemesi.
- Arka planda zamanlanmış iş gerektirmesi (projede yok; Arıza'nın 3 günlük otomatik kapanışı da hesaplanarak yapılır).
- Sakinin herhangi bir uçtan görev verisi görebilmesi.

## Kısıtlar

- Modüler monolit kuralları (`AGENTS.md`): modül yalnızca `Siteteskop.Shared`'a bağlı; diğer modüllere Shared arayüzleriyle.
- `ITenantEntity` + tenant izolasyon testi; soft delete; filtreli tekil indeksler; enum'lar metin.
- Gün sınırı Türkiye saati (UTC+3, `SiteClock`). "Bugün" ve "gün bitti" hep buna göre.
- Dosyalar `IFileStorage` + `UploadRules` (uzantı listesi, 10 MB), Duyurular/Arıza ile aynı.
- Frontend'de "bugün" `todayIso` (UTC+3) kullanılır.

## Yaklaşımlar

| | Yaklaşım | Artı | Eksi |
|---|---|---|---|
| **A (seçilen)** | Tarihler kuraldan **hesaplanır**; yalnızca **kayıtlar** (yapıldı/atlandı) saklanır; kural değişikliği yeni bir **kural sürümü** açar | Arka plan işi yok; Arıza'nın türetilmiş durumuyla aynı desen; kural değişince geçmiş sürüm aynen kalır | Okumada hesaplama (görev sayısı küçük, sorun değil) |
| B | Her gün için iş satırı bir **arka plan işiyle** üretilir | Sorgu basit | Barındırılan servis, kaçırılan çalışmaların telafisi, çok kopyada çakışma; projede hiç arka plan işi yok |
| C | Satırlar okunurken eksikse **o an üretilir** | Arka plan işi yok | GET içinde yazma, eşzamanlı isteklerde yarış, kilit gerekir |

Kullanıcı nasıl yapılacağını Claude'a bıraktı; Claude **A**'yı seçti: Arıza otomatik kapanışıyla tutarlı, B ve C'nin
taşıdığı altyapı/yarış riskini taşımıyor.

## Kullanıcının kararları

- Modül görev yönetimidir, personel kaydı değil (2026-12-22).
- Takip yönetimin iç takibi; sakin görmez; fotoğraf isteğe bağlı.
- Tekrar: takvime bağlı + aralığa bağlı + tek seferlik, üçü birlikte.
- Atama isteğe bağlı; atanmamış görev herkesin listesinde; başkası da işaretleyebilir, işaretleyen kaydedilir.
- Önerilen tasarım (aşağıdaki kurallar ve ekranlar) "uygun" ile onaylandı.

## Mimari (Claude'un önerisi — dokümanın onayıyla kesinleşir)

### Modül

`backend/src/Modules/WorkTasks` → `Siteteskop.Modules.WorkTasks`, `WorkTasksModule : IModule`. Ad bilerek `Tasks`
değil: `Task` (System.Threading.Tasks) ile karışmasın. Varlıklar `WorkTask…`.

### Veri modeli (hepsi `ITenantEntity`, `BaseEntity`)

- **`WorkTask`** (düzenlenebilir): `Title` (≤ 200), `Description` (≤ 2000, isteğe bağlı), `Location` (≤ 200, isteğe
  bağlı), `Kind` `Calendar | Interval | OneOff`, `IsActive`. Kayıtları olan görev silinemez (409), yalnızca pasife alınır.
  Kaydı olmayan görev silinebilir (soft delete).
- **`WorkTaskSchedule`** (kural sürümü; değişmez gibi kullanılır, yalnızca `ValidTo` kapatılır):
  `TaskId`, `ValidFrom` (DateOnly), `ValidTo` (DateOnly?, hariç), `AssigneeUserId` (Guid?),
  - Calendar: `Frequency` `Daily | Weekly | Monthly`, `Weekdays` (Weekly; `int[]`, 1 = Pazartesi … 7 = Pazar, en az bir),
    `MonthDay` (Monthly; 1–31; ayda o gün yoksa ayın son günü),
  - Interval: `IntervalDays` (1–365),
  - OneOff: `DueDate`.
  Kural, atama ya da tarih değişince güncel sürüm `ValidTo = bugün` ile kapatılır ve `ValidFrom = bugün` ile yeni sürüm
  açılır (aynı gün içinde ikinci değişiklik, bugün açılmış sürümü yerinde günceller; geçmiş etkilenmez). Pasife alma
  güncel sürümü bugün kapatır; yeniden aktif etme bugünden yeni sürüm açar. İlk sürümün `ValidFrom`'u görevin
  **başlangıç tarihidir** (oluştururken seçilir, varsayılan bugün; geçmiş tarih olamaz). İsteğe bağlı **bitiş tarihi**
  son sürümün `ValidTo`'sunu belirler.
- **`WorkTaskRecord`**: `TaskId`, `OccurrenceDate` (DateOnly; hangi günün/vadenin işi), `Kind` `Done | Skipped`,
  `DoneOn` (DateOnly, Türkiye saatiyle kaydın günü), `ByUserId`, `Note` (≤ 1000; Skipped'de zorunlu). Bir görev+tarih
  için tek kayıt (filtreli tekil indeks `is_deleted = false`). Geri alma = soft delete.
- **`WorkTaskAttachment`**: `RecordId`, dosya bilgisi; kayıt başına ≤ 5.

### Hesaplama (`Occurrences`, tek kaynak, saf fonksiyon — birim testli)

Bir tarih aralığı için görevin "beklenen işlerini" üretir, kayıtlarla eşleştirir, her birine durum verir:

- **Calendar:** aralıktaki her gün, o günü kapsayan sürümün kuralına uyuyorsa bir iştir; atanan kişi o sürümünkidir.
  Durum: kayıt `Done` → **Yapıldı** (`DoneOn > OccurrenceDate` ise **Geç yapıldı**); `Skipped` → **Atlandı**; kayıt yok
  ve tarih < bugün → **Kaçırıldı**; tarih = bugün → **Bekliyor**.
- **Interval:** tek bir "sıradaki vade" vardır: son `Done`/`Skipped` kaydının `DoneOn`'u + `IntervalDays`; hiç kayıt
  yoksa sürümün `ValidFrom`'u. Vade ≤ bugün ve kayıt yok → vade < bugün ise **Gecikmiş (N gün)**, = bugün ise
  **Bekliyor**. İşaretlenen kayıt `OccurrenceDate = vade` taşır. Aralık değişirse yeni sürüm: sıradaki vade
  son kayıt + yeni aralık (kayıt yoksa yeni `ValidFrom`).
- **OneOff:** tek iş, `DueDate`. Kayıt yok: vade < bugün **Gecikmiş**, vade ≥ bugün **Bekliyor** (vadeden önce de
  listede görünür; bkz. Bugün). `Done` → bitti. `Skipped` → **İptal**.
- Pasif görev ve `ValidTo` sonrası günler iş üretmez.

### Yetki

| İşlem | Kim |
|---|---|
| Görevleri, Bugün'ü, Geçmiş'i görmek | `SiteStaff` (SiteManager, Accountant, Staff, SuperAdmin) |
| Görev tanımlamak, düzenlemek, pasife almak, silmek | `SiteManagement` |
| **Yapıldı** işaretlemek, not/dosya eklemek | SiteManager, Staff, SuperAdmin (Accountant **hayır** → 403) |
| **Atla** (Calendar/Interval), **İptal** (OneOff) | `SiteManagement` |
| Geri almak | işaretleyen kişi aynı gün (Türkiye saatiyle); yönetici her zaman |

Sakinler (Owner/Tenant) her uçta 403 (grup politikası `SiteStaff`).

### Kurallar

- Geçmiş tarih işaretleme: Calendar'da en çok **30 gün** geriye (Claude'un kararı; hesaplamayı sınırlar), ileri tarih
  olamaz (400 `date`). Bekliyor/Kaçırıldı olmayan bir tarihe (kurala uymayan gün, pasif dönem) kayıt → 400.
  Aynı tarih zaten kayıtlı → 409.
- Interval/OneOff işaretlemede tarih istemciden gelmez; sunucu sıradaki vadeyi kullanır.
- Atanan kişi sitenin aktif SiteManager ya da Staff üyesi olmalı (400 `assigneeUserId`). Üyelikten çıkarılan atanan
  kişinin açık görevleri atanmamış gibi herkesin listesinde çıkar (sürüm değişmez; okumada üyelik kontrol edilir).
- Yazmalar site başına advisory lock altında (`pg_advisory_xact_lock(class, key)`, Arıza ve rezervasyonla ayrı sınıf):
  aynı işin iki kişi tarafından aynı anda işaretlenmesi tekil indeksle 409'a düşer.

### Uçlar (`/api/work-tasks`, grup `SiteStaff`, `.WithTags("WorkTasks")`)

- `GET /` — tanımlar (sayfalı; `search`, `active`, `assigneeUserId`, `kind`); her satırda kuralın Türkçe özeti için
  alanlar + sıradaki iş tarihi.
- `GET /{id}` — görev + güncel sürüm + sürüm geçmişi + son 30 günün işleri.
- `POST /` (201), `PUT /{id}`, `POST /{id}/deactivate`, `POST /{id}/activate`, `DELETE /{id}` (kaydı varsa 409).
- `GET /today?mine=` — Bugün listesi: bugünün işleri (Bekliyor + bugün yapılmış/atlanmış), son **7 gün**ün Kaçırıldı
  işleri, Gecikmiş Interval/OneOff işleri, vadesi önümüzdeki 7 gün içindeki OneOff'lar. `mine=true`: bana atanmış +
  atanmamış.
- `GET /history` — sayfalı iş satırları: `from`, `to` (≤ 1 yıl), `taskId`, `userId` (atanan ya da işaretleyen),
  `status`; altta durum sayıları (`done`, `late`, `skipped`, `missed`).
- `GET /summary` — `todayTotal`, `todayDone`, `missedThisWeek` (Pazartesi'den bugüne), `overdue`, `openForMe`
  (rozet: bugün bekleyen + gecikmiş, bana atanmış + atanmamış).
- `POST /{id}/records` `{ date?, kind, note? }` (201), `DELETE /{id}/records/{recordId}` (204),
  `POST /{id}/records/{recordId}/attachments` (multipart `files`, antiforgery kapalı),
  `GET|DELETE /{id}/records/{recordId}/attachments/{attId}`.
- `GET /assignees` — atanabilir kişiler (aktif SiteManager + Staff üyeleri).

Elle yazılan FK'lar (migration `AddWorkTasks`): `site_id → sites` (4 tablo), `assignee_user_id`/`by_user_id → users`.

### Ön yüz (`frontend/src/modules/work-tasks`, rota `/gorevler`)

- Menü öğesi **Görevler** (SiteStaff rolleri), rozet = `summary.openForMe`.
- **Bugün** sekmesi (herkes için varsayılan): satır başına durum simgesi, görev, tarih/gecikme, atanan; **Yapıldı**
  (tek dokunuş; isteğe bağlı not + dosya ekleyebilen küçük pencere, "Kaydet" ya da doğrudan "Yapıldı"), **Atla**
  (yönetici, not zorunlu), **Geri al**. Üstte **Yalnız benimkiler** anahtarı (görevli için varsayılan açık).
- **Görevler** sekmesi (yalnız yönetici): tanım listesi, **Yeni görev** formu: başlık, açıklama, yer, tür; türe göre
  gün seçici (Pzt…Paz düğmeleri) / ayın günü / aralık gün sayısı / bitiş tarihi; başlangıç ve isteğe bağlı bitiş;
  atanan (isteğe bağlı). Pasife al / aktif et / sil.
- **Geçmiş** sekmesi: tarih aralığı, görev, kişi, durum süzgeçleri; durum sayıları.
- Görev detayı `/gorevler/:id`: kural özeti ("Her Pazartesi ve Perşembe"), sürüm geçmişi, son 30 gün takvim şeridi.
- Genel bakış: SiteManager, Accountant ve Staff için `WorkTasksWidget` ("Bugün 5/7 yapıldı · bu hafta 2 kaçırıldı ·
  1 gecikmiş").
- Sorgu anahtarları `workTasks` + aktif site; değişiklik sonrası `invalidateWorkTasks(qc)`.
- Etiketler `shared/i18n/tr.ts`.

## Testler

- `OccurrencesTests` (DB'siz): Calendar günlük/haftalık/aylık (31 → ayın son günü, Şubat), sürüm değişimi geçmişi
  korur, aynı gün ikinci değişiklik, pasif dönem; Interval sıradaki vade (kayıtsız, kayıtlı, atlanmış, aralık değişimi);
  OneOff durumları; Türkiye saatiyle gün sınırı.
- `WorkTaskTests` (HTTP, Testcontainers): tanımlama ve yetki (Staff tanımlayamaz, Accountant işaretleyemez, sakin 403);
  işaretle/geç işaretle/30 gün sınırı/ileri tarih/kurala uymayan gün/çift kayıt 409; atla (not zorunlu); geri alma
  (aynı gün işaretleyen evet, ertesi gün hayır — `ExecuteSqlAsync` ile `created_at` geri alınarak; yönetici her zaman);
  Bugün listesi (`mine`, kaçırılan 7 gün, atanan kişinin üyeliği bitince herkese); geçmiş sayıları; özet; kayıtlı görev
  silinemez; dosya ekleme sınırları.
- `TenantIsolationTests` tarzı: A sitesinin kullanıcısı B'nin görevine/kaydına/dosyasına her uçtan 403/404.

## Dokümantasyon

- Kılavuz: yeni bölüm `kullanim_kilavuzu/13-gorevler.md` (`roller: yonetim`); SSS 14'e kaydırılır; README içerik ve
  modül durumu tabloları, `01-baslarken.md` rol tablosu, `sozluk.md` (görev, kaçırıldı, gecikmiş, atlandı).
- `AGENTS.md` (modül listesi, yeni bölüm, yol haritasında Staff/tasks ✅), `backend/README.md`.
- `PageHeader` `help` bağlantısı yeni bölüme.

## Kurucuya bırakılanlar

- Kural özeti metninin tam biçimi, ekran yerleşiminin ayrıntıları, simge seçimi.
- `Weekdays` saklama biçimi (`int[]` ya da bit maskesi) ve `GET /` satırındaki "sıradaki iş" hesabının ayrıntısı.
- Geçmiş sorgusunda sayfalama hesaplanan satırlar üzerinde bellekte yapılır (yıllık aralık, site başına az görev).
