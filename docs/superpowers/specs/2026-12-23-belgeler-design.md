# Belge arşivi — tasarım

Tarih: 2026-12-23 · Faz 2 (son modül) · Durum: tasarım sohbette onaylandı ("uygun")

## Amaç ve neden

Yönetim planı, genel kurul kararları, sözleşmeler ve projeler bugün dağınık duruyor; sakin bir belgeyi yönetimden
istemek zorunda. Belgeler tek yerde dursun, sakinlere açık olanı sakin kendisi indirsin. (Neden, Claude'un okumasıdır;
kullanıcı itiraz etmedi.)

**Başarı:** yönetici yönetim planını bir kez yükleyip sakinlere açar; sakin **Belgeler** sayfasından indirir; asansör
sözleşmesini yalnız yönetici ve muhasebeci görür.

## Hedefler

- Her belge için görünürlük: **Sadece yönetim** ya da **Sakinlere açık** (kullanıcı kararı). Varsayılan **Sadece yönetim**.
- "Sadece yönetim" belgelerini yalnız yönetici ve muhasebeci (ve SuperAdmin) görür; görevli görmez, yalnız sakinlere açık
  belgeleri görür (Claude'un önerisi, kullanıcı onayladı).
- Belge: başlık, kategori, belge tarihi, isteğe bağlı açıklama, tek dosya. Arama ve kategori süzgeci.
- Hazır kategoriler: Yönetim planı, Genel kurul, Karar defteri, Sözleşmeler, Sigorta, Proje ve ruhsat, Diğer. Site kendi
  kategorisini ekler.
- Sakinlere açık belge sitenin bütün sakinlerine açıktır; blok seçimi yok.

## Hedef dışı (ilk sürüm)

Klasör ağacı, eski sürüm takibi, süre bitimi uyarısı, dosya içinde arama, kimin indirdiğinin takibi.

## Anti-hedefler

- Yetkisiz kişinin gizli belgenin **varlığını** öğrenmesi (liste, sayı, kategori adı, 403 yerine 404 farkı dahil).
- Görünürlük seçilmeden yüklenen belgenin sakinlere açılması.
- Dosyası olmayan belge kaydı.

## Kısıtlar

- Modül kuralları (`AGENTS.md`): yalnız `Siteteskop.Shared`; `ITenantEntity`; soft delete; izolasyon testi.
- `IFileStorage` + `UploadRules` aynen: PDF, görsel, Word, Excel, PowerPoint, TXT; 10 MB (nginx 12m). Büyük taranmış PDF
  bu sınıra takılabilir; sınır değişmez.

## Yaklaşımlar

| | Yaklaşım | Artı | Eksi |
|---|---|---|---|
| **A (seçilen)** | Ayrı `Documents` modülü, kategori + arama | Kalıcı arşiv, kendi yetki kuralı | Yeni modül iskeleti |
| B | Duyurulara "belge" türü eklemek | Az kod | Duyurunun yayın süresi ve hedef kitlesi var, arşiv kalıcı; iki kural karışır |
| C | Klasör ağacı | Tanıdık | Bu ölçekte gereksiz; klasör yetkisi ve taşıma gerekir |

Claude A'yı önerdi, kullanıcı onayladı.

## Mimari

- **`DocumentCategory`**: `Name` (≤ 100, site içinde tekil), `IsActive`, `SortOrder`. Hazır liste ilk kullanımda eklenir
  (Arıza kategorileriyle aynı desen). Kullanılan kategori silinemez (409), pasife alınır.
- **`Document`**: `Title` (≤ 200), `CategoryId`, `DocumentDate`, `Description` (≤ 2000), `Visibility`
  `Management | Residents`, `FileName`, `ContentType`, `Size`, `StorageKey`.
- Belge ve dosya **tek istekte** yüklenir (multipart); dosyasız kayıt oluşamaz.

| İşlem | Kim |
|---|---|
| Sakinlere açık belgeyi görmek, indirmek | sitenin her üyesi |
| Sadece yönetim belgesini görmek, indirmek | SiteManager, Accountant, SuperAdmin; diğerlerine 404 |
| Yüklemek, bilgilerini ve görünürlüğünü düzenlemek, kategoriler | SiteManager, Accountant, SuperAdmin |
| Silmek | SiteManager, SuperAdmin |

- Yönetim dışındaki üyeye kategori listesi yalnız görebildiği belgesi olan kategorileri döner.
- Uçlar: `/api/documents` (liste, `{id}`, `{id}/file`, POST, PUT, DELETE) ve `/api/document-categories`.
- Ön yüz: `/belgeler`, menüde **Belgeler** herkeste.

## Claude'un kararları (düzeltilebilir)

- Yüklenen dosya sonradan değiştirilmez; yanlış dosyada yönetici belgeyi siler, yeniden yüklenir. Muhasebeci silemediği
  için yöneticiden ister.
- Sıralama belge tarihine göre, yeni önce. Yükleyen kişinin adı gösterilmez, yüklenme tarihi gösterilir.
- Silme soft delete'tir; dosya içeriği diğer eklerdeki gibi depoda kalır.

## Belgeler (dokümantasyon)

Kılavuzda yeni `14-belgeler.md` (`roller: herkes`), SSS 15'e kayar; README, rol tablosu, sözlük, `AGENTS.md`,
`backend/README.md` güncellenir.
