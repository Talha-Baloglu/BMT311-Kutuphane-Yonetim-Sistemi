# Kütüphane Yönetim Sistemi

**BMT-311 Veritabanı Yönetim Sistemleri** dönem projesi: PostgreSQL 16 ve C# (.NET 9 Windows Forms) ile geliştirilmiş, çok şubeli bir kütüphanenin katalog, nüsha, üye, ödünç/iade, rezervasyon, ceza ve kitap yorumu süreçlerini yöneten masaüstü uygulaması.

![Giriş ekranı](rapor_gorselleri/ekran01_giris_paneli.png)

## İçerik

| Yol | Açıklama |
| :--- | :--- |
| `veritabani_kurulum.sql` | 19 tablo, kısıtlar, indeksler, 17 trigger, 11 stored procedure, 2 view ve başlangıç verileri |
| `KutuphaneYonetimSistemi/` | C# Windows Forms uygulamasının kaynak kodu |
| `BMT311_Kutuphane_Yonetim_Sistemi_Proje_Raporu.md` / `.docx` | Proje raporu |
| `Kutuphane_Yonetim_Sistemi_ERD.svg` / `.pdf` | ER diyagramı (Crow's Foot) |
| `rapor_gorselleri/` | Rapordaki ekran görüntüleri ve ERD görseli |

## Özellikler

- **Üç rol:** Okuyucu Üye, Kütüphane Görevlisi ve Yönetici; her rol yalnızca kendi ekranlarını görür.
- **Üye kaydı (Sign Up):** okuyucu kendi hesabını açar; şifreler SHA-256 özetiyle saklanır.
- **Ödünç kuralları veritabanında:** üyelik türüne göre limit ve süre, borçlu veya gecikmiş kitabı olan üyeye ödünç verilmemesi, rezervasyon sırası önceliği, tek seferlik süre uzatma.
- **Trigger'lar:** stok ve şube sayaçları, otomatik gecikme cezası (5 TL/gün), üye borç bakiyesi, yorum beğeni sayaçları ve değişen alanları kaydeden denetim logu.
- **Kitap yorumları:** üye yalnızca ödünç aldığı kitaba, kendi adına ve kitap başına bir yorum yazar; kendi yorumunu oylayamaz; görevliler uygunsuz yorumları kaldırır ve yorum yazan üyeyi yorum bölümünden geçici (1–365 gün) veya kalıcı olarak engelleyebilir (engel geçmişi `yorum_engelleri` tablosunda tutulur).
- **Arayüz:** giriş, kayıt ve ana ekranlarda ortak açık/koyu tema; kullanıcıya teknik ifade içermeyen, kişi ve kitap adlarıyla yazılmış bilgi mesajları.
- **Hazır demo verisi:** 56 kitap, 91 nüsha (bakımda ve kayıp nüshalar dahil), 12 üye, 50 ödünç işlemi (gecikmiş, bugün/yarın iade edilecek, uzatılmış), ödenmiş ve ödenmemiş cezalar, rezervasyon sıraları, 21 yorum ve bir yorum engeli. Tarihler kurulum gününe göre üretilir.

## Kurulum ve Çalıştırma

1. **PostgreSQL 16** kurun (`psql.exe` uygulama tarafından otomatik bulunur).
2. **.NET 9 SDK** ile uygulamayı çalıştırın:
   ```powershell
   cd KutuphaneYonetimSistemi
   dotnet run
   ```
3. Giriş ekranında **Veritabanı Bağlantı Ayarları** ile sunucu bilgilerini girip **Veritabanını Kur ve Bağlantıyı Test Et** butonuna basın. `kutuphane_db` veritabanı oluşturulur ve `veritabani_kurulum.sql` yüklenir. (Alternatif: `psql -U postgres -d kutuphane_db -f veritabani_kurulum.sql`)

PostgreSQL'e ulaşılamazsa uygulama aynı kurallarla çevrimdışı modda (yerel önbellek) çalışır.

### Demo hesaplar (şifre: `123456`)

| Kullanıcı adı | Ad Soyad | Rol |
| :--- | :--- | :--- |
| `admin` | Kemal Öztürk | Yönetici |
| `personel1` | Zeynep Kaya | Kütüphane Görevlisi |
| `uye1` | Ahmet Yılmaz | Okuyucu Üye |

Diğer hesaplar: `personel2`, `personel3` (görevli); `uye2` … `uye12` (okuyucu, `uye10` pasif).

Yeni hesaplarda şifre en az 8 karakter olmalı ve harf + rakam içermelidir.
