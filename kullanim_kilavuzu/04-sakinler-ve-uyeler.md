---
baslik: Sakinler ve üyeler
roller: yonetim
---

# 4. Sakinler ve üyeler

[← İçindekiler](README.md)

**Menü:** Sakinler & Üyeler

**Kimler kullanabilir:** Site yöneticisi, muhasebeci ve personel listeyi görür. Üye ekleme, rol değiştirme, siteden çıkarma
ve bölüme bağlama yalnızca **site yöneticisi** (ve sistem yöneticisi) içindir.

## Temel kavramlar

- **Üye:** Siteye erişimi olan kişidir. Her üyenin o sitede bir **rolü** vardır: *Site Yöneticisi*, *Muhasebeci*, *Personel*,
  *Kat Maliki* veya *Kiracı*. Rollerin yetkileri için bkz. [Roller ve yetkiler](01-baslarken.md#roller-ve-yetkiler).
- **Sakinlik kaydı:** Bir üyeyi bir bağımsız bölüme **Malik** ya da **Kiracı** olarak bağlar. Giriş ve çıkış tarihleri
  tutulur. Çıkış tarihi boşsa kişi halen oturuyordur.
- Aidat borcu **kişiye değil bağımsız bölüme** yazılır. Kiracı değişse de bölümün carisi devam eder.

## Liste

Sütunlar: **Ad soyad**, **E-posta**, **Telefon**, **Rol**, **Bağımsız bölüm**, **Durum** (Aktif / Pasif), **Eklenme**.
**Ad veya e-posta ara…** kutusuyla ve **Rol** filtresiyle süzebilirsiniz.

## Üye ekleme

1. **Üye ekle** butonuna basın.
2. **E-posta** girin.
   - Bu e-posta sistemde **kayıtlıysa** kişi yalnızca siteye eklenir. Ad ve şifre gerekmez.
   - **Kayıtlı değilse** **Ad soyad** ve **Geçici şifre** girerek yeni bir kullanıcı oluşturursunuz. Geçici şifreyi kişiye
     iletin. Şifre en az 8 karakter olmalı, rakam ve küçük harf içermelidir. Şifreyi elle yazabilir ya da **Şifre oluştur**'a
     basarak rastgele bir şifre ürettirebilirsiniz. Kaydetmeden önce kopyalama simgesiyle kopyalayın; şifre sonradan görüntülenemez.
3. **Telefon** isteğe bağlıdır ve `(5xx) xxx xx xx` biçimindedir.
4. **Rol** seçin.
5. İsteğe bağlı **Bağımsız bölüm** alanından kişiyi hemen bir bölüme bağlayabilirsiniz:
   - Bölümü blok adı veya numarayla arayın.
   - **İlişki:** *Kiracı* rolü için kendiliğinden *Kiracı*, diğer roller için *Malik* seçilir. Değiştirebilirsiniz.
   - **Giriş tarihi** isteğe bağlıdır.
6. **Kaydet**'e basın.

## Rol değiştirme

Satırdaki kalem simgesine (**Rolü değiştir**) tıklayın, yeni rolü seçip kaydedin.

## Siteden çıkarma

Satırdaki kişi-eksi simgesine (**Siteden çıkar**) tıklayıp onaylayın. Birden fazla üyeyi onay kutularıyla seçip listenin üstündeki
çubuktan **Siteden çıkar** ile toplu olarak da çıkarabilirsiniz.

- Kişinin **kullanıcı hesabı silinmez.** Yalnızca bu siteye erişimi kalkar. Başka sitelerdeki üyelikleri sürer.
- Kişinin bu sitede halen devam eden sakinlik kayıtları **bugünün tarihiyle kapatılır.** Geçmiş kayıtlar korunur.

## Koruma kuralları

- Kimse **kendi** rolünü değiştiremez ve kendini siteden çıkaramaz.
- Sitenin **son site yöneticisi** çıkarılamaz ve rolü düşürülemez. Önce başka birini site yöneticisi yapın.
  (Sistem yöneticisi bu kurala tabi değildir.)
- Toplu çıkarmada seçilenlerden biri bu kurallara takılıyorsa **hiçbir üye çıkarılmaz.**

## Bölüm sakinlik kayıtları

Sakinlik kayıtlarını iki yerden yönetebilirsiniz:

- **Sakinler & Üyeler** listesinde satırdaki ev simgesi (**Bağımsız bölümlere bağla**): kişinin bağlı olduğu bölümleri gösterir.
- **Bağımsız Bölümler** listesinde satırdaki kişi simgesi: o bölümün sakinlerini gösterir.

Açılan pencerede:

- **Sakin ekle** / **Bölüme bağla:** Üyeyi veya bölümü seçin, **İlişki** (Malik / Kiracı) ve isteğe bağlı **Giriş tarihi** girip ekleyin.
- **Taşındı olarak işaretle (bugün):** Kaydın çıkış tarihine bugünü yazar. Kayıt *Eski sakin* olarak görünmeye devam eder.
- **Düzenle:** İlişkiyi, giriş ve çıkış tarihlerini değiştirir. *Çıkış tarihi* boş bırakılırsa kişi halen oturuyor sayılır.
- **Kaydı sil:** Yanlış açılmış bir kaydı tamamen kaldırır.

**Kurallar**

- Bir bölüme yalnızca o sitenin **aktif üyesi** bağlanabilir.
- Aynı kişinin aynı bölümde aynı anda tek bir güncel kaydı olabilir.
- Siteden çıkarılan bir kişinin kapanmış kaydı, kişi yeniden üye yapılmadan tekrar açılamaz (çıkış tarihi silinemez).
