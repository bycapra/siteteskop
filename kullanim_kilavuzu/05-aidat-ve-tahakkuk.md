---
baslik: Aidat ve tahakkuk
roller: finans
---

# 5. Aidat ve tahakkuk

[← İçindekiler](README.md)

**Menü:** Aidat & Tahakkuk

**Kimler kullanabilir:** Site yöneticisi ve muhasebeci (ve sistem yöneticisi).

## Bu sayfa ne işe yarar

**Tahakkuk**, bağımsız bölümlere borç yazmaktır. Aylık aidatı, çatı onarımı gibi ek ödemeleri ve diğer tek seferlik
borçları burada oluşturursunuz. Borç her zaman bağımsız bölüme yazılır, kişiye yazılmaz. Sitede bağımsız bölüm yoksa
bu sayfa önce bölüm eklemenizi ister.

## Tahakkuk türleri

| Tür | Ne için | Özellik |
|-----|---------|---------|
| **Aidat** | Aylık aidat | Dönem (ay/yıl) seçilir. Tek seferde 1–12 aylık tahakkuk oluşturulabilir. Başlık boşsa "Aidat - Ocak 2027" gibi adlandırılır. |
| **Ek ödeme** | Onarım, yakıt farkı vb. | Başlık zorunludur. Tek kayıttır. |
| **Diğer** | Diğer tek seferlik borçlar | Başlık zorunludur. Tek kayıttır. |

## Yeni tahakkuk oluşturma

1. **Yeni tahakkuk** butonuna basın.
2. Üstten türü seçin: **Aidat**, **Ek ödeme** veya **Diğer**.
3. **Aidat** için:
   - **Dönem (ay)** ve **Yıl** seçin. Varsayılan olarak bir sonraki ay seçilidir.
   - **Kaç ay için:** *Yalnızca bu ay* ya da 2–12 ay. Birden fazla ay seçilirse her ay için **ayrı** bir tahakkuk oluşur ve tarihler aydan aya kayar.
   - **Başlık (isteğe bağlı).**
4. **Ek ödeme / Diğer** için **Başlık** girin (ör. "Çatı onarımı").
5. **Tahakkuk tarihi** ve **Son ödeme tarihi** girin. Aidatta bu tarihler kendiliğinden ayın 1'i ve 10'u olur; değiştirebilirsiniz.
   Son ödeme tarihi tahakkuk tarihinden önce olamaz.
6. **Dağıtım** yöntemini ve **Tutar türü**nü seçin (aşağıdaki tabloya bakın), ardından tutarı girin (ör. `1.500,00`).
7. Kapsamı daraltmak isterseniz:
   - **Bölüm tipleri:** ör. yalnızca *Daire* (boşsa tümü)
   - **Bloklar:** ör. yalnızca *A Blok* (boşsa tümü)
8. **Açıklama** isteğe bağlıdır.
9. Altta **Önizleme** kendiliğinden güncellenir: bölüm sayısı, dönem başına toplam, birden fazla ay seçildiyse genel toplam ve
   her bölüme düşen tutar. Kaydetmeden önce bu tutarları kontrol edin.
10. **Tahakkuk et** (birden fazla ayda **N tahakkuk oluştur**) butonuna basın.

### Dağıtım yöntemleri

| Dağıtım | Tutar türü: **Bölüm / m² başına** | Tutar türü: **Toplam (paylaştır)** |
|---|---|---|
| **Eşit** | Her bölüme girilen tutar yazılır. *Örnek:* 1.500 ₺ → her daireye 1.500 ₺ | Toplam tutar bölüm sayısına eşit bölünür. *Örnek:* 48.000 ₺ / 32 daire = 1.500 ₺ |
| **Brüt m²** / **Net m²** | m² başına tutar × bölümün m²'si. *Örnek:* 12 ₺ × 120 m² = 1.440 ₺ | Toplam, m²'ler oranında paylaştırılır |
| **Arsa payı** | Kullanılamaz | Toplam, arsa payları oranında paylaştırılır |

- Toplam paylaştırıldığında satırların toplamı girilen tutara kuruşu kuruşuna eşit olur. Yuvarlamadan kalan kuruşlar,
  payı en çok aşağı yuvarlanan bölümlere birer kuruş eklenerek dağıtılır.
- m² ya da arsa payı eksik olan bölüm varsa tahakkuk oluşturulmaz ve eksik bölümler listelenir. Önce bu bilgileri
  [Bağımsız Bölümler](03-bloklar-ve-bagimsiz-bolumler.md) sayfasından tamamlayın.

## Liste ve filtreler

Sütunlar: **Başlık**, **Tür**, **Dönem**, **Son ödeme**, **Dağıtım**, **Bölüm** (sayısı), **Toplam**, **Durum**.
Listeyi **Başlık ara…** kutusuyla ve **Tür**, **Yıl**, **Durum** filtreleriyle süzebilirsiniz. Detay için satırdaki göz simgesine
basın ya da satıra çift tıklayın (telefonda karta dokunun).

**Durumlar**

- **Geçerli:** normal tahakkuk.
- **İptal edildi:** bu tahakkuk iptal edildi ve tutarları ters kayıtla sıfırlandı.
- **İptal kaydı:** başka bir tahakkuku iptal eden ters kayıttır. Tutarlar eksi görünür ve gerekçe başlığın altında yazar.

## Detay ve iptal

Detay penceresinde tür, dönem, tarihler, dağıtım, girilen tutar, bölüm sayısı, toplam, kaydı oluşturan kişi ve
her bölümün satırı görünür.

**Tahakkuku iptal etmek için:**

1. Detayda **Tahakkuku iptal et**'e basın.
2. **İptal gerekçesi** yazın (zorunlu).
3. **İptal kaydı oluştur**'a basın.

İptal, asıl kaydı silmez. Her bölüme eksi tutarlı bir ters kayıt yazar. Bu tahakkuka yapılmış ödemeler boşa çıkar ve
**avans** olarak bölümde kalır. Sistem bu avansı bölümün diğer açık borçlarına kendiliğinden mahsup eder. Bir tahakkuk
yalnızca **bir kez** iptal edilebilir. İptal kaydı da iptal edilemez. Detaydaki **Asıl kaydı aç** / **İptal kaydını aç**
butonları birbirine bağlı kayıtlar arasında geçiş yapar.

## Kurallar ve uyarılar

- Tahakkuk kaydedildikten sonra **değiştirilemez ve silinemez.** Yanlışsa iptal edip doğrusunu yeniden oluşturun.
- Aynı dönem için iptal edilmemiş **tek bir aidat tahakkuku** olabilir. Aynı ayı ikinci kez tahakkuk ettirmek isterseniz
  önce eskisini iptal edin.
- Tahakkuku olan bağımsız bölüm silinemez.
- Bölümde avans varsa (önceden fazla ödeme yapılmışsa), yeni tahakkuk oluşturulduğunda avans bu borca kendiliğinden mahsup edilir.
