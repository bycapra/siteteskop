# Siteteskop Kullanım Kılavuzu

Siteteskop, apartman ve siteler için hazırlanmış bir yönetim panelidir. Bu kılavuz uygulamayı kullanan site yöneticileri,
muhasebeciler, personel, sakinler ve sistem yöneticileri içindir. Her bölüm bir menü sayfasını anlatır.

> Kılavuz, uygulamanın **şu anki** sürümünü anlatır. Uygulamaya yeni bir modül eklendikçe ilgili bölüm eklenir
> veya güncellenir (bkz. [Bu kılavuz nasıl güncellenir?](#bu-kılavuz-nasıl-güncellenir)).

## İçindekiler

| # | Bölüm | Menüdeki adı | Kimler kullanır |
|---|-------|--------------|-----------------|
| 1 | [Başlarken](01-baslarken.md): giriş, site seçimi, roller, ilk kurulum | – | Herkes |
| 2 | [Siteler](02-siteler.md) | Yönetim › Siteler | Sistem yöneticisi, site yöneticisi |
| 3 | [Bloklar ve bağımsız bölümler](03-bloklar-ve-bagimsiz-bolumler.md) | Bloklar, Bağımsız Bölümler | Yönetici, muhasebeci, personel |
| 4 | [Sakinler ve üyeler](04-sakinler-ve-uyeler.md) | Sakinler & Üyeler | Yönetici, muhasebeci, personel |
| 5 | [Aidat ve tahakkuk](05-aidat-ve-tahakkuk.md) | Aidat & Tahakkuk | Yönetici, muhasebeci |
| 6 | [Tahsilat ve daire carileri](06-tahsilat-ve-daire-carileri.md) | Tahsilatlar, Daire Carileri | Yönetici, muhasebeci |
| 7 | [Kasa & banka, gelir & gider](07-kasa-banka-gelir-gider.md) | Kasa & Banka, Gelir & Gider | Yönetici, muhasebeci |
| 8 | [Kullanıcılar](08-kullanicilar.md) | Yönetim › Kullanıcılar | Sistem yöneticisi |
| 9 | [Duyurular](09-duyurular.md) | Duyurular | Herkes okur; yönetici, muhasebeci, personel yayınlar |
| 10 | [Arıza ve talepler](10-ariza-ve-talepler.md) | Arıza & Talepler | Herkes açar ve takip eder; yönetim kadrosu yürütür |
| 11 | [Ortak alan rezervasyonları](11-rezervasyonlar.md) | Rezervasyonlar | Herkes, alan ayarları yöneticilere açık |
| 12 | [Raporlar](12-raporlar.md): gelir-gider tablosu, borçlu listesi, ekstre, tahsilat dökümü (PDF/Excel) | Raporlar | Yönetici, muhasebeci; sakin yalnız kendi ekstresi |
| 13 | [Görevler](13-gorevler.md): tekrar eden ve tek seferlik işlerin takibi | Görevler | Yönetici, muhasebeci, personel |
| 14 | [Belgeler](14-belgeler.md): yönetim planı, genel kurul kararları, sözleşmeler | Belgeler | Herkes görür; yönetici, muhasebeci yükler |
| 15 | [Anketler](15-anketler.md): sakinlerin fikrini sorma, daire başına bir oy | Anketler | Sakinler oy verir; yönetici hazırlar |
| 16 | [Genel kurul](16-genel-kurul.md): çağrı, malik listesi, yeter sayı, oylar, tutanak | Genel Kurul | Yönetici yürütür; muhasebeci izler ve belge indirir; malikler çağrıyı, herkes kararları görür |
| 17 | [Sık sorulan sorular](17-sik-sorulan-sorular.md) | – | Herkes |
| – | [Sözlük](sozluk.md): tahakkuk, mahsup, avans, arsa payı… | – | Herkes |

## Modül durumu

| Modül | Durum |
|-------|-------|
| Giriş, siteler, bloklar, bağımsız bölümler | ✅ Kullanımda |
| Sakinler ve üyeler | ✅ Kullanımda |
| Aidat ve tahakkuk | ✅ Kullanımda |
| Tahsilat ve daire carileri | ✅ Kullanımda |
| Kasa & banka, gelir & gider | ✅ Kullanımda |
| Duyurular | ✅ Kullanımda |
| Genel bakış (mali özet, aylık grafik, sakinin kendi borcu) | ✅ Kullanımda |
| Arıza ve talepler (durum takibi, atama, yazışma, fotoğraf, masraf) | ✅ Kullanımda |
| Ortak alan rezervasyonu | ✅ Kullanımda |
| Raporlar (PDF/Excel: gelir-gider, borçlu listesi, ekstre, tahsilat dökümü) | ✅ Kullanımda |
| Görevler (tekrar eden ve tek seferlik işler, işaretleme, geçmiş) | ✅ Kullanımda |
| Belgeler (belge arşivi, belge başına görünürlük) | ✅ Kullanımda |
| Anketler (daire başına bir oy, bitince sonuç) | ✅ Kullanımda |
| Genel kurul (çağrı, yeter sayı, oylar, karar tutanağı) | ✅ Kullanımda |
| Ziyaretçi/kargo takibi, sayaca göre gider paylaşımı | 🗓️ Sonraki aşama |
| SMS/e-posta bildirimi, online ödeme, sakin mobil uygulaması | 🗓️ Daha sonraki aşama |

## Önemli ilke: mali kayıtlar silinmez, iptal edilir

Tahakkuk, tahsilat, gider ve gelir kayıtları kaydedildikten sonra **değiştirilemez ve silinemez**. Hatalı bir kaydı düzeltmek
için **iptal** edersiniz. İptal, asıl kaydın tersini yazan ayrı bir kayıttır ve bir gerekçe ister. Böylece her hareketin kimin
tarafından, ne zaman ve neden yapıldığı geriye dönük olarak görülebilir. Bu ilke tüm mali bölümler için geçerlidir.

---

## Bu kılavuz nasıl güncellenir?

Bu bölüm kılavuzu güncel tutanlar (geliştiriciler) içindir.

- Kılavuz Markdown dosyalarından oluşur ve uygulama koduyla aynı depodadır. Kullanıcıya görünen bir özellik eklendiğinde,
  değiştiğinde veya kaldırıldığında kılavuz **aynı değişiklikte** güncellenir.
- **Yeni modül:** yeni bir `NN-modul-adi.md` dosyası açın (sıradaki numarayla). Yukarıdaki *İçindekiler* ve *Modül durumu*
  tablolarını güncelleyin. Gerekirse [Başlarken](01-baslarken.md) içindeki *Roller ve yetkiler* tablosuna ve
  [Sözlük](sozluk.md)e ekleme yapın.
- **Yazım kuralları:**
  - Menü, buton ve alan adlarını ekranda yazdığı gibi **kalın** yazın (ör. **Yeni tahakkuk**, **Tahsilatı kaydet**).
  - Kullanıcı dili kullanın. API, veritabanı ve kod terimleri kullanmayın.
  - Her bölümde şu sıra izlenir: *Bu sayfa ne işe yarar*, *Kimler kullanabilir*, *Adım adım işlemler*, *Kurallar ve
    uyarılar*, *İpuçları*.
  - Sayısal örnekler verin (ör. gecikme tazminatı hesabı). Örnek adlar uydurma olsun ve gerçek kişi bilgisi içermesin.
- **Bölüm başlığı (frontmatter):** README dışındaki her dosya şu başlıkla başlar:

  ```
  ---
  baslik: Aidat ve tahakkuk
  roller: finans
  ---
  ```

  `baslik` uygulamadaki Yardım menüsünde görünen addır. `roller` bölümü kimin göreceğini belirler: `herkes`, `yonetim`
  (yönetici, muhasebeci, personel), `finans` (yönetici, muhasebeci), `site-yoneticisi` veya `sistem` (yalnızca sistem
  yöneticisi). Sistem yöneticisi her bölümü görür.
- **Uygulama içi yardım:** Kılavuz, uygulamadaki **Kullanım Kılavuzu** sayfasında bu dosyalardan doğrudan
  gösterilir. Ayrıca bir kopya tutulmaz. Bir sayfanın başlığındaki **?** simgesi `PageHeader` bileşeninin `help` değeriyle
  bir bölüme bağlanır (ör. `help="07-kasa-banka-gelir-gider#gelir--gider"`). Başlık bağlantıları GitHub kuralıyla oluşur:
  küçük harf, boşluk yerine `-`, noktalama silinir. Bir başlığın adını değiştirirseniz ona bağlanan `help` değerlerini de
  güncelleyin.
- **Word sürümü:** `sh kullanim_kilavuzu/araclar/docx.sh <çıktı.docx>` bütün bölümleri tek bir Word belgesinde birleştirir
  (pandoc gerekir; kurulu değilse Docker ile çalışır). Docker imajı bu dosyayı derleme sırasında kendisi üretir. Yerelde
  denemek için `frontend` klasöründe `npm run kilavuz:docx` çalıştırın.
- Ekran görüntüsü eklenecekse `kullanim_kilavuzu/gorseller/` klasörüne koyun ve göreli bağlantıyla verin.
