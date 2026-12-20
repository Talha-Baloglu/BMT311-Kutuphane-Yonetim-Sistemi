# GAZİ ÜNİVERSİTESİ
# TEKNOLOJİ FAKÜLTESİ
# BİLGİSAYAR MÜHENDİSLİĞİ BÖLÜMÜ

## BMT-311 VERİ TABANI YÖNETİM SİSTEMLERİ 2025-2026 GÜZ DÖNEMİ
## PROJE RAPORU

**GRUP ÜYELERİ:**  
- Talha Baloğlu - 24181616062

---

## İÇİNDEKİLER

1. [1. GİRİŞ](#1-giriş)
2. [2. PROJE İÇERİĞİ](#2-proje-içeriği)
   - [2.1. PROJE TANITIMI](#21-proje-tanıtımı)
   - [2.2. PROJE TASARIM VE GELİŞTİRME AŞAMALARI](#22-proje-tasarım-ve-geliştirme-aşamaları)
   - [2.3. KULLANILAN TEKNOLOJİLER](#23-kullanılan-teknolojiler)
3. [3. VERİ TABANI TASARIM AŞAMALARI](#3-veri-tabani-tasarim-aşamalari)
   - [3.1. Kavramsal Tasarım (Adım 1–4)](#31-kavramsal-tasarım-adım-14-uygulanması)
   - [3.2. Mantıksal Tasarım (Güçlü/Zayıf Varlıklar, İlişkiler ve UNF-1NF-2NF-3NF Normalizasyon)](#32-mantıksal-tasarım)
   - [3.3. Fiziksel Tasarım (Adım 3–8: Tablolar, Kısıtlar, İndeksler, Trigger, Procedure, View ve İlk Veriler)](#33-fiziksel-tasarım-adım-3ten-adım-8e-kadar)
4. [4. GÜNCEL VERİTABANI VE UML / ER DİYAGRAMI](#4-güncel-veritabani-ve-uml--er-diyagrami)
5. [5. SONUÇ](#5-sonuç)
6. [6. KAYNAKÇA](#6-kaynakça)

---

## 1. GİRİŞ

Üniversite, araştırma ve halk kütüphanelerinde binlerce basılı eser bulunur. Aynı eserin birden çok fiziksel nüshası, farklı şubelere dağılmış envanter, okuyucu üyelikleri, ödünç/iade hareketleri, bekleme sıraları ve gecikme cezaları vardır. Bunlar bütünleşik olmayan yöntemlerle takip edildiğinde ciddi veri tutarsızlıkları ortaya çıkar [1]. Örneğin katalog kaydı ile raftaki nüshalar ayrılmazsa stok yanlış görünür. Gecikme cezası elle hesaplanırsa hata yapılır. Okuyucu kendi hesabını açamazsa her kayıt personel kuyruğunda bekler. Kitap yorumlarının kime ait olduğu denetlenmezse bir okuyucu başkasının adına yorum yazabilir.

Bu projede **BMT-311 Veritabanı Yönetim Sistemleri** dersi kapsamında bu problemlere uçtan uca çözüm sunan bir **Kütüphane Yönetim Sistemi** tasarlanmış ve gerçeklenmiştir. Veritabanı **Üçüncü Normal Form (3NF)** kurallarına uygundur ve **PostgreSQL 16** üzerinde çalışır. Uygulama **C# (.NET 9.0 Windows Forms)** ile geliştirilmiştir [2], [3].

**Projenin Temel Amaçları:**
- Katalog kaydını (`kitaplar`) fiziksel nüshalardan (`kitap_kopyalari` — zayıf varlık) ayırarak barkod, raf ve kondisyon bazlı stok takibi yapmak.
- Yönetici, Kütüphane Görevlisi ve Okuyucu Üye rollerini (`roller`, `kullanicilar`) birbirinden ayırmak. Her rol yalnızca kendi yetkisindeki ekranları görür. Şifreler açık metin olarak değil **SHA-256 özeti** olarak saklanır.
- Okuyucuların kütüphaneye gelmeden **kendi kendine üye olabilmesini (Sign Up)** sağlamak. Kayıt sırasında T.C. Kimlik No biçimi ve tekrarı, şifre politikası, yaş sınırı ve KVKK onayı denetlenir.
- Ödünç verme, iade, süre uzatma, rezervasyon, ceza tahsilatı, kıdem zammı ve yorum engelleme süreçlerini 11 adet **Stored Procedure** ile veritabanı katmanında atomik olarak yürütmek. İş kuralları burada denetlendiği için uygulama tarafında atlanamaz.
- Stok sayaçlarını, gecikme cezası tahakkukunu, üye borç bakiyesini, yorum beğeni sayaçlarını ve denetim kayıtlarını (`sistem_loglari`) **Trigger**'larla otomatikleştirmek.
- Okuyucuların yalnızca ödünç alıp okudukları kitaplara, kendi adlarına ve kitap başına tek bir yorum yazabildiği **gerçekçi bir yorum/oylama modülü** sunmak. Kuralları ihlal eden üyeler görevli tarafından yorum bölümünden **geçici veya kalıcı olarak engellenebilir**.

**Hedef Kitle:** Üniversite kütüphaneleri, fakülte okuma salonları, belediye ve araştırma kütüphanelerinde çalışan yöneticiler ve görevliler ile kitap ödünç alan öğrenci, akademisyen ve diğer okuyucular.

**Proje GitHub / GitLab Public Repo Adresi:**  
https://github.com/Talha-Baloglu/BMT311-Kutuphane-Yonetim-Sistemi

---

## 2. PROJE İÇERİĞİ

### 2.1. PROJE TANITIMI

**Kütüphane Yönetim Sistemi**, çok şubeli bir kütüphane organizasyonunun operasyonel süreçlerini tek bir merkezi ilişkisel veritabanı (`kutuphane_db`) üzerinden yöneten bir masaüstü bilgi sistemidir. Sistemde üç kullanıcı rolü vardır:

| Rol | Erişebildiği Ekranlar | Yapabildiği Başlıca İşlemler |
| :--- | :--- | :--- |
| **Okuyucu Üye** | Panelim, Kitap Kataloğu, Ödünç ve Rezervasyonlarım, Kitap Yorumları, Profilim | Kendi kendine üye olma; katalog arama; rafta nüshası kalmayan kitap için rezervasyon (bekleme sırası); kendi rezervasyonunu iptal etme; ödünç süresini bir kez uzatma; okuduğu kitaba kendi adına yorum ve puan verme, yorumunu düzenleme ve silme; başkalarının yorumlarını beğenme/beğenmeme; profil ve şifre güncelleme |
| **Kütüphane Görevlisi** | Ana Sayfa, Kitap Kataloğu ve Nüshalar, Ödünç-İade-Ceza, Üyeler ve Rezervasyonlar, Raporlar ve Kayıtlar, Yorum Moderasyonu | Kitap/nüsha CRUD; ödünç verme ve iade alma; ceza tahsilatı; üye kaydı, güncelleme ve pasifleştirme; personel adına rezervasyon; kurallara aykırı yorumları kaldırma (moderasyon); yorum yazan üyeyi yorum bölümünden geçici (1–365 gün) veya kalıcı olarak engelleme ve engeli kaldırma |
| **Yönetici** | Görevli ekranlarının tamamı + Personel ve Şubeler | Personel ekleme/güncelleme/silme; yıllık kıdem zammı; ham tablo görüntüleme ve personel raporu dahil tüm raporlar |

**Sistemin Çözdüğü Problemler ve Yaklaşımımız:**
1. **Katalog ve Fiziksel Nüsha Ayrımı:** Klasik sistemlerde aynı ISBN'li bir kitabın 3 nüshası olduğunda kitap bilgisi 3 kez tekrarlanır ya da hangi barkodlu nüshanın kimde olduğu izlenemez. Bu projede `kitaplar` güçlü varlık, `kitap_kopyalari` ise `(kitap_id, kopya_no)` bileşik anahtarlı **zayıf varlık** olarak modellenmiştir [1]. Kısmi benzersiz indeks `ux_odunc_aktif_nusha` sayesinde bir nüsha aynı anda yalnızca bir aktif ödünçte bulunabilir.
2. **Stok ve Bakiye Senkronizasyonu:** Kitabın `/mevcut_adet`, şubenin `/toplam_kitap_sayisi` ve üyenin `/aktif_odunc_sayisi` ile `/toplam_ceza_borcu` değerleri uygulama kodunda güncellenmeyi unutursa veri tutarsız hale gelir. Yorumların `/begeni_sayisi` değerleri için de aynı risk vardır. Bu türetilmiş nitelikler PostgreSQL **Trigger**'ları ile veritabanı motoru seviyesinde hesaplanır [4].
3. **Üyelik Türüne Göre Ödünç Kuralları:** Öğrenci, akademisyen ve standart üyelerin ödünç limitleri ve süreleri farklıdır. Bu kurallar koda gömülmek yerine `uyelik_tipleri` arama tablosunda tutulur (Standart 3 kitap/14 gün, Öğrenci 5/21, Akademisyen 10/30, VIP 7/30). Kurallar değiştiğinde yalnızca bu tablo güncellenir.
4. **Yorumların Sahipliği ve Güvenilirliği:** Bir okuyucu yalnızca **ödünç aldığı** kitaba, **kendi adına** ve kitap başına **tek** yorum yazabilir (`UNIQUE (kitap_id, uye_id)` ve `trg_yorum_yazma_kontrol`). Oylar `yorum_oylari` tablosunda üye başına bir kez tutulur. Kişi kendi yorumunu oylayamaz (`trg_yorum_oy_kontrol`). Görevliler yorum yazmaz ve oy vermez, yalnızca moderasyon yapar. Kuralları tekrar ihlal eden üye `yorum_engelleri` tablosuna kaydedilen geçici veya kalıcı bir engelle yorum bölümünden uzaklaştırılır.
5. **Çok Yazarlı Eserler ve Hiyerarşik Veri:** Bir kitabın birden çok yazarı olabilir (`M:N`); bu ilişki `kitap_yazarlari` kesişim tablosu ile çözülmüştür. Alt kategoriler ve personelin yönetici ilişkisi ise **özyinelemeli (recursive)** yabancı anahtarlarla (`ust_kategori_id`, `yonetici_id`) modellenmiştir [2].

### 2.2. PROJE TASARIM VE GELİŞTİRME AŞAMALARI

Projenin tasarım ve geliştirme süreci dört ardışık aşamada yürütülmüştür:
1. **Gereksinim Analizi ve Kavramsal Modelleme:** Kütüphane iş kuralları belirlenmiştir. 15 güçlü varlık ile 4 zayıf/kesişim varlığından oluşan **19 varlık tipi** ve aralarındaki **28 ilişki** rol adları ve kardinaliteleriyle (`1..1`, `0..1`, `1..*`, `0..*`) Crow's Foot gösterimiyle modellenmiştir.
2. **Mantıksal Tasarım ve Normalizasyon (UNF → 3NF):** Ham ödünç ve envanter formu verileri sırasıyla 1NF, 2NF ve 3NF aşamalarından geçirilmiş, kısmi ve geçişken bağımlılıklar giderilmiştir.
3. **Fiziksel Veritabanı Kurulumu:** PostgreSQL 16 üzerinde `veritabani_kurulum.sql` betiği ile şu nesneler oluşturulmuştur:
   - 19 tablo ve `PK`, `FK`, `UK`, `CHECK` kısıtları,
   - 3 kısmi benzersiz ve 6 performans indeksi,
   - 3 yardımcı fonksiyon,
   - 8 trigger fonksiyonu ve bunlara bağlı 17 trigger,
   - 11 stored procedure ve 2 view,
   - başlangıç verileri.
4. **C# (.NET 9.0 Windows Forms) Arayüz Geliştirme:** Açık/koyu tema destekli bir arayüz geliştirilmiştir. Giriş, kayıt olma ve rol bazlı sayfalardan oluşur; Üye için 5, Görevli için 6 ve Yönetici için 7 sayfa bulunur. Tema seçimi giriş, kayıt ve ana ekranlar arasında ortaktır.

**Geliştirme Aşamasında Karşılaşılan Problemler ve Üretilen Çözümler:**
- **Problem 1 – Kayıt olma (Sign Up) ekranı yoktu:** Yeni okuyucular yalnızca personel tarafından eklenebiliyordu. **Çözüm:** Giriş ekranına “Hesabınız yok mu? Üye Olun” bağlantısı ve kayıt formu eklenmiştir. Kayıt `sp_uye_kayit` prosedürüyle `kullanicilar` ve `uyeler` tablolarına tek işlemde yazılır. Bu prosedür kullanıcı adı, T.C. Kimlik No ve e-posta tekrarını ve 7 yaş sınırını denetler. Uygulama ayrıca T.C. Kimlik No biçimini (11 hane, yalnızca rakam, 0 ile başlamaz) ve şifre politikasını (en az 8 karakter, harf + rakam) kontrol eder. Okuyucu kendi kaydında yalnızca *Standart* veya *Öğrenci* üyelik türünü seçebilir. *Akademisyen* ve *VIP* türlerini yalnızca personel atayabilir.
- **Problem 2 – Giriş ekranında kullanıcıların kim olduğu görünmüyordu:** Hızlı giriş butonlarında yalnızca rol adı yazıyordu. **Çözüm:** Demo hesap butonları ad, soyad, rol ve kullanıcı adını veritabanından okuyarak gösterir (ör. “Ahmet Yılmaz · Okuyucu Üye (uye1)”).
- **Problem 3 – Okuyucu her yorumu silebiliyor, başkası adına yorum yazabiliyordu:** Ekranda bir “Yorum Yapan Üye” seçim kutusu vardı. **Çözüm:** Yorumun sahibi oturum açan üyedir ve seçim kutusu kaldırılmıştır. Silme ve düzenleme yalnızca yorum sahibine açıktır, moderasyon için silme yetkisi görevliye verilmiştir. Kural veritabanında da korunur: kitap başına tek yorum (`UNIQUE`), yalnızca ödünç alınmış kitaba yorum (`trg_yorum_yazma_kontrol`), kendi yorumunu oylama yasağı (`trg_yorum_oy_kontrol`). Beğeni sayaçları elle artırılamaz, `trg_yorum_oy_sayac` tarafından türetilir.
- **Problem 4 – Borçlu üyeye ve aynı nüshanın iki kez ödünç verilmesi:** Eski kural 100 TL'ye kadar borcu olan üyeye kitap verilmesine izin veriyordu. **Çözüm:** `sp_kitap_odunc_ver` artık aşağıdaki durumlarda ödünç vermeyi reddeder:
  - ödenmemiş **herhangi bir** ceza borcu varsa,
  - iade tarihi geçmiş bir kitap üyede duruyorsa,
  - hesap pasifse,
  - üyelik türünün limiti dolmuşsa,
  - üye aynı kitabın başka bir nüshasını zaten almışsa,
  - raftaki nüsha rezervasyon sırasında önde bekleyen bir üyeye ayrılmışsa.

  Eşzamanlı iki işlemin aynı nüshayı alması `SELECT ... FOR UPDATE` satır kilidi ve `ux_odunc_aktif_nusha` kısmi benzersiz indeksiyle engellenir.
- **Problem 5 – Anlamsız rezervasyonlar:** Rafta nüshası olan kitap için de rezervasyon yapılabiliyordu. **Çözüm:** `sp_rezervasyon_olustur` yalnızca rafta nüsha kalmadığında rezervasyon kabul eder. Üye başına en fazla 3 bekleyen rezervasyona izin verilir ve geçerlilik süresi otomatik hesaplanır. `sp_gunluk_durum_guncelle` süresi dolan rezervasyonları ve geciken ödünçleri her açılışta günceller.
- **Problem 6 – Geçmişi olan kaydın silinmesi:** Ödünç geçmişi olan bir üyenin silinmesi geçmiş kayıtları bozar. **Çözüm:** Yabancı anahtarlarda `ON DELETE RESTRICT` kullanılır. Ödünç geçmişi olan üye silinmez, hesabı **pasifleştirilir** (`aktif_mi = FALSE`).
- **Problem 7 – Tekrarlanabilen kıdem zammı ve kayıt dışı işlemler:** Kıdem zammı aynı yıl içinde birden fazla uygulanabiliyordu. Ödünç, iade ve tahsilatı hangi görevlinin yaptığı kaydedilmiyordu. **Çözüm:** `sp_personel_kidem_zammi` aynı yıl ikinci kez çalıştırılırsa hata verir. Oturum açan görevlinin `personel_id`'si ödünç, iade ve ceza tahsilatına (`tahsil_eden_personel_id`) yazılır. `fn_aktif_kullanici()` sayesinde denetim kayıtlarında işlemi yapan kullanıcı görünür.
- **Problem 8 – Kuralları tekrar ihlal eden üyeye karşı yaptırım yoktu:** Görevli uygunsuz bir yorumu silebiliyor, ancak aynı üye hemen yeni bir yorum yazabiliyordu. **Çözüm:** Görevli, yorum yazan üyeyi gerekçe yazarak yorum bölümünden **geçici** (1, 3, 7, 15, 30, 90, 180 veya 365 gün) ya da **kalıcı** olarak engelleyebilir. Engeller `yorum_engelleri` tablosunda tutulur ve hiçbir zaman silinmez; engel kaldırıldığında kaldırılma tarihi ve kaldıran görevli yazılır, böylece engel geçmişi korunur. `ux_yorum_engel_acik` kısmi benzersiz indeksi bir üyenin aynı anda tek açık engeli olmasını sağlar. Kural veritabanında uygulanır: `trg_yorum_yazma_kontrol` ve `trg_yorum_oy_kontrol` trigger'ları `fn_yorum_engel_mesaji` fonksiyonuyla engeli kontrol eder ve engelli üyenin yorum yazmasını, yorumunu düzenlemesini ve oy kullanmasını reddeder. Geçici engel süresi dolunca kendiliğinden geçersiz olur. Engelli üye yorumları okuyabilir ve kendi yorumunu silebilir.
- **Problem 9 – Bilgi mesajlarında teknik ifadeler vardı:** Örneğin ceza tahsilatından sonra “üye borcu trigger ile güncellendi” gibi kullanıcıyı ilgilendirmeyen teknik ifadeler gösteriliyordu; veritabanı hataları da İngilizce ve teknik ayrıntılarıyla ekrana yansıyabiliyordu. **Çözüm:** Tüm bilgi ve uyarı pencereleri kütüphane personelinin ve okuyucunun anlayacağı bir dille yeniden yazılmıştır (ör. *“Burak Şahin adlı üyeden 30,00 TL gecikme cezası tahsil edildi. Üyenin ödenmemiş borcu kalmadı.”*). İşlemlerde kayıt numarası yerine kişi ve kitap adları kullanılır. PostgreSQL hataları SQLSTATE koduna göre sınıflandırılır: iş kuralı mesajları (`RAISE EXCEPTION`) olduğu gibi Türkçe gösterilir; benzersizlik (`23505`), yabancı anahtar (`23503`), geçersiz değer (`23514`) ve bağlantı hataları ise sade açıklamalara çevrilir.
- **Problem 10 – Arayüzde taşan ve boş kalan alanlar:** Kayıt formu sabit açık renkteydi ve tema seçeneği yoktu. Raporlar ekranında yöneticinin “Tablo Seçimi” alanı kartın dışına taşıyor, görevlide ise gizlenen “Personel Görevleri” butonu yerinde boşluk bırakıyordu. Ana sayfadaki ödünç kartı iki basamaklı sayılarda kesiliyor, bazı sayfalarda sağdaki işlem formları dar kalıyordu. **Çözüm:** Kayıt formu ana ekranlarla aynı kart tasarımına ve açık/koyu tema düğmesine kavuşmuştur; formda değiştirilen tema giriş ekranına da yansır. Rapor butonları akış düzeninde (`FlowLayoutPanel`) dizilir: rolün göremediği rapor boşluk bırakmaz, pencere daraldığında butonlar alt satıra geçer. Tablo seçimi kartın sağında sabit genişlikte ayrı bir alana alınmıştır. İşlem formlarının bulunduğu sütun genişletilmiştir.
- **Problem 11 – Sunumda gösterilebilecek senaryolar azdı:** 6 kitap ve 5 ödünç kaydıyla gecikme, bakım, rezervasyon sırası gibi durumlar tek tek elle hazırlanmak zorundaydı. **Çözüm:** Kurulum betiğine 50 yeni kitap ile farklı ödünç, iade, gecikme, ceza, rezervasyon ve yorum senaryoları eklenmiştir (bkz. Bölüm 3.3 – 7). Aynı veriler çevrimdışı modda da birebir üretilir.

#### Uygulama Arayüzü Ekran Görüntüleri

Aşağıda uygulamanın temel ekran görüntüleri ve açıklamaları yer almaktadır. Görüntüler uygulamanın `--screenshots` modu ile kurulum betiğindeki başlangıç verileri üzerinde otomatik olarak alınmıştır.

**1. Kullanıcı Giriş Paneli:**
![Şekil 2.1: Kullanıcı Giriş Paneli](rapor_gorselleri/ekran01_giris_paneli.png)
*Açıklama:* `kullanicilar` ve `roller` tabloları üzerinden SHA-256 şifre özetiyle kimlik doğrulaması yapan giriş ekranıdır. Demo hesap butonları kullanıcının adını, soyadını ve rolünü gösterir. Ekrandan yeni üye kaydı açılabilir ve PostgreSQL bağlantı ayarlarına ulaşılabilir. Pasif hesaplar giriş yapamaz ve başarılı girişler `son_giris_tarihi` alanına yazılır.

**2. Yeni Üye Kayıt (Sign Up) Formu:**
![Şekil 2.2: Üye Kayıt Formu](rapor_gorselleri/ekran02_uye_kayit_formu.png)
*Açıklama:* Okuyucunun kendi hesabını oluşturduğu formdur. Ana ekranlarla aynı kart tasarımını kullanır ve sağ üstteki düğmeyle açık/koyu tema arasında geçiş yapılabilir. Seçilen üyelik türünün ödünç kuralları `uyelik_tipleri` tablosundan okunarak anında gösterilir. Kayıt `CALL sp_uye_kayit(...)` ile tek işlemde yapılır. Üyelik numarası (`UYE-YYYY-NNN`) otomatik üretilir.

**3. Yönetici – Ana Sayfa (Koyu Tema):**
![Şekil 2.3: Yönetici Ana Sayfası](rapor_gorselleri/ekran03_yonetici_ana_sayfa.png)
*Açıklama:* Toplam eser ve nüsha, raftaki nüsha, aktif üye, ödünçteki kitap (iade süresi geçenlerin sayısı kartın alt satırında), ödenmemiş ceza ve bekleyen rezervasyon sayılarını gösterir. Altında şube bazlı envanter, son ödünç işlemleri ve trigger'ların ürettiği son sistem hareketleri yer alır.

**4. Kitap Kataloğu ve Nüshalar (CRUD + Zayıf Varlık):**
![Şekil 2.4: Kitap Kataloğu ve Nüshalar](rapor_gorselleri/ekran04_katalog_ve_nushalar.png)
*Açıklama:* `kitaplar` tablosu üzerinde kitap adı, ISBN, yazar, kategori ve şubeye göre arama ile ekleme, güncelleme ve silme işlemleri yapılır. Alt tabloda seçili kitabın fiziksel nüshaları (`kitap_kopyalari`) listelenir. Nüsha eklendiğinde veya durumu değiştiğinde `trg_kitap_kopya_stok_guncelle` stokları otomatik günceller.

**5. Ödünç, İade ve Ceza İşlemleri (Stored Procedure Merkezi):**
![Şekil 2.5: Ödünç, İade ve Ceza İşlemleri](rapor_gorselleri/ekran05_odunc_iade_ceza.png)
*Açıklama:* `CALL sp_kitap_odunc_ver`, `CALL sp_kitap_iade_al` ve `CALL sp_ceza_tahsil_et` çağrılarının yapıldığı ekrandır. Üye seçildiğinde üyelik türü, ödünç limiti, ödünç süresi ve ceza borcu önceden gösterilir. Gecikmeli iadede `trg_odunc_durum_ve_stok` gecikme gününü hesaplar ve `cezalar` tablosuna 5 TL/gün üzerinden otomatik ceza kaydı ekler.

**6. Üyeler ve Kitap Rezervasyonları:**
![Şekil 2.6: Üyeler ve Rezervasyonlar](rapor_gorselleri/ekran06_uyeler_ve_rezervasyon.png)
*Açıklama:* Görevlinin üye ekleme, güncelleme, pasifleştirme ve rezervasyon işlemlerini yaptığı ekrandır. *Akademisyen* ve *VIP* üyelik türlerini yalnızca bu ekrandan personel atayabilir. Rezervasyon tablosunda her talebin bekleme sırasındaki yeri gösterilir.

**7. Personel ve Şubeler (Yalnızca Yönetici):**
![Şekil 2.7: Personel ve Şubeler](rapor_gorselleri/ekran07_personel_ve_subeler.png)
*Açıklama:* Personel, şube, kategori ve yazar listeleri bu ekranda yer alır. Personel ekleme ve güncelleme ile `CALL sp_personel_kidem_zammi()` çağrısı da buradan yapılır. Özyinelemeli `yonetici_id` ilişkisi “Bağlı Olduğu Yönetici” sütununda gösterilir.

**8. Raporlar ve Sistem İşlem Geçmişi:**
![Şekil 2.8: Raporlar ve Denetim Kayıtları](rapor_gorselleri/ekran08_raporlar_ve_loglar.png)
*Açıklama:* Proje isterlerindeki *“Sorgulara yazılım arayüzü aracılığı ile geçiş mümkün olmalıdır”* gereksinimini karşılar. 6 hazır rapora tek tıkla geçilir:
- geciken ödünçler ve ödenmemiş cezalar,
- `M:N` kitap–yazar eşleşmesi,
- şube bazlı `GROUP BY` özeti,
- özyinelemeli personel ve yönetici listesi (yalnızca yönetici),
- üst/alt kategoriler,
- en çok ödünç alınan ve en beğenilen kitaplar.

Rapor butonları kullanıcının rolüne göre gösterilir; görevlinin göremediği personel raporu çubukta boşluk bırakmaz. Yöneticiye özel **Tablo Seçimi** alanından 19 tablonun ham içeriği açılabilir. Alt panelde trigger'ların `sistem_loglari` tablosuna yazdığı `INSERT`, `UPDATE` ve `DELETE` kayıtları listelenir.

**9. Okuyucu Üye – Panelim:**
![Şekil 2.9: Üye Paneli](rapor_gorselleri/ekran09_uye_paneli.png)
*Açıklama:* Okuyucunun kendi durumunu gördüğü ekrandır:
- ödünç limiti ve kullanımı,
- en yakın iade tarihi,
- ceza borcu,
- bekleyen rezervasyonlar ve yorum sayısı,
- elindeki kitaplar,
- en beğenilen kitaplar.

Okuyucu başka üyelerin kişisel bilgilerini göremez.

**10. Okuyucu Üye – Ödünç ve Rezervasyonlarım:**
![Şekil 2.10: Üyenin Ödünç ve Rezervasyonları](rapor_gorselleri/ekran10_uye_odunc_rezervasyon.png)
*Açıklama:* Okuyucu kendi ödünç geçmişini, cezalarını ve rezervasyonlarını görür. `CALL sp_odunc_sure_uzat(...)` ile süresini bir kez uzatabilir. Süre uzatma gecikmiş kitapta, borç varken veya kitabı bekleyen başka bir üye varken reddedilir. Okuyucu `sp_rezervasyon_iptal` ile yalnızca kendi rezervasyonunu iptal edebilir.

**11. Okuyucu Üye – Kitap Yorumları:**
![Şekil 2.11: Üyenin Kitap Yorumları](rapor_gorselleri/ekran11_uye_kitap_yorumlari.png)
*Açıklama:* Yorum formunda “Yorum Yapan” alanı oturumdaki üyeye sabitlenmiştir. Kitap listesinde yalnızca üyenin ödünç geçmişindeki kitaplar çıkar. Aynı kitaba ikinci kez yorum yapılmaz, mevcut yorum güncellenir. Başkalarının yorumlarına beğeni veya beğenmeme verilebilir; aynı butona tekrar basmak oyu geri alır. Başkasının yorumu seçildiğinde yalnızca Beğen / Beğenme butonları, kendi yorumu seçildiğinde yalnızca “Yorumumu Sil” butonu görünür.

**12. Görevli – Yorum Moderasyonu:**
![Şekil 2.12: Yorum Moderasyonu](rapor_gorselleri/ekran12_yorum_moderasyonu.png)
*Açıklama:* Görevliler yorum yazmaz ve oy vermez. Kurallara aykırı yorumları onay alarak kaldırırlar. Seçili yorumun yazarını **“Yorum Yazarını Engelle”** butonuyla yorum bölümünden engelleyebilir, engelliyse **“Engeli Değiştir”** veya **“Engeli Kaldır”** seçeneklerini kullanabilirler. Yorum tablosundaki *Yazar Durumu* sütunu yazarın engel durumunu (Aktif / Geçici / Kalıcı) gösterir. Sağdaki **Yorum Bölümünden Engelli Üyeler** listesi yürürlükteki tüm engelleri, bitiş tarihlerini ve sebeplerini listeler; yorumları silinmiş bir üyenin engeli de buradan kaldırılabilir. Yorum silme `trg_log_yorumlar`, engelleme işlemleri `trg_log_yorum_engelleri` tarafından denetim kaydına yazılır.

**13. Görevli – Yorum Bölümünden Engelleme Penceresi:**
![Şekil 2.13: Yorum Engelleme Penceresi](rapor_gorselleri/ekran13_yorum_engelleme_penceresi.png)
*Açıklama:* Görevli engel türünü (geçici veya kalıcı) seçer, geçici engel için süreyi (1–365 gün) belirler ve üyeye gösterilecek sebebi yazar. Kalıcı engel için ayrıca onay istenir. Üyenin yürürlükte bir engeli varsa pencere bunu gösterir ve yeni engel eskisinin yerine geçer (ör. geçici engel kalıcıya çevrilebilir). İşlem `CALL sp_yorum_engelle(p_uye_id, p_personel_id, p_sebep, p_gun)` ile veritabanına yazılır; `p_gun` boş bırakılırsa engel kalıcıdır.

**14. Okuyucu Üye – Yorum Bölümünden Engellenmiş Üye Görünümü:**
![Şekil 2.14: Engellenmiş Üyenin Yorum Ekranı](rapor_gorselleri/ekran14_engelli_uye_yorumlari.png)
*Açıklama:* Engellenen üye yorumları okumaya devam eder. Yorum yazma alanı salt okunur hale gelir, yayınla butonu “Yorum Yazmanız Engellendi” olarak pasifleşir ve altında engelin bitiş tarihi ile sebebi gösterilir. Beğen / Beğenme butonları gösterilmez. Üye isterse kendi yorumunu silebilir. Uygulama atlanıp doğrudan SQL ile yorum yazılmaya çalışılsa bile trigger'lar aynı mesajla işlemi reddeder.

#### Kodda Kullanılan Önemli Kısımların Açıklaması

Veritabanı katmanı `PgDatabaseService.cs` sınıfında toplanmıştır. Uygulama PostgreSQL'e `psql` istemcisi üzerinden bağlanır. Her yazma işlemi tek bir transaction içinde SQL/`CALL` olarak çalıştırılır ve hata olursa geri alınır (`ROLLBACK`). Ardından tablolar yeniden okunur; böylece trigger'ların hesapladığı değerler ekrana doğrudan yansır. PostgreSQL'e ulaşılamadığında aynı kurallar yerel bir önbellek üzerinde simüle edilir (çevrimdışı mod).

Aşağıda ödünç verme işleminin uygulamadaki karşılığı verilmiştir:

```csharp
// Ödünç verme: önce kullanıcıya anlaşılır bir ön kontrol yapılır,
// asıl kontrol ve kayıt PostgreSQL'deki sp_kitap_odunc_ver prosedüründe gerçekleşir.
public (bool Success, string Message) CallSpKitapOduncVer(int uyeId, int kitapId, int kopyaNo, int personelId)
{
    // 1) Pasif hesap, ödenmemiş ceza, gecikmiş kitap, üyelik türü limiti,
    //    aynı kitabın ikinci nüshası ve rezervasyon önceliği kontrolleri
    string err = CheckLoanEligibility(uyeId, kitapId);
    if (err != null) return (false, err);

    // 2) Ödünç süresi üyelik türünden (uyelik_tipleri) okunur
    var kural = GetUyelikKuraliByUye(uyeId);
    DateTime sonIade = DateTime.Today.AddDays(kural.SureGun);

    // 3) Stored Procedure tek transaction içinde çağrılır; hata olursa ROLLBACK yapılır.
    //    personelId = oturum açan görevlinin personel_id'si
    var res = Persist($"CALL sp_kitap_odunc_ver({uyeId}, {kitapId}, {kopyaNo}, {personelId});",
                      offlineSimulation: () => { /* çevrimdışı modda aynı kuralların simülasyonu */ }, "");
    // trg_odunc_durum_ve_stok   -> nüsha 'Ödünçte', üyenin aktif_odunc_sayisi güncellenir
    // trg_kitap_kopya_stok_guncelle -> kitaplar.mevcut_adet ve şube toplamı güncellenir
    // trg_log_odunc             -> sistem_loglari tablosuna denetim kaydı yazılır
    ...
}
```

Şifreler uygulama ve veritabanında aynı yöntemle özetlenir. Kullanıcı adı tuz (salt) olarak kullanıldığından aynı şifreyi seçen iki kullanıcının özeti farklıdır:

```csharp
public static string HashPassword(string kullaniciAdi, string sifre)
{
    // SHA-256( küçük_harf(kullanıcı_adı) + ":" + şifre )  ==  SQL: fn_sifre_hash(...)
    byte[] veri = Encoding.UTF8.GetBytes(kullaniciAdi.Trim().ToLowerInvariant() + ":" + sifre);
    return Convert.ToHexString(SHA256.HashData(veri)).ToLowerInvariant();
}
```

### 2.3. KULLANILAN TEKNOLOJİLER

Projenin geliştirilmesinde aşağıdaki yazılım, dil ve veritabanı teknolojileri kullanılmıştır:

1. **PostgreSQL 16 (İlişkisel Veritabanı Yönetim Sistemi):**  
   Proje isterlerinde zorunlu tutulan iki RDBMS seçeneğinden (Oracle DB / PostgreSQL) açık kaynaklı ve ACID işlem güvenliği sunan **PostgreSQL 16** tercih edilmiştir [4]. **Tercih Nedenlerimiz:**
   - `PL/pgSQL` dili ile trigger fonksiyonları ve stored procedure'lar yazılabilmesi,
   - bileşik yabancı anahtar desteği (`FOREIGN KEY (kitap_id, kopya_no)`),
   - **kısmi benzersiz indeksler** (`CREATE UNIQUE INDEX ... WHERE odunc_durumu <> 'İade Edildi'`),
   - düzenli ifade `CHECK` kısıtları,
   - `JSONB` tabanlı genel denetim trigger'ı,
   - `sha256()` fonksiyonu.
2. **pgAdmin 4 (Veritabanı Yönetim Aracı):**  
   SQL sorgularının test edilmesi ve trigger/procedure nesnelerinin incelenmesi için kullanılmıştır [5].
3. **C# ve .NET 9.0 Windows Forms (Masaüstü Uygulama Geliştirme):**  
   Proje isterlerinde kabul edilen dillerden (Java / C#) **C#** ve **.NET 9.0 Windows Forms** tercih edilmiştir [6]. **Sağladığı Kolaylıklar:** `DataSet`/`DataTable` ve `DataGridView` veri bağlama yetenekleri sayesinde 19 tablo, arama filtreleri ve `JOIN` sorguları yüksek DPI uyumlu, açık/koyu temalı bir arayüzde sunulmuştur. Harici NuGet paketi kullanılmamıştır.

---

## 3. VERİ TABANI TASARIM AŞAMALARI

### 3.1. Kavramsal Tasarım (Adım 1–4 Uygulanması)

Kavramsal veritabanı tasarımı, organizasyonun veri gereksinimlerinin uygulama ve donanım detaylarından bağımsız olarak varlık, nitelik ve ilişkilerle modellenmesidir [1], [2].

- **Adım 1 (Varlık Tiplerinin Belirlenmesi):** Toplam **19 varlık tipi** belirlenmiştir:
  - **15 Güçlü Varlık:** `roller`, `kullanicilar`, `kutuphane_subeleri`, `uyelik_tipleri`, `uyeler`, `personeller`, `kategoriler`, `yayinevleri`, `yazarlar`, `kitaplar`, `odunc_islemleri`, `rezervasyonlar`, `sistem_loglari`, `kitap_yorumlari`, `yorum_engelleri`.
  - **4 Zayıf / Kesişim Varlığı:** `kitap_kopyalari`, `cezalar`, `kitap_yazarlari`, `yorum_oylari`.
- **Adım 2 (İlişki Tiplerinin ve Rol Adlarının Belirlenmesi):** Varlıklar arasındaki **28 ilişki** tanımlanmıştır. Her ilişki için ad, rol adları (ör. *Yönetici / Alt Personel*, *Ödünç Alan Üye / Ödünç Kaydı*, *Ana Eser / Fiziksel Nüsha*, *Yorum Sahibi / Oy Veren*, *Engelleyen Görevli / Engellenen Üye*) ve kardinalite/katılım kısıtları (`1..1`, `0..1`, `1..*`, `0..*`) belirlenmiştir. İlişkilerin tam listesi ER diyagramında numaralı olarak verilmiştir.
- **Adım 3 (Niteliklerin ve Özel Nitelik Türlerinin Belirlenmesi):**
  - **Basit Nitelikler:** `isbn`, `kitap_adi`, `basim_yili`, `maas`, `sicil_no`, `puan` vb.
  - **Bileşik Nitelik (Composite Attribute):** `uyeler` varlığındaki `adres` niteliği `adres_il`, `adres_ilce` ve `adres_detay` alt bileşenlerinden oluşur.
  - **Çok Değerli Nitelik (Multi-valued Attribute):** Kavramsal modelde kitabın `yazarlar` niteliği çok değerlidir; bir kitabın birden çok yazarı olabilir. Mantıksal tasarımda bu nitelik `kitap_yazarlari` tablosuna ayrılmıştır.
  - **Türetilmiş Nitelikler (Derived Attributes):** Trigger'larla hesaplanan `/toplam_kitap_sayisi`, `/toplam_adet`, `/mevcut_adet`, `/aktif_odunc_sayisi`, `/toplam_ceza_borcu`, `/gecikme_gun_sayisi`, `/toplam_ceza_tutari`, `/begeni_sayisi` ve `/begenmeme_sayisi`.
- **Adım 4 (Aday ve Birincil Anahtarların Seçilmesi):** Güçlü varlıklar için tekil `{PK}` ve aday anahtarlar `{UK}` belirlenmiştir (ör. `isbn`, `tc_kimlik_no`, `eposta`, `barkod_no`, `sicil_no`). Zayıf ve kesişim varlıklarının anahtarları şunlardır:
  - `kitap_kopyalari`: `{kitap_id, kopya_no}`, yani tanımlayıcı varlığın anahtarı ile kısmi anahtarın birleşimi,
  - `kitap_yazarlari`: `{kitap_id, yazar_id}`,
  - `yorum_oylari`: `{yorum_id, uye_id}`.

  Arama tablosu `uyelik_tipleri` için doğal anahtar `uyelik_tipi` seçilmiştir.

#### Kavramsal ve Fiziksel ER Diyagramı
![Şekil 3.1: Kütüphane Yönetim Sistemi ER Diyagramı](rapor_gorselleri/erd_diyagrami.png)

#### Veri Sözlüğü (Data Dictionary — 19 Tablonun Tamamı)

| Tablo Adı | Sütun (Nitelik) Adı | Veri Tipi | Kısıtlar (PK/FK/UK/Check) | Açıklama |
| :--- | :--- | :--- | :--- | :--- |
| **1. roller** | `rol_id` | `SERIAL` | `PRIMARY KEY` | Rol kimlik numarası |
| | `rol_adi` | `VARCHAR(30)` | `NOT NULL, UNIQUE` | Yönetici, Personel, Üye |
| | `yetki_seviyesi` | `INTEGER` | `NOT NULL, CHECK (1..10)` | Sayısal yetki seviyesi |
| | `aciklama` | `VARCHAR(150)` | `NULL` | Rol yetki açıklaması |
| **2. kullanicilar** | `kullanici_id` | `SERIAL` | `PRIMARY KEY` | Kullanıcı kimlik numarası |
| | `rol_id` | `INTEGER` | `FK -> roller, ON DELETE RESTRICT` | Kullanıcının rolü |
| | `kullanici_adi` | `VARCHAR(40)` | `NOT NULL, UNIQUE, CHECK (^[A-Za-z0-9_.]{3,40}$)` | Giriş kullanıcı adı |
| | `sifre_hash` | `CHAR(64)` | `NOT NULL` | SHA-256 şifre özeti (64 hex karakter) |
| | `ad`, `soyad` | `VARCHAR(50)` | `NOT NULL` | Kullanıcının adı ve soyadı |
| | `tc_kimlik_no` | `CHAR(11)` | `NOT NULL, UNIQUE, CHECK (^[1-9][0-9]{10}$)` | T.C. Kimlik Numarası |
| | `eposta` | `VARCHAR(100)` | `NOT NULL, UNIQUE, CHECK (e-posta biçimi)` | Elektronik posta adresi |
| | `telefon` | `VARCHAR(20)` | `CHECK (^0[0-9]{10}$)` | Cep telefonu (05XXXXXXXXX) |
| | `kayit_tarihi` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | Hesap oluşturulma zamanı |
| | `son_giris_tarihi` | `TIMESTAMP` | `NULL` | Son başarılı giriş zamanı |
| | `aktif_mi` | `BOOLEAN` | `DEFAULT TRUE` | Hesap aktif/pasif durumu |
| **3. kutuphane_subeleri** | `sube_id` | `SERIAL` | `PRIMARY KEY` | Şube kimlik numarası |
| | `sube_adi` | `VARCHAR(100)` | `NOT NULL, UNIQUE` | Şube adı |
| | `sehir`, `ilce` | `VARCHAR(40)` | `NOT NULL` | Şubenin il ve ilçesi |
| | `acik_adres` | `VARCHAR(250)` | `NULL` | Şube açık adresi |
| | `telefon` | `VARCHAR(20)` | `NULL` | Şube telefonu |
| | `toplam_kitap_sayisi` | `INTEGER` | `DEFAULT 0, CHECK (>=0) {Türetilmiş}` | Trigger ile hesaplanan toplam nüsha |
| **4. uyelik_tipleri** | `uyelik_tipi` | `VARCHAR(20)` | `PRIMARY KEY` | Standart, Öğrenci, Akademisyen, VIP |
| *(Arama Tablosu)* | `max_odunc` | `SMALLINT` | `NOT NULL, CHECK (1..20)` | Aynı anda alınabilecek en fazla kitap |
| | `odunc_suresi_gun` | `SMALLINT` | `NOT NULL, CHECK (1..90)` | Ödünç süresi (gün) |
| | `aciklama` | `VARCHAR(150)` | `NULL` | Üyelik türü açıklaması |
| **5. uyeler** | `uye_id` | `SERIAL` | `PRIMARY KEY` | Üye kimlik numarası |
| | `kullanici_id` | `INTEGER` | `FK, UNIQUE -> kullanicilar` | 1:1 hesap bağlantısı |
| | `uyelik_no` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | Üyelik numarası (UYE-YYYY-NNN) |
| | `dogum_tarihi` | `DATE` | `NOT NULL` | Doğum tarihi (en az 7 yaş) |
| | `adres_il`, `adres_ilce` | `VARCHAR(40)` | `NOT NULL {Bileşik: adres}` | Adresin il ve ilçe bileşenleri |
| | `adres_detay` | `VARCHAR(200)` | `{Bileşik: adres}` | Mahalle/sokak detayı |
| | `uyelik_tipi` | `VARCHAR(20)` | `FK -> uyelik_tipleri, DEFAULT 'Standart'` | Üyelik türü (ödünç kuralı) |
| | `aktif_odunc_sayisi` | `INTEGER` | `DEFAULT 0, CHECK (>=0) {Türetilmiş}` | Üyedeki iade edilmemiş kitap sayısı |
| | `toplam_ceza_borcu` | `NUMERIC(8,2)` | `DEFAULT 0.00, CHECK (>=0) {Türetilmiş}` | Ödenmemiş toplam ceza |
| **6. personeller** | `personel_id` | `SERIAL` | `PRIMARY KEY` | Personel kimlik numarası |
| | `kullanici_id` | `INTEGER` | `FK, UNIQUE -> kullanicilar` | 1:1 hesap bağlantısı |
| | `sube_id` | `INTEGER` | `FK -> kutuphane_subeleri` | Görev yaptığı şube |
| | `yonetici_id` | `INTEGER` | `FK -> personeller, CHECK (<> personel_id)` | Özyinelemeli üst yönetici |
| | `sicil_no` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | Personel sicil numarası |
| | `unvan` | `VARCHAR(40)` | `NOT NULL` | Görev unvanı |
| | `maas` | `NUMERIC(10,2)` | `NOT NULL, CHECK (>=0)` | Aylık brüt maaş |
| | `ise_giris_tarihi` | `DATE` | `NOT NULL` | Kıdem hesabında kullanılan tarih |
| **7. kategoriler** | `kategori_id` | `SERIAL` | `PRIMARY KEY` | Kategori kimlik numarası |
| | `ust_kategori_id` | `INTEGER` | `FK -> kategoriler, ON DELETE SET NULL` | Özyinelemeli üst kategori |
| | `kategori_adi` | `VARCHAR(60)` | `NOT NULL, UNIQUE` | Kategori adı |
| | `raf_kodu` | `VARCHAR(20)` | `NOT NULL` | Raf kodu |
| | `aciklama` | `VARCHAR(200)` | `NULL` | Kategori açıklaması |
| **8. yayinevleri** | `yayinevi_id` | `SERIAL` | `PRIMARY KEY` | Yayınevi kimlik numarası |
| | `yayinevi_adi` | `VARCHAR(100)` | `NOT NULL, UNIQUE` | Yayınevi adı |
| | `iletisim_tel`, `eposta` | `VARCHAR(20)`, `VARCHAR(100)` | `NULL` | İletişim bilgileri |
| | `merkez_sehir`, `web_sitesi` | `VARCHAR(40)`, `VARCHAR(120)` | `NULL` | Merkez şehir ve web adresi |
| **9. yazarlar** | `yazar_id` | `SERIAL` | `PRIMARY KEY` | Yazar kimlik numarası |
| | `yazar_ad`, `yazar_soyad` | `VARCHAR(50)` | `NOT NULL` | Yazarın adı ve soyadı |
| | `ulke` | `VARCHAR(50)` | `NULL` | Ülkesi |
| | `dogum_yili` | `SMALLINT` | `NULL` | Doğum yılı |
| | `biyografi` | `TEXT` | `NULL` | Kısa özgeçmiş |
| **10. kitaplar** | `kitap_id` | `SERIAL` | `PRIMARY KEY` | Katalog kimlik numarası |
| | `isbn` | `VARCHAR(20)` | `NOT NULL, UNIQUE` | Uluslararası Standart Kitap Numarası |
| | `kitap_adi` | `VARCHAR(150)` | `NOT NULL` | Eserin adı |
| | `kategori_id` | `INTEGER` | `FK -> kategoriler` | Kategorisi |
| | `yayinevi_id` | `INTEGER` | `FK -> yayinevleri` | Yayınevi |
| | `sube_id` | `INTEGER` | `FK -> kutuphane_subeleri` | Kayıtlı olduğu şube |
| | `basim_yili` | `INTEGER` | `CHECK (1450..2100)` | Basım yılı |
| | `sayfa_sayisi` | `INTEGER` | `CHECK (>0)` | Sayfa sayısı |
| | `dil` | `VARCHAR(30)` | `DEFAULT 'Türkçe'` | Eserin dili |
| | `toplam_adet` | `INTEGER` | `DEFAULT 0 {Türetilmiş}` | Kayıp olmayan nüsha sayısı |
| | `mevcut_adet` | `INTEGER` | `DEFAULT 0, CHECK (<= toplam_adet) {Türetilmiş}` | Raftaki nüsha sayısı |
| **11. kitap_yazarlari** | `kitap_id` | `INTEGER` | `PK, FK -> kitaplar (CASCADE)` | M:N kitap referansı |
| *(Kesişim Varlığı)* | `yazar_id` | `INTEGER` | `PK, FK -> yazarlar (CASCADE)` | M:N yazar referansı |
| | `yazar_sirasi` | `SMALLINT` | `DEFAULT 1` | Eserdeki yazar sırası |
| | `katki_rolu` | `VARCHAR(40)` | `DEFAULT 'Ana Yazar'` | Baş Yazar, Ortak Yazar vb. |
| **12. kitap_kopyalari** | `kitap_id` | `INTEGER` | `PK, FK -> kitaplar (CASCADE)` | Tanımlayıcı kitap anahtarı |
| *(Zayıf Varlık)* | `kopya_no` | `INTEGER` | `PK {Kısmi Anahtar}, CHECK (>0)` | Kitap içi nüsha numarası |
| | `barkod_no` | `VARCHAR(30)` | `NOT NULL, UNIQUE` | Barkod etiketi |
| | `kondisyon_durumu` | `VARCHAR(30)` | `DEFAULT 'İyi', CHECK` | Yeni, İyi, Orta, Yıpranmış |
| | `kopya_durumu` | `VARCHAR(25)` | `DEFAULT 'Rafta', CHECK` | Rafta, Ödünçte, Bakımda, Kayıp |
| | `raf_konumu` | `VARCHAR(30)` | `NULL` | Raf/sıra konumu |
| **13. odunc_islemleri** | `odunc_id` | `SERIAL` | `PRIMARY KEY` | Ödünç işlem numarası |
| | `uye_id` | `INTEGER` | `FK -> uyeler, ON DELETE RESTRICT` | Ödünç alan üye |
| | `kitap_id`, `kopya_no` | `INTEGER` | `FK (bileşik) -> kitap_kopyalari` | Ödünç verilen nüsha |
| | `teslim_eden_personel_id` | `INTEGER` | `FK -> personeller, NOT NULL` | Kitabı teslim eden görevli |
| | `teslim_alan_personel_id` | `INTEGER` | `FK -> personeller, NULL` | İadeyi alan görevli |
| | `odunc_tarihi` | `DATE` | `DEFAULT CURRENT_DATE` | Ödünç tarihi |
| | `son_iade_tarihi` | `DATE` | `NOT NULL, CHECK (> odunc_tarihi)` | Son iade tarihi |
| | `gercek_iade_tarihi` | `DATE` | `NULL, CHECK (>= odunc_tarihi)` | Fiili iade tarihi |
| | `uzatma_sayisi` | `SMALLINT` | `DEFAULT 0, CHECK (0..1)` | Süre uzatma sayısı (en fazla 1) |
| | `odunc_durumu` | `VARCHAR(20)` | `CHECK; 'İade Edildi' ⇔ gercek_iade_tarihi dolu` | Ödünçte, İade Edildi, Gecikmiş |
| **14. cezalar** | `ceza_id` | `SERIAL` | `PRIMARY KEY` | Ceza kaydı numarası |
| *(Bağımlı Varlık)* | `odunc_id` | `INTEGER` | `FK, UNIQUE -> odunc_islemleri (CASCADE)` | Cezayı doğuran ödünç işlemi |
| | `uye_id` | `INTEGER` | `FK -> uyeler` | Borçlu üye |
| | `gecikme_gun_sayisi` | `INTEGER` | `CHECK (>0) {Türetilmiş}` | `gercek_iade - son_iade` |
| | `gunluk_ceza_tutari` | `NUMERIC(6,2)` | `DEFAULT 5.00` | Günlük ceza birim tutarı |
| | `toplam_ceza_tutari` | `NUMERIC(8,2)` | `CHECK (>=0) {Türetilmiş}` | `gecikme_gun × gunluk_ceza` |
| | `odeme_durumu` | `BOOLEAN` | `DEFAULT FALSE` | Tahsil edildi mi? |
| | `odeme_tarihi` | `TIMESTAMP` | `CHECK (odeme_durumu ⇔ dolu)` | Tahsilat zamanı |
| | `tahsil_eden_personel_id` | `INTEGER` | `FK -> personeller, ON DELETE SET NULL` | Tahsilatı yapan görevli |
| **15. rezervasyonlar** | `rezervasyon_id` | `SERIAL` | `PRIMARY KEY` | Rezervasyon numarası |
| | `uye_id` | `INTEGER` | `FK -> uyeler` | Rezervasyon yapan üye |
| | `kitap_id` | `INTEGER` | `FK -> kitaplar` | Rezerve edilen kitap |
| | `talep_tarihi` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | Talep zamanı (sıra önceliği) |
| | `gecerlilik_bitis_tarihi` | `DATE` | `NOT NULL` | Son geçerlilik tarihi |
| | `rezervasyon_durumu` | `VARCHAR(20)` | `DEFAULT 'Beklemede', CHECK` | Beklemede, Tamamlandı, İptal Edildi, Süresi Doldu |
| **16. sistem_loglari** | `log_id` | `SERIAL` | `PRIMARY KEY` | Log numarası |
| | `kullanici_id` | `INTEGER` | `FK -> kullanicilar, ON DELETE SET NULL` | İşlemi yapan kullanıcı |
| | `islem_tipi` | `VARCHAR(20)` | `NOT NULL` | INSERT, UPDATE, DELETE, LOGIN, LOGOUT, KIDEM_ZAMMI |
| | `ilgili_tablo` | `VARCHAR(40)` | `NOT NULL` | İşlem yapılan tablo |
| | `ilgili_kayit_id` | `INTEGER` | `NOT NULL` | Etkilenen kaydın anahtarı |
| | `aciklama` | `VARCHAR(255)` | `NULL` | Değişen alanlarla birlikte açıklama |
| | `islem_zamani` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | İşlem zamanı |
| **17. kitap_yorumlari** | `yorum_id` | `SERIAL` | `PRIMARY KEY` | Yorum numarası |
| | `kitap_id` | `INTEGER` | `FK -> kitaplar; UNIQUE (kitap_id, uye_id)` | Yorumlanan kitap |
| | `uye_id` | `INTEGER` | `FK -> uyeler; UNIQUE (kitap_id, uye_id)` | Yorumun sahibi (kitap başına tek yorum) |
| | `puan` | `SMALLINT` | `DEFAULT 5, CHECK (1..5)` | Yıldız puanı |
| | `yorum_metni` | `TEXT` | `NOT NULL, CHECK (en az 10 karakter)` | Yorum içeriği |
| | `begeni_sayisi` | `INTEGER` | `DEFAULT 0 {Türetilmiş}` | Beğeni sayısı |
| | `begenmeme_sayisi` | `INTEGER` | `DEFAULT 0 {Türetilmiş}` | Beğenmeme sayısı |
| | `yorum_tarihi` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | Yazılma zamanı |
| | `guncelleme_tarihi` | `TIMESTAMP` | `NULL` | Son düzenleme zamanı (trigger) |
| **18. yorum_oylari** | `yorum_id` | `INTEGER` | `PK, FK -> kitap_yorumlari (CASCADE)` | Oylanan yorum |
| *(Kesişim Varlığı)* | `uye_id` | `INTEGER` | `PK, FK -> uyeler (CASCADE)` | Oy veren üye (yorum başına tek oy) |
| | `begendi_mi` | `BOOLEAN` | `NOT NULL` | TRUE = beğendi, FALSE = beğenmedi |
| | `oy_tarihi` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | Oy zamanı |
| **19. yorum_engelleri** | `engel_id` | `SERIAL` | `PRIMARY KEY` | Engel kaydı numarası |
| | `uye_id` | `INTEGER` | `FK -> uyeler (CASCADE); kısmi UNIQUE (açık engel)` | Engellenen üye (aynı anda tek açık engel) |
| | `engelleyen_personel_id` | `INTEGER` | `FK -> personeller (SET NULL)` | Engeli uygulayan görevli |
| | `engel_turu` | `VARCHAR(10)` | `CHECK IN ('Geçici', 'Kalıcı')` | Engel türü |
| | `sebep` | `VARCHAR(250)` | `NOT NULL, CHECK (en az 5 karakter)` | Üyeye gösterilen gerekçe |
| | `baslangic_tarihi` | `TIMESTAMP` | `DEFAULT CURRENT_TIMESTAMP` | Engelin başladığı zaman |
| | `bitis_tarihi` | `TIMESTAMP` | `CHECK (Kalıcı → NULL, Geçici → başlangıçtan sonra)` | Geçici engelin bitişi |
| | `kaldirilma_tarihi` | `TIMESTAMP` | `NULL, CHECK (≥ başlangıç)` | Engel kaldırıldıysa zamanı (kayıt silinmez) |
| | `kaldiran_personel_id` | `INTEGER` | `FK -> personeller (SET NULL)` | Engeli kaldıran görevli |

---

### 3.2. Mantıksal Tasarım

Mantıksal tasarım aşamasında kavramsal ER modelindeki güçlü varlıklar, zayıf varlıklar ve ilişki tipleri ilişkisel şemaya dönüştürülmüş, ardından normalizasyon kuralları (`UNF` → `1NF` → `2NF` → `3NF`) uygulanmıştır [1], [2].

#### 1) Güçlü ve Zayıf Varlık Tiplerinin Gösterimi
- **Güçlü Varlık Tipleri (Strong Entities — 15 adet):** Kendi birincil anahtarına (`{PK}`) sahip olan ve var olmak için başka bir varlığa bağımlı olmayan varlıklardır: `roller`, `kullanicilar`, `kutuphane_subeleri`, `uyelik_tipleri`, `uyeler`, `personeller`, `kategoriler`, `yayinevleri`, `yazarlar`, `kitaplar`, `odunc_islemleri`, `rezervasyonlar`, `sistem_loglari`, `kitap_yorumlari`, `yorum_engelleri`.
- **Zayıf, Bağımlı ve Kesişim Varlık Tipleri (4 adet):**
  1. `kitap_kopyalari` (zayıf varlık): Fiziksel nüsha ancak bir katalog kitabı varsa var olabilir. Kısmi anahtarı (discriminator) `kopya_no`'dur; birincil anahtar tanımlayıcı varlığın anahtarıyla birleşerek `{kitap_id (PK, FK), kopya_no (PK)}` olur. Kitap silinirse nüshaları da silinir (`ON DELETE CASCADE`).
  2. `cezalar` (bağımlı varlık): Ceza ancak gecikmiş bir ödünç işlemi olduğunda ortaya çıkar. Her ödünç işlemi için en fazla bir ceza vardır (`odunc_id {FK, UK}`, `ON DELETE CASCADE`).
  3. `kitap_yazarlari` (kesişim varlığı): `kitaplar` ile `yazarlar` arasındaki `M:N` ilişkiyi çözer: `{kitap_id (PK, FK), yazar_id (PK, FK)}`.
  4. `yorum_oylari` (kesişim varlığı): `uyeler` ile `kitap_yorumlari` arasındaki “oy verir” `M:N` ilişkisini çözer. Bileşik anahtar `{yorum_id (PK, FK), uye_id (PK, FK)}` sayesinde bir üye bir yoruma yalnızca bir kez oy verebilir.

#### 2) Veri Modelleri İçin İlişkilerin Türetimi
- **Bire-Bir (`1:1`) İlişkiler:**
  - `kullanicilar (1..1) ── (0..1) uyeler`: `uyeler.kullanici_id {FK, UNIQUE}`.
  - `kullanicilar (1..1) ── (0..1) personeller`: `personeller.kullanici_id {FK, UNIQUE}`.
  - `odunc_islemleri (1..1) ── (0..1) cezalar`: `cezalar.odunc_id {FK, UNIQUE}`.
- **Bire-Çok (`1:N`) İlişkiler:**
  - `roller (1..1) ── (0..*) kullanicilar` (`kullanicilar.rol_id`)
  - `kullanicilar (0..1) ── (0..*) sistem_loglari` (`sistem_loglari.kullanici_id`, sistem işlemlerinde NULL)
  - `uyelik_tipleri (1..1) ── (0..*) uyeler` (`uyeler.uyelik_tipi`)
  - `kutuphane_subeleri (1..1) ── (1..*) personeller` (`personeller.sube_id`)
  - `kutuphane_subeleri (1..1) ── (0..*) kitaplar` (`kitaplar.sube_id`)
  - `kategoriler (1..1) ── (0..*) kitaplar` (`kitaplar.kategori_id`)
  - `yayinevleri (1..1) ── (0..*) kitaplar` (`kitaplar.yayinevi_id`)
  - `kitaplar (1..1) ── (1..*) kitap_kopyalari` (`kitap_kopyalari.kitap_id {PK, FK}`)
  - `kitap_kopyalari (1..1) ── (0..*) odunc_islemleri` (bileşik FK `(kitap_id, kopya_no)`)
  - `uyeler (1..1) ── (0..*) odunc_islemleri` (`odunc_islemleri.uye_id`)
  - `personeller (1..1) ── (0..*) odunc_islemleri` (`teslim_eden_personel_id`, `teslim_alan_personel_id`)
  - `uyeler (1..1) ── (0..*) cezalar` (`cezalar.uye_id`) ve `personeller (0..1) ── (0..*) cezalar` (`tahsil_eden_personel_id`)
  - `uyeler (1..1) ── (0..*) rezervasyonlar` ve `kitaplar (1..1) ── (0..*) rezervasyonlar`
  - `uyeler (1..1) ── (0..*) kitap_yorumlari` ve `kitaplar (1..1) ── (0..*) kitap_yorumlari`; `UNIQUE (kitap_id, uye_id)` nedeniyle kitap başına tek yorum
  - `uyeler (1..1) ── (0..*) yorum_engelleri` (`yorum_engelleri.uye_id`; engel geçmişi tutulur, `ux_yorum_engel_acik` nedeniyle aynı anda tek açık engel) ve `personeller (0..1) ── (0..*) yorum_engelleri` (`engelleyen_personel_id`, `kaldiran_personel_id`)
- **Çoka-Çok (`M:N`) İlişkiler:**
  - `kitaplar (1..*) ── (1..*) yazarlar` → `kitap_yazarlari(kitap_id {PK,FK}, yazar_id {PK,FK}, yazar_sirasi, katki_rolu)`.
  - `uyeler (0..*) ── (0..*) kitap_yorumlari` (“oy verir”) → `yorum_oylari(yorum_id {PK,FK}, uye_id {PK,FK}, begendi_mi, oy_tarihi)`.
- **Özyinelemeli (`Recursive / Unary 1:N`) İlişkiler:**
  - `personeller (0..1 Yönetici) ── (0..* Alt Personel)`: `yonetici_id {FK -> personeller.personel_id}`. Bir personelin kendi kendisinin yöneticisi olması `CHECK` ile engellenir.
  - `kategoriler (0..1 Üst Kategori) ── (0..* Alt Kategori)`: `ust_kategori_id {FK -> kategoriler.kategori_id}`.

#### 3) Normalleştirme Aşamaları (UNF → 1NF → 2NF → 3NF)

Kütüphanede kullanılan ham “Kitap Ödünç, Envanter ve Değerlendirme Formu” (`UNF`) üzerinden 3NF'e geçiş adımları aşağıda örnek verilerle gösterilmiştir:

##### A) Normalleşmemiş Form (UNF - Unnormalized Form)
UNF aşamasında bir hücre içinde birden fazla değer vardır (tekrarlayan gruplar: `yazarlar`, `kopyalar`, `odunc_gecmisi`, `yorumlar`). Bileşik adres bilgisi de tek alanda tutulmaktadır:

| kitap_id | isbn | kitap_adi | yazarlar (Çoklu) | kategori_ve_raf | yayinevi_ve_sehir | kopya_barkodlari | odunc_uye_ve_ceza_bilgisi | yorumlar (Çoklu) |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | 978-605-355-412-1 | Veritabanı Sistemlerinin Temelleri | Ramez Elmasri (ABD), Shamkant Navathe (ABD) | Veritabanı Yönetim Sistemleri (RAF-A1-01) | Palme Yayıncılık (Ankara) | Kopya 1: BRK-2026-0001, Kopya 2: BRK-2026-0002, Kopya 3: BRK-2026-0003 | Ahmet Yılmaz (Öğrenci, Yenimahalle/Ankara) – Ödünçte – Ceza: 0 TL | Ahmet Yılmaz 5★ (3 beğeni) |
| 4 | 978-975-080-714-5 | İnce Memed 1 | Yaşar Kemal (Türkiye) | Türk ve Dünya Edebiyatı (RAF-B1) | İş Bankası Kültür Yayınları (İstanbul) | Kopya 1: BRK-2026-0008, Kopya 2: BRK-2026-0009 | Burak Şahin (Akademisyen, Gölbaşı/Ankara) – 6 gün gecikme – Ceza: 30.00 TL | Burak Şahin 5★ (2 beğeni, 1 beğenmeme) |

##### B) Birinci Normal Form (1NF - First Normal Form)
**Kural:** Tüm nitelikler atomik (bölünemez) olmalı, tekrarlayan gruplar kaldırılmalı ve her satırı tekil tanımlayan bir birincil anahtar belirlenmelidir [1].  
**Uygulama:** Çoklu yazarlar, nüshalar, ödünçler ve yorumlar ayrı satırlara açılmıştır. Bileşik `adres` alanı `adres_il`, `adres_ilce`, `adres_detay` olarak, `yazar` alanı ise `yazar_ad`, `yazar_soyad` olarak atomik sütunlara bölünmüştür. Birincil anahtar: `(kitap_id, kopya_no, yazar_id, odunc_id)`.

| kitap_id (PK) | kopya_no (PK) | yazar_id (PK) | odunc_id (PK) | kitap_adi | yazar_ad | yazar_soyad | kategori_id | kategori_adi | raf_kodu | yayinevi_id | yayinevi_adi | barkod_no | uye_id | uye_ad | uyelik_tipi | max_odunc | adres_ilce | ceza_tutari |
| :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- | :--- |
| 1 | 1 | 1 | 1 | Veritabanı Sistemlerinin Temelleri | Ramez | Elmasri | 2 | Veritabanı Yön. Sis. | RAF-A1-01 | 1 | Palme | BRK-2026-0001 | 1 | Ahmet | Öğrenci | 5 | Yenimahalle | 0.00 |
| 1 | 1 | 2 | 1 | Veritabanı Sistemlerinin Temelleri | Shamkant | Navathe | 2 | Veritabanı Yön. Sis. | RAF-A1-01 | 1 | Palme | BRK-2026-0001 | 1 | Ahmet | Öğrenci | 5 | Yenimahalle | 0.00 |
| 4 | 1 | 4 | 3 | İnce Memed 1 | Yaşar | Kemal | 4 | Türk ve Dünya Ed. | RAF-B1 | 3 | İş Bankası | BRK-2026-0008 | 3 | Burak | Akademisyen | 10 | Gölbaşı | 30.00 |

*1NF Sorunu:* Bileşik anahtarın yalnızca bir kısmına bağımlı nitelikler (**Kısmi Bağımlılık / Partial Dependency**) vardır. Örneğin `kitap_adi` yalnızca `kitap_id`'ye, `yazar_ad` yalnızca `yazar_id`'ye, `barkod_no` ise `(kitap_id, kopya_no)` ikilisine bağımlıdır.

##### C) İkinci Normal Form (2NF - Second Normal Form)
**Kural:** Tablo 1NF'de olmalı ve anahtar olmayan hiçbir nitelik bileşik birincil anahtarın bir alt kümesine **kısmi bağımlı** olmamalıdır [1].  
**Uygulama:** Kısmi bağımlılıklar ayrıştırılmıştır:
- `kitap_id → isbn, kitap_adi, kategori_id, kategori_adi, raf_kodu, yayinevi_id, yayinevi_adi, sube_id, sube_adi` (**Kitaplar_2NF**)
- `yazar_id → yazar_ad, yazar_soyad, ulke` (**Yazarlar_2NF**)
- `(kitap_id, yazar_id) → yazar_sirasi, katki_rolu` (**Kitap_Yazarlari_2NF**)
- `(kitap_id, kopya_no) → barkod_no, kondisyon_durumu, kopya_durumu` (**Kitap_Kopyalari_2NF**)
- `odunc_id → uye_id, uye_ad, uyelik_tipi, max_odunc, odunc_suresi_gun, rol_id, rol_adi, kitap_id, kopya_no, odunc_tarihi, gecikme_gun, ceza_tutari` (**Odunc_2NF**)
- `(kitap_id, uye_id) → yorum_id, puan, yorum_metni` ve `(yorum_id, oy_veren_uye_id) → begendi_mi` (**Yorumlar_2NF**, **Oylar_2NF**)

*2NF Sorunu:* Anahtar olmayan nitelikler arasında **Geçişken Bağımlılıklar (Transitive Dependencies)** vardır:
- `Kitaplar_2NF` içinde: `kitap_id → kategori_id → (kategori_adi, raf_kodu)`, `kitap_id → yayinevi_id → yayinevi_adi` ve `kitap_id → sube_id → sube_adi`.
- `Odunc_2NF` içinde:
  - `odunc_id → uye_id → uyelik_tipi → (max_odunc, odunc_suresi_gun)`,
  - `odunc_id → uye_id → kullanici_id → rol_id → rol_adi`,
  - `odunc_id → ceza_id → (gecikme_gun_sayisi, toplam_ceza_tutari)`.

##### D) Üçüncü Normal Form (3NF - Third Normal Form)
**Kural:** Tablo 2NF'de olmalı ve anahtar olmayan hiçbir nitelik birincil anahtara başka bir anahtar olmayan nitelik üzerinden **geçişken bağımlı** olmamalıdır. Yani *X → Y* ve *Y → Z* iken *Y* aday anahtar değilse *Z* ayrı bir tabloya taşınmalıdır [1], [2].  
**Uygulama:** Geçişken bağımlılıklar giderilerek **19 adet 3NF tablosu** elde edilmiştir. Özellikle ödünç limiti ve süresinin üyeye değil üyelik türüne bağlı olması (`uyelik_tipi → max_odunc, odunc_suresi_gun`) `uyelik_tipleri` arama tablosunun ayrılmasını gerektirmiştir:
1. `roller (rol_id {PK}, rol_adi {UK}, yetki_seviyesi, aciklama)`
2. `kullanicilar (kullanici_id {PK}, rol_id {FK}, kullanici_adi {UK}, sifre_hash, ad, soyad, tc_kimlik_no {UK}, eposta {UK}, telefon, kayit_tarihi, son_giris_tarihi, aktif_mi)`
3. `kutuphane_subeleri (sube_id {PK}, sube_adi {UK}, sehir, ilce, acik_adres, telefon, toplam_kitap_sayisi)`
4. `uyelik_tipleri (uyelik_tipi {PK}, max_odunc, odunc_suresi_gun, aciklama)`
5. `uyeler (uye_id {PK}, kullanici_id {FK,UK}, uyelik_no {UK}, dogum_tarihi, adres_il, adres_ilce, adres_detay, uyelik_tipi {FK}, aktif_odunc_sayisi, toplam_ceza_borcu)`
6. `personeller (personel_id {PK}, kullanici_id {FK,UK}, sube_id {FK}, yonetici_id {FK}, sicil_no {UK}, unvan, maas, ise_giris_tarihi)`
7. `kategoriler (kategori_id {PK}, ust_kategori_id {FK}, kategori_adi {UK}, raf_kodu, aciklama)`
8. `yayinevleri (yayinevi_id {PK}, yayinevi_adi {UK}, iletisim_tel, eposta, merkez_sehir, web_sitesi)`
9. `yazarlar (yazar_id {PK}, yazar_ad, yazar_soyad, ulke, dogum_yili, biyografi)`
10. `kitaplar (kitap_id {PK}, isbn {UK}, kitap_adi, kategori_id {FK}, yayinevi_id {FK}, sube_id {FK}, basim_yili, sayfa_sayisi, dil, toplam_adet, mevcut_adet)`
11. `kitap_yazarlari (kitap_id {PK,FK}, yazar_id {PK,FK}, yazar_sirasi, katki_rolu)`
12. `kitap_kopyalari (kitap_id {PK,FK}, kopya_no {PK}, barkod_no {UK}, kondisyon_durumu, kopya_durumu, raf_konumu)`
13. `odunc_islemleri (odunc_id {PK}, uye_id {FK}, kitap_id {FK}, kopya_no {FK}, teslim_eden_personel_id {FK}, teslim_alan_personel_id {FK}, odunc_tarihi, son_iade_tarihi, gercek_iade_tarihi, uzatma_sayisi, odunc_durumu)`
14. `cezalar (ceza_id {PK}, odunc_id {FK,UK}, uye_id {FK}, gecikme_gun_sayisi, gunluk_ceza_tutari, toplam_ceza_tutari, odeme_durumu, odeme_tarihi, tahsil_eden_personel_id {FK})`
15. `rezervasyonlar (rezervasyon_id {PK}, uye_id {FK}, kitap_id {FK}, talep_tarihi, gecerlilik_bitis_tarihi, rezervasyon_durumu)`
16. `sistem_loglari (log_id {PK}, kullanici_id {FK}, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama, islem_zamani)`
17. `kitap_yorumlari (yorum_id {PK}, kitap_id {FK}, uye_id {FK}, puan, yorum_metni, begeni_sayisi, begenmeme_sayisi, yorum_tarihi, guncelleme_tarihi)` — `{UK: (kitap_id, uye_id)}`
18. `yorum_oylari (yorum_id {PK,FK}, uye_id {PK,FK}, begendi_mi, oy_tarihi)`
19. `yorum_engelleri (engel_id {PK}, uye_id {FK}, engelleyen_personel_id {FK}, engel_turu, sebep, baslangic_tarihi, bitis_tarihi, kaldirilma_tarihi, kaldiran_personel_id {FK})`

> **Not (Bilinçli Türetilmiş Nitelikler):** `toplam_adet`, `mevcut_adet`, `aktif_odunc_sayisi`, `toplam_ceza_borcu`, `begeni_sayisi` gibi alanlar sık okunan sayaçlardır ve performans için tabloda tutulur. Bu alanlar yalnızca trigger'lar tarafından kaynak tablolardan yeniden hesaplanır; kullanıcı veya uygulama tarafından elle değiştirilmez. Böylece tutarlılık korunur.

---

### 3.3. Fiziksel Tasarım (Adım 3'ten Adım 8'e Kadar)

Mantıksal tasarımın PostgreSQL 16 üzerinde fiziksel olarak gerçeklenmesi aşağıda özetlenmiştir. Tam SQL kodu proje dizinindeki `veritabani_kurulum.sql` dosyasındadır.

#### 1) Fiziksel Tablolar ve Kısıtlar (DDL - `CREATE TABLE`)
Tüm tablolarda şu yapılar kullanılmıştır:
- `SERIAL` birincil anahtarlar,
- `REFERENCES ... ON UPDATE CASCADE ON DELETE RESTRICT/CASCADE/SET NULL` bütünlük kısıtları,
- `UNIQUE` kısıtları,
- düzenli ifadeli ve tablolar arası tutarlılık sağlayan `CHECK` kısıtları.

```sql
CREATE TABLE kullanicilar (
    kullanici_id SERIAL PRIMARY KEY,
    rol_id INTEGER NOT NULL REFERENCES roller(rol_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    kullanici_adi VARCHAR(40) NOT NULL UNIQUE CHECK (kullanici_adi ~ '^[A-Za-z0-9_.]{3,40}$'),
    sifre_hash CHAR(64) NOT NULL,
    ad VARCHAR(50) NOT NULL,
    soyad VARCHAR(50) NOT NULL,
    tc_kimlik_no CHAR(11) NOT NULL UNIQUE CHECK (tc_kimlik_no ~ '^[1-9][0-9]{10}$'),
    eposta VARCHAR(100) NOT NULL UNIQUE CHECK (eposta ~* '^[^@\s]+@[^@\s]+\.[^@\s]+$'),
    telefon VARCHAR(20) CHECK (telefon IS NULL OR telefon ~ '^0[0-9]{10}$'),
    kayit_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    son_giris_tarihi TIMESTAMP,
    aktif_mi BOOLEAN NOT NULL DEFAULT TRUE
);

CREATE TABLE odunc_islemleri (
    odunc_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    kitap_id INTEGER NOT NULL,
    kopya_no INTEGER NOT NULL,
    teslim_eden_personel_id INTEGER NOT NULL REFERENCES personeller(personel_id),
    teslim_alan_personel_id INTEGER REFERENCES personeller(personel_id) ON DELETE SET NULL,
    odunc_tarihi DATE NOT NULL DEFAULT CURRENT_DATE,
    son_iade_tarihi DATE NOT NULL,
    gercek_iade_tarihi DATE,
    uzatma_sayisi SMALLINT NOT NULL DEFAULT 0 CHECK (uzatma_sayisi BETWEEN 0 AND 1),
    odunc_durumu VARCHAR(20) NOT NULL DEFAULT 'Ödünçte'
        CHECK (odunc_durumu IN ('Ödünçte', 'İade Edildi', 'Gecikmiş')),
    FOREIGN KEY (kitap_id, kopya_no) REFERENCES kitap_kopyalari(kitap_id, kopya_no),
    CHECK (son_iade_tarihi > odunc_tarihi),
    -- İade edilmiş kaydın iade tarihi olmak ZORUNDA, iade edilmemişin olamaz
    CHECK ((odunc_durumu = 'İade Edildi') = (gercek_iade_tarihi IS NOT NULL))
);

CREATE TABLE yorum_oylari (
    yorum_id INTEGER NOT NULL REFERENCES kitap_yorumlari(yorum_id) ON DELETE CASCADE,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON DELETE CASCADE,
    begendi_mi BOOLEAN NOT NULL,
    oy_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (yorum_id, uye_id)          -- bir üye bir yoruma yalnızca BİR oy verebilir
);

CREATE TABLE yorum_engelleri (
    engel_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON DELETE CASCADE,
    engelleyen_personel_id INTEGER REFERENCES personeller(personel_id) ON DELETE SET NULL,
    engel_turu VARCHAR(10) NOT NULL CHECK (engel_turu IN ('Geçici', 'Kalıcı')),
    sebep VARCHAR(250) NOT NULL CHECK (length(trim(sebep)) >= 5),
    baslangic_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    bitis_tarihi TIMESTAMP,
    kaldirilma_tarihi TIMESTAMP,              -- engel kaldırılınca doldurulur; kayıt silinmez
    kaldiran_personel_id INTEGER REFERENCES personeller(personel_id) ON DELETE SET NULL,
    CHECK ((engel_turu = 'Kalıcı' AND bitis_tarihi IS NULL) OR (engel_turu = 'Geçici' AND bitis_tarihi > baslangic_tarihi)),
    CHECK (kaldirilma_tarihi IS NULL OR kaldirilma_tarihi >= baslangic_tarihi)
);
```

#### 2) İndeksler
- **Kısmi benzersiz indeksler** iş kurallarını veritabanı seviyesinde garanti eder:
  - `ux_odunc_aktif_nusha ON odunc_islemleri (kitap_id, kopya_no) WHERE odunc_durumu <> 'İade Edildi'`: bir nüsha aynı anda yalnızca bir aktif ödünçte olabilir.
  - `ux_rezervasyon_bekleyen ON rezervasyonlar (uye_id, kitap_id) WHERE rezervasyon_durumu = 'Beklemede'`: bir üyenin aynı kitap için yalnızca bir bekleyen rezervasyonu olabilir.
  - `ux_yorum_engel_acik ON yorum_engelleri (uye_id) WHERE kaldirilma_tarihi IS NULL`: bir üyenin aynı anda yalnızca bir açık yorum engeli olabilir.
- **Performans indeksleri:** `ix_odunc_uye`, `ix_odunc_durum`, `ix_ceza_uye`, `ix_rezervasyon_kitap`, `ix_yorum_kitap`, `ix_log_zaman`.

#### 3) Yardımcı Fonksiyonlar
- **`fn_aktif_kullanici()`:** Uygulamanın oturuma yazdığı `app.kullanici_id` değerini okur. Böylece trigger'lar işlemi kimin yaptığını loglayabilir.
- **`fn_sifre_hash(kullanici_adi, sifre)`:** `SHA-256(lower(kullanici_adi) || ':' || sifre)` özetini üretir. C# tarafındaki `HashPassword` ile birebir aynı sonucu verir.
- **`fn_yorum_engel_mesaji(uye_id)`:** Üyenin yürürlükteki (kaldırılmamış ve süresi dolmamış) yorum engelini açıklayan mesajı döndürür, engel yoksa `NULL` verir. Yorum ve oy trigger'ları bu fonksiyonu kullanır; geçici engelin süresi dolduğunda engel kendiliğinden geçersiz sayılır.

#### 4) Veritabanı Trigger Uygulamaları (8 trigger fonksiyonu, 17 trigger)
1. **`trg_kitap_kopya_stok_guncelle` (`fn_kitap_stok_senkronize`):** Nüsha eklendiğinde, silindiğinde veya durumu değiştiğinde `kitaplar(toplam_adet, mevcut_adet)` ve `kutuphane_subeleri(toplam_kitap_sayisi)` değerlerini yeniden hesaplar. Bu trigger'ın yardımcısı **`trg_kitap_sube_degisimi`** (`fn_sube_stok_yeniden_hesapla`) kitap başka şubeye taşındığında eski ve yeni şubenin toplamlarını düzeltir.
2. **`trg_odunc_durum_ve_stok` (`fn_odunc_islem_yonetimi`):** Ödünç verildiğinde nüshayı `'Ödünçte'`, iade alındığında `'Rafta'` yapar ve üyenin `aktif_odunc_sayisi` değerini günceller. `gercek_iade_tarihi > son_iade_tarihi` ise `cezalar` tablosuna 5 TL/gün üzerinden otomatik ceza kaydı ekler.
3. **`trg_ceza_uye_bakiye_guncelle` (`fn_uye_ceza_borcu_guncelle`):** Ceza oluştuğunda veya ödendiğinde `uyeler(toplam_ceza_borcu)` değerini ödenmemiş cezaların toplamı olarak yeniden hesaplar.
4. **`trg_log_*` — 10 tabloda denetim trigger'ı (`fn_sistem_denetim_logla`):** `kitaplar`, `kitap_kopyalari`, `kullanicilar`, `uyeler`, `personeller`, `odunc_islemleri`, `cezalar`, `rezervasyonlar`, `kitap_yorumlari` ve `yorum_engelleri` tablolarındaki `INSERT`, `UPDATE` ve `DELETE` işlemlerini `sistem_loglari`'na yazar. Kaydın eski ve yeni hali `JSONB` ile karşılaştırılır; açıklamada **değişen alanlar** listelenir. Yalnızca türetilmiş sayaçlar değiştiyse log yazılmaz, böylece log kirliliği önlenir.
5. **`trg_yorum_yazma_kontrol` (`fn_yorum_yazma_kontrol`):** Üye ödünç almadığı bir kitaba yorum yazamaz; yorum bölümünden engelliyse yorum yazamaz ve yorumunu düzenleyemez. Düzenleme yapıldığında `guncelleme_tarihi` otomatik atanır.
6. **`trg_yorum_oy_kontrol` (`fn_yorum_oy_kontrol`):** Üyenin kendi yorumuna oy vermesini ve yorum bölümünden engelli üyenin oy kullanmasını engeller.
7. **`trg_yorum_oy_sayac` (`fn_yorum_oy_sayac_guncelle`):** Oy eklendiğinde, değiştiğinde veya geri alındığında yorumun `begeni_sayisi` ve `begenmeme_sayisi` değerlerini `yorum_oylari`'ndan yeniden hesaplar.

#### 5) Stored Procedure Uygulamaları (11 adet)
1. **`sp_uye_kayit(...)`:** Yeni üyeyi `kullanicilar` ve `uyeler` tablolarına tek işlemde ekler. Kullanıcı adı, T.C. Kimlik No ve e-posta tekrarını ve 7 yaş sınırını denetler, `uyelik_no` değerini otomatik üretir.
2. **`sp_kitap_odunc_ver(p_uye_id, p_kitap_id, p_kopya_no, p_personel_id)`:** Şu durumlarda ödünç vermeyi reddeder:
   - hesap pasifse,
   - ödenmemiş ceza varsa,
   - iade tarihi geçmiş kitap üyede duruyorsa,
   - üyelik türünün limiti dolmuşsa,
   - aynı kitabın başka bir nüshası üyedeyse,
   - nüsha rafta değilse,
   - nüsha rezervasyon sırasında önde bekleyenlere ayrılmışsa.

   Kontroller geçilirse ödünç kaydı oluşturulur. Ödünç süresi `uyelik_tipleri` tablosundan alınır ve üyenin bekleyen rezervasyonu `'Tamamlandı'` yapılır. Nüsha satırı `FOR UPDATE` ile kilitlenir.
3. **`sp_kitap_iade_al(p_odunc_id, p_teslim_alan_personel_id, p_yeni_kondisyon)`:** İadeyi alır ve nüsha kondisyonunu günceller. Gecikme cezasını trigger oluşturur.
4. **`sp_ceza_tahsil_et(p_ceza_id, p_personel_id)`:** Ödenmemiş cezayı tahsil eder; ödeme zamanını ve tahsilatı yapan görevliyi kaydeder.
5. **`sp_personel_kidem_zammi()`:** Kıdeme göre yıllık zam uygular: 0–3 yıl %4, 3–6 yıl %6, 6 yıl ve üzeri %8. Aynı takvim yılında ikinci kez çalıştırılamaz ve `KIDEM_ZAMMI` log kaydı bırakır.
6. **`sp_gunluk_durum_guncelle()`:** Süresi geçen ödünçleri `'Gecikmiş'`, süresi dolan rezervasyonları `'Süresi Doldu'` yapar. Uygulama her açılışta çağırır; gerçek bir sistemde `pg_cron` ile her gece çalıştırılabilir.
7. **`sp_odunc_sure_uzat(p_odunc_id, p_uye_id)`:** Üyenin kendi ödüncünü, üyelik türünün süresi kadar ve yalnızca bir kez uzatır. Gecikmiş kitapta, borç varken veya kitabı bekleyen başka bir üye varken reddedilir.
8. **`sp_rezervasyon_olustur(p_uye_id, p_kitap_id)`:** Yalnızca rafta nüsha kalmadığında rezervasyon oluşturur ve üye başına en fazla 3 bekleyen rezervasyona izin verir. Geçerlilik süresi ödünçteki nüshaların en geç iade tarihinden itibaren 7 gündür.
9. **`sp_rezervasyon_iptal(p_rezervasyon_id, p_uye_id)`:** Bekleyen rezervasyonu iptal eder. `p_uye_id` verilirse üye yalnızca kendi rezervasyonunu iptal edebilir.
10. **`sp_yorum_engelle(p_uye_id, p_personel_id, p_sebep, p_gun)`:** Yalnızca personel çalıştırabilir. `p_gun` boşsa **kalıcı**, 1–365 arasındaysa o kadar günlük **geçici** engel oluşturur; sebep en az 5 karakter olmalıdır. Üyenin açık bir engeli varsa önce o kayıt kapatılır (süresi dolmuşsa bitiş tarihinde, hâlâ geçerliyse şimdi ve bu personel adına), ardından yeni engel eklenir.
11. **`sp_yorum_engel_kaldir(p_uye_id, p_personel_id)`:** Yalnızca personel çalıştırabilir. Üyenin yürürlükteki engelini kaldırır; kaydı silmek yerine `kaldirilma_tarihi` ve `kaldiran_personel_id` alanlarını doldurur. Yürürlükte engel yoksa hata verir.

#### 6) Görünümler (View)
- **`vw_kitap_puanlari`:** Kitap başına yorum sayısı ve ortalama puan (`LEFT JOIN` + `GROUP BY`).
- **`vw_uye_ozet`:** Üyenin aktif ödünç sayısı, üyelik türü limiti, borcu ve hesap durumu (`uyeler ⋈ kullanicilar ⋈ uyelik_tipleri`).

#### 7) İlk Verilerin Yüklenmesi (Seed Data)
`veritabani_kurulum.sql` betiği aşağıdaki başlangıç verilerini yükler:

| Veri | Adet |
| :--- | ---: |
| Kullanıcı rolü | 3 |
| Üyelik türü | 4 |
| Kullanıcı (şifreler SHA-256 özetiyle) | 16 |
| Kütüphane şubesi | 3 |
| Üye (1'i pasif hesap) | 12 |
| Personel (her şubede en az bir görevli) | 4 |
| Kategori | 11 |
| Yayınevi | 8 |
| Yazar | 44 |
| Kitap (5'inin henüz nüshası yok) | 56 |
| Kitap–yazar eşleşmesi | 61 |
| Fiziksel nüsha (5'i bakımda, 2'si kayıp) | 91 |
| Ödünç işlemi (24 iade edilmiş, 22 ödünçte, 4 gecikmiş) | 50 |
| Gecikme cezası (3 ödenmiş, 3 ödenmemiş) | 6 |
| Rezervasyon | 12 |
| Kitap yorumu | 21 |
| Yorum oyu | 48 |
| Yorum engeli | 1 |

Gecikmeli iade edilen ödünç kayıtları için ceza kayıtlarını trigger kendiliğinden üretir; ödenmiş cezalarda tahsil eden görevli ve ödeme tarihi tutulur. Stok sayıları, üyelerin aktif ödünç sayıları ve borçları, beğeni sayaçları ve denetim logları da trigger'lar tarafından hesaplanır. Tarihler kurulum gününe göre (`CURRENT_DATE` temelli) üretildiğinden betik hangi gün çalıştırılırsa çalıştırılsın gecikmiş, bugün ve yarın iade edilecek ödünçler bulunur. Tüm demo hesapların şifresi `123456`'dır. Yeni oluşturulan hesaplarda ise en az 8 karakterli, harf ve rakam içeren şifre zorunludur.

**Sunumda gösterilebilecek hazır senaryolar:**

| Senaryo | Örnek veri |
| :--- | :--- |
| Gecikmiş ödünç ve tahmini ceza | Emre Doğan (`uye9`) ve Mehmet Koç (`uye5`) üzerindeki gecikmiş kitaplar; gecikmiş kitabı olan üyeye yeni kitap verilmez |
| Gecikmeli iade ve otomatik ceza | Gecikmiş bir kitabın iadesi alındığında gecikme gününe göre 5 TL/gün ceza yazılır |
| Ceza tahsilatı ve borç engeli | Burak Şahin (30 TL), Mehmet Koç (20 TL) ve Gizem Polat (5 TL) ödenmemiş cezaları; borçlu üye ödünç ve rezervasyon yapamaz |
| Rezervasyon sırası | *1984*, *Küçük Prens* ve *Sefiller* için bekleyen sıralar; iade edilen nüsha sıradaki üyeye ayrılır ve başkasına verilmez |
| Süre uzatma | Kitabı bekleyen üye varken uzatma reddedilir; daha önce uzatılmış ödünçler de veride yer alır |
| Nüsha durumları | Bakımdaki ve kayıp nüshalar, nüshası hiç olmayan 5 kitap (rezervasyon yapılamaz, nüsha eklenebilir) ve farklı kondisyonlar (Yeni, İyi, Orta, Yıpranmış) |
| Üyelik türleri ve limitler | Standart, Öğrenci, Akademisyen ve VIP üyeler; pasif hesap (`uye10`) giriş yapamaz |
| Yorum ve moderasyon | 21 yorum ve 48 oy; Mehmet Koç yorum bölümünden geçici olarak engellidir |
| Şubeler ve görevliler | Her şubede bir görevli; *Çankaya Araştırma Kütüphanesi* görevlisi Hakan Yurt (`personel3`) |

**Test ve Doğrulama:** Uygulamanın veritabanı katmanı, gerçek PostgreSQL veritabanı ve çevrimdışı mod üzerinde 108 adımlık otomatik bir senaryo testiyle denenmiştir. Testler kayıt olma, kimlik doğrulama, ödünç verme, iade, gecikme cezası, tahsilat, süre uzatma, rezervasyon sırası, yorum, oylama, moderasyon, yorum engeli, nüsha ve kitap işlemleri ile kullanıcıya gösterilen mesajların sadeliğini kapsar ve iki modda da tamamı başarılıdır. Ayrıca kurulum sonrası verinin tutarlılığı SQL sorgularıyla kontrol edilmiştir: ödünçteki nüsha sayısı aktif ödünç sayısına eşittir, hiçbir üye limitini aşmaz, rafta nüshası olan kitap için bekleyen rezervasyon ve aynı nüshada çakışan ödünç yoktur. Çevrimdışı modda üretilen veri PostgreSQL verisiyle alan alan karşılaştırılmış ve birebir aynı bulunmuştur.

---

## 4. GÜNCEL VERİTABANI VE UML / ER DİYAGRAMI

PostgreSQL 16 veritabanındaki **19 tablonun son hali** aşağıdaki diyagramda gösterilmiştir. Diyagramda şu bilgiler yer alır:
- birincil, yabancı ve tekil anahtarlar (`{PK}`, `{FK}`, `{UK}`),
- veri tipleri ve türetilmiş nitelikler (`/nitelik`),
- güçlü varlık, zayıf varlık, kesişim varlığı ve arama tablosu ayrımları,
- 28 ilişkinin adı ve Crow's Foot kardinaliteleri (`1..1`, `0..1`, `1..*`, `0..*`).

![Şekil 4.1: Güncel Veritabanı Şeması ve ER/UML Diyagramı](rapor_gorselleri/erd_diyagrami.png)

*(Diyagramın tam boy vektörel versiyonu proje klasöründeki `Kutuphane_Yonetim_Sistemi_ERD.svg` ve `Kutuphane_Yonetim_Sistemi_ERD.pdf` dosyalarında yer almaktadır.)*

---

## 5. SONUÇ

Bu dönem projesinde **BMT-311 Veritabanı Yönetim Sistemleri** dersinin temel konuları uygulanarak gerçek hayatta kullanılabilecek bir **Kütüphane Yönetim Sistemi** geliştirilmiştir. Uygulanan konular şunlardır: kavramsal modelleme, mantıksal tasarım, **3NF normalizasyon (`UNF` → `1NF` → `2NF` → `3NF`)**, **trigger**, **stored procedure**, **view**, **kısmi indeks** ve **rol tabanlı yetkilendirme**.

**Mevcut Sistemlere Göre Artı ve Eksi Yönleri:**
- **Artı Yönleri:**
  - Katalog kaydı ile fiziksel nüshalar ayrıldığı için her nüshanın barkodu, rafı ve kondisyonu bağımsız izlenebilmektedir.
  - İş kuralları (ödünç limiti, borç engeli, rezervasyon önceliği, tek yorum, kendi yorumunu oylama yasağı, yorum engeli) uygulama kodunda değil veritabanında tanımlıdır. Bu nedenle başka bir istemci (web, mobil) eklendiğinde de aynı kurallar geçerli olur.
  - Stok, sayaç, ceza ve denetim kayıtları trigger'larla yönetildiğinden kullanıcı bunları elle bozamaz. Her değişiklik, kimin yaptığı ve hangi alanların değiştiğiyle birlikte loglanır.
  - Okuyucu kendi kendine üye olabilir. Rezervasyon, süre uzatma ve yorum işlemlerini personele ihtiyaç duymadan yapabilir. Personel ve yönetici ise yalnızca kendi yetkisindeki ekranları görür.
  - Şifreler özetlenerek saklanır. T.C. Kimlik No, e-posta ve telefon biçimleri hem uygulamada hem veritabanında denetlenir.
- **Eksi Yönleri ve İleriki Aşamalarda Yapılabilecek Geliştirmeler:**
  - Uygulama şu anda Windows Forms masaüstü mimarisinde çalışmaktadır. Aynı veritabanı şeması korunarak okuyucular için bir Web API ve mobil arayüz eklenebilir.
  - Şifre özetinde kullanıcı adı tuz olarak kullanılmaktadır. Üretim ortamında rastgele tuz içeren yavaş özet algoritmalarına (bcrypt/Argon2) geçilmelidir. Uygulamanın `psql` üzerinden bağlanması yerine Npgsql ile parametreli sorgu kullanılabilir.
  - Ders ortamında rastgele numarayla deneme kaydı yapılabilsin diye T.C. Kimlik No'nun resmi kontrol basamağı algoritması zorunlu tutulmamıştır (`IsTcKimlikChecksumValid` metodu hazırdır). Gerçek kullanımda bu kontrol açılmalı veya NVİ (MERNİS) kimlik doğrulama servisi kullanılmalıdır.
  - Barkod okuyucu veya RFID entegrasyonu ile iade tarihi yaklaşan ya da rezervasyonu hazır olan üyelere e-posta/SMS bildirimi gönderen bir servis eklenebilir.

**Edinilen Kazanımlar:** Bu proje sürecinde şu konularda kapsamlı uygulama deneyimi kazanılmıştır:
- gerçek bir problemi 3NF kurallarına uygun 19 tablolu bir ilişkisel şemaya dönüştürme,
- ER diyagramı tasarlama,
- `PL/pgSQL` ile trigger ve stored procedure geliştirme,
- iş kurallarını kısıt ve indekslerle veritabanı seviyesinde güvenceye alma,
- C# masaüstü uygulamasını ilişkisel veritabanıyla bütünleştirme.

---

## 6. KAYNAKÇA

[1]: R. Elmasri and S. B. Navathe, *Fundamentals of Database Systems*, 7th ed. Boston, MA, USA: Pearson, 2016. https://www.pearson.com/en-us/subject-catalog/p/fundamentals-of-database-systems/P200000003546

[2]: T. M. Connolly and C. E. Begg, *Database Systems: A Practical Approach to Design, Implementation, and Management*, 6th ed. Harlow, UK: Pearson Education, 2015.

[3]: A. Silberschatz, H. F. Korth, and S. Sudarshan, *Database System Concepts*, 7th ed. New York, NY, USA: McGraw-Hill, 2019. https://www.db-book.com/

[4]: PostgreSQL Global Development Group, *PostgreSQL 16 Official Documentation — Chapter 38: Triggers & Chapter 43: PL/pgSQL*, 2026. https://www.postgresql.org/docs/16/index.html

[5]: pgAdmin Development Team, *pgAdmin 4 Documentation*, 2026. https://www.pgadmin.org/docs/pgadmin4/latest/

[6]: Microsoft Corporation, *.NET 9.0 & Windows Forms Desktop Guide (C# Documentation)*, 2026. https://learn.microsoft.com/en-us/dotnet/desktop/winforms/
