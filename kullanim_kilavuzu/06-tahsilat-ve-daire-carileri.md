---
baslik: Tahsilat ve daire carileri
roller: finans
---

# 6. Tahsilat ve daire carileri

[← İçindekiler](README.md)

**Menü:** Tahsilatlar · Daire Carileri

**Kimler kullanabilir:** Site yöneticisi ve muhasebeci (ve sistem yöneticisi).

**Tahsilat**, bir bağımsız bölüm için alınan ödemenin kaydıdır. **Daire carisi**, bir bölümün borç-alacak hesabıdır:
tahakkuklar borç, tahsilatlar alacak olarak yazılır.

---

## Tahsilat kaydetme

Tahsilatı iki yerden kaydedebilirsiniz: **Tahsilatlar › Yeni tahsilat** ya da bir bölümün carisinde **Tahsilat al** (bu durumda
bölüm önceden seçilidir).

1. **Bağımsız bölüm**'ü seçin. Numara ya da blok adıyla arayabilirsiniz. Listede her bölümün bakiyesi görünür
   (*Borç yok*, borç tutarı ya da *Avans*).
2. Bölüm seçilince özet çıkar: **Bakiye** ya da **Avans**, varsa *Bugüne kadar işlemiş tazminat*. Tutarı hızlıca doldurmak
   için **Vadesi geçmiş: …** veya **Tüm borç: …** butonlarına basabilirsiniz.
3. **Ödeme tarihi** girin. İleri bir tarih girilemez.
4. **Tutar** girin (ör. `1.500,00`).
5. **Yöntem** seçin: *Nakit*, *Havale/EFT*, *Kredi kartı* veya *Diğer*.
6. **Hesap** seçin: paranın girdiği kasa ya da banka hesabı. Varsayılan hesap seçili gelir.
7. İsteğe bağlı alanlar: **Ödeyen**, **Dekont / referans no**, **Açıklama**.
8. İsterseniz **Ödeme tarihine kadar işlemiş gecikme tazminatından vazgeç** kutusunu işaretleyin (aşağıya bakın).
9. **Mahsup önizlemesi**'ni kontrol edin. Önizleme, tutarın anaparaya, gecikme tazminatına ve avansa nasıl dağıldığını, hangi
   borçların kapandığını ve kalan anaparayı gösterir.
10. **Tahsilatı kaydet**'e basın. Her tahsilata site içinde sıra numaralı bir **makbuz no** verilir (#1, #2…).

### Ödeme nasıl mahsup edilir?

Ödenen tutar şu sırayla borçlara dağıtılır (TBK md. 100):

1. Önce **işlemiş gecikme tazminatı**, en eski vadeli borçtan başlayarak,
2. sonra **anapara**, yine en eski vadeli borçtan başlayarak,
3. artan tutar **avans** olarak bölümde kalır ve sonraki tahakkuklara kendiliğinden mahsup edilir.

Açık borç yoksa tutarın tamamı avans olur.

### Gecikme tazminatı

- Kat Mülkiyeti Kanunu md. 20 gereği, son ödeme tarihi geçmiş **anaparaya aylık %5** gecikme tazminatı işler.
- Hesap **günlüktür** (bir ay = 30 gün) ve basittir; tazminata yeniden tazminat işlemez.
- Tazminat ayrı bir tahakkuk olarak yazılmaz. Sistem onu her an güncel olarak hesaplar. Sistemde yalnızca **tahsil edilen** ve
  **vazgeçilen** tazminat tutarları saklanır.

**Örnek:** Son ödeme tarihi 10 Ocak olan 1.000 ₺ aidat 25 Ocak'ta ödeniyor. Gecikme 15 gündür.
Tazminat = 1.000 × %5 × 15 / 30 = **25 ₺**. 1.025 ₺ ödenirse önce 25 ₺ tazminat, sonra 1.000 ₺ anapara kapanır.

**Tazminattan vazgeçmek:** Kutu işaretlenirse ödeme tarihine kadar işlemiş tazminat **vazgeçilen tazminat** olarak kaydedilir
ve ödeme doğrudan anaparaya gider. Vazgeçme işlemi de kayıt altında tutulur.

---

## Tahsilatlar listesi

Sütunlar: **Makbuz**, **Tarih**, **Bölüm** (altında ödeyen ya da iptal gerekçesi), **Yöntem / hesap**, tutarlar ve **Durum**.
Filtreler: arama (**Bölüm, ödeyen, makbuz no…**), **Yöntem**, **Durum**, **Başlangıç** ve **Bitiş** tarihleri.

### Tahsilat detayı ve iptal

Detayda bölüm, tarih, yöntem ve hesap, **Tutar**, **Anapara**, **Gecikme tazminatı**, varsa **Vazgeçilen tazminat** ve
**Avans (mahsup edilmemiş)** bilgileri ile ödemenin hangi borçlara mahsup edildiği görünür.

**İptal için:** **Tahsilatı iptal et** → **İptal gerekçesi** → **İptal kaydı oluştur**.

- İptal, **aynı tarihli** eksi tutarlı bir ters kayıt yazar. Asıl kayıt silinmez.
- Bu tahsilatın kapattığı borçlar **yeniden açılır.** Gecikme tazminatı, ödeme hiç yapılmamış gibi vadeden itibaren işler.
- Bir tahsilat yalnızca bir kez iptal edilebilir.

---

## Daire carileri

**Daire Carileri** sayfasının üstünde site geneli özet kartları bulunur:

- **Açık borç:** ödenmemiş toplam anapara ve borçlu bölüm sayısı
- **Vadesi geçmiş:** son ödeme tarihi geçmiş anapara ve varsa işleyen tazminat
- **Bu ay tahsilat**
- **Avans:** bölümlerde bekleyen toplam fazla ödeme

Listede her bölümün **Bakiye**, **Vadesi geçmiş**, **İşleyen tazminat** ve **Son ödeme** bilgisi vardır.
Kırmızı tutar **borç**, yeşil *Avans* ise fazla ödeme demektir. Filtreler: **Bölüm ara…**, **Blok**,
**Sıralama** (*Blok / numara* veya *En çok borçlu önce*) ve **Yalnızca borçlular** anahtarı.

### Bölüm carisi

Listede bir satıra (telefonda karta) dokununca ya da tıklayınca bölümün carisi açılır:

- **Kartlar:** **Bakiye**, **Vadesi geçmiş**, **Gecikme tazminatı**, **Ödenecek** (bugün ödenmesi gereken tutar; avans varsa düşülmüş olarak).
- **Açık borçlar:** her borç için tutar, ödenen, kalan, gecikme gün sayısı ve tazminat.
- **Hesap ekstresi:** tarih sırasıyla bütün hareketler (tahakkuk, tahakkuk iptali, gecikme tazminatı, tahsilat, tahsilat
  iptali), **Borç**, **Alacak** ve yürüyen **Bakiye** sütunlarıyla.
- Sağ üstteki **Tahsilat al** butonu bu bölüm için tahsilat formunu açar.
- **Ekstre indir** butonu bu yılın başından bugüne kadarki ekstreyi PDF veya Excel olarak indirir. Başka bir dönem için
  [Raporlar](12-raporlar.md#bölüm-hesap-ekstresi) sayfasını kullanın.

**Bakiye nasıl hesaplanır?** Bakiye = tahakkuklar + tahsil edilen tazminat − tahsilatlar. Artı bakiye borç, eksi bakiye avanstır.
