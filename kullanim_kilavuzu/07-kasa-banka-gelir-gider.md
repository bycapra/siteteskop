---
baslik: Kasa & banka, gelir & gider
roller: finans
---

# 7. Kasa & banka, gelir & gider

[← İçindekiler](README.md)

**Menü:** Kasa & Banka · Gelir & Gider

**Kimler kullanabilir:** Site yöneticisi ve muhasebeci (ve sistem yöneticisi).

---

## Kasa & Banka

Sitenin parası bu hesaplarda durur: elde tutulan nakit (**Kasa**) ve banka hesapları (**Banka**). Her hesap bir kart
olarak görünür. Kartta güncel bakiye ve şu üç kalem yer alır: **Tahsilatlar**, **Diğer gelirler**, **Giderler**.
Sayfa başlığının altında bütün hesapların toplamı yazar.

**Bakiye = tahsilatlar + diğer gelirler − giderler.**

### Varsayılan "Kasa" hesabı

Site kasa/banka ekranını ilk açtığında ya da ilk tahsilatı kaydettiğinde sistem kendiliğinden **Kasa** adlı bir hesap açar
ve onu **varsayılan** hesap yapar. Tahsilat formunda varsayılan hesap seçili gelir.

### Yeni hesap ekleme

1. **Yeni hesap**'a basın.
2. **Hesap adı** (zorunlu, ör. "Ziraat aidat hesabı"), **Tür** (*Kasa* / *Banka*), banka için **Banka** adı ve **IBAN** girin.
3. **Varsayılan hesap (tahsilat formunda seçili gelir)** anahtarıyla bu hesabı varsayılan yapabilirsiniz. Her sitede tek bir varsayılan hesap olur.
4. **Kaydet**'e basın.

### Hesabı düzenleme, pasife alma, silme

- Kalem simgesiyle bilgileri değiştirin.
- **Aktif** anahtarını kapatırsanız hesap pasife alınır. Pasif hesaba yeni tahsilat, gider ya da gelir kaydedilemez, ama geçmişi görünür.
- **Varsayılan hesap pasife alınamaz ve silinemez.** Önce başka bir hesabı varsayılan yapın.
- **Hareketi olan hesap silinemez.** Kullanmayacaksanız pasife alın.

### Bilinmesi gerekenler

- Bakiyeler sıfırdan başlar. Şu an açılış bakiyesi girme ve hesaplar arası virman (ör. kasadan bankaya para yatırma)
  özellikleri yoktur.
- Bakiye eksiye düşebilir. Sistem gider girerken uyarır ama engellemez.

---

## Gelir & Gider

Aidat dışındaki para hareketlerini burada kaydedersiniz: **giderler** (elektrik, personel, bakım-onarım…) ve **aidat dışı
gelirler** (mevduat faizi, ortak alan kirası…). Aidat ödemeleri buraya girilmez. Onları **Tahsilatlar** sayfasından kaydedin.

### Özet kartları

- **Gelir (aidat dışı)**, **Gider**, **Net** (gelir − gider). Kartlar seçili filtrelere göre hesaplanır. Tahsilatlar bu kartlara dahil değildir.

### Gider veya gelir kaydetme

1. **Gider** ya da **Gelir** butonuna basın. Formun üstünden türü yine değiştirebilirsiniz.
2. **Tarih** girin (ileri tarih girilemez) ve **Tutar** yazın.
3. Hesabı seçin: gider için **Ödendiği hesap**, gelir için **Girdiği hesap**. Alanın altında hesabın güncel bakiyesi görünür.
4. **Kategori** seçin.
5. **Açıklama** yazın (zorunlu, ör. "Aralık elektrik faturası").
6. İsteğe bağlı: gider için **Tedarikçi / ödenen**, gelir için **Ödeyen**, ve **Fatura / belge no**.
7. **Kaydet**'e basın. Gider hesabı eksiye düşürecekse form sizi uyarır.

Gider **doğrudan ödeme** olarak kaydedilir: kayıt, paranın o gün o hesaptan çıktığı anlamına gelir. Şu an tedarikçi carisi
(ödenmemiş fatura takibi) yoktur.

### Liste ve filtreler

Sütunlar: **Tarih**, **Açıklama** (altında tedarikçi/ödeyen ya da iptal gerekçesi), **Kategori**, **Hesap**, **Tutar**
(gider kırmızı ve eksi, gelir yeşil), **Durum**. Filtreler: arama (**Açıklama, tedarikçi, belge no…**), **Tür**, **Hesap**,
**Kategori**, **Durum**, **Başlangıç**, **Bitiş**.

Kasa & Banka sayfasında bir hesap kartındaki **Gelir & gider kayıtları** butonu, bu listeyi o hesaba göre süzülmüş olarak açar.

### Kaydı iptal etme

Detayda **Kaydı iptal et** → **İptal gerekçesi** → **İptal kaydı oluştur**. İptal, aynı tarihli ters bir kayıt yazar ve
hesabın bakiyesi buna göre düzelir. Kayıtlar değiştirilemez ve silinemez. Bir kayıt yalnızca bir kez iptal edilebilir.

### Kategoriler

**Kategoriler** butonu kategori penceresini açar. Pencerenin üstünden **Gider** ya da **Gelir** kategorilerine geçebilirsiniz.

- **Hazır liste:** Site ilk kez bu ekrana geldiğinde şu kategoriler kendiliğinden eklenir:
  - *Gider:* Elektrik, Su, Doğalgaz / yakıt, Personel, Temizlik, Bakım-onarım, Asansör, Bahçe / peyzaj, Güvenlik, Sigorta,
    Yönetim gideri, Banka masrafı, Kırtasiye, Diğer gider
  - *Gelir:* Mevduat faizi, Ortak alan kirası, Reklam geliri, Diğer gelir
- **Ekle:** Adı yazıp **Ekle**'ye basın.
- **Pasife al / Aktif et:** Anahtarla açıp kapatın. Pasif kategori yeni kayıtlarda seçilemez.
- **Sil:** Yalnızca hiç kullanılmamış kategoriler silinebilir. Kullanılan kategorilerin yanında **Kullanılıyor** etiketi
  vardır. Bunları silmek yerine pasife alın.
