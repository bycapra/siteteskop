---
baslik: Raporlar
roller: finans
---

# 12. Raporlar

[← İçindekiler](README.md)

## Bu sayfa ne işe yarar?

**Raporlar** sayfasında sitenin mali durumunu resmi belge olarak alırsınız. Her rapor **PDF** veya **Excel** olarak iner.

- **PDF**, genel kurulda okunacak, sakine verilecek veya denetçiye teslim edilecek belge içindir. Her sayfada site adı ve
  adresi, raporun adı, dönemi, sayfa numarası ve raporu kimin ne zaman oluşturduğu yazar. Tablo bir sonraki sayfaya
  taşarsa sütun başlıkları o sayfada tekrar edilir.
- **Excel**, rakamlar üzerinde çalışmak içindir. Tutarlar ve tarihler hesaplanabilir hücrelerdir. Toplayabilir,
  süzebilir ve sıralayabilirsiniz.

Raporlardaki tutarlar ilgili ekranlardaki tutarlarla aynı hesaptan gelir. **Daire Carileri** sayfasında ne görüyorsanız
borçlu listesinde de onu görürsünüz.

## Kimler kullanabilir?

Site yöneticisi, muhasebeci ve sistem yöneticisi. Menüde **Raporlar** olarak görünür. Personel bu sayfayı görmez.

Kat maliki ve kiracı yalnızca **kendi bölümünün** ekstresini indirebilir. Bunun için [Sakinin kendi ekstresi](#sakinin-kendi-ekstresi)
bölümüne bakın.

## Adım adım işlemler

### Dönem seçmek

Sayfanın üstünde **Başlangıç** ve **Bitiş** tarihleri bulunur. Açılışta bu ayın başından bugüne kadarki dönem seçilidir.
Hızlı seçim için **Bu ay**, **Geçen ay**, **Bu yıl** veya **Geçen yıl** düğmelerini kullanın.

**Hesap** alanı, gelir-gider tablosunu ve tahsilat dökümünü tek bir kasa veya banka hesabıyla sınırlar. **Tüm hesaplar**
seçiliyse bütün hesaplar raporlanır.

### Gelir-gider tablosu

Seçilen dönemin gelirlerini ve giderlerini kategori kategori gösterir:

- **Gelir:** ilk satırda **Aidat ve tahakkuk tahsilatları** (dönemde alınan bütün tahsilatlar), altında aidat dışı gelirler
  kategori bazında. En altta **Toplam gelir**.
- **Gider:** giderler kategori bazında, en altta **Toplam gider**.
- **Net sonuç:** toplam gelir eksi toplam gider.
- Belgenin sonunda **Yönetici** ve **Denetçi** için imza kutuları vardır (ad soyad, imza, tarih).

Dönemde hiç hareketi olmayan kategoriler tabloya yazılmaz.

**Örnek:** Mart ayında 18.000 TL aidat tahsil edildi, otopark kirasından 1.500 TL gelir girildi; temizliğe 6.000 TL,
elektriğe 2.400 TL gider yazıldı. Tabloda Toplam gelir 19.500,00 ₺, Toplam gider 8.400,00 ₺, Net sonuç 11.100,00 ₺ olur.

### Borçlu listesi

Bugün itibarıyla borcu olan bölümleri en çok borçlu olandan başlayarak listeler. Sütunlar: **Blok**, **Bölüm**,
**Sakin(ler)** (malik ve kiracı adlarıyla), **Vadesi geçmiş anapara**, **Toplam anapara**, **Gecikme tazminatı** ve
**Toplam borç**. En altta toplamlar ve borçlu bölüm sayısı yazar.

Bu rapor her zaman bugünün tarihiyle hazırlanır, çünkü gecikme tazminatı her gün işler. Sayfada seçtiğiniz dönem ve hesap
bu raporu etkilemez. Anaparası ödenmiş ama gecikme tazminatı kalmış bölümler de listede yer alır.

### Bölüm hesap ekstresi

1. **Bölüm hesap ekstresi** kartında **Bağımsız bölüm** alanından bölümü seçin (blok adı veya bölüm numarasıyla arayabilirsiniz).
2. Dönemi seçin.
3. **PDF indir** veya **Excel indir**e basın.

Ekstrede şunlar bulunur:

- **Devreden bakiye:** dönem başlangıcından önceki bütün hareketlerin bakiyesi.
- **Hesap hareketleri:** dönem içindeki tahakkuklar, tahsilatlar, tahsil edilen gecikme tazminatları ve iptaller (iptaller
  soluk renkte), yürüyen **Bakiye** ile.
- **Dönem sonu bakiye.**
- **Açık kalemler:** bugün itibarıyla ödenmemiş borçlar, gecikme günü ve tazminatıyla. Altında **Bugün ödenmesi gereken** tutar.

Aynı ekstreyi **Daire Carileri** sayfasında bir bölümü açıp sağ üstteki **Ekstre indir** düğmesiyle de alabilirsiniz. Bu
düğme bu yılın başından bugüne kadarki ekstreyi indirir.

### Tahsilat dökümü

Seçilen dönemde kaydedilen tahsilatları tarih sırasıyla listeler: **Makbuz no**, **Tarih**, **Bölüm**, **Ödeyen**,
**Yöntem**, **Hesap**, **Durum** ve **Tutar**. İptal edilen bir tahsilat *İptal edildi*, onu sıfırlayan ters kayıt
*İptal kaydı* olarak görünür. Bu ikisi birbirini sıfırladığı için en alttaki toplam nettir.

### Sakinin kendi ekstresi

Kat maliki ve kiracı, **Genel Bakış** sayfasındaki bölüm kartında **Ekstre indir** düğmesini görür. Düğme bu yılın başından
bugüne kadarki ekstreyi PDF veya Excel olarak indirir.

Ekstre, sakinin o bölüme **giriş tarihinden** itibaren başlar. Giriş tarihinden önceki hareketler (ör. önceki kiracı
dönemine ait tahakkuk ve ödemeler) satır satır gösterilmez; toplamları **Devreden bakiye** satırında yer alır. Bölüme giriş
tarihi girilmemişse ekstre seçilen dönemin başından başlar.

Sakinin kendi ekstresinde **Sakin(ler)** satırında yalnızca kendi adı yazar. Aynı bölümdeki malik ya da kiracının adı bu
ekstrede görünmez; yöneticinin indirdiği bölüm hesap ekstresinde ise bölümün bütün güncel sakinleri yer alır.

## Kurallar ve uyarılar

- Başlangıç ve bitiş tarihleri zorunludur (borçlu listesi hariç). Bitiş tarihi bugünden ileri olamaz, başlangıçtan önce
  olamaz. Bir rapor en çok 5 yıllık dönemi kapsar. Kurala uymayan bir dönemde rapor inmez, kartta bir uyarı görünür.
- Raporlar o anki kayıtlardan her seferinde yeniden hazırlanır, uygulamada saklanmaz. Daha sonra bir kayıt iptal edilirse
  aynı dönemin raporu farklı çıkar. Genel kurula sunduğunuz belgeyi kendiniz saklayın.
- Gelir-gider tablosunda hesaplar arası aktarım ve açılış bakiyesi yoktur (uygulama bunları henüz tutmuyor).
- İptal edilen kayıtlar toplamlara dahil edilmez.

## İpuçları

- Genel kurul için **Bu yıl** veya **Geçen yıl** ile gelir-gider tablosunu PDF olarak alın, imzalatın ve borçlu
  listesini ekleyin.
- Banka mutabakatı için **Hesap** alanında banka hesabını seçip tahsilat dökümünü Excel olarak indirin.
- Sakin "borcum neden bu kadar?" diye sorduğunda bölüm hesap ekstresini PDF olarak verin.
