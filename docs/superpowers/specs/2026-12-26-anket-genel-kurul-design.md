# Anket ve genel kurul — tasarım

Tarih: 2026-12-26 · Faz 3 (ilk modül) · Durum: tasarım onaylandı

## Amaç ve neden

Yönetici sakinlerin fikrini bugün uygulama dışında topluyor; genel kurulda yeter sayıyı ve oyları elle hesaplıyor.
Anket fikir toplar ve bağlayıcı değildir. Genel kurul bölümü toplantının hazırlığını, hesabını ve evrakını üretir;
resmî kayıt ıslak imzalı evraktır. (Neden, Claude'un okumasıdır.)

**Başarı:** yönetici bir anketi birkaç dakikada açar ve sonucu daire bazında görür. Toplantı günü katılanları işaretler,
yeter sayıyı anında görür, toplantı bitince imzaya hazır tutanağı indirir.

## Hedefler

- **Anket:** soru, seçenekler, bitiş tarihi; hedef kitle malikler ya da tüm sakinler; daire başına bir oy, bitişe kadar
  değiştirilebilir; sonuç bitince görünür; kimin ne oy verdiği görünmez.
- **Toplantı:** tarih, yer, gündem, ikinci toplantı; malikler çağrıyı uygulamada görür.
- **Toplantı günü:** katılım ve vekâlet, yeter sayı, gündem maddesi başına oylar ve karar.
- **Çıktı:** çağrı metni, hazirun cetveli, karar tutanağı (PDF). Kararları sakinler de görür.
- Uygulamaya üye olmayan malik elle eklenebilir.

## Hedef dışı (ilk sürüm)

- Uygulamadan genel kurul oyu, çevrim içi toplantı, e-imza (kullanıcı kararı: oy salonda verilir).
- Blok, ada ve temsilciler kurulu toplantıları (KMK md. 69–71). Yalnız sitenin tüm maliklerinin toplantısı desteklenir.
- Gizli oylama, çok seçimli anket, bildirim (SMS/e-posta Faz 4), hazır gündem şablonu.
- İmzalı evrakın taraması bu modülde tutulmaz; **Belgeler**'e yüklenir.

## Anti-hedefler

- Uygulamadaki çağrının resmî tebligat sanılması. Çağrı ekranında ve çıktıda uyarı yazar.
- Eksik veriyle "yeter sayı var" denmesi.
- Anket oyunun bir kişiye ya da daireye bağlanarak gösterilmesi (yönetici dahil).

## Yasal dayanak

634 sayılı KMK, mevzuat.gov.tr metni, 2026-12-26'da okundu (7579 sayılı Kanun, yürürlük 22/5/2026, işlenmiş).
Hukuki görüş değildir; yönetim planı farklı hüküm içerebilir.

| Madde | Kural | Uygulamadaki karşılığı |
|---|---|---|
| 29 | Çağrı en az 15 gün önce, imza karşılığı ya da taahhütlü mektupla. İkinci toplantının yeri ve tarihi ilk çağrıda yazar; iki toplantı arası en az 7 gün | 15 günden kısa süre uyarı verir. Madde bu süreyi olağanüstü toplantı için yazar, biz hepsinde uyarırız |
| 30 | İlk toplantı: maliklerin sayı **ve** arsa payı bakımından yarısından fazlası. İkinci toplantı en geç 15 gün sonra; karar, katılanların salt çoğunluğu | İkinci tarih ilkinden 7–15 gün sonra olmalı, değilse kayıt reddedilir |
| 31 | Her bağımsız bölüm için ayrı oy; bir malikin oyu tüm oyların 1/3'ünü geçemez, kesir atılır. Ortak malikleri bir kişi temsil eder | Oy hesabı aşağıda |
| 31 | Vekil, oyların %5'inden fazlasını kullanamaz; 40 ve daha az bölümde en fazla iki kişiye vekâlet eder | Sınır aşımı kaydedilmez, nedeni yazar |
| 31 | Kendisini doğrudan ilgilendiren kararda malik oy kullanamaz | "Oya katılamaz" seçeneği |
| 32 | Karar noter onaylı deftere yazılır, katılanlar imzalar, karşı oy veren nedenini yazar | Tutanakta karşı oylar ve neden alanı; defterin yerine geçmediği notu |
| 28, 34, 41, 42, 45 | Bazı kararlar özel çoğunluk ister | Karar türü (aşağıda) |

## Yaklaşımlar

| | Yaklaşım | Artı | Eksi |
|---|---|---|---|
| **A (seçilen)** | Oy salonda, uygulama hesap ve evrak üretir | İtiraz riski düşük, resmî kayıt imzalı kâğıt | Uzaktaki malik yalnız vekille katılır |
| B | Malik uygulamadan oy verir | Katılım artar | Geçerliliği tartışmalı; kimlik doğrulama ve itiraz kaydı gerekir |

Claude A'yı önerdi, kullanıcı seçti. Kod tarafında (Claude'un kararı): anket ve genel kurul tek `Governance` modülünde
iki bölümdür, çünkü ikisi de "bu dairenin söz hakkı kimde" sorusunu paylaşır. Duyurulara anket eklemek elendi: duyuru
kişi bazında okunur, anket daire bazında oylanır.

## Anket

- `Poll`: `Question` (≤ 300), `Description` (≤ 4000), `Audience` `Owners | Residents`, `EndsAt`, `PublishedAt`, `ClosedAt`,
  `CancelledAt`. `PollOption` (2–10, ≤ 200). `PollVote`: anket + bölüm başına bir kayıt (süzülmüş tekil indeks).
- Durum türetilir: Taslak, Açık, Bitti, İptal. Arka plan işi yoktur; `EndsAt` geçince anket bitmiştir.
- Oy hakkı **rolden değil güncel sakin kaydından** gelir (`ISiteResidency.ListCurrentAsync`): `Owners` için yalnız malik
  kaydı, `Residents` için malik ya da kiracı. Yönetici de sitede malikse oy verir. Birden çok dairesi olan her daire için
  ayrı oy verir.
- Aynı dairede oy hakkı olan birkaç kişi varsa **son verilen oy geçerlidir**; hepsi dairenin seçimini görür. Ekran bunu
  oydan önce söyler.
  (İnceleme sonrası daraltıldı: daireye oydan sonra bağlanan kişi önceki seçimi göremez, yoksa yönetici kendini daireye
  bağlayıp oyu okuyabilirdi.)
- Bitişe kadar herkes, yönetici dahil, yalnız katılımı görür ("42 / 128 daire"). Ara sonuç gösterilmez: oy
  değiştirilebildiği için sayının değişmesi kimin ne seçtiğini ele verebilir.
- Bitince seçenek başına daire sayısı ve yüzde görünür. Daire–seçenek eşleşmesi hiçbir uçtan dönmez.
- Taslak serbestçe düzenlenir ve silinir. Yayından sonra soru, seçenek ve kitle kilitlenir; bitiş uzatılabilir, anket erken
  bitirilebilir ya da iptal edilebilir.
- Hedef kitlede olmayan üyeye anket 404'tür. Yönetici ve muhasebeci hepsini görür.

## Genel kurul

### Kayıtlar

- `Assembly`: `Kind` `Ordinary | Extraordinary` (olağan/olağanüstü), `Title`, `Location`, `FirstAt`, `SecondAt`, `SecondLocation`, `Status`, divan
  başkanı ve kâtip (serbest metin).
- `AssemblyAgendaItem`: sıra, başlık, açıklama, karar türü, karar metni, sonuç, sonuç notu.
- `AssemblyOwner`: ad, isteğe bağlı `UserId`. `AssemblyUnit`: bölüm, `AssemblyOwner`, blok/no ve arsa payının o anki kopyası.
- `AssemblyAttendance`: toplantı turu (1 ya da 2) + malik; `InPerson | ByProxy`, vekil (listedeki bir malik ya da adı
  yazılan kişi).
- `AssemblyVote`: gündem maddesi + malik; `Yes | No | Abstain | Excluded`, karşı oy nedeni.

### Malik listesi

- Toplantı oluşturulunca sitenin **bütün** bölümlerinden ve güncel malik kayıtlarından kurulur. Depo ve otopark da bağımsız
  bölümdür, listeye girer.
- Aynı malik kümesine ait bölümler tek malikte toplanır. Ortak malikler tek satırdır ("A. Y., B. Y.") ve tek temsilciyle oy
  kullanır.
- Maliki kayıtlı olmayan bölüme ad elle yazılır; aynı kişinin birkaç bölümü tek malike bağlanabilir. Sonraki toplantıda, hâlâ
  kayıtlı maliki olmayan bölümler için son toplantıdaki adlar önerilir.
- "Kayıtlardan yenile" toplantı başlayana kadar çalışır, elle girilenleri korur. Toplantı başlayınca liste donar; sonraki
  satışlar geçmiş toplantıyı değiştirmez.

### Akış

`Taslak → Çağrı yapıldı → Toplantı açık → Tamamlandı`; tamamlanmadan önce `İptal` edilebilir.

1. **Çağrı yap:** en az bir gündem maddesi gerekir. Malikler toplantıyı ve gündemi görür. Tarih, yer ya da gündem sonradan
   değişirse ekran çağrının yeniden tebliğ edilmesi gerekebileceğini söyler.
2. **Toplantıyı başlat:** liste donar, birinci tur açılır, katılım işaretlenir.
3. Yeter sayı yoksa **İkinci toplantıya bırak**: birinci turun katılımı saklanır, ikinci tur boş katılımla açılır. Yeter sayı
   varken bu düğme çıkmaz.
4. **Oylar:** her maddede katılanların hepsi başta "Kabul" gelir; yönetici yalnız ret, çekimser ve oya katılamazları işaretler,
   sonra maddeyi kaydeder. Kaydedilmemiş madde "oylanmadı" görünür. Karar gerektirmeyen madde "Bilgi" türündedir.
   Bir madde kaydedildikten sonra katılım değişirse o maddenin yeniden kaydedilmesi gerekir.
5. **Tamamla:** bütün karar maddeleri kayıtlı olmalıdır. Yönetici gerekçe yazarak kaydı düzeltmeye açabilir; gerekçe
   geçmişte görünür.

### Hesap

Saf ve birim testli tek sınıfta (`AssemblyMath`) durur.

- **Toplam oy** = listedeki bölüm sayısı. **Malikin oyu** = bölüm sayısı, en çok ⌊toplam / 3⌋ (en az 1).
- **İlk toplantı yeter sayısı:** katılan malik sayısı > toplam malik / 2 **ve** katılan arsa payı > toplam / 2. Birden çok
  bölümü olan malik kişi sayısında bir sayılır. Vekille katılan katılmış sayılır.
- Arsa payı kesir olarak, yuvarlamadan toplanır; tam yarı yetmez.
- Bir bölümün arsa payı eksikse arsa payına bağlı sonuç **"Hesaplanamıyor"** olur ve eksik bölümler listelenir. Paylar 1'e
  tamamlanmıyorsa hesap yapılır, yanında uyarı çıkar.
- **Vekil sınırı:** toplam bölüm > 40 ise vekilin başkaları adına kullandığı oy ≤ ⌊toplam × %5⌋; ≤ 40 ise en fazla iki malik.
  Adı yazılan vekiller, büyük/küçük harf ve boşluk farkı yok sayılarak aynı kişi kabul edilir.

| Karar türü | Kabul için gereken |
|---|---|
| Olağan | Kabul oyu, toplantıya katılan oyların yarısından fazla (iki turda da) |
| Sayı ve arsa payı çoğunluğu (yönetici, denetçi, ortak yerde yenilik) | **Bütün** maliklerin sayıca ve arsa payınca yarısından fazlası |
| Beşte dört (yönetim planı değişikliği) | Bütün maliklerin sayıca en az 4/5'i |
| Oybirliği (md. 24, 45) | Bütün malikler |

Uygulama sonucu **önerir**, yönetici onaylar. Öneriden farklı sonuç seçilirse not zorunludur ve tutanağa yazılır: yönetim
planı ya da divan farklı yorumlayabilir.

### Çıktılar

`Shared/Reports` ile yalnız PDF üretilir.

- **Çağrı:** toplantı bilgileri, ikinci toplantı, gündem ve maliklerin imzalayacağı tebliğ listesi.
- **Hazirun cetveli:** blok/no, malik, arsa payı, oy, vekil, imza. Tur başına ayrıdır.
- **Karar tutanağı:** yeter sayı özeti, madde başına oylar, sonuç ve karar metni, karşı oylar ve nedenleri, divan imzaları.
  İlk toplantı yapılamadıysa bu da yazar.

## Yetkiler

| İşlem | Kim |
|---|---|
| Anket ve toplantı oluşturmak, yönetmek | SiteManager, SuperAdmin |
| Tamamını görmek, çıktı almak | + Accountant |
| Ankete oy vermek | Hedef kitledeki güncel sakin, yalnız kendi dairesi için |
| Çağrıyı ve gündemi görmek | Güncel malik kaydı olan üye |
| Tamamlanan toplantının kararlarını görmek | Sitenin her üyesi |

Yönetim dışındakiler kararda madde, karar metni, sonuç ve oy toplamlarını görür; malik adlarını, katılımı ve karşı oyların
sahibini görmez. Taslak ve iptal edilen taslak onlara 404'tür. Çağrısı yapılıp iptal edilen toplantı maliklere "İptal"
olarak görünür.

## Mimari

- `backend/src/Modules/Governance`, yalnız `Siteteskop.Shared`'a bağlıdır. Tüm kayıtlar `ITenantEntity`, soft delete.
- Uçlar: `/api/polls` (liste, `{id}`, POST, PUT, DELETE, `{id}/publish|close|cancel`, `PUT {id}/votes/{unitId}`),
  `/api/assemblies` (liste, `{id}`, POST, PUT, DELETE taslak, `{id}/owners`, `{id}/call|start|adjourn|complete|reopen|cancel`,
  `{id}/attendance`, `{id}/agenda/{itemId}/votes`, `{id}/documents/{call|attendance|minutes}`).
- Yazmalar site başına advisory lock altında çalışır. Oy verme, bitişi kilit içinde yeniden denetler.
- Anket oyu ya da toplantı kaydı olan bölüm silinemez (`IUnitDeletionGuard`, 409).
- Diğer modül tablolarına FK'ler migration'a elle yazılır (`AddPolls`, `AddAssemblies`).
- Ön yüz: `/anketler` (herkes; menü rozeti oy bekleyen anket sayısı) ve `/genel-kurul` (herkes; içerik yetkiye göre).
  Toplantı günü ekranı telefonda ve tablette kullanılabilir olmalıdır.

## Teslim sırası

1. **Anket** (tek başına kullanılabilir). 2. **Genel kurul.** Her biri ayrı plan ve ayrı commit.

## Testler

- `AssemblyMath` birim testleri: tam yarı, 1/3 tavanı, 40 ve 41 bölümde vekil sınırı, eksik arsa payı, farklı paydalar.
- HTTP testleri: site izolasyonu, malik/kiracı/yönetici görünürlüğü, bitişten sonra oy, ikinci toplantı akışı, donan liste.
- Hiçbir anket yanıtında daire–seçenek eşleşmesi bulunmadığı ayrıca sınanır (kişinin kendi dairesi hariç).

## Claude'un kararları (düzeltilebilir)

- Oylar toplam sayı olarak değil malik bazında işaretlenir. Özel çoğunluk arsa payı ister, tutanak karşı oy sahiplerini ister;
  yalnız toplam girilse ikisi de çıkmaz.
- Kanun metninin açık bırakabildiği üç yorum: kişi sayısında çok bölümlü malik bir sayılır; ortak malikler tek malik
  sayılır; ilk toplantıda "oy çokluğu", katılanların yarısından fazlası olarak aranır (temkinli okuma).
- Yönetici ara anket sonucunu görmez.

## Belgeler (dokümantasyon)

Yeni `15-anketler.md` ve `16-genel-kurul.md`; SSS önce 16'ya, sonra 17'ye kayar. README, rol tablosu, sözlük (yeter sayı,
hazirun, vekâlet), `AGENTS.md` ve `backend/README.md` güncellenir.
