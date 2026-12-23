---
baslik: Bloklar ve bağımsız bölümler
roller: yonetim
---

# 3. Bloklar ve bağımsız bölümler

[← İçindekiler](README.md)

**Menü:** Bloklar · Bağımsız Bölümler

**Kimler kullanabilir:** Site yöneticisi, muhasebeci ve personel bu sayfaları görür. Ekleme, düzenleme ve silme yalnızca
**site yöneticisi** (ve sistem yöneticisi) içindir.

Bağımsız bölüm (daire, dükkan, ofis, depo, otopark) her zaman bir bloğa bağlıdır. Önce blokları, sonra bölümleri oluşturun.

---

## Bloklar

### Blok ekleme

1. **Yeni blok** butonuna basın.
2. **Blok adı** (zorunlu, ör. "A Blok"), **Kat sayısı** (1–200, isteğe bağlı) ve **Açıklama** girin.
3. **Kaydet**'e basın.

Her blok bir kart olarak görünür. Kartta kat sayısı ve bloktaki bağımsız bölüm sayısı yazar.

### Toplu birim ekleme

Bir bloğun bütün dairelerini bu işlemle tek seferde açarsınız.

1. Blok kartında **Toplu birim ekle**'ye basın.
2. Doldurun:
   - **Başlangıç katı** ve **Bitiş katı** (-10 ile 200 arasında; bodrum katlar eksi sayıdır, zemin kat 0'dır)
   - **Kat başına birim** (1–50)
   - **Birim türü** (Daire, Dükkan, Ofis, Depo, Otopark, Diğer)
   - **Numaralandırma:**
     - **Kat bazlı:** 1. kat `101, 102…`, 2. kat `201, 202…`. Zemin kat `Z1, Z2…`, 1. bodrum `B1-1, B1-2…`
     - **Sıralı:** `1, 2, 3…`. **Başlangıç no** boş bırakılırsa bloktaki en büyük numaradan devam eder.
   - İsteğe bağlı: **Brüt alan m²**, **Net alan m²**, **Oda sayısı** (ör. `3+1`). Girilen değerler bütün yeni bölümlere uygulanır.
3. Formun altındaki bilgi kutusu kaç bölüm oluşturulacağını gösterir. **Oluştur**'a basın.

Tek seferde en fazla 500 bölüm oluşturabilirsiniz.

**Örnek:** Başlangıç katı 1, bitiş katı 8, kat başına 4 daire, kat bazlı numaralandırma → 32 daire açılır (101–104 … 801–804).

### Blok düzenleme ve silme

- Kalem simgesi (**Düzenle**) bloğun bilgilerini değiştirir.
- Çöp kutusu simgesi (**Sil**) bloğu siler. **İçinde bağımsız bölüm olan blok silinemez.** Önce bölümleri silin.
- **Toplu silme:** **Tümünü seç** ya da kartlardaki onay kutularıyla birden fazla blok seçin. Listenin üstündeki çubuktan **Sil**'e basın.
  Seçilenlerden biri bile silinemiyorsa (içinde bölüm varsa) **hiçbiri silinmez.**

---

## Bağımsız bölümler

Liste şu sütunları gösterir: **Blok**, **No**, **Kat**, **Tür**, **Oda**, **Brüt m²**, **Net m²**, **Arsa payı**,
**Sakinler**. Listeyi **No veya not ara…** kutusuyla, **Blok** ve **Tür** filtreleriyle süzebilirsiniz.

### Tek bölüm ekleme veya düzenleme

1. **Yeni birim** butonuna basın. Düzenlemek için satırdaki kalem simgesini kullanın.
2. Alanlar:
   - **Blok** (zorunlu), **Tür**
   - **Bağımsız bölüm no** (zorunlu). Aynı blokta aynı numara iki kez kullanılamaz; büyük/küçük harf farkı önemsizdir (`z1` = `Z1`).
   - **Kat** (-10 ile 200 arası)
   - **Brüt alan (m²)**, **Net alan (m²)**. Net alan brüt alandan büyük olamaz.
   - **Arsa payı (pay / payda):** Tapudaki gibi girin, ör. pay `12`, payda `480`. İkisi birlikte girilmelidir ve pay paydadan büyük olamaz.
   - **Oda sayısı** (ör. `3+1`), **Notlar**
3. **Kaydet**'e basın.

> **Neden önemli?** Aidatı *Brüt m²*, *Net m²* veya *Arsa payı*na göre dağıtacaksanız, bu bilgisi eksik tek bir bölüm bile
> tahakkuk oluşturmayı engeller. Sistem eksik bölümleri listeler. Arsa paylarının toplamı 1 olmalıdır; kontrolünü **Genel Bakış**
> sayfasında görebilirsiniz.

### Sakinleri görme

Satırdaki kişi simgesi bölümün sakinlerini (malik / kiracı) gösteren pencereyi açar. Ayrıntılar için bkz.
[Sakinler ve üyeler](04-sakinler-ve-uyeler.md#bölüm-sakinlik-kayıtları).

### Silme

- Satırdaki çöp kutusu simgesi bölümü siler. **Bölüme bağlı sakin kayıtları da silinir.**
- **Toplu silme:** Satırların başındaki onay kutularıyla seçip listenin üstündeki çubuktan **Sil**'e basın.
- **Tahakkuk veya tahsilat kaydı olan bölüm silinemez.** Bu kural mali geçmişi korur.
