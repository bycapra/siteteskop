---
baslik: Başlarken
roller: herkes
---

# 1. Başlarken

[← İçindekiler](README.md)

## Giriş yapma

1. Tarayıcıda Siteteskop adresini açın. **Hoş geldiniz** ekranı gelir.
2. **E-posta** ve **Şifre** alanlarını doldurun. Şifrenizi görmek için alanın sağındaki göz simgesine tıklayın.
3. **Giriş yap** butonuna basın.

**Güvenlik kuralları**

- Şifre 5 kez üst üste yanlış girilirse hesap 10 dakika kilitlenir. Süre dolunca yeniden deneyebilirsiniz.
- Çok kısa sürede çok sayıda giriş denemesi yapılırsa sistem bir süre yeni denemeleri reddeder. Bir dakika bekleyip tekrar deneyin.
- Şifre en az 8 karakter olmalı, en az bir rakam ve bir küçük harf içermelidir.
- Oturumunuz siz kullandıkça kendiliğinden yenilenir. Uygulamayı 7 gün hiç açmazsanız yeniden giriş yapmanız gerekir.

**Çıkış yapmak için:** sağ üstteki baş harflerinizin yazdığı yuvarlak simgeye tıklayın ve **Çıkış yap**'ı seçin.

> Şifrenizi unuttuysanız site yöneticinize ya da sistem yöneticisine başvurun. Uygulamada şu an "şifremi unuttum"
> bağlantısı yoktur. Şifreyi sistem yöneticisi **Kullanıcılar** sayfasından yeniler.

## Ekranın bölümleri

- **Sol menü:** Rolünüze göre yalnızca kullanabileceğiniz sayfalar görünür. Sayfalar **Günlük işler**, **Site yapısı**,
  **Mali işler** ve **Yönetim** başlıkları altında toplanır. **Yönetim** altında Siteler ve Kullanıcılar bulunur. Mobilde menüyü sol üstteki ☰ simgesiyle açarsınız.
- **Üst çubuk, site seçici:** Birden fazla siteye üyeyseniz, hangi sitede çalıştığınızı buradan seçersiniz.
  Tüm sayfalar seçili sitenin verisini gösterir. Site değiştirdiğinizde ekrandaki bilgiler o siteye göre yenilenir.
- **Üst çubuk, rol etiketi:** Seçili sitedeki rolünüzü gösterir (ör. *Site Yöneticisi*).
- **Listeler:** Tablolarda arama kutusu ve filtreler bulunur. Sayfa başına 25, 50 veya 100 satır gösterebilirsiniz.
  Satırın sonundaki göz simgesi (**Detay**) kaydın ayrıntısını açar. Bazı listelerde satıra çift tıklamak da aynı işi görür.
  Telefonda ve dar ekranda tablo yerine her kayıt için bir **kart** görünür: ayrıntıyı açmak için karta dokunun. Toplu seçim olan
  listelerde kartın onay kutusunu ya da **Bu sayfadakileri seç**'i kullanın.
- **Yardım:** Sol menünün en altındaki **Kullanım Kılavuzu** bu kılavuzu uygulamanın içinde açar. Yalnızca rolünüzün
  kullanabildiği bölümler listelenir. Soldaki **Kılavuzda ara…** kutusuyla bütün bölümlerde arama yapabilirsiniz.
  Sayfa başlıklarının yanındaki **?** simgesi, o sayfayı anlatan bölümü doğrudan açar.
- **Kılavuzu indirme:** Kullanım Kılavuzu sayfasındaki **PDF olarak kaydet** butonu, görebildiğiniz bütün bölümleri tek
  sayfada açar ve yazdırma penceresini getirir. Hedef olarak *PDF olarak kaydet*i seçin. **Word olarak indir** butonu ise
  kılavuzun tamamını Word belgesi olarak indirir (bu buton yalnızca sunucuda Word dosyası hazırsa görünür).

## Roller ve yetkiler

Bir kullanıcının her sitede ayrı bir rolü olur. Örneğin bir kişi A sitesinde *Site Yöneticisi*, B sitesinde *Kat Maliki*
olabilir. Ayrıca bütün sistemden sorumlu bir **Sistem Yöneticisi** rolü vardır.

| Sayfa / işlem | Sistem Yöneticisi | Site Yöneticisi | Muhasebeci | Personel | Kat Maliki / Kiracı |
|---|:-:|:-:|:-:|:-:|:-:|
| Genel Bakış: site yapısı | ✅ | ✅ | ✅ | ✅ | – |
| Genel Bakış: mali özet, aylık grafik | ✅ | ✅ | ✅ | – | – |
| Genel Bakış: kendi bölümünün borcu, son duyurular | – | – | – | – | ✅ |
| Kullanım Kılavuzu | ✅ | ✅ | ✅ | ✅ | ✅ (kendisini ilgilendiren bölümler) |
| Duyurular: **okuma** | ✅ | ✅ | ✅ | ✅ | ✅ (kendisine gidenler) |
| Duyurular: **yayınlama, düzenleme, silme, kim okudu** | ✅ | ✅ | ✅ | ✅ | – |
| **Rezervasyonlar** · Kendi adına rezervasyon ve iptal | ✅ | ✅ | ✅ | ✅ | ✅ |
| **Rezervasyonlar** · Alan ayarları ve diğer üyelerin rezervasyonlarını iptal | ✅ | ✅ | – | – | – |
| Arıza & Talepler: **talep açma, yazışma** | ✅ | ✅ | ✅ | ✅ | ✅ (kendi bölümü ve ortak alan) |
| Arıza & Talepler: **görüntüleme** | ✅ | ✅ | ✅ | ✅ | kendi talepleri ve ortak alan talepleri |
| Arıza & Talepler: **işleme alma, çözüldü, iç not** | ✅ | ✅ | ✅ | ✅ | – |
| Arıza & Talepler: **sorumlu atama, iptal, gider bağlama, kategoriler** | ✅ | ✅ | ✅ | – | – |
| Görevler: **Bugün listesi ve geçmişi görme** | ✅ | ✅ | ✅ | ✅ | – |
| Görevler: **Yapıldı işaretleme, not ve fotoğraf** | ✅ | ✅ | – | ✅ | – |
| Görevler: **tanımlama, düzenleme, atlama, pasife alma** | ✅ | ✅ | – | – | – |
| Anketler: **oy verme** | dairesi varsa | dairesi varsa | dairesi varsa | dairesi varsa | ✅ (kendi dairesi için) |
| Anketler: **bütün anketleri görme** | ✅ | ✅ | ✅ | – | – |
| Anketler: **hazırlama, yayınlama, bitirme, iptal** | ✅ | ✅ | – | – | – |
| Genel Kurul: **tamamlanan kararları görme** | ✅ | ✅ | ✅ | ✅ | ✅ |
| Genel Kurul: **çağrıyı ve gündemi görme** | ✅ | ✅ | ✅ | dairesinin malikiyse | yalnız malik |
| Genel Kurul: **malik listesi, katılım ve oylar, belge indirme** | ✅ | ✅ | ✅ | – | – |
| Genel Kurul: **hazırlama, çağrı, katılım ve oy girişi, tamamlama** | ✅ | ✅ | – | – | – |
| Belgeler: **görme ve indirme** | ✅ | ✅ | ✅ | sakinlere açık olanlar | sakinlere açık olanlar |
| Belgeler: **yükleme, düzenleme, kategoriler** | ✅ | ✅ | ✅ | – | – |
| Belgeler: **silme** | ✅ | ✅ | – | – | – |
| Bloklar, Bağımsız Bölümler, Sakinler & Üyeler: **görüntüleme** | ✅ | ✅ | ✅ | ✅ | – |
| Bloklar, Bağımsız Bölümler, Sakinler & Üyeler: **ekleme, düzenleme, silme** | ✅ | ✅ | – | – | – |
| Aidat & Tahakkuk, Tahsilatlar, Daire Carileri | ✅ | ✅ | ✅ | – | – |
| Kasa & Banka, Gelir & Gider | ✅ | ✅ | ✅ | – | – |
| Raporlar (gelir-gider, borçlu listesi, ekstre, tahsilat dökümü) | ✅ | ✅ | ✅ | – | – |
| Kendi bölümünün ekstresini indirme (Genel Bakış) | – | – | – | – | ✅ |
| Siteler: site bilgilerini düzenleme | ✅ | ✅ (kendi sitesi) | – | – | – |
| Siteler: yeni site, silme, pasife alma | ✅ | – | – | – | – |
| Kullanıcılar | ✅ | – | – | – | – |

> Kat maliki ve kiracılar **Genel Bakış**, **Duyurular**, **Anketler**, **Genel Kurul**, **Belgeler**, **Arıza & Talepler**, **Rezervasyonlar** ve **Kullanım Kılavuzu** sayfalarını görür.
> Genel Bakış'ta oturdukları bölümün borcunu ve aktif taleplerini görürler.

## İlk kurulum: adım adım

Yeni bir siteyi kullanıma almak için önerilen sıra:

1. **Siteyi oluşturun** (sistem yöneticisi): *Yönetim › Siteler › **Yeni site***. Bkz. [Siteler](02-siteler.md).
2. **Site yöneticisini ekleyin:** Üst çubuktan yeni siteyi seçin ve *Sakinler & Üyeler › **Üye ekle*** ile yöneticiyi
   *Site Yöneticisi* rolüyle ekleyin.
3. **Blokları oluşturun:** *Bloklar › **Yeni blok***. Tek binalı bir apartmanda da bir blok açılır (ör. "A Blok" ya da apartmanın adı).
4. **Bağımsız bölümleri oluşturun:** Blok kartındaki **Toplu birim ekle** ile katları ve daireleri tek seferde açın.
   Bkz. [Bloklar ve bağımsız bölümler](03-bloklar-ve-bagimsiz-bolumler.md).
5. **m² ve arsa paylarını girin:** Aidatı m²'ye veya arsa payına göre dağıtacaksanız her bölüm için bu bilgiler eksiksiz
   olmalıdır. **Genel Bakış**'taki *Arsa payı kontrolü* kartı eksikleri gösterir.
6. **Sakinleri ekleyin:** Malik ve kiracıları üye olarak ekleyip dairelerine bağlayın. Bkz. [Sakinler ve üyeler](04-sakinler-ve-uyeler.md).
7. **Kasa ve banka hesaplarını tanımlayın:** Sistem varsayılan bir **Kasa** hesabı açar. Banka hesaplarınızı ekleyin.
   Bkz. [Kasa & banka](07-kasa-banka-gelir-gider.md).
8. **Aidatı tahakkuk ettirin:** *Aidat & Tahakkuk › **Yeni tahakkuk***. Bkz. [Aidat ve tahakkuk](05-aidat-ve-tahakkuk.md).
9. **Sakinlere duyurun:** *Duyurular › **Yeni duyuru*** ile ilk duyurunuzu yayınlayın. Bkz. [Duyurular](09-duyurular.md).
10. **Ödemeleri kaydedin:** *Tahsilatlar › **Yeni tahsilat*** ya da daire carisinden **Tahsilat al**.
   Bkz. [Tahsilat ve daire carileri](06-tahsilat-ve-daire-carileri.md).

## Genel Bakış sayfası

Sayfa, girişten sonra ilk açılan ekrandır. Ne gösterdiği rolünüze göre değişir.

### Yönetici ve muhasebeci

Site yöneticisi ve muhasebeci sayfanın üstünde sitenin mali durumunu görür:

- **Açık borç:** bölümlerin ödenmemiş aidat ve diğer borçlarının toplamı. Altında kaç bölümün borçlu olduğu yazar.
- **Vadesi geçmiş:** son ödeme tarihi geçmiş borç. Altında işleyen gecikme tazminatı yazar.
- **Bu ay tahsilat:** bu ay kaydedilen tahsilatların toplamı.
- **Kasa ve banka:** aktif kasa ve banka hesaplarındaki paranın toplamı.
- **Aylık tahakkuk, tahsilat ve gider** grafiği: her ay bölümlere yazılan borç, alınan tahsilat ve yapılan gider yan yana
  görünür. Sağ üstteki **Son 3 ay**, **Son 6 ay**, **Son 9 ay** ve **Son 12 ay** butonlarıyla dönemi seçin; seçiminiz
  hatırlanır. İptal edilen kayıtlar tutarlardan düşülmüştür.
- **En borçlu daireler:** borcu en yüksek beş bölüm (tazminat dahil). Bölüme tıklayınca carisi açılır, **Tümü** bütün
  daire carilerini gösterir.
- **Son hareketler:** son tahsilatlar ile gelir ve gider kayıtları, en yenisi üstte. Tahsilata tıklayınca bölümün carisi,
  gelir ya da gidere tıklayınca **Gelir & Gider** sayfası açılır.

Bunların altında **Site yapısı** başlığıyla aşağıdaki kartlar yer alır.

### Site yapısı (yönetici, muhasebeci, personel)

- **Bağımsız bölüm**, **Blok**, **Üye / sakin** sayıları ve **Toplam brüt alan** (altında net alan).
- **Birim dağılımı:** daire, dükkan, ofis gibi türlerin sayısı ve oranı.
- **Arsa payı kontrolü:** Bütün bölümlerin arsa payı girilmiş ve payların toplamı 1 ise yeşil *"Arsa payları tutarlı"*
  mesajı görünür. Değilse bir uyarı çıkar. Uyarıda payı girilmiş ve eksik bölümlerin sayısı ile payların toplamı yer alır.

Personel mali bilgileri görmez; sayfada yalnızca site yapısı ve son duyurular bulunur.

### Kat maliki ve kiracı

Sakinler halen oturdukları her bölüm için bir kart görür. Kartın başlığında blok ve bölüm numarası ile *Malik* ya da
*Kiracı* etiketi bulunur. Kartta şunlar yazar:

- **Borç** (fazla ödeme varsa **Avans**, hesap kapalıysa *Borç yok*).
- **Bugün ödenecek:** bugün ödenmesi gereken toplam, gecikme tazminatı dahil.
- **Vadesi geçmiş** ve **Gecikme tazminatı**.
- Açık borçların listesi: her borcun adı, son ödeme tarihi, kalan tutarı, kaç gün geciktiği ve işleyen tazminatı.

Kartın sağ üstündeki **Ekstre indir** düğmesi bu yılın başından bugüne kadarki hesap ekstresini PDF veya Excel olarak
indirir (bkz. [Sakinin kendi ekstresi](12-raporlar.md#sakinin-kendi-ekstresi)).

Tutarlar sayfanın açıldığı günün tarihiyle hesaplanır. Ödemeler yönetim tarafından tahsilat olarak kaydedildikçe karta
yansır. Bölüm bağlantısı olmayan bir sakin *"Size bağlı bir bağımsız bölüm yok"* mesajını görür; bu durumda site
yönetimine başvurmalıdır.

Sayfanın altında herkes için **Son duyurular** kartı bulunur.
