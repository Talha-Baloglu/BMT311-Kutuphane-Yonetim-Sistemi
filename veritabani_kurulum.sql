-- =============================================================================
-- GAZİ ÜNİVERSİTESİ TEKNOLOJİ FAKÜLTESİ BİLGİSAYAR MÜHENDİSLİĞİ BÖLÜMÜ
-- BMT-311 VERİ TABANI YÖNETİM SİSTEMLERİ DÖNEM PROJESİ
-- PROJE KONUSU : KÜTÜPHANE YÖNETİM SİSTEMİ
-- VERİTABANI   : PostgreSQL 16 (pgAdmin 4 Uyumlu)
-- SÜRÜM        : 2.2 (Rol bazlı yetki, üye kaydı, yorum/oy sistemi, yorum engelleme, rezervasyon teslim süresi, rapor görünümleri)
-- =============================================================================

SET client_encoding = 'UTF8';

-- =============================================================================
-- 0. TEMİZLİK (Yeniden kurulum kolaylığı için)
-- =============================================================================
DROP TABLE IF EXISTS yorum_engelleri CASCADE;
DROP TABLE IF EXISTS yorum_oylari CASCADE;
DROP TABLE IF EXISTS kitap_yorumlari CASCADE;
DROP TABLE IF EXISTS sistem_loglari CASCADE;
DROP TABLE IF EXISTS cezalar CASCADE;
DROP TABLE IF EXISTS odunc_islemleri CASCADE;
DROP TABLE IF EXISTS rezervasyonlar CASCADE;
DROP TABLE IF EXISTS kitap_kopyalari CASCADE;
DROP TABLE IF EXISTS kitap_yazarlari CASCADE;
DROP TABLE IF EXISTS kitaplar CASCADE;
DROP TABLE IF EXISTS yazarlar CASCADE;
DROP TABLE IF EXISTS yayinevleri CASCADE;
DROP TABLE IF EXISTS kategoriler CASCADE;
DROP TABLE IF EXISTS personeller CASCADE;
DROP TABLE IF EXISTS uyeler CASCADE;
DROP TABLE IF EXISTS uyelik_tipleri CASCADE;
DROP TABLE IF EXISTS kutuphane_subeleri CASCADE;
DROP TABLE IF EXISTS kullanicilar CASCADE;
DROP TABLE IF EXISTS roller CASCADE;

-- Eski sürümlerden kalan (parametre listesi değişmiş) tüm sp_ / fn_ rutinlerini kaldır.
-- Aksi halde CREATE OR REPLACE farklı imzalı yeni bir "overload" oluşturur ve CALL belirsizleşir.
DO $$
DECLARE
    r RECORD;
BEGIN
    FOR r IN
        SELECT p.oid::regprocedure AS imza, p.prokind
        FROM pg_proc p
        JOIN pg_namespace n ON n.oid = p.pronamespace
        WHERE n.nspname = 'public' AND (p.proname LIKE 'sp\_%' OR p.proname LIKE 'fn\_%')
    LOOP
        IF r.prokind = 'p' THEN
            EXECUTE 'DROP PROCEDURE ' || r.imza || ' CASCADE';
        ELSE
            EXECUTE 'DROP FUNCTION ' || r.imza || ' CASCADE';
        END IF;
    END LOOP;
END;
$$;

-- =============================================================================
-- 1. TABLOLARIN OLUŞTURULMASI (3NF NORMALİZASYON - 19 TABLO)
-- =============================================================================

-- 1) ROLLER (Güçlü Varlık - Yönetici / Personel / Üye)
CREATE TABLE roller (
    rol_id SERIAL PRIMARY KEY,
    rol_adi VARCHAR(30) NOT NULL UNIQUE,
    yetki_seviyesi INTEGER NOT NULL CHECK (yetki_seviyesi BETWEEN 1 AND 10),
    aciklama VARCHAR(150)
);

-- 2) KULLANICILAR (Güçlü Varlık - Kimlik doğrulama; şifreler SHA-256 özetiyle saklanır)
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

-- 3) KÜTÜPHANE ŞUBELERİ (Güçlü Varlık)
CREATE TABLE kutuphane_subeleri (
    sube_id SERIAL PRIMARY KEY,
    sube_adi VARCHAR(100) NOT NULL UNIQUE,
    sehir VARCHAR(40) NOT NULL,
    ilce VARCHAR(40) NOT NULL,
    acik_adres VARCHAR(250),
    telefon VARCHAR(20),
    toplam_kitap_sayisi INTEGER NOT NULL DEFAULT 0 CHECK (toplam_kitap_sayisi >= 0)
);

-- 4) ÜYELİK TİPLERİ (Arama/Lookup tablosu - ödünç limiti ve süresi üyelik türüne göre belirlenir)
CREATE TABLE uyelik_tipleri (
    uyelik_tipi VARCHAR(20) PRIMARY KEY,
    max_odunc SMALLINT NOT NULL CHECK (max_odunc BETWEEN 1 AND 20),
    odunc_suresi_gun SMALLINT NOT NULL CHECK (odunc_suresi_gun BETWEEN 1 AND 90),
    aciklama VARCHAR(150)
);

-- 5) ÜYELER (Güçlü Varlık - kullanicilar ile 1:1)
CREATE TABLE uyeler (
    uye_id SERIAL PRIMARY KEY,
    kullanici_id INTEGER NOT NULL UNIQUE REFERENCES kullanicilar(kullanici_id) ON UPDATE CASCADE ON DELETE CASCADE,
    uyelik_no VARCHAR(20) NOT NULL UNIQUE,
    dogum_tarihi DATE NOT NULL,
    adres_il VARCHAR(40) NOT NULL,
    adres_ilce VARCHAR(40) NOT NULL,
    adres_detay VARCHAR(200),
    uyelik_tipi VARCHAR(20) NOT NULL DEFAULT 'Standart' REFERENCES uyelik_tipleri(uyelik_tipi) ON UPDATE CASCADE ON DELETE RESTRICT,
    aktif_odunc_sayisi INTEGER NOT NULL DEFAULT 0 CHECK (aktif_odunc_sayisi >= 0),
    toplam_ceza_borcu NUMERIC(8, 2) NOT NULL DEFAULT 0.00 CHECK (toplam_ceza_borcu >= 0)
);

-- 6) PERSONELLER (Güçlü Varlık - kullanicilar ile 1:1, özyinelemeli yönetici ilişkisi)
CREATE TABLE personeller (
    personel_id SERIAL PRIMARY KEY,
    kullanici_id INTEGER NOT NULL UNIQUE REFERENCES kullanicilar(kullanici_id) ON UPDATE CASCADE ON DELETE CASCADE,
    sube_id INTEGER NOT NULL REFERENCES kutuphane_subeleri(sube_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    yonetici_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    sicil_no VARCHAR(20) NOT NULL UNIQUE,
    unvan VARCHAR(40) NOT NULL,
    maas NUMERIC(10, 2) NOT NULL CHECK (maas >= 0),
    ise_giris_tarihi DATE NOT NULL,
    CHECK (yonetici_id IS NULL OR yonetici_id <> personel_id)
);

-- 7) KATEGORİLER (Güçlü Varlık - özyinelemeli üst/alt kategori)
CREATE TABLE kategoriler (
    kategori_id SERIAL PRIMARY KEY,
    ust_kategori_id INTEGER REFERENCES kategoriler(kategori_id) ON UPDATE CASCADE ON DELETE SET NULL,
    kategori_adi VARCHAR(60) NOT NULL UNIQUE,
    raf_kodu VARCHAR(20) NOT NULL,
    aciklama VARCHAR(200)
);

-- 8) YAYINEVLERİ (Güçlü Varlık)
CREATE TABLE yayinevleri (
    yayinevi_id SERIAL PRIMARY KEY,
    yayinevi_adi VARCHAR(100) NOT NULL UNIQUE,
    iletisim_tel VARCHAR(20),
    eposta VARCHAR(100),
    merkez_sehir VARCHAR(40),
    web_sitesi VARCHAR(120)
);

-- 9) YAZARLAR (Güçlü Varlık)
CREATE TABLE yazarlar (
    yazar_id SERIAL PRIMARY KEY,
    yazar_ad VARCHAR(50) NOT NULL,
    yazar_soyad VARCHAR(50) NOT NULL,
    ulke VARCHAR(50),
    dogum_yili SMALLINT,
    biyografi TEXT
);

-- 10) KİTAPLAR (Güçlü Varlık - Katalog kaydı)
CREATE TABLE kitaplar (
    kitap_id SERIAL PRIMARY KEY,
    isbn VARCHAR(20) NOT NULL UNIQUE,
    kitap_adi VARCHAR(150) NOT NULL,
    kategori_id INTEGER NOT NULL REFERENCES kategoriler(kategori_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    yayinevi_id INTEGER NOT NULL REFERENCES yayinevleri(yayinevi_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    sube_id INTEGER NOT NULL REFERENCES kutuphane_subeleri(sube_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    basim_yili INTEGER CHECK (basim_yili BETWEEN 1450 AND 2100),
    sayfa_sayisi INTEGER CHECK (sayfa_sayisi > 0),
    dil VARCHAR(30) NOT NULL DEFAULT 'Türkçe',
    toplam_adet INTEGER NOT NULL DEFAULT 0 CHECK (toplam_adet >= 0),
    mevcut_adet INTEGER NOT NULL DEFAULT 0 CHECK (mevcut_adet >= 0),
    CHECK (mevcut_adet <= toplam_adet)
);

-- 11) KİTAP_YAZARLARI (M:N kesişim varlığı)
CREATE TABLE kitap_yazarlari (
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON UPDATE CASCADE ON DELETE CASCADE,
    yazar_id INTEGER NOT NULL REFERENCES yazarlar(yazar_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    yazar_sirasi SMALLINT NOT NULL DEFAULT 1,
    katki_rolu VARCHAR(40) NOT NULL DEFAULT 'Ana Yazar',
    PRIMARY KEY (kitap_id, yazar_id)
);

-- 12) KİTAP_KOPYALARI (Zayıf Varlık - kitap_id + kısmi anahtar kopya_no)
CREATE TABLE kitap_kopyalari (
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON UPDATE CASCADE ON DELETE CASCADE,
    kopya_no INTEGER NOT NULL CHECK (kopya_no > 0),
    barkod_no VARCHAR(30) NOT NULL UNIQUE,
    kondisyon_durumu VARCHAR(30) NOT NULL DEFAULT 'İyi' CHECK (kondisyon_durumu IN ('Yeni', 'İyi', 'Orta', 'Yıpranmış')),
    kopya_durumu VARCHAR(25) NOT NULL DEFAULT 'Rafta' CHECK (kopya_durumu IN ('Rafta', 'Ödünçte', 'Bakımda', 'Kayıp')),
    raf_konumu VARCHAR(30),
    PRIMARY KEY (kitap_id, kopya_no)
);

-- 13) ÖDÜNÇ İŞLEMLERİ (Güçlü Varlık)
CREATE TABLE odunc_islemleri (
    odunc_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    kitap_id INTEGER NOT NULL,
    kopya_no INTEGER NOT NULL,
    teslim_eden_personel_id INTEGER NOT NULL REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    teslim_alan_personel_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    odunc_tarihi DATE NOT NULL DEFAULT CURRENT_DATE,
    son_iade_tarihi DATE NOT NULL,
    gercek_iade_tarihi DATE,
    uzatma_sayisi SMALLINT NOT NULL DEFAULT 0 CHECK (uzatma_sayisi BETWEEN 0 AND 1),
    odunc_durumu VARCHAR(20) NOT NULL DEFAULT 'Ödünçte' CHECK (odunc_durumu IN ('Ödünçte', 'İade Edildi', 'Gecikmiş')),
    FOREIGN KEY (kitap_id, kopya_no) REFERENCES kitap_kopyalari(kitap_id, kopya_no) ON UPDATE CASCADE ON DELETE RESTRICT,
    UNIQUE (odunc_id, uye_id), -- cezalar tablosundaki bileşik yabancı anahtarın hedefi
    CHECK (son_iade_tarihi > odunc_tarihi),
    CHECK (gercek_iade_tarihi IS NULL OR gercek_iade_tarihi >= odunc_tarihi),
    -- İade edilmiş bir kaydın iade tarihi olmak ZORUNDA, iade edilmemişin olamaz
    CHECK ((odunc_durumu = 'İade Edildi') = (gercek_iade_tarihi IS NOT NULL))
);

-- 14) CEZALAR (odunc_islemleri'ne bağımlı gecikme cezaları)
CREATE TABLE cezalar (
    ceza_id SERIAL PRIMARY KEY,
    odunc_id INTEGER NOT NULL UNIQUE,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    gecikme_gun_sayisi INTEGER NOT NULL CHECK (gecikme_gun_sayisi > 0),
    gunluk_ceza_tutari NUMERIC(6, 2) NOT NULL DEFAULT 5.00 CHECK (gunluk_ceza_tutari >= 0),
    -- Türetilmiş nitelik: elle yazılamaz, PostgreSQL her zaman gün x günlük tutar olarak hesaplar
    toplam_ceza_tutari NUMERIC(8, 2) GENERATED ALWAYS AS (gecikme_gun_sayisi * gunluk_ceza_tutari) STORED,
    odeme_durumu BOOLEAN NOT NULL DEFAULT FALSE,
    odeme_tarihi TIMESTAMP,
    tahsil_eden_personel_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    -- Bileşik yabancı anahtar: ceza, yalnızca o ödüncü yapan üyeye yazılabilir
    FOREIGN KEY (odunc_id, uye_id) REFERENCES odunc_islemleri(odunc_id, uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    CHECK (odeme_durumu = (odeme_tarihi IS NOT NULL))
);

-- 15) REZERVASYONLAR (Güçlü Varlık - kitap için bekleme sırası)
--     gecerlilik_bitis_tarihi: üye sırada beklerken NULL'dır. Rafa dönen nüsha üyeye ayrıldığında
--     7 günlük teslim alma süresi başlar; üye bu tarihe kadar kitabı almazsa talep 'Süresi Doldu' olur.
CREATE TABLE rezervasyonlar (
    rezervasyon_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON UPDATE CASCADE ON DELETE CASCADE,
    talep_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    gecerlilik_bitis_tarihi DATE,
    rezervasyon_durumu VARCHAR(20) NOT NULL DEFAULT 'Beklemede' CHECK (rezervasyon_durumu IN ('Beklemede', 'Tamamlandı', 'İptal Edildi', 'Süresi Doldu')),
    -- Kitap üyeye hiç ayrılmadıysa talebin süresi dolmuş olamaz
    CHECK (rezervasyon_durumu <> 'Süresi Doldu' OR gecerlilik_bitis_tarihi IS NOT NULL)
);

-- 16) SİSTEM LOGLARI (Trigger denetim izleri / Audit log)
CREATE TABLE sistem_loglari (
    log_id SERIAL PRIMARY KEY,
    kullanici_id INTEGER REFERENCES kullanicilar(kullanici_id) ON UPDATE CASCADE ON DELETE SET NULL,
    islem_tipi VARCHAR(20) NOT NULL,
    ilgili_tablo VARCHAR(40) NOT NULL,
    ilgili_kayit_id INTEGER NOT NULL,
    aciklama VARCHAR(255),
    islem_zamani TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP
);

-- 17) KİTAP YORUMLARI (Özgün Özellik - her üye bir kitaba yalnızca BİR yorum yazabilir)
CREATE TABLE kitap_yorumlari (
    yorum_id SERIAL PRIMARY KEY,
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON UPDATE CASCADE ON DELETE CASCADE,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    puan SMALLINT NOT NULL DEFAULT 5 CHECK (puan BETWEEN 1 AND 5),
    yorum_metni TEXT NOT NULL CHECK (length(trim(yorum_metni)) >= 10),
    begeni_sayisi INTEGER NOT NULL DEFAULT 0 CHECK (begeni_sayisi >= 0),
    begenmeme_sayisi INTEGER NOT NULL DEFAULT 0 CHECK (begenmeme_sayisi >= 0),
    yorum_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    guncelleme_tarihi TIMESTAMP,
    UNIQUE (kitap_id, uye_id)
);

-- 18) YORUM OYLARI (M:N - bir üye bir yoruma yalnızca BİR oy verebilir; beğeni sayaçları buradan türetilir)
CREATE TABLE yorum_oylari (
    yorum_id INTEGER NOT NULL REFERENCES kitap_yorumlari(yorum_id) ON UPDATE CASCADE ON DELETE CASCADE,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    begendi_mi BOOLEAN NOT NULL,
    oy_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    PRIMARY KEY (yorum_id, uye_id)
);

-- 19) YORUM ENGELLERİ (Moderasyon - görevli bir üyeyi yorum bölümünden GEÇİCİ veya KALICI olarak engeller)
--     Kayıtlar silinmez; engel kaldırıldığında kaldirilma_tarihi doldurulur, böylece engel geçmişi korunur.
CREATE TABLE yorum_engelleri (
    engel_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    engelleyen_personel_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    engel_turu VARCHAR(10) NOT NULL CHECK (engel_turu IN ('Geçici', 'Kalıcı')),
    sebep VARCHAR(250) NOT NULL CHECK (length(trim(sebep)) >= 5),
    baslangic_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    bitis_tarihi TIMESTAMP,
    kaldirilma_tarihi TIMESTAMP,
    kaldiran_personel_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    -- Kalıcı engelin bitişi yoktur; geçici engelin bitişi başlangıçtan sonra olmalıdır
    CHECK ((engel_turu = 'Kalıcı' AND bitis_tarihi IS NULL) OR (engel_turu = 'Geçici' AND bitis_tarihi > baslangic_tarihi)),
    CHECK (kaldirilma_tarihi IS NULL OR kaldirilma_tarihi >= baslangic_tarihi)
);

-- -----------------------------------------------------------------------------
-- İNDEKSLER (Kısmi benzersiz indeksler iş kurallarını veritabanı seviyesinde garanti eder)
-- -----------------------------------------------------------------------------
-- Bir fiziksel nüsha aynı anda yalnızca BİR aktif ödünç işleminde olabilir
CREATE UNIQUE INDEX ux_odunc_aktif_nusha ON odunc_islemleri (kitap_id, kopya_no) WHERE odunc_durumu <> 'İade Edildi';
-- Bir üyenin aynı kitap için yalnızca BİR bekleyen rezervasyonu olabilir
CREATE UNIQUE INDEX ux_rezervasyon_bekleyen ON rezervasyonlar (uye_id, kitap_id) WHERE rezervasyon_durumu = 'Beklemede';
-- Sık kullanılan sorgular için performans indeksleri
CREATE INDEX ix_odunc_uye ON odunc_islemleri (uye_id);
CREATE INDEX ix_odunc_durum ON odunc_islemleri (odunc_durumu);
CREATE INDEX ix_ceza_uye ON cezalar (uye_id);
CREATE INDEX ix_rezervasyon_kitap ON rezervasyonlar (kitap_id, rezervasyon_durumu);
CREATE INDEX ix_yorum_kitap ON kitap_yorumlari (kitap_id);
-- Bir üyenin aynı anda yalnızca BİR açık (kaldırılmamış) yorum engeli olabilir
CREATE UNIQUE INDEX ux_yorum_engel_acik ON yorum_engelleri (uye_id) WHERE kaldirilma_tarihi IS NULL;
-- Kullanıcı adı ve e-posta büyük/küçük harf farkıyla ikinci kez kaydedilemez ('uye1' ile 'UYE1' aynı hesaptır)
CREATE UNIQUE INDEX ux_kullanici_adi_kucuk ON kullanicilar (lower(kullanici_adi COLLATE "C"));
CREATE UNIQUE INDEX ux_eposta_kucuk ON kullanicilar (lower(eposta COLLATE "C"));
CREATE INDEX ix_log_zaman ON sistem_loglari (islem_zamani DESC);

-- =============================================================================
-- 2. YARDIMCI FONKSİYONLAR
-- =============================================================================

-- Uygulamanın oturuma yazdığı aktif kullanıcıyı okur (SET app.kullanici_id = 'X').
-- Trigger'lar böylece işlemi KİMİN yaptığını loglayabilir.
CREATE OR REPLACE FUNCTION fn_aktif_kullanici()
RETURNS INTEGER
LANGUAGE plpgsql
STABLE
AS $$
BEGIN
    RETURN NULLIF(current_setting('app.kullanici_id', true), '')::INTEGER;
EXCEPTION WHEN others THEN
    RETURN NULL;
END;
$$;

-- Şifre özeti: SHA-256( küçük_harf(kullanıcı_adı) || ':' || şifre ). Kullanıcı adı "tuz" (salt) görevi görür;
-- aynı şifreyi kullanan iki kullanıcının özeti farklı olur. Uygulama tarafı (C#) birebir aynı hesaplamayı yapar.
CREATE OR REPLACE FUNCTION fn_sifre_hash(p_kullanici_adi VARCHAR, p_sifre VARCHAR)
RETURNS CHAR(64)
LANGUAGE sql
IMMUTABLE
AS $$
    SELECT encode(sha256(convert_to(lower(p_kullanici_adi COLLATE "C") || ':' || p_sifre, 'UTF8')), 'hex');
$$;


-- Üyenin yürürlükteki yorum engelini açıklayan mesajı döndürür; engel yoksa NULL.
-- Geçici engelin süresi dolduysa (bitis_tarihi geçtiyse) engel kendiliğinden geçersiz sayılır.
CREATE OR REPLACE FUNCTION fn_yorum_engel_mesaji(p_uye_id INTEGER)
RETURNS TEXT
LANGUAGE sql
STABLE
AS $$
    SELECT CASE WHEN e.engel_turu = 'Kalıcı'
                THEN 'Yorum bölümünü kullanmanız kalıcı olarak engellenmiştir. Sebep: ' || e.sebep
                ELSE 'Yorum bölümünü kullanmanız ' || to_char(e.bitis_tarihi, 'DD.MM.YYYY HH24:MI')
                     || ' tarihine kadar engellenmiştir. Sebep: ' || e.sebep
           END
    FROM yorum_engelleri e
    WHERE e.uye_id = p_uye_id
      AND e.kaldirilma_tarihi IS NULL
      AND (e.bitis_tarihi IS NULL OR e.bitis_tarihi > CURRENT_TIMESTAMP)
    LIMIT 1;
$$;


-- Üye şu anda kitap ödünç alamıyorsa sebebini döndürür; engel yoksa NULL (tüm üyelik kuralları tek yerdedir).
CREATE OR REPLACE FUNCTION fn_uye_odunc_engeli(p_uye_id INTEGER)
RETURNS TEXT
LANGUAGE plpgsql
STABLE
AS $$
DECLARE
    v_uye RECORD;
    v_geciken INTEGER;
BEGIN
    SELECT u.aktif_odunc_sayisi, u.toplam_ceza_borcu, u.uyelik_tipi, k.aktif_mi, t.max_odunc
    INTO v_uye
    FROM uyeler u
    JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
    JOIN uyelik_tipleri t ON t.uyelik_tipi = u.uyelik_tipi
    WHERE u.uye_id = p_uye_id;

    IF NOT FOUND THEN
        RETURN 'Üye kaydı bulunamadı.';
    END IF;
    IF NOT v_uye.aktif_mi THEN
        RETURN 'Üyelik hesabı pasif durumda olduğu için ödünç verilemez.';
    END IF;
    IF v_uye.toplam_ceza_borcu > 0 THEN
        RETURN format('Üyenin %s TL ödenmemiş ceza borcu var. Borç ödenmeden yeni kitap verilemez.',
                      to_char(v_uye.toplam_ceza_borcu, 'FM999990.00'));
    END IF;

    SELECT COUNT(*) INTO v_geciken
    FROM odunc_islemleri
    WHERE uye_id = p_uye_id AND odunc_durumu <> 'İade Edildi' AND son_iade_tarihi < CURRENT_DATE;
    IF v_geciken > 0 THEN
        RETURN format('Üyenin iade tarihi geçmiş %s kitabı var. Önce bu kitaplar iade edilmelidir.', v_geciken);
    END IF;

    IF v_uye.aktif_odunc_sayisi >= v_uye.max_odunc THEN
        RETURN format('%s üyeleri aynı anda en fazla %s kitap ödünç alabilir.', v_uye.uyelik_tipi, v_uye.max_odunc);
    END IF;
    RETURN NULL;
END;
$$;


-- Bir kitabın bekleme sırasını günceller: raftaki her nüsha, sıradaki ilk UYGUN üyeye ayrılır ve
-- 7 günlük teslim alma süresi başlar. Şu anda kitap alamayan (pasif, borçlu, gecikmiş kitabı olan veya limiti dolu)
-- üye sırasını korur ama arkasındakileri bekletmez. Kitap bir üyeye ayrıldıysa süresi dolana kadar onundur;
-- rafta nüsha kalmadıysa başlamış süre geri alınır.
CREATE OR REPLACE FUNCTION fn_rezervasyon_sira_guncelle(p_kitap_id INTEGER)
RETURNS VOID
LANGUAGE sql
AS $$
    WITH uygun AS (
        SELECT r.rezervasyon_id,
               ROW_NUMBER() OVER (ORDER BY (r.gecerlilik_bitis_tarihi IS NULL), r.talep_tarihi, r.rezervasyon_id) AS sira
        FROM rezervasyonlar r
        WHERE r.kitap_id = p_kitap_id AND r.rezervasyon_durumu = 'Beklemede'
          AND fn_uye_odunc_engeli(r.uye_id) IS NULL
    ), hedef AS (
        SELECT r.rezervasyon_id,
               CASE WHEN u.sira <= k.mevcut_adet
                    THEN COALESCE(r.gecerlilik_bitis_tarihi, CURRENT_DATE + 7) END AS yeni_tarih
        FROM rezervasyonlar r
        JOIN kitaplar k ON k.kitap_id = r.kitap_id
        LEFT JOIN uygun u ON u.rezervasyon_id = r.rezervasyon_id
        WHERE r.kitap_id = p_kitap_id AND r.rezervasyon_durumu = 'Beklemede'
    )
    UPDATE rezervasyonlar r
    SET gecerlilik_bitis_tarihi = h.yeni_tarih
    FROM hedef h
    WHERE r.rezervasyon_id = h.rezervasyon_id
      AND r.gecerlilik_bitis_tarihi IS DISTINCT FROM h.yeni_tarih;
$$;


-- Üyenin durumu değiştiğinde (iade, ödünç, ceza) beklediği kitapların sırasını yeniden hesaplar.
CREATE OR REPLACE FUNCTION fn_uye_rezervasyon_sira_guncelle(p_uye_id INTEGER)
RETURNS VOID
LANGUAGE plpgsql
AS $$
DECLARE
    v_kitap_id INTEGER;
BEGIN
    FOR v_kitap_id IN
        SELECT kitap_id FROM rezervasyonlar WHERE uye_id = p_uye_id AND rezervasyon_durumu = 'Beklemede'
    LOOP
        PERFORM fn_rezervasyon_sira_guncelle(v_kitap_id);
    END LOOP;
END;
$$;

-- =============================================================================
-- 3. TRIGGER VE TRIGGER FONKSİYONLARI
-- =============================================================================

-- TRIGGER 1: Nüsha eklendiğinde / silindiğinde / durumu değiştiğinde kitap ve şube stoklarını senkronize eder,
-- ardından kitabın rezervasyon sırasını günceller (rafa dönen nüsha sıradaki üyeye ayrılır).
CREATE OR REPLACE FUNCTION fn_kitap_stok_senkronize()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_kitap_id INTEGER;
    v_sube_id INTEGER;
BEGIN
    v_kitap_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.kitap_id ELSE NEW.kitap_id END;

    UPDATE kitaplar
    SET toplam_adet = (SELECT COUNT(*) FROM kitap_kopyalari WHERE kitap_id = v_kitap_id AND kopya_durumu <> 'Kayıp'),
        mevcut_adet = (SELECT COUNT(*) FROM kitap_kopyalari WHERE kitap_id = v_kitap_id AND kopya_durumu = 'Rafta')
    WHERE kitap_id = v_kitap_id
    RETURNING sube_id INTO v_sube_id;

    IF v_sube_id IS NOT NULL THEN
        UPDATE kutuphane_subeleri
        SET toplam_kitap_sayisi = COALESCE((SELECT SUM(toplam_adet) FROM kitaplar WHERE sube_id = v_sube_id), 0)
        WHERE sube_id = v_sube_id;
    END IF;

    PERFORM fn_rezervasyon_sira_guncelle(v_kitap_id);

    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_kitap_kopya_stok_guncelle
AFTER INSERT OR UPDATE OR DELETE ON kitap_kopyalari
FOR EACH ROW
EXECUTE FUNCTION fn_kitap_stok_senkronize();


-- TRIGGER 1-B: Kitap başka bir şubeye taşındığında ESKİ ve YENİ şubenin toplamlarını yeniden hesaplar.
CREATE OR REPLACE FUNCTION fn_sube_stok_yeniden_hesapla()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    UPDATE kutuphane_subeleri s
    SET toplam_kitap_sayisi = COALESCE((SELECT SUM(k.toplam_adet) FROM kitaplar k WHERE k.sube_id = s.sube_id), 0)
    WHERE s.sube_id IN (OLD.sube_id, NEW.sube_id);
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_kitap_sube_degisimi
AFTER UPDATE OF sube_id ON kitaplar
FOR EACH ROW
WHEN (OLD.sube_id IS DISTINCT FROM NEW.sube_id)
EXECUTE FUNCTION fn_sube_stok_yeniden_hesapla();


-- TRIGGER 2: Ödünç verildiğinde nüshayı 'Ödünçte' yapar (yalnızca RAFTAKİ nüsha verilebilir); iade edildiğinde veya
-- kayıt silindiğinde nüshayı rafa döndürür, üyenin aktif ödünç sayısını günceller ve gecikme varsa OTOMATİK ceza yazar.
CREATE OR REPLACE FUNCTION fn_odunc_islem_yonetimi()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_onceden_uyede BOOLEAN := FALSE;
    v_simdi_uyede BOOLEAN := FALSE;
    v_uye_id INTEGER;
BEGIN
    IF TG_OP <> 'INSERT' THEN
        v_onceden_uyede := (OLD.odunc_durumu <> 'İade Edildi');
    END IF;
    IF TG_OP <> 'DELETE' THEN
        v_simdi_uyede := (NEW.odunc_durumu <> 'İade Edildi');
    END IF;

    -- Türetilmiş alan: üyenin elindeki (iade edilmemiş) kitap sayısı
    v_uye_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.uye_id ELSE NEW.uye_id END;
    UPDATE uyeler
    SET aktif_odunc_sayisi = (
        SELECT COUNT(*) FROM odunc_islemleri
        WHERE uye_id = v_uye_id AND odunc_durumu <> 'İade Edildi'
    )
    WHERE uye_id = v_uye_id;

    IF v_simdi_uyede AND NOT v_onceden_uyede THEN
        -- Doğrudan INSERT ile bile bakımdaki, kayıp veya başka üyedeki bir nüsha ödünç verilemez
        UPDATE kitap_kopyalari
        SET kopya_durumu = 'Ödünçte'
        WHERE kitap_id = NEW.kitap_id AND kopya_no = NEW.kopya_no AND kopya_durumu = 'Rafta';
        IF NOT FOUND THEN
            RAISE EXCEPTION 'Yalnızca rafta bulunan nüshalar ödünç verilebilir.';
        END IF;

    ELSIF v_onceden_uyede AND NOT v_simdi_uyede THEN
        IF TG_OP = 'UPDATE' AND NEW.gercek_iade_tarihi > NEW.son_iade_tarihi THEN
            INSERT INTO cezalar (odunc_id, uye_id, gecikme_gun_sayisi)
            VALUES (NEW.odunc_id, NEW.uye_id, NEW.gercek_iade_tarihi - NEW.son_iade_tarihi)
            ON CONFLICT (odunc_id) DO NOTHING;
        END IF;

        UPDATE kitap_kopyalari
        SET kopya_durumu = 'Rafta'
        WHERE kitap_id = OLD.kitap_id AND kopya_no = OLD.kopya_no;
    END IF;

    -- Üyenin limiti veya gecikme durumu değişti: sırada beklediği kitaplar yeniden değerlendirilir
    IF v_simdi_uyede <> v_onceden_uyede THEN
        PERFORM fn_uye_rezervasyon_sira_guncelle(v_uye_id);
    END IF;

    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_odunc_durum_ve_stok
AFTER INSERT OR UPDATE OR DELETE ON odunc_islemleri
FOR EACH ROW
EXECUTE FUNCTION fn_odunc_islem_yonetimi();


-- TRIGGER 3: Ceza oluştuğunda / ödendiğinde üyenin toplam ceza borcunu günceller.
CREATE OR REPLACE FUNCTION fn_uye_ceza_borcu_guncelle()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_uye_id INTEGER;
BEGIN
    v_uye_id := CASE WHEN TG_OP = 'DELETE' THEN OLD.uye_id ELSE NEW.uye_id END;

    UPDATE uyeler
    SET toplam_ceza_borcu = COALESCE((
        SELECT SUM(toplam_ceza_tutari) FROM cezalar
        WHERE uye_id = v_uye_id AND odeme_durumu = FALSE
    ), 0.00)
    WHERE uye_id = v_uye_id;

    -- Borç oluştuğunda / kapandığında üyenin beklediği kitapların sırası yeniden değerlendirilir
    PERFORM fn_uye_rezervasyon_sira_guncelle(v_uye_id);

    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_ceza_uye_bakiye_guncelle
AFTER INSERT OR UPDATE OR DELETE ON cezalar
FOR EACH ROW
EXECUTE FUNCTION fn_uye_ceza_borcu_guncelle();


-- TRIGGER 4: Genel denetim (audit) trigger'ı. JSONB ile satırın eski/yeni hallerini karşılaştırır.
-- Parametreler: TG_ARGV[0] = birincil anahtar sütunu, TG_ARGV[1] = açıklamada gösterilecek sütun,
--               TG_ARGV[2..] = yok sayılacak TÜRETİLMİŞ sütunlar (sadece bunlar değiştiyse log yazılmaz).
CREATE OR REPLACE FUNCTION fn_sistem_denetim_logla()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_yeni JSONB := CASE WHEN TG_OP <> 'DELETE' THEN to_jsonb(NEW) END;
    v_eski JSONB := CASE WHEN TG_OP <> 'INSERT' THEN to_jsonb(OLD) END;
    v_satir JSONB;
    v_degisen TEXT;
    v_tablo_etiket TEXT;
    v_islem_etiket TEXT;
    i INTEGER;
BEGIN
    IF TG_OP = 'UPDATE' THEN
        FOR i IN 2 .. TG_NARGS - 1 LOOP
            v_yeni := v_yeni - TG_ARGV[i];
            v_eski := v_eski - TG_ARGV[i];
        END LOOP;
        IF v_yeni = v_eski THEN
            RETURN NEW; -- Yalnızca türetilmiş sayaçlar değişti; log kirliliği oluşturma
        END IF;
        SELECT string_agg(y.key, ', ') INTO v_degisen
        FROM jsonb_each(v_yeni) y
        WHERE y.value IS DISTINCT FROM v_eski -> y.key;
    END IF;

    v_satir := COALESCE(v_yeni, v_eski);
    v_tablo_etiket := CASE TG_TABLE_NAME
        WHEN 'kitaplar' THEN 'Kitap'
        WHEN 'kitap_kopyalari' THEN 'Nüsha'
        WHEN 'uyeler' THEN 'Üye'
        WHEN 'kullanicilar' THEN 'Kullanıcı hesabı'
        WHEN 'personeller' THEN 'Personel'
        WHEN 'odunc_islemleri' THEN 'Ödünç işlemi'
        WHEN 'cezalar' THEN 'Ceza kaydı'
        WHEN 'rezervasyonlar' THEN 'Rezervasyon'
        WHEN 'kitap_yorumlari' THEN 'Kitap yorumu'
        WHEN 'yorum_engelleri' THEN 'Yorum engeli'
        WHEN 'kutuphane_subeleri' THEN 'Şube'
        WHEN 'kategoriler' THEN 'Kategori'
        WHEN 'yayinevleri' THEN 'Yayınevi'
        WHEN 'yazarlar' THEN 'Yazar'
        ELSE TG_TABLE_NAME END;
    v_islem_etiket := CASE TG_OP WHEN 'INSERT' THEN 'eklendi' WHEN 'UPDATE' THEN 'güncellendi' ELSE 'silindi' END;

    INSERT INTO sistem_loglari (kullanici_id, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama)
    VALUES (
        fn_aktif_kullanici(),
        TG_OP,
        TG_TABLE_NAME,
        COALESCE((v_satir ->> TG_ARGV[0])::INTEGER, 0),
        left(
            v_tablo_etiket || ' ' || v_islem_etiket
            || COALESCE(' (' || NULLIF(v_satir ->> TG_ARGV[1], '') || ')', '')
            || COALESCE(' — değişen alanlar: ' || v_degisen, ''),
            255)
    );

    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_log_kitaplar AFTER INSERT OR UPDATE OR DELETE ON kitaplar
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('kitap_id', 'kitap_adi', 'toplam_adet', 'mevcut_adet');
CREATE TRIGGER trg_log_kopyalar AFTER INSERT OR UPDATE OR DELETE ON kitap_kopyalari
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('kitap_id', 'barkod_no');
CREATE TRIGGER trg_log_kullanicilar AFTER INSERT OR UPDATE OR DELETE ON kullanicilar
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('kullanici_id', 'kullanici_adi', 'son_giris_tarihi');
CREATE TRIGGER trg_log_uyeler AFTER INSERT OR UPDATE OR DELETE ON uyeler
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('uye_id', 'uyelik_no', 'aktif_odunc_sayisi', 'toplam_ceza_borcu');
CREATE TRIGGER trg_log_personeller AFTER INSERT OR UPDATE OR DELETE ON personeller
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('personel_id', 'sicil_no');
CREATE TRIGGER trg_log_odunc AFTER INSERT OR UPDATE OR DELETE ON odunc_islemleri
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('odunc_id', 'odunc_durumu');
CREATE TRIGGER trg_log_cezalar AFTER INSERT OR UPDATE OR DELETE ON cezalar
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('ceza_id', 'toplam_ceza_tutari');
CREATE TRIGGER trg_log_rezervasyonlar AFTER INSERT OR UPDATE OR DELETE ON rezervasyonlar
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('rezervasyon_id', 'rezervasyon_durumu', 'gecerlilik_bitis_tarihi');
CREATE TRIGGER trg_log_yorumlar AFTER INSERT OR UPDATE OR DELETE ON kitap_yorumlari
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('yorum_id', 'puan', 'begeni_sayisi', 'begenmeme_sayisi');
CREATE TRIGGER trg_log_yorum_engelleri AFTER INSERT OR UPDATE OR DELETE ON yorum_engelleri
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('engel_id', 'engel_turu');
CREATE TRIGGER trg_log_subeler AFTER INSERT OR UPDATE OR DELETE ON kutuphane_subeleri
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('sube_id', 'sube_adi', 'toplam_kitap_sayisi');
CREATE TRIGGER trg_log_kategoriler AFTER INSERT OR UPDATE OR DELETE ON kategoriler
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('kategori_id', 'kategori_adi');
CREATE TRIGGER trg_log_yayinevleri AFTER INSERT OR UPDATE OR DELETE ON yayinevleri
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('yayinevi_id', 'yayinevi_adi');
CREATE TRIGGER trg_log_yazarlar AFTER INSERT OR UPDATE OR DELETE ON yazarlar
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('yazar_id', 'yazar_soyad');


-- TRIGGER 5: Yorum yazma kuralı — üye YALNIZCA ödünç aldığı (okuduğu) bir kitaba yorum yazabilir
--            ve yorum bölümünden engellenmişse (geçici/kalıcı) yorum yazamaz veya yorumunu düzenleyemez.
CREATE OR REPLACE FUNCTION fn_yorum_yazma_kontrol()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_engel TEXT := fn_yorum_engel_mesaji(NEW.uye_id);
BEGIN
    IF v_engel IS NOT NULL THEN
        RAISE EXCEPTION '%', v_engel;
    END IF;

    IF NOT EXISTS (
        SELECT 1 FROM odunc_islemleri
        WHERE uye_id = NEW.uye_id AND kitap_id = NEW.kitap_id
    ) THEN
        RAISE EXCEPTION 'Yalnızca ödünç alıp okuduğunuz kitaplara yorum yazabilirsiniz.';
    END IF;

    IF TG_OP = 'UPDATE' THEN
        NEW.guncelleme_tarihi := CURRENT_TIMESTAMP;
    END IF;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_yorum_yazma_kontrol
BEFORE INSERT OR UPDATE OF kitap_id, uye_id, puan, yorum_metni ON kitap_yorumlari
FOR EACH ROW
EXECUTE FUNCTION fn_yorum_yazma_kontrol();


-- TRIGGER 6: Oy kuralı — üye kendi yorumuna oy veremez; yorum bölümünden engelliyse oy kullanamaz.
CREATE OR REPLACE FUNCTION fn_yorum_oy_kontrol()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_engel TEXT := fn_yorum_engel_mesaji(NEW.uye_id);
BEGIN
    IF v_engel IS NOT NULL THEN
        RAISE EXCEPTION '%', v_engel;
    END IF;
    IF EXISTS (SELECT 1 FROM kitap_yorumlari WHERE yorum_id = NEW.yorum_id AND uye_id = NEW.uye_id) THEN
        RAISE EXCEPTION 'Kendi yorumunuzu beğenemez veya beğenmeme olarak işaretleyemezsiniz.';
    END IF;
    NEW.oy_tarihi := CURRENT_TIMESTAMP;
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_yorum_oy_kontrol
BEFORE INSERT OR UPDATE ON yorum_oylari
FOR EACH ROW
EXECUTE FUNCTION fn_yorum_oy_kontrol();


-- TRIGGER 7: Oy eklendiğinde / değiştiğinde / geri alındığında yorumun beğeni-beğenmeme sayaçlarını
-- yorum_oylari tablosundan yeniden hesaplar (türetilmiş nitelik; elle artırılamaz).
CREATE OR REPLACE FUNCTION fn_yorum_oy_sayac_guncelle()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_yorum_id INTEGER := CASE WHEN TG_OP = 'DELETE' THEN OLD.yorum_id ELSE NEW.yorum_id END;
BEGIN
    UPDATE kitap_yorumlari
    SET begeni_sayisi = (SELECT COUNT(*) FROM yorum_oylari WHERE yorum_id = v_yorum_id AND begendi_mi),
        begenmeme_sayisi = (SELECT COUNT(*) FROM yorum_oylari WHERE yorum_id = v_yorum_id AND NOT begendi_mi)
    WHERE yorum_id = v_yorum_id;
    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_yorum_oy_sayac
AFTER INSERT OR UPDATE OR DELETE ON yorum_oylari
FOR EACH ROW
EXECUTE FUNCTION fn_yorum_oy_sayac_guncelle();


-- TRIGGER 8: Bir talep sonuçlandığında (tamamlandı / iptal / süresi doldu) veya silindiğinde sıra bir sonraki üyeye geçer.
CREATE OR REPLACE FUNCTION fn_rezervasyon_sonrasi_sira()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    PERFORM fn_rezervasyon_sira_guncelle(OLD.kitap_id);
    RETURN COALESCE(NEW, OLD);
END;
$$;

CREATE TRIGGER trg_rezervasyon_sira
AFTER UPDATE OF rezervasyon_durumu OR DELETE ON rezervasyonlar
FOR EACH ROW
EXECUTE FUNCTION fn_rezervasyon_sonrasi_sira();


-- TRIGGER 9: Üyenin hesabı pasif duruma alındığında bekleyen rezervasyonları iptal edilir (sırayı bekletmesin).
CREATE OR REPLACE FUNCTION fn_pasif_uye_rezervasyon_iptal()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
BEGIN
    UPDATE rezervasyonlar
    SET rezervasyon_durumu = 'İptal Edildi'
    WHERE rezervasyon_durumu = 'Beklemede'
      AND uye_id IN (SELECT uye_id FROM uyeler WHERE kullanici_id = NEW.kullanici_id);
    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_kullanici_pasif_rezervasyon
AFTER UPDATE OF aktif_mi ON kullanicilar
FOR EACH ROW
WHEN (OLD.aktif_mi AND NOT NEW.aktif_mi)
EXECUTE FUNCTION fn_pasif_uye_rezervasyon_iptal();

-- =============================================================================
-- 4. STORED PROCEDURE'LER
-- =============================================================================

-- SP 1: Yeni üye kaydı (kullanicilar + uyeler tek işlemde; uyelik_no otomatik üretilir)
CREATE OR REPLACE PROCEDURE sp_uye_kayit(
    p_kullanici_adi VARCHAR, p_sifre_hash CHAR(64), p_ad VARCHAR, p_soyad VARCHAR,
    p_tc CHAR(11), p_eposta VARCHAR, p_telefon VARCHAR, p_dogum_tarihi DATE,
    p_il VARCHAR, p_ilce VARCHAR, p_adres VARCHAR, p_uyelik_tipi VARCHAR DEFAULT 'Standart'
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_kullanici_id INTEGER;
    v_uye_id INTEGER;
BEGIN
    IF p_dogum_tarihi > CURRENT_DATE - INTERVAL '7 years' THEN
        RAISE EXCEPTION 'Kütüphaneye üye olabilmek için en az 7 yaşında olmalısınız.';
    END IF;
    IF EXISTS (SELECT 1 FROM kullanicilar WHERE lower(kullanici_adi) = lower(p_kullanici_adi)) THEN
        RAISE EXCEPTION 'Bu kullanıcı adı başka bir hesap tarafından kullanılıyor.';
    END IF;
    IF EXISTS (SELECT 1 FROM kullanicilar WHERE tc_kimlik_no = p_tc) THEN
        RAISE EXCEPTION 'Bu TC Kimlik Numarası ile kayıtlı bir hesap zaten var.';
    END IF;
    IF EXISTS (SELECT 1 FROM kullanicilar WHERE lower(eposta) = lower(p_eposta)) THEN
        RAISE EXCEPTION 'Bu e-posta adresi ile kayıtlı bir hesap zaten var.';
    END IF;

    INSERT INTO kullanicilar (rol_id, kullanici_adi, sifre_hash, ad, soyad, tc_kimlik_no, eposta, telefon)
    VALUES ((SELECT rol_id FROM roller WHERE rol_adi = 'Üye'), p_kullanici_adi, p_sifre_hash, p_ad, p_soyad, p_tc, p_eposta, NULLIF(p_telefon, ''))
    RETURNING kullanici_id INTO v_kullanici_id;

    v_uye_id := nextval(pg_get_serial_sequence('uyeler', 'uye_id'));
    INSERT INTO uyeler (uye_id, kullanici_id, uyelik_no, dogum_tarihi, adres_il, adres_ilce, adres_detay, uyelik_tipi)
    VALUES (v_uye_id, v_kullanici_id,
            'UYE-' || to_char(CURRENT_DATE, 'YYYY') || '-' || lpad(v_uye_id::TEXT, GREATEST(3, length(v_uye_id::TEXT)), '0'),
            p_dogum_tarihi, p_il, p_ilce, p_adres, p_uyelik_tipi);
END;
$$;


-- SP 2: Kitap ödünç verme. Tüm iş kuralları veritabanında denetlenir.
--   * Hesap pasifse, ödenmemiş ceza varsa veya iade tarihi geçmiş kitabı varsa ödünç verilemez
--   * Ödünç limiti ve süresi üyelik türüne göre (uyelik_tipleri) belirlenir
--   * Aynı kitabın ikinci nüshası verilemez
--   * Rafta kalan nüshalar rezervasyon sırasındaki (daha önce talep etmiş, kitap alabilecek durumdaki) üyelere ayrılır
--   * Aynı üyeye eşzamanlı iki ödünç işlemi limiti aşamaz (üye satırı kilitlenir)
CREATE OR REPLACE PROCEDURE sp_kitap_odunc_ver(
    p_uye_id INTEGER,
    p_kitap_id INTEGER,
    p_kopya_no INTEGER,
    p_personel_id INTEGER
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_engel TEXT;
    v_sure_gun SMALLINT;
    v_kopya_durumu VARCHAR(25);
    v_rafta INTEGER;
    v_ayrilan INTEGER;
    v_kendisine_ayrildi BOOLEAN;
BEGIN
    -- Üye satırı kilitlenir: aynı üyeye iki bankodan aynı anda kitap verilirse ikinci işlem birincinin
    -- bitmesini bekler ve limiti güncel sayaçla denetler (ödünç limiti eşzamanlı işlemle aşılamaz).
    SELECT t.odunc_suresi_gun INTO v_sure_gun
    FROM uyeler u
    JOIN uyelik_tipleri t ON t.uyelik_tipi = u.uyelik_tipi
    WHERE u.uye_id = p_uye_id
    FOR UPDATE OF u;

    v_engel := fn_uye_odunc_engeli(p_uye_id);
    IF v_engel IS NOT NULL THEN
        RAISE EXCEPTION '%', v_engel;
    END IF;

    IF EXISTS (SELECT 1 FROM odunc_islemleri WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND odunc_durumu <> 'İade Edildi') THEN
        RAISE EXCEPTION 'Üye bu kitabın bir nüshasını zaten ödünç almış durumda.';
    END IF;

    SELECT kopya_durumu INTO v_kopya_durumu
    FROM kitap_kopyalari
    WHERE kitap_id = p_kitap_id AND kopya_no = p_kopya_no
    FOR UPDATE; -- Eşzamanlı iki ödünç işleminin aynı nüshayı almasını engeller (satır kilidi)

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Seçilen kitap nüshası bulunamadı.';
    END IF;
    IF v_kopya_durumu <> 'Rafta' THEN
        RAISE EXCEPTION 'Seçilen nüsha şu anda rafta değil (Durum: %).', v_kopya_durumu;
    END IF;

    -- Rezervasyon sırası: raftaki nüshalar, teslim alma süresi başlamış üyelere ayrılmıştır
    PERFORM fn_rezervasyon_sira_guncelle(p_kitap_id);

    SELECT COUNT(*) FILTER (WHERE uye_id <> p_uye_id), COALESCE(BOOL_OR(uye_id = p_uye_id), FALSE)
    INTO v_ayrilan, v_kendisine_ayrildi
    FROM rezervasyonlar
    WHERE kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede' AND gecerlilik_bitis_tarihi IS NOT NULL;

    SELECT mevcut_adet INTO v_rafta FROM kitaplar WHERE kitap_id = p_kitap_id;
    IF NOT v_kendisine_ayrildi AND v_ayrilan >= v_rafta THEN
        RAISE EXCEPTION 'Raftaki nüshalar, bu kitabı daha önce rezerve eden % üye için ayrılmıştır.', v_ayrilan;
    END IF;

    UPDATE rezervasyonlar
    SET rezervasyon_durumu = 'Tamamlandı'
    WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede';

    INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
    VALUES (p_uye_id, p_kitap_id, p_kopya_no, p_personel_id, CURRENT_DATE, CURRENT_DATE + v_sure_gun, 'Ödünçte');
END;
$$;


-- SP 3: Kitap iade alma (Trigger nüshayı rafa koyar ve gecikme varsa cezayı otomatik oluşturur)
CREATE OR REPLACE PROCEDURE sp_kitap_iade_al(
    p_odunc_id INTEGER,
    p_teslim_alan_personel_id INTEGER,
    p_yeni_kondisyon VARCHAR(30) DEFAULT 'İyi'
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_kitap_id INTEGER;
    v_kopya_no INTEGER;
    v_durum VARCHAR(20);
BEGIN
    SELECT kitap_id, kopya_no, odunc_durumu
    INTO v_kitap_id, v_kopya_no, v_durum
    FROM odunc_islemleri
    WHERE odunc_id = p_odunc_id
    FOR UPDATE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Ödünç kaydı bulunamadı.';
    END IF;
    IF v_durum = 'İade Edildi' THEN
        RAISE EXCEPTION 'Bu kitap zaten iade alınmış.';
    END IF;

    UPDATE odunc_islemleri
    SET teslim_alan_personel_id = p_teslim_alan_personel_id,
        gercek_iade_tarihi = CURRENT_DATE,
        odunc_durumu = 'İade Edildi'
    WHERE odunc_id = p_odunc_id;

    UPDATE kitap_kopyalari
    SET kondisyon_durumu = p_yeni_kondisyon
    WHERE kitap_id = v_kitap_id AND kopya_no = v_kopya_no;
END;
$$;


-- SP 4: Gecikme cezası tahsilatı (tahsilatı yapan görevli kayıt altına alınır)
CREATE OR REPLACE PROCEDURE sp_ceza_tahsil_et(
    p_ceza_id INTEGER,
    p_personel_id INTEGER
)
LANGUAGE plpgsql
AS $$
BEGIN
    UPDATE cezalar
    SET odeme_durumu = TRUE,
        odeme_tarihi = CURRENT_TIMESTAMP,
        tahsil_eden_personel_id = p_personel_id
    WHERE ceza_id = p_ceza_id AND odeme_durumu = FALSE;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Tahsil edilecek ödenmemiş bir ceza bulunamadı.';
    END IF;
END;
$$;


-- SP 5: Kıdeme göre yıllık maaş güncellemesi (3 yıldan az %4, 3 yıl ve üzeri %6, 6 yıl ve üzeri %8). Yalnızca aktif personel.
-- Aynı takvim yılında YALNIZCA BİR KEZ uygulanabilir.
CREATE OR REPLACE PROCEDURE sp_personel_kidem_zammi()
LANGUAGE plpgsql
AS $$
DECLARE
    v_adet INTEGER;
BEGIN
    IF EXISTS (
        SELECT 1 FROM sistem_loglari
        WHERE islem_tipi = 'KIDEM_ZAMMI'
          AND EXTRACT(YEAR FROM islem_zamani) = EXTRACT(YEAR FROM CURRENT_DATE)
    ) THEN
        RAISE EXCEPTION '% yılı kıdem zammı zaten uygulanmış. Aynı yıl içinde ikinci kez uygulanamaz.', EXTRACT(YEAR FROM CURRENT_DATE);
    END IF;

    UPDATE personeller
    SET maas = CASE
        WHEN EXTRACT(YEAR FROM AGE(CURRENT_DATE, ise_giris_tarihi)) < 3 THEN ROUND(maas * 1.04, 2)
        WHEN EXTRACT(YEAR FROM AGE(CURRENT_DATE, ise_giris_tarihi)) < 6 THEN ROUND(maas * 1.06, 2)
        ELSE ROUND(maas * 1.08, 2)
    END
    WHERE kullanici_id IN (SELECT kullanici_id FROM kullanicilar WHERE aktif_mi);
    GET DIAGNOSTICS v_adet = ROW_COUNT;

    INSERT INTO sistem_loglari (kullanici_id, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama)
    VALUES (fn_aktif_kullanici(), 'KIDEM_ZAMMI', 'personeller', 0,
            EXTRACT(YEAR FROM CURRENT_DATE) || ' yılı kıdem zammı uygulandı (' || v_adet || ' personel).');
END;
$$;


-- SP 6: Günlük bakım — süresi geçen ödünçleri 'Gecikmiş' yapar; kendisine ayrılan kitabı 7 gün içinde almayan üyenin
-- rezervasyonunu 'Süresi Doldu' yapar (sıra trigger ile sonraki üyeye geçer). Sırada bekleyen talepler süre aşımına uğramaz.
-- Uygulama her açılışta çağırır (gerçek sistemde pg_cron ile her gece çalıştırılabilir).
CREATE OR REPLACE PROCEDURE sp_gunluk_durum_guncelle()
LANGUAGE plpgsql
AS $$
DECLARE
    v_kitap_id INTEGER;
BEGIN
    UPDATE odunc_islemleri
    SET odunc_durumu = 'Gecikmiş'
    WHERE odunc_durumu = 'Ödünçte' AND son_iade_tarihi < CURRENT_DATE;

    -- Dün uygun olan bir üye bugün gecikmeye düşmüş olabilir: tüm sıralar yeniden hesaplanır
    FOR v_kitap_id IN SELECT DISTINCT kitap_id FROM rezervasyonlar WHERE rezervasyon_durumu = 'Beklemede' LOOP
        PERFORM fn_rezervasyon_sira_guncelle(v_kitap_id);
    END LOOP;

    UPDATE rezervasyonlar
    SET rezervasyon_durumu = 'Süresi Doldu'
    WHERE rezervasyon_durumu = 'Beklemede' AND gecerlilik_bitis_tarihi < CURRENT_DATE;
END;
$$;


-- SP 7: Ödünç süresi uzatma (üye kendisi yapar; yalnızca 1 kez, gecikmemişse ve kitabı bekleyen yoksa)
CREATE OR REPLACE PROCEDURE sp_odunc_sure_uzat(
    p_odunc_id INTEGER,
    p_uye_id INTEGER
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_kayit odunc_islemleri%ROWTYPE;
    v_sure_gun SMALLINT;
    v_borc NUMERIC(8, 2);
BEGIN
    SELECT * INTO v_kayit FROM odunc_islemleri WHERE odunc_id = p_odunc_id FOR UPDATE;
    IF NOT FOUND OR v_kayit.uye_id <> p_uye_id THEN
        RAISE EXCEPTION 'Size ait böyle bir ödünç kaydı bulunamadı.';
    END IF;
    IF v_kayit.odunc_durumu = 'İade Edildi' THEN
        RAISE EXCEPTION 'İade edilmiş bir kitabın süresi uzatılamaz.';
    END IF;
    IF v_kayit.odunc_durumu = 'Gecikmiş' OR v_kayit.son_iade_tarihi < CURRENT_DATE THEN
        RAISE EXCEPTION 'İade tarihi geçmiş kitapların süresi uzatılamaz. Lütfen kitabı kütüphaneye iade edin.';
    END IF;
    IF v_kayit.uzatma_sayisi >= 1 THEN
        RAISE EXCEPTION 'Bu ödünç işleminin süresi daha önce uzatılmış. Bir ödünç yalnızca bir kez uzatılabilir.';
    END IF;
    IF EXISTS (SELECT 1 FROM rezervasyonlar WHERE kitap_id = v_kayit.kitap_id AND rezervasyon_durumu = 'Beklemede') THEN
        RAISE EXCEPTION 'Bu kitabı sırada bekleyen başka üyeler olduğu için süre uzatılamaz.';
    END IF;

    SELECT t.odunc_suresi_gun, u.toplam_ceza_borcu INTO v_sure_gun, v_borc
    FROM uyeler u JOIN uyelik_tipleri t ON t.uyelik_tipi = u.uyelik_tipi
    WHERE u.uye_id = p_uye_id;
    IF v_borc > 0 THEN
        RAISE EXCEPTION 'Ödenmemiş ceza borcunuz olduğu için süre uzatılamaz.';
    END IF;

    UPDATE odunc_islemleri
    SET son_iade_tarihi = son_iade_tarihi + v_sure_gun,
        uzatma_sayisi = uzatma_sayisi + 1
    WHERE odunc_id = p_odunc_id;
END;
$$;


-- SP 8: Rezervasyon (bekleme sırası) oluşturma
CREATE OR REPLACE PROCEDURE sp_rezervasyon_olustur(
    p_uye_id INTEGER,
    p_kitap_id INTEGER
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_hesap_aktif BOOLEAN;
    v_borc NUMERIC(8, 2);
    v_toplam INTEGER;
    v_rafta INTEGER;
    v_ayrilan INTEGER;
    v_bekleyen INTEGER;
BEGIN
    SELECT k.aktif_mi, u.toplam_ceza_borcu INTO v_hesap_aktif, v_borc
    FROM uyeler u JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
    WHERE u.uye_id = p_uye_id
    FOR UPDATE OF u; -- Eşzamanlı iki talep "en fazla 3 rezervasyon" sınırını aşamasın
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Üye kaydı bulunamadı.';
    END IF;
    IF NOT v_hesap_aktif THEN
        RAISE EXCEPTION 'Pasif hesaplar rezervasyon yapamaz.';
    END IF;
    IF v_borc > 0 THEN
        RAISE EXCEPTION 'Ödenmemiş ceza borcu bulunan üyeler rezervasyon yapamaz.';
    END IF;

    SELECT toplam_adet, mevcut_adet INTO v_toplam, v_rafta FROM kitaplar WHERE kitap_id = p_kitap_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Kitap bulunamadı.';
    END IF;
    IF v_toplam = 0 THEN
        RAISE EXCEPTION 'Bu kitabın kütüphanede kullanılabilir nüshası yok.';
    END IF;
    -- Raftaki nüshaların tamamı sıradaki üyelere ayrılmışsa yeni üye de sıraya girebilir
    SELECT COUNT(*) INTO v_ayrilan
    FROM rezervasyonlar
    WHERE kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede' AND gecerlilik_bitis_tarihi IS NOT NULL;
    IF v_rafta > v_ayrilan THEN
        RAISE EXCEPTION 'Bu kitabın rafta % nüshası mevcut; rezervasyona gerek yok, kütüphaneden doğrudan ödünç alabilirsiniz.', v_rafta - v_ayrilan;
    END IF;
    IF EXISTS (SELECT 1 FROM odunc_islemleri WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND odunc_durumu <> 'İade Edildi') THEN
        RAISE EXCEPTION 'Bu kitap zaten sizde ödünç olarak bulunuyor.';
    END IF;
    IF EXISTS (SELECT 1 FROM rezervasyonlar WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede') THEN
        RAISE EXCEPTION 'Bu kitap için zaten bekleyen bir rezervasyonunuz var.';
    END IF;

    SELECT COUNT(*) INTO v_bekleyen FROM rezervasyonlar WHERE uye_id = p_uye_id AND rezervasyon_durumu = 'Beklemede';
    IF v_bekleyen >= 3 THEN
        RAISE EXCEPTION 'Aynı anda en fazla 3 bekleyen rezervasyonunuz olabilir.';
    END IF;

    -- Teslim alma süresi, kitap üyeye ayrıldığında trigger ile başlar (gecerlilik_bitis_tarihi şimdilik NULL)
    INSERT INTO rezervasyonlar (uye_id, kitap_id, rezervasyon_durumu)
    VALUES (p_uye_id, p_kitap_id, 'Beklemede');
END;
$$;


-- SP 9: Rezervasyon iptali (p_uye_id verilirse yalnızca kendi rezervasyonunu iptal edebilir)
CREATE OR REPLACE PROCEDURE sp_rezervasyon_iptal(
    p_rezervasyon_id INTEGER,
    p_uye_id INTEGER DEFAULT NULL
)
LANGUAGE plpgsql
AS $$
BEGIN
    UPDATE rezervasyonlar
    SET rezervasyon_durumu = 'İptal Edildi'
    WHERE rezervasyon_id = p_rezervasyon_id
      AND rezervasyon_durumu = 'Beklemede'
      AND (p_uye_id IS NULL OR uye_id = p_uye_id);

    IF NOT FOUND THEN
        RAISE EXCEPTION 'İptal edilebilecek (bekleyen) bir rezervasyon bulunamadı.';
    END IF;
END;
$$;


-- SP 10: Yorum engeli (yalnızca personel). p_gun NULL => KALICI engel, aksi halde 1-365 günlük GEÇİCİ engel.
-- Üyenin açık bir engeli varsa (ör. geçici engeli kalıcıya çevirmek) yeni engel onun yerine geçer; eski kayıt kapatılır.
CREATE OR REPLACE PROCEDURE sp_yorum_engelle(
    p_uye_id INTEGER,
    p_personel_id INTEGER,
    p_sebep VARCHAR,
    p_gun INTEGER DEFAULT NULL
)
LANGUAGE plpgsql
AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM personeller WHERE personel_id = p_personel_id) THEN
        RAISE EXCEPTION 'Yorum engelini yalnızca kütüphane personeli uygulayabilir.';
    END IF;
    IF NOT EXISTS (SELECT 1 FROM uyeler WHERE uye_id = p_uye_id) THEN
        RAISE EXCEPTION 'Engellenecek üye bulunamadı.';
    END IF;
    IF p_gun IS NOT NULL AND (p_gun < 1 OR p_gun > 365) THEN
        RAISE EXCEPTION 'Geçici engel süresi 1 ile 365 gün arasında olmalıdır.';
    END IF;
    IF length(trim(COALESCE(p_sebep, ''))) < 5 THEN
        RAISE EXCEPTION 'Engel sebebi en az 5 karakter olmalıdır.';
    END IF;

    -- Açık kaydı kapat: süresi dolmuşsa bitiş tarihinde, hâlâ geçerliyse şimdi (bu personel tarafından)
    UPDATE yorum_engelleri
    SET kaldirilma_tarihi = LEAST(CURRENT_TIMESTAMP, COALESCE(bitis_tarihi, CURRENT_TIMESTAMP)),
        kaldiran_personel_id = CASE WHEN bitis_tarihi IS NULL OR bitis_tarihi > CURRENT_TIMESTAMP THEN p_personel_id END
    WHERE uye_id = p_uye_id AND kaldirilma_tarihi IS NULL;

    INSERT INTO yorum_engelleri (uye_id, engelleyen_personel_id, engel_turu, sebep, bitis_tarihi)
    VALUES (p_uye_id, p_personel_id,
            CASE WHEN p_gun IS NULL THEN 'Kalıcı' ELSE 'Geçici' END,
            trim(p_sebep),
            CASE WHEN p_gun IS NULL THEN NULL ELSE CURRENT_TIMESTAMP + make_interval(days => p_gun) END);
END;
$$;


-- SP 11: Yorum engelini kaldırma (yalnızca personel). Kayıt silinmez; kaldırılma tarihi ve kaldıran personel yazılır.
CREATE OR REPLACE PROCEDURE sp_yorum_engel_kaldir(
    p_uye_id INTEGER,
    p_personel_id INTEGER
)
LANGUAGE plpgsql
AS $$
BEGIN
    IF NOT EXISTS (SELECT 1 FROM personeller WHERE personel_id = p_personel_id) THEN
        RAISE EXCEPTION 'Yorum engelini yalnızca kütüphane personeli kaldırabilir.';
    END IF;

    UPDATE yorum_engelleri
    SET kaldirilma_tarihi = CURRENT_TIMESTAMP,
        kaldiran_personel_id = p_personel_id
    WHERE uye_id = p_uye_id
      AND kaldirilma_tarihi IS NULL
      AND (bitis_tarihi IS NULL OR bitis_tarihi > CURRENT_TIMESTAMP);

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Bu üyenin yürürlükte olan bir yorum engeli yok.';
    END IF;
END;
$$;

-- =============================================================================
-- 5. GÖRÜNÜMLER (VIEW)
-- =============================================================================

-- Kitapların ortalama puanı ve yorum sayısı
CREATE OR REPLACE VIEW vw_kitap_puanlari AS
SELECT k.kitap_id, k.kitap_adi,
       COUNT(y.yorum_id) AS yorum_sayisi,
       ROUND(AVG(y.puan)::NUMERIC, 2) AS ortalama_puan
FROM kitaplar k
LEFT JOIN kitap_yorumlari y ON y.kitap_id = k.kitap_id
GROUP BY k.kitap_id, k.kitap_adi;

-- Üye bazlı özet (aktif ödünç, limit, borç)
CREATE OR REPLACE VIEW vw_uye_ozet AS
SELECT u.uye_id, u.uyelik_no, k.ad || ' ' || k.soyad AS ad_soyad, u.uyelik_tipi,
       u.aktif_odunc_sayisi, t.max_odunc, u.toplam_ceza_borcu, k.aktif_mi
FROM uyeler u
JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
JOIN uyelik_tipleri t ON t.uyelik_tipi = u.uyelik_tipi;

-- -----------------------------------------------------------------------------
-- RAPOR GÖRÜNÜMLERİ (uygulamadaki "Raporlar ve Kayıtlar" sayfası bu görünümleri sorgular)
-- -----------------------------------------------------------------------------

-- Rapor 1: Geciken ödünçler ve ödenmemiş cezalar (5 tablo JOIN; iade edilmeyenlerde ceza tahminidir)
CREATE OR REPLACE VIEW vw_rapor_geciken_ve_cezali AS
SELECT o.odunc_id, k.ad || ' ' || k.soyad AS uye, k.telefon, kt.kitap_adi, o.son_iade_tarihi,
       COALESCE(c.gecikme_gun_sayisi, CURRENT_DATE - o.son_iade_tarihi) AS gecikme_gun,
       COALESCE(c.toplam_ceza_tutari, (CURRENT_DATE - o.son_iade_tarihi) * 5.00) AS ceza_tutari,
       (c.ceza_id IS NULL) AS tahmini_mi
FROM odunc_islemleri o
JOIN uyeler u ON u.uye_id = o.uye_id
JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
JOIN kitaplar kt ON kt.kitap_id = o.kitap_id
LEFT JOIN cezalar c ON c.odunc_id = o.odunc_id
WHERE (o.odunc_durumu <> 'İade Edildi' AND o.son_iade_tarihi < CURRENT_DATE)
   OR c.odeme_durumu = FALSE;

-- Rapor 2: Kitap - yazar eşleşmeleri (M:N ilişkinin çözümü)
CREATE OR REPLACE VIEW vw_rapor_kitap_yazar AS
SELECT kt.kitap_id, kt.isbn, kt.kitap_adi, y.yazar_ad || ' ' || y.yazar_soyad AS yazar, y.ulke,
       ky.yazar_sirasi, ky.katki_rolu
FROM kitap_yazarlari ky
JOIN kitaplar kt ON kt.kitap_id = ky.kitap_id
JOIN yazarlar y ON y.yazar_id = ky.yazar_id;

-- Rapor 3: Şube envanteri (GROUP BY ile özetlenmiş alt sorgular)
CREATE OR REPLACE VIEW vw_rapor_sube_envanter AS
SELECT s.sube_id, s.sube_adi, s.sehir || ' / ' || s.ilce AS konum,
       COALESCE(kt.kitap_sayisi, 0) AS kitap_sayisi,
       s.toplam_kitap_sayisi AS toplam_nusha,
       COALESCE(kt.raftaki, 0) AS raftaki_nusha,
       COALESCE(p.personel_sayisi, 0) AS aktif_personel
FROM kutuphane_subeleri s
LEFT JOIN (SELECT sube_id, COUNT(*) AS kitap_sayisi, SUM(mevcut_adet) AS raftaki
           FROM kitaplar GROUP BY sube_id) kt ON kt.sube_id = s.sube_id
LEFT JOIN (SELECT pr.sube_id, COUNT(*) AS personel_sayisi
           FROM personeller pr JOIN kullanicilar k ON k.kullanici_id = pr.kullanici_id
           WHERE k.aktif_mi GROUP BY pr.sube_id) p ON p.sube_id = s.sube_id;

-- Rapor 4: Personel ve yöneticileri (özyinelemeli ilişki: personeller tablosu kendisiyle JOIN edilir)
CREATE OR REPLACE VIEW vw_rapor_personel AS
SELECT p.personel_id, p.sicil_no, k.ad || ' ' || k.soyad AS ad_soyad, p.unvan, s.sube_adi,
       yk.ad || ' ' || yk.soyad AS yonetici, p.maas, p.ise_giris_tarihi,
       EXTRACT(YEAR FROM AGE(CURRENT_DATE, p.ise_giris_tarihi))::INTEGER AS hizmet_yili, k.aktif_mi
FROM personeller p
JOIN kullanicilar k ON k.kullanici_id = p.kullanici_id
JOIN kutuphane_subeleri s ON s.sube_id = p.sube_id
LEFT JOIN personeller y ON y.personel_id = p.yonetici_id
LEFT JOIN kullanicilar yk ON yk.kullanici_id = y.kullanici_id;

-- Rapor 5: Kategori hiyerarşisi (özyinelemeli ilişki)
CREATE OR REPLACE VIEW vw_rapor_kategori AS
SELECT kt.kategori_id, ust.kategori_adi AS ust_kategori, kt.kategori_adi, kt.raf_kodu, kt.aciklama
FROM kategoriler kt
LEFT JOIN kategoriler ust ON ust.kategori_id = kt.ust_kategori_id;

-- Rapor 6: En çok ödünç alınan ve en beğenilen kitaplar (vw_kitap_puanlari ile birlikte)
CREATE OR REPLACE VIEW vw_rapor_populer_kitap AS
SELECT v.kitap_id, v.kitap_adi,
       COALESCE(o.toplam, 0) AS toplam_odunc, COALESCE(o.aktif, 0) AS aktif_odunc,
       COALESCE(r.bekleyen, 0) AS bekleyen_rezervasyon, v.ortalama_puan, v.yorum_sayisi
FROM vw_kitap_puanlari v
LEFT JOIN (SELECT kitap_id, COUNT(*) AS toplam, COUNT(*) FILTER (WHERE odunc_durumu <> 'İade Edildi') AS aktif
           FROM odunc_islemleri GROUP BY kitap_id) o ON o.kitap_id = v.kitap_id
LEFT JOIN (SELECT kitap_id, COUNT(*) AS bekleyen
           FROM rezervasyonlar WHERE rezervasyon_durumu = 'Beklemede' GROUP BY kitap_id) r ON r.kitap_id = v.kitap_id;

-- =============================================================================
-- 6. BAŞLANGIÇ VERİLERİ (SEED DATA)
-- =============================================================================

-- 1) Roller
INSERT INTO roller (rol_adi, yetki_seviyesi, aciklama) VALUES
('Yönetici', 10, 'Sistem, personel ve şubeler üzerinde tam yetkili yönetici'),
('Personel', 5, 'Kitap, üye, ödünç/iade, rezervasyon ve ceza işlemlerini yürüten kütüphane görevlisi'),
('Üye', 1, 'Katalog arama, rezervasyon, süre uzatma, kendi ödünç/ceza geçmişini görme ve yorum yazma yetkili okuyucu');

-- 2) Üyelik tipleri (ödünç kuralları)
INSERT INTO uyelik_tipleri (uyelik_tipi, max_odunc, odunc_suresi_gun, aciklama) VALUES
('Standart', 3, 14, 'Genel okuyucu üyeliği'),
('Öğrenci', 5, 21, 'Öğrenci belgesi ile doğrulanan üyelik'),
('Akademisyen', 10, 30, 'Akademik personel üyeliği'),
('VIP', 7, 30, 'Bağışçı / onur üyeliği');

-- 3) Kullanıcılar (Tüm demo hesapların şifresi: 123456 — veritabanında SHA-256 özeti saklanır)
INSERT INTO kullanicilar (rol_id, kullanici_adi, sifre_hash, ad, soyad, tc_kimlik_no, eposta, telefon, kayit_tarihi, aktif_mi) VALUES
(1, 'admin',     fn_sifre_hash('admin', '123456'),     'Kemal',  'Öztürk', '10293847561', 'kemal.ozturk@kutuphane.edu.tr',    '05321112233', CURRENT_TIMESTAMP - INTERVAL '24 months', TRUE),
(2, 'personel1', fn_sifre_hash('personel1', '123456'), 'Zeynep', 'Kaya',   '21394857612', 'zeynep.kaya@kutuphane.edu.tr',     '05332223344', CURRENT_TIMESTAMP - INTERVAL '18 months', TRUE),
(2, 'personel2', fn_sifre_hash('personel2', '123456'), 'Murat',  'Çelik',  '32495867123', 'murat.celik@kutuphane.edu.tr',     '05443334455', CURRENT_TIMESTAMP - INTERVAL '10 months', TRUE),
(3, 'uye1',      fn_sifre_hash('uye1', '123456'),      'Ahmet',  'Yılmaz', '43596871234', 'ahmet.yilmaz@ogrenci.gazi.edu.tr', '05054445566', CURRENT_TIMESTAMP - INTERVAL '6 months', TRUE),
(3, 'uye2',      fn_sifre_hash('uye2', '123456'),      'Elif',   'Demir',  '54697812345', 'elif.demir@ogrenci.gazi.edu.tr',   '05065556677', CURRENT_TIMESTAMP - INTERVAL '5 months', TRUE),
(3, 'uye3',      fn_sifre_hash('uye3', '123456'),      'Burak',  'Şahin',  '65798123456', 'burak.sahin@gazi.edu.tr',          '05356667788', CURRENT_TIMESTAMP - INTERVAL '4 months', TRUE),
(3, 'uye4',      fn_sifre_hash('uye4', '123456'),      'Selin',  'Aydın',  '76891234567', 'selin.aydin@ogrenci.gazi.edu.tr',  '05427778899', CURRENT_TIMESTAMP - INTERVAL '2 months', TRUE);

-- 4) Kütüphane Şubeleri
INSERT INTO kutuphane_subeleri (sube_adi, sehir, ilce, acik_adres, telefon) VALUES
('Gazi Merkez Kütüphanesi', 'Ankara', 'Yenimahalle', 'Emniyet Mah. Bandırma Cad. No:6/1 Yenimahalle/Ankara', '03122022000'),
('Teknoloji Fakültesi Şubesi', 'Ankara', 'Yenimahalle', 'Teknoloji Fakültesi B Blok Giriş Kat Beşevler/Ankara', '03122028500'),
('Çankaya Araştırma Kütüphanesi', 'Ankara', 'Çankaya', 'Atatürk Bulvarı No:142 Kızılay/Ankara', '03124181020');

-- 5) Üyeler
INSERT INTO uyeler (kullanici_id, uyelik_no, dogum_tarihi, adres_il, adres_ilce, adres_detay, uyelik_tipi) VALUES
(4, 'UYE-2026-001', '2003-04-15', 'Ankara', 'Yenimahalle', 'Beşevler Mah. Dögol Cad. No:18/4', 'Öğrenci'),
(5, 'UYE-2026-002', '2004-08-22', 'Ankara', 'Çankaya', 'Bahçelievler 7. Cad. No:45/9', 'Öğrenci'),
(6, 'UYE-2026-003', '1988-11-03', 'Ankara', 'Gölbaşı', 'İncek Mah. Akademi Sok. No:12', 'Akademisyen'),
(7, 'UYE-2026-004', '2002-01-29', 'Ankara', 'Keçiören', 'Etlik Cad. No:92/11', 'Standart');

-- 6) Personeller (personel_id=1 müdür, 2 ve 3 ona bağlı)
INSERT INTO personeller (kullanici_id, sube_id, yonetici_id, sicil_no, unvan, maas, ise_giris_tarihi) VALUES
(1, 1, NULL, 'PER-1001', 'Kütüphane Müdürü', 62500.00, '2017-02-15'),
(2, 1, 1, 'PER-1002', 'Kıdemli Kütüphaneci', 44000.00, '2021-09-01'),
(3, 2, 1, 'PER-1003', 'Kütüphane Memuru', 38500.00, '2024-03-10');

-- 7) Kategoriler
INSERT INTO kategoriler (ust_kategori_id, kategori_adi, raf_kodu, aciklama) VALUES
(NULL, 'Bilgisayar ve Bilişim Bilimleri', 'RAF-A1', 'Yazılım, donanım, veritabanı ve yapay zeka eserleri'),
(1, 'Veritabanı Yönetim Sistemleri', 'RAF-A1-01', 'SQL, PostgreSQL, Oracle, İlişkisel Veritabanı Tasarımı'),
(1, 'Yazılım Mühendisliği ve Algoritmalar', 'RAF-A1-02', 'Veri yapıları, algoritmalar ve nesne yönelimli programlama'),
(NULL, 'Türk ve Dünya Edebiyatı', 'RAF-B1', 'Roman, öykü, şiir ve edebi inceleme eserleri'),
(NULL, 'Bilim Tarihi ve Felsefe', 'RAF-C1', 'Bilim tarihi, mantık ve felsefi eserler');

-- 8) Yayınevleri
INSERT INTO yayinevleri (yayinevi_adi, iletisim_tel, eposta, merkez_sehir, web_sitesi) VALUES
('Palme Yayıncılık', '03124333757', 'bilgi@palmeyayinevi.com', 'Ankara', 'www.palmeyayinevi.com'),
('Papatya Bilim Yayınevi', '02125275253', 'iletisim@papatyabilim.com.tr', 'İstanbul', 'www.papatyabilim.com.tr'),
('İş Bankası Kültür Yayınları', '02122523991', 'info@iskultur.com.tr', 'İstanbul', 'www.iskultur.com.tr'),
('TÜBİTAK Popüler Bilim Yayınları', '03124685300', 'kitap@tubitak.gov.tr', 'Ankara', 'yayinlar.tubitak.gov.tr');

-- 9) Yazarlar
INSERT INTO yazarlar (yazar_ad, yazar_soyad, ulke, dogum_yili, biyografi) VALUES
('Ramez', 'Elmasri', 'ABD', 1950, 'Veritabanı sistemleri alanında dünyaca ünlü akademisyen ve yazar.'),
('Shamkant', 'Navathe', 'ABD', 1948, 'Georgia Tech Bilgisayar Bilimleri profesörü, veritabanı uzmanı.'),
('Thomas', 'Connolly', 'İskoçya', 1957, 'Database Systems: A Practical Approach to Design kitabının başyazarı.'),
('Yaşar', 'Kemal', 'Türkiye', 1923, 'Türk edebiyatının en önemli roman ve öykü yazarlarından biri.'),
('Sabahattin', 'Ali', 'Türkiye', 1907, 'Kürk Mantolu Madonna ve Kuyucaklı Yusuf eserlerinin yazarı.'),
('Cahit', 'Arf', 'Türkiye', 1910, 'Arf değişmezi ve Hasse-Arf teoremi ile tanınan dünyaca ünlü Türk matematikçi.');

-- 10) Kitaplar
INSERT INTO kitaplar (isbn, kitap_adi, kategori_id, yayinevi_id, sube_id, basim_yili, sayfa_sayisi, dil) VALUES
('978-605-355-412-1', 'Veritabanı Sistemlerinin Temelleri (Fundamentals of Database Systems)', 2, 1, 1, 2021, 1180, 'Türkçe'),
('978-605-420-819-4', 'Veritabanı Sistemleri: Tasarım, Uygulama ve Yönetim', 2, 2, 1, 2022, 960, 'Türkçe'),
('978-605-420-905-4', 'Algoritmalar ve Veri Yapıları: C# ve Java Uygulamalı', 3, 2, 2, 2023, 540, 'Türkçe'),
('978-975-080-714-5', 'İnce Memed 1', 4, 3, 1, 2020, 436, 'Türkçe'),
('978-975-363-802-9', 'Kürk Mantolu Madonna', 4, 3, 2, 2022, 160, 'Türkçe'),
('978-975-403-411-0', 'Matematik ve Bilim Üzerine Denemeler', 5, 4, 3, 2019, 248, 'Türkçe');

-- 11) Kitap - Yazar eşleşmeleri (M:N)
INSERT INTO kitap_yazarlari (kitap_id, yazar_id, yazar_sirasi, katki_rolu) VALUES
(1, 1, 1, 'Baş Yazar'),
(1, 2, 2, 'Ortak Yazar'),
(2, 3, 1, 'Baş Yazar'),
(3, 2, 1, 'Baş Yazar'),
(4, 4, 1, 'Ana Yazar'),
(5, 5, 1, 'Ana Yazar'),
(6, 6, 1, 'Ana Yazar');

-- 12) Kitap Nüshaları (Trigger stokları otomatik günceller)
INSERT INTO kitap_kopyalari (kitap_id, kopya_no, barkod_no, kondisyon_durumu, kopya_durumu, raf_konumu) VALUES
(1, 1, 'BRK-2026-0001', 'Yeni', 'Rafta', 'RAF-A1-01 / Sıra 1'),
(1, 2, 'BRK-2026-0002', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 1'),
(1, 3, 'BRK-2026-0003', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 2'),
(2, 1, 'BRK-2026-0004', 'Yeni', 'Rafta', 'RAF-A1-01 / Sıra 3'),
(2, 2, 'BRK-2026-0005', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 3'),
(3, 1, 'BRK-2026-0006', 'Yeni', 'Rafta', 'RAF-A1-02 / Sıra 1'),
(3, 2, 'BRK-2026-0007', 'İyi', 'Rafta', 'RAF-A1-02 / Sıra 2'),
(4, 1, 'BRK-2026-0008', 'İyi', 'Rafta', 'RAF-B1 / Sıra 4'),
(4, 2, 'BRK-2026-0009', 'Orta', 'Rafta', 'RAF-B1 / Sıra 4'),
(5, 1, 'BRK-2026-0010', 'Yeni', 'Rafta', 'RAF-B1 / Sıra 7'),
(6, 1, 'BRK-2026-0011', 'Yeni', 'Rafta', 'RAF-C1 / Sıra 2');

-- 13) Ödünç işlemleri (Trigger'lar nüsha durumunu, üye sayaçlarını ve cezaları otomatik günceller)
-- Örnek 1: Devam eden ödünç (Ahmet Yılmaz)
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (1, 1, 1, 2, CURRENT_DATE - 5, CURRENT_DATE + 16, 'Ödünçte');

-- Örnek 2: Zamanında iade edilmiş ödünç (Elif Demir)
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (2, 2, 1, 2, CURRENT_DATE - 27, CURRENT_DATE - 6, 'Ödünçte');
UPDATE odunc_islemleri
SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 8, odunc_durumu = 'İade Edildi'
WHERE odunc_id = 2;

-- Örnek 3: 6 gün gecikmeli iade (Burak Şahin) -> Trigger otomatik 30 TL ceza oluşturur
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (3, 4, 1, 2, CURRENT_DATE - 41, CURRENT_DATE - 11, 'Ödünçte');
UPDATE odunc_islemleri
SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 5, odunc_durumu = 'İade Edildi'
WHERE odunc_id = 3;

-- Örnek 4: Teslim tarihi geçmiş, henüz iade edilmemiş (Selin Aydın)
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (4, 5, 1, 3, CURRENT_DATE - 18, CURRENT_DATE - 4, 'Gecikmiş');

-- Örnek 5: Geçmişte okunup zamanında iade edilmiş (Ahmet Yılmaz - yorum yazabilmesi için)
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (1, 3, 1, 3, CURRENT_DATE - 40, CURRENT_DATE - 19, 'Ödünçte');
UPDATE odunc_islemleri
SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 22, odunc_durumu = 'İade Edildi'
WHERE odunc_id = 5;

-- 14) Rezervasyonlar (Kürk Mantolu Madonna'nın tek nüshası ödünçte -> 2 kişilik bekleme sırası; Burak Şahin talebini iptal etti)
INSERT INTO rezervasyonlar (uye_id, kitap_id, talep_tarihi, gecerlilik_bitis_tarihi, rezervasyon_durumu) VALUES
(2, 5, CURRENT_TIMESTAMP - INTERVAL '2 days', NULL, 'Beklemede'),
(1, 5, CURRENT_TIMESTAMP - INTERVAL '1 day', NULL, 'Beklemede'),
(3, 5, CURRENT_TIMESTAMP - INTERVAL '10 days', NULL, 'İptal Edildi');

-- 15) Kitap yorumları (her biri, yorumu yazan üyenin ödünç geçmişindeki bir kitaba aittir)
INSERT INTO kitap_yorumlari (kitap_id, uye_id, puan, yorum_metni, yorum_tarihi) VALUES
(1, 1, 5, 'Veritabanı dersi ve ER modelleme için okuduğum en kapsamlı başucu kitabı. Normalizasyon örnekleri çok anlaşılır.', CURRENT_TIMESTAMP - INTERVAL '4 days'),
(2, 2, 5, 'SQL, Trigger ve Stored Procedure konularını adım adım vaka çalışmalarıyla anlatıyor. Kesinlikle tavsiye ederim.', CURRENT_TIMESTAMP - INTERVAL '8 days'),
(4, 3, 5, 'Yaşar Kemal''in betimlemeleri ve Çukurova atmosferi olağanüstü. Bir solukta okunuyor.', CURRENT_TIMESTAMP - INTERVAL '5 days'),
(5, 4, 4, 'Karakter analizleri çok derin ve etkileyici, kısa sürede bitirilebilecek harika bir klasik eser.', CURRENT_TIMESTAMP - INTERVAL '3 days'),
(3, 1, 4, 'C# ile veri yapıları ve algoritma mantığını pekiştirmek isteyenler için kod örnekleri oldukça faydalı.', CURRENT_TIMESTAMP - INTERVAL '20 days');

-- 16) Yorum oyları (Trigger beğeni/beğenmeme sayaçlarını otomatik hesaplar; kimse kendi yorumuna oy veremez)
INSERT INTO yorum_oylari (yorum_id, uye_id, begendi_mi) VALUES
(1, 2, TRUE), (1, 3, TRUE), (1, 4, TRUE),
(2, 1, TRUE), (2, 3, TRUE),
(3, 1, TRUE), (3, 2, TRUE), (3, 4, FALSE),
(4, 1, TRUE), (4, 2, FALSE),
(5, 2, TRUE), (5, 4, TRUE);

-- >>> GENİŞLETİLMİŞ DEMO VERİLERİ (sunum için) — demo_veri_uret.py ile üretilmiştir
-- 50 ek kitap, 8 ek üye, 1 ek görevli; ödünç / iade / gecikme / ceza / rezervasyon / yorum örnekleri.
-- Tarihler CURRENT_DATE'e göre görelidir: gecikmeler ve yaklaşan iade tarihleri her kurulumda güncel kalır.

-- 17) Ek kategoriler, yayınevleri ve yazarlar
INSERT INTO kategoriler (ust_kategori_id, kategori_adi, raf_kodu, aciklama) VALUES
(1, 'Yapay Zeka ve Veri Bilimi', 'RAF-A1-03', 'Makine öğrenmesi, derin öğrenme ve veri analitiği eserleri'),
(1, 'Bilgisayar Ağları ve İşletim Sistemleri', 'RAF-A1-04', 'Ağ protokolleri, işletim sistemleri ve dağıtık sistemler'),
(4, 'Türk Romanı ve Öyküsü', 'RAF-B1-01', 'Cumhuriyet dönemi ve modern Türk edebiyatı'),
(4, 'Dünya Klasikleri', 'RAF-B1-02', 'Çeviri dünya edebiyatı klasikleri'),
(NULL, 'Tarih', 'RAF-D1', 'Türk ve dünya tarihi, medeniyet tarihi eserleri'),
(5, 'Popüler Bilim', 'RAF-C1-01', 'Fizik, astronomi ve biyoloji üzerine popüler bilim eserleri');
INSERT INTO yayinevleri (yayinevi_adi, iletisim_tel, eposta, merkez_sehir, web_sitesi) VALUES
('Yapı Kredi Yayınları', '02122931080', 'iletisim@ykykultur.com.tr', 'İstanbul', 'kitap.ykykultur.com.tr'),
('Can Yayınları', '02122529675', 'info@canyayinlari.com', 'İstanbul', 'www.canyayinlari.com'),
('İletişim Yayınları', '02125162260', 'iletisim@iletisim.com.tr', 'İstanbul', 'www.iletisim.com.tr'),
('Pearson Education', '00442070102000', 'contact@pearson.com', 'Londra', 'www.pearson.com');
INSERT INTO yazarlar (yazar_ad, yazar_soyad, ulke, dogum_yili, biyografi) VALUES
('Orhan', 'Pamuk', 'Türkiye', 1952, '2006 Nobel Edebiyat Ödülü sahibi romancı.'),
('Ahmet Hamdi', 'Tanpınar', 'Türkiye', 1901, 'Şair, romancı ve edebiyat tarihçisi.'),
('Oğuz', 'Atay', 'Türkiye', 1934, 'Türk edebiyatında postmodern romanın öncüsü.'),
('Halide Edib', 'Adıvar', 'Türkiye', 1884, 'Romancı, akademisyen ve Kurtuluş Savaşı''nın önemli isimlerinden.'),
('Reşat Nuri', 'Güntekin', 'Türkiye', 1889, 'Çalıkuşu ile tanınan romancı ve oyun yazarı.'),
('Sait Faik', 'Abasıyanık', 'Türkiye', 1906, 'Modern Türk öykücülüğünün kurucularından.'),
('Nazım', 'Hikmet', 'Türkiye', 1902, 'Serbest nazmın Türk şiirindeki en güçlü temsilcisi.'),
('Peyami', 'Safa', 'Türkiye', 1899, 'Psikolojik romanın önemli Türk temsilcilerinden.'),
('Fyodor', 'Dostoyevski', 'Rusya', 1821, 'Suç ve Ceza ile Karamazov Kardeşler''in yazarı.'),
('Lev', 'Tolstoy', 'Rusya', 1828, 'Savaş ve Barış ile Anna Karenina''nın yazarı.'),
('George', 'Orwell', 'İngiltere', 1903, '1984 ve Hayvan Çiftliği ile tanınan yazar.'),
('Victor', 'Hugo', 'Fransa', 1802, 'Fransız romantizminin önde gelen yazarı.'),
('Franz', 'Kafka', 'Çekya', 1883, 'Dönüşüm ve Dava''nın yazarı.'),
('Albert', 'Camus', 'Fransa', 1913, '1957 Nobel Edebiyat Ödülü sahibi yazar ve düşünür.'),
('Jules', 'Verne', 'Fransa', 1828, 'Bilimkurgu edebiyatının öncülerinden.'),
('Miguel de', 'Cervantes', 'İspanya', 1547, 'Don Kişot''un yazarı.'),
('Antoine de', 'Saint-Exupéry', 'Fransa', 1900, 'Küçük Prens''in yazarı ve pilot.'),
('Stefan', 'Zweig', 'Avusturya', 1881, 'Novella ve biyografi ustası.'),
('Robert C.', 'Martin', 'ABD', 1952, 'Clean Code ve Clean Architecture kitaplarının yazarı.'),
('Thomas H.', 'Cormen', 'ABD', 1956, 'Introduction to Algorithms kitabının başyazarı.'),
('Charles E.', 'Leiserson', 'ABD', 1953, 'MIT bilgisayar bilimleri profesörü.'),
('Andrew S.', 'Tanenbaum', 'Hollanda', 1944, 'Bilgisayar ağları ve işletim sistemleri kitaplarının yazarı.'),
('Stuart', 'Russell', 'İngiltere', 1962, 'UC Berkeley yapay zeka profesörü.'),
('Peter', 'Norvig', 'ABD', 1956, 'Yapay zeka araştırmacısı ve yazar.'),
('Abraham', 'Silberschatz', 'ABD', 1952, 'Veritabanı ve işletim sistemleri kitaplarının yazarı.'),
('Ian', 'Goodfellow', 'ABD', 1985, 'Üretici çekişmeli ağların (GAN) geliştiricisi.'),
('Erich', 'Gamma', 'İsviçre', 1961, 'Tasarım kalıpları kitabının yazarlarından (Gang of Four).'),
('Martin', 'Fowler', 'İngiltere', 1963, 'Yazılım mimarisi ve yeniden düzenleme uzmanı.'),
('Stephen', 'Hawking', 'İngiltere', 1942, 'Teorik fizikçi ve kozmolog.'),
('Carl', 'Sagan', 'ABD', 1934, 'Astronom ve bilim iletişimcisi.'),
('Yuval Noah', 'Harari', 'İsrail', 1976, 'Tarihçi, Sapiens kitabının yazarı.'),
('İlber', 'Ortaylı', 'Türkiye', 1947, 'Osmanlı tarihi alanında tanınan tarihçi.'),
('Halil', 'İnalcık', 'Türkiye', 1916, 'Osmanlı tarihçiliğinin öncü ismi.'),
('Jared', 'Diamond', 'ABD', 1937, 'Coğrafyacı ve tarihçi, Pulitzer ödüllü yazar.'),
('Bertrand', 'Russell', 'İngiltere', 1872, 'Filozof, mantıkçı, 1950 Nobel Edebiyat Ödülü sahibi.'),
('Thomas', 'Kuhn', 'ABD', 1922, 'Bilim tarihçisi ve felsefecisi.'),
('Albert', 'Einstein', 'Almanya', 1879, 'Görelilik kuramının kurucusu, 1921 Nobel Fizik Ödülü sahibi.'),
('Douglas', 'Hofstadter', 'ABD', 1945, 'Bilişsel bilimci, Gödel, Escher, Bach kitabının yazarı.');

-- 18) Ek kullanıcılar (şifre: 123456), görevli ve üyeler — Deniz Aksoy'un hesabı pasiftir
INSERT INTO kullanicilar (rol_id, kullanici_adi, sifre_hash, ad, soyad, tc_kimlik_no, eposta, telefon, kayit_tarihi, aktif_mi) VALUES
(2, 'personel3', fn_sifre_hash('personel3', '123456'), 'Hakan', 'Yurt', '29384756102', 'hakan.yurt@kutuphane.edu.tr', '05375556644', CURRENT_TIMESTAMP - INTERVAL '9 months', TRUE),
(3, 'uye5', fn_sifre_hash('uye5', '123456'), 'Mehmet', 'Koç', '18273645901', 'mehmet.koc@gmail.com', '05301112244', CURRENT_TIMESTAMP - INTERVAL '8 months', TRUE),
(3, 'uye6', fn_sifre_hash('uye6', '123456'), 'Zehra', 'Arslan', '28374659012', 'zehra.arslan@ogrenci.gazi.edu.tr', '05312223355', CURRENT_TIMESTAMP - INTERVAL '7 months', TRUE),
(3, 'uye7', fn_sifre_hash('uye7', '123456'), 'Can', 'Yıldız', '38475960123', 'can.yildiz@outlook.com', '05323334466', CURRENT_TIMESTAMP - INTERVAL '12 months', TRUE),
(3, 'uye8', fn_sifre_hash('uye8', '123456'), 'Ayşe', 'Kılıç', '48576071234', 'ayse.kilic@gazi.edu.tr', '05334445577', CURRENT_TIMESTAMP - INTERVAL '11 months', TRUE),
(3, 'uye9', fn_sifre_hash('uye9', '123456'), 'Emre', 'Doğan', '58677182345', 'emre.dogan@ogrenci.gazi.edu.tr', '05345556688', CURRENT_TIMESTAMP - INTERVAL '6 months', TRUE),
(3, 'uye10', fn_sifre_hash('uye10', '123456'), 'Deniz', 'Aksoy', '68778293456', 'deniz.aksoy@gmail.com', '05356667799', CURRENT_TIMESTAMP - INTERVAL '14 months', FALSE),
(3, 'uye11', fn_sifre_hash('uye11', '123456'), 'Gizem', 'Polat', '78879304567', 'gizem.polat@ogrenci.gazi.edu.tr', '05367778800', CURRENT_TIMESTAMP - INTERVAL '3 months', TRUE),
(3, 'uye12', fn_sifre_hash('uye12', '123456'), 'Oğuz', 'Şen', '88970415678', 'oguz.sen@gazi.edu.tr', '05378889911', CURRENT_TIMESTAMP - INTERVAL '10 months', TRUE);
INSERT INTO personeller (kullanici_id, sube_id, yonetici_id, sicil_no, unvan, maas, ise_giris_tarihi) VALUES
(8, 3, 1, 'PER-1004', 'Kütüphane Memuru', 37000.00, '2025-02-03');
INSERT INTO uyeler (kullanici_id, uyelik_no, dogum_tarihi, adres_il, adres_ilce, adres_detay, uyelik_tipi) VALUES
(9, 'UYE-2026-005', '1995-06-12', 'Ankara', 'Çankaya', 'Kavaklıdere Mah. Tunalı Hilmi Cad. No:61/5', 'Standart'),
(10, 'UYE-2026-006', '2005-02-17', 'Ankara', 'Yenimahalle', 'Demetevler 4. Cad. No:23/7', 'Öğrenci'),
(11, 'UYE-2026-007', '1979-09-30', 'Ankara', 'Çankaya', 'Gaziosmanpaşa Mah. Filistin Cad. No:14', 'VIP'),
(12, 'UYE-2026-008', '1984-12-05', 'Ankara', 'Etimesgut', 'Eryaman 3. Etap Mimoza Sok. No:8/12', 'Akademisyen'),
(13, 'UYE-2026-009', '2003-07-21', 'Ankara', 'Keçiören', 'Kalaba Mah. Yükseltepe Sok. No:5/3', 'Öğrenci'),
(14, 'UYE-2026-010', '1990-03-08', 'Ankara', 'Mamak', 'Abidinpaşa Mah. Tıp Fakültesi Cad. No:77/2', 'Standart'),
(15, 'UYE-2026-011', '2004-11-14', 'Ankara', 'Yenimahalle', 'Batıkent Bulvarı No:112/9', 'Öğrenci'),
(16, 'UYE-2026-012', '1976-05-25', 'Ankara', 'Çankaya', 'Ümitköy Mah. 2432. Cad. No:6', 'Akademisyen');

-- 19) 50 ek kitap ve yazar eşleşmeleri
INSERT INTO kitaplar (isbn, kitap_adi, kategori_id, yayinevi_id, sube_id, basim_yili, sayfa_sayisi, dil) VALUES
('978-605-433-007-2', 'Veritabanı Sistem Kavramları', 2, 1, 1, 2020, 1376, 'Türkçe'),
('978-605-352-008-5', 'Temiz Kod: Çevik Yazılım Ustalığı', 3, 2, 2, 2021, 464, 'Türkçe'),
('978-605-271-009-8', 'Algoritmalara Giriş', 3, 1, 2, 2022, 1312, 'Türkçe'),
('978-605-190-010-0', 'Bilgisayar Ağları', 7, 1, 2, 2021, 960, 'Türkçe'),
('978-605-109-011-5', 'Modern İşletim Sistemleri', 7, 1, 2, 2019, 1136, 'Türkçe'),
('978-605-028-012-8', 'İşletim Sistemi Kavramları', 7, 2, 1, 2020, 944, 'Türkçe'),
('978-605-947-013-1', 'Yapay Zeka: Modern Bir Yaklaşım', 6, 1, 2, 2023, 1152, 'Türkçe'),
('978-605-866-014-4', 'Derin Öğrenme', 6, 2, 2, 2022, 800, 'Türkçe'),
('978-605-785-015-7', 'Tasarım Kalıpları: Yeniden Kullanılabilir Nesne Yönelimli Yazılım', 3, 2, 2, 2018, 416, 'Türkçe'),
('978-605-704-016-9', 'Yeniden Düzenleme: Mevcut Kodun Tasarımını İyileştirmek', 3, 2, 1, 2021, 448, 'Türkçe'),
('978-605-623-017-2', 'Fundamentals of Database Systems (7th Edition)', 2, 8, 3, 2016, 1272, 'İngilizce'),
('978-605-542-018-5', 'Database Systems: A Practical Approach (6th Edition)', 2, 8, 3, 2015, 1440, 'İngilizce'),
('978-605-461-019-8', 'Artificial Intelligence: A Modern Approach (4th Edition)', 6, 8, 3, 2020, 1136, 'İngilizce'),
('978-605-380-020-0', 'Clean Architecture', 3, 8, 3, 2017, 432, 'İngilizce'),
('978-605-299-021-6', 'Saatleri Ayarlama Enstitüsü', 8, 5, 1, 2021, 382, 'Türkçe'),
('978-605-218-022-8', 'Huzur', 8, 5, 1, 2020, 448, 'Türkçe'),
('978-605-137-023-1', 'Tutunamayanlar', 8, 7, 2, 2019, 724, 'Türkçe'),
('978-605-056-024-4', 'Tehlikeli Oyunlar', 8, 7, 1, 2018, 488, 'Türkçe'),
('978-605-975-025-7', 'Sinekli Bakkal', 8, 6, 1, 2020, 416, 'Türkçe'),
('978-605-894-026-0', 'Çalıkuşu', 8, 3, 2, 2021, 544, 'Türkçe'),
('978-605-813-027-2', 'Semaver', 8, 5, 3, 2019, 112, 'Türkçe'),
('978-605-732-028-5', 'Memleketimden İnsan Manzaraları', 8, 5, 1, 2022, 576, 'Türkçe'),
('978-605-651-029-8', 'Kuyucaklı Yusuf', 8, 5, 2, 2021, 224, 'Türkçe'),
('978-605-570-030-0', 'İçimizdeki Şeytan', 8, 5, 1, 2020, 248, 'Türkçe'),
('978-605-489-031-6', 'Kar', 8, 5, 3, 2018, 432, 'Türkçe'),
('978-605-408-032-8', 'Benim Adım Kırmızı', 8, 5, 1, 2019, 472, 'Türkçe'),
('978-605-327-033-1', 'Dokuzuncu Hariciye Koğuşu', 8, 3, 2, 2020, 96, 'Türkçe'),
('978-605-246-034-4', 'Yer Demir Gök Bakır', 8, 5, 3, 2018, 400, 'Türkçe'),
('978-605-165-035-7', 'Suç ve Ceza', 9, 3, 1, 2021, 704, 'Türkçe'),
('978-605-084-036-0', 'Karamazov Kardeşler', 9, 3, 3, 2020, 1064, 'Türkçe'),
('978-605-003-037-2', 'Anna Karenina', 9, 3, 2, 2019, 912, 'Türkçe'),
('978-605-922-038-5', '1984', 9, 6, 1, 2022, 352, 'Türkçe'),
('978-605-841-039-8', 'Hayvan Çiftliği', 9, 6, 2, 2021, 152, 'Türkçe'),
('978-605-760-040-0', 'Sefiller', 9, 3, 1, 2020, 1724, 'Türkçe'),
('978-605-679-041-6', 'Dönüşüm', 9, 3, 2, 2022, 80, 'Türkçe'),
('978-605-598-042-9', 'Yabancı', 9, 6, 1, 2021, 112, 'Türkçe'),
('978-605-517-043-1', 'Denizler Altında Yirmi Bin Fersah', 9, 3, 3, 2019, 472, 'Türkçe'),
('978-605-436-044-4', 'Don Kişot', 9, 5, 3, 2017, 1096, 'Türkçe'),
('978-605-355-045-7', 'Küçük Prens', 9, 6, 1, 2023, 112, 'Türkçe'),
('978-605-274-046-0', 'Satranç', 9, 3, 2, 2022, 80, 'Türkçe'),
('978-605-193-047-3', 'Zamanın Kısa Tarihi', 11, 6, 3, 2021, 248, 'Türkçe'),
('978-605-112-048-5', 'Kozmos', 11, 4, 3, 2020, 488, 'Türkçe'),
('978-605-031-049-8', 'Sapiens: İnsan Türünün Kısa Bir Tarihi', 10, 6, 1, 2022, 412, 'Türkçe'),
('978-605-950-050-0', 'Osmanlı''yı Yeniden Keşfetmek', 10, 7, 3, 2019, 304, 'Türkçe'),
('978-605-869-051-6', 'Osmanlı İmparatorluğu Klasik Çağ (1300-1600)', 10, 5, 3, 2018, 368, 'Türkçe'),
('978-605-788-052-9', 'Tüfek, Mikrop ve Çelik', 10, 4, 2, 2020, 592, 'Türkçe'),
('978-605-707-053-1', 'Batı Felsefesi Tarihi', 5, 3, 3, 2019, 896, 'Türkçe'),
('978-605-626-054-4', 'Bilimsel Devrimlerin Yapısı', 5, 6, 1, 2021, 280, 'Türkçe'),
('978-605-545-055-7', 'Görelilik: Özel ve Genel Kuram', 11, 4, 2, 2018, 176, 'Türkçe'),
('978-605-464-056-0', 'Gödel, Escher, Bach: Bir Ebedi Gökçe Örgü', 5, 4, 3, 2017, 824, 'Türkçe');
INSERT INTO kitap_yazarlari (kitap_id, yazar_id, yazar_sirasi, katki_rolu) VALUES
(7, 31, 1, 'Ana Yazar'),
(8, 25, 1, 'Ana Yazar'),
(9, 26, 1, 'Baş Yazar'),
(9, 27, 2, 'Ortak Yazar'),
(10, 28, 1, 'Ana Yazar'),
(11, 28, 1, 'Ana Yazar'),
(12, 31, 1, 'Ana Yazar'),
(13, 29, 1, 'Baş Yazar'),
(13, 30, 2, 'Ortak Yazar'),
(14, 32, 1, 'Ana Yazar'),
(15, 33, 1, 'Ana Yazar'),
(16, 34, 1, 'Ana Yazar'),
(17, 1, 1, 'Baş Yazar'),
(17, 2, 2, 'Ortak Yazar'),
(18, 3, 1, 'Ana Yazar'),
(19, 29, 1, 'Baş Yazar'),
(19, 30, 2, 'Ortak Yazar'),
(20, 25, 1, 'Ana Yazar'),
(21, 8, 1, 'Ana Yazar'),
(22, 8, 1, 'Ana Yazar'),
(23, 9, 1, 'Ana Yazar'),
(24, 9, 1, 'Ana Yazar'),
(25, 10, 1, 'Ana Yazar'),
(26, 11, 1, 'Ana Yazar'),
(27, 12, 1, 'Ana Yazar'),
(28, 13, 1, 'Ana Yazar'),
(29, 5, 1, 'Ana Yazar'),
(30, 5, 1, 'Ana Yazar'),
(31, 7, 1, 'Ana Yazar'),
(32, 7, 1, 'Ana Yazar'),
(33, 14, 1, 'Ana Yazar'),
(34, 4, 1, 'Ana Yazar'),
(35, 15, 1, 'Ana Yazar'),
(36, 15, 1, 'Ana Yazar'),
(37, 16, 1, 'Ana Yazar'),
(38, 17, 1, 'Ana Yazar'),
(39, 17, 1, 'Ana Yazar'),
(40, 18, 1, 'Ana Yazar'),
(41, 19, 1, 'Ana Yazar'),
(42, 20, 1, 'Ana Yazar'),
(43, 21, 1, 'Ana Yazar'),
(44, 22, 1, 'Ana Yazar'),
(45, 23, 1, 'Ana Yazar'),
(46, 24, 1, 'Ana Yazar'),
(47, 35, 1, 'Ana Yazar'),
(48, 36, 1, 'Ana Yazar'),
(49, 37, 1, 'Ana Yazar'),
(50, 38, 1, 'Ana Yazar'),
(51, 39, 1, 'Ana Yazar'),
(52, 40, 1, 'Ana Yazar'),
(53, 41, 1, 'Ana Yazar'),
(54, 42, 1, 'Ana Yazar'),
(55, 43, 1, 'Ana Yazar'),
(56, 44, 1, 'Ana Yazar');

-- 20) Nüshalar: farklı kondisyonlar; bakımda ve kayıp nüshalar; 5 kitabın henüz nüshası yok (temin bekleniyor)
INSERT INTO kitap_kopyalari (kitap_id, kopya_no, barkod_no, kondisyon_durumu, kopya_durumu, raf_konumu) VALUES
(7, 1, 'BRK-2026-0012', 'Yeni', 'Rafta', 'RAF-A1-01 / Sıra 8'),
(7, 2, 'BRK-2026-0013', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 8'),
(8, 1, 'BRK-2026-0014', 'İyi', 'Rafta', 'RAF-A1-02 / Sıra 9'),
(8, 2, 'BRK-2026-0015', 'Orta', 'Rafta', 'RAF-A1-02 / Sıra 9'),
(9, 1, 'BRK-2026-0016', 'Yeni', 'Rafta', 'RAF-A1-02 / Sıra 1'),
(9, 2, 'BRK-2026-0017', 'İyi', 'Bakımda', 'RAF-A1-02 / Sıra 1'),
(9, 3, 'BRK-2026-0018', 'İyi', 'Rafta', 'RAF-A1-02 / Sıra 1'),
(10, 1, 'BRK-2026-0019', 'İyi', 'Rafta', 'RAF-A1-04 / Sıra 2'),
(10, 2, 'BRK-2026-0020', 'İyi', 'Rafta', 'RAF-A1-04 / Sıra 2'),
(11, 1, 'BRK-2026-0021', 'Yeni', 'Rafta', 'RAF-A1-04 / Sıra 3'),
(11, 2, 'BRK-2026-0022', 'Orta', 'Rafta', 'RAF-A1-04 / Sıra 3'),
(13, 1, 'BRK-2026-0023', 'Yeni', 'Rafta', 'RAF-A1-03 / Sıra 5'),
(13, 2, 'BRK-2026-0024', 'İyi', 'Rafta', 'RAF-A1-03 / Sıra 5'),
(14, 1, 'BRK-2026-0025', 'Yeni', 'Rafta', 'RAF-A1-03 / Sıra 6'),
(14, 2, 'BRK-2026-0026', 'Yeni', 'Rafta', 'RAF-A1-03 / Sıra 6'),
(15, 1, 'BRK-2026-0027', 'İyi', 'Rafta', 'RAF-A1-02 / Sıra 7'),
(16, 1, 'BRK-2026-0028', 'Orta', 'Rafta', 'RAF-A1-02 / Sıra 8'),
(16, 2, 'BRK-2026-0029', 'İyi', 'Rafta', 'RAF-A1-02 / Sıra 8'),
(17, 1, 'BRK-2026-0030', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 9'),
(17, 2, 'BRK-2026-0031', 'Orta', 'Rafta', 'RAF-A1-01 / Sıra 9'),
(18, 1, 'BRK-2026-0032', 'İyi', 'Rafta', 'RAF-A1-01 / Sıra 1'),
(19, 1, 'BRK-2026-0033', 'Yeni', 'Rafta', 'RAF-A1-03 / Sıra 2'),
(21, 1, 'BRK-2026-0034', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 4'),
(21, 2, 'BRK-2026-0035', 'Yıpranmış', 'Bakımda', 'RAF-B1-01 / Sıra 4'),
(22, 1, 'BRK-2026-0036', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 5'),
(22, 2, 'BRK-2026-0037', 'Orta', 'Rafta', 'RAF-B1-01 / Sıra 5'),
(23, 1, 'BRK-2026-0038', 'Orta', 'Rafta', 'RAF-B1-01 / Sıra 6'),
(23, 2, 'BRK-2026-0039', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 6'),
(24, 1, 'BRK-2026-0040', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 7'),
(25, 1, 'BRK-2026-0041', 'Yıpranmış', 'Rafta', 'RAF-B1-01 / Sıra 8'),
(25, 2, 'BRK-2026-0042', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 8'),
(26, 1, 'BRK-2026-0043', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 9'),
(26, 2, 'BRK-2026-0044', 'Orta', 'Kayıp', 'RAF-B1-01 / Sıra 9'),
(27, 1, 'BRK-2026-0045', 'Yeni', 'Rafta', 'RAF-B1-01 / Sıra 1'),
(29, 1, 'BRK-2026-0046', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 3'),
(29, 2, 'BRK-2026-0047', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 3'),
(30, 1, 'BRK-2026-0048', 'Orta', 'Rafta', 'RAF-B1-01 / Sıra 4'),
(30, 2, 'BRK-2026-0049', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 4'),
(31, 1, 'BRK-2026-0050', 'Yeni', 'Rafta', 'RAF-B1-01 / Sıra 5'),
(31, 2, 'BRK-2026-0051', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 5'),
(32, 1, 'BRK-2026-0052', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 6'),
(32, 2, 'BRK-2026-0053', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 6'),
(32, 3, 'BRK-2026-0054', 'Orta', 'Rafta', 'RAF-B1-01 / Sıra 6'),
(33, 1, 'BRK-2026-0055', 'Yıpranmış', 'Rafta', 'RAF-B1-01 / Sıra 7'),
(34, 1, 'BRK-2026-0056', 'İyi', 'Rafta', 'RAF-B1-01 / Sıra 8'),
(34, 2, 'BRK-2026-0057', 'Orta', 'Rafta', 'RAF-B1-01 / Sıra 8'),
(35, 1, 'BRK-2026-0058', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 9'),
(35, 2, 'BRK-2026-0059', 'Orta', 'Rafta', 'RAF-B1-02 / Sıra 9'),
(35, 3, 'BRK-2026-0060', 'Yıpranmış', 'Bakımda', 'RAF-B1-02 / Sıra 9'),
(36, 1, 'BRK-2026-0061', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 1'),
(37, 1, 'BRK-2026-0062', 'Orta', 'Rafta', 'RAF-B1-02 / Sıra 2'),
(37, 2, 'BRK-2026-0063', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 2'),
(38, 1, 'BRK-2026-0064', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 3'),
(38, 2, 'BRK-2026-0065', 'Orta', 'Rafta', 'RAF-B1-02 / Sıra 3'),
(38, 3, 'BRK-2026-0066', 'İyi', 'Kayıp', 'RAF-B1-02 / Sıra 3'),
(39, 1, 'BRK-2026-0067', 'Yeni', 'Rafta', 'RAF-B1-02 / Sıra 4'),
(39, 2, 'BRK-2026-0068', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 4'),
(40, 1, 'BRK-2026-0069', 'Yıpranmış', 'Bakımda', 'RAF-B1-02 / Sıra 5'),
(41, 1, 'BRK-2026-0070', 'Orta', 'Rafta', 'RAF-B1-02 / Sıra 6'),
(41, 2, 'BRK-2026-0071', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 6'),
(42, 1, 'BRK-2026-0072', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 7'),
(43, 1, 'BRK-2026-0073', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 8'),
(43, 2, 'BRK-2026-0074', 'Orta', 'Rafta', 'RAF-B1-02 / Sıra 8'),
(45, 1, 'BRK-2026-0075', 'Yeni', 'Rafta', 'RAF-B1-02 / Sıra 1'),
(46, 1, 'BRK-2026-0076', 'İyi', 'Rafta', 'RAF-B1-02 / Sıra 2'),
(47, 1, 'BRK-2026-0077', 'Yeni', 'Bakımda', 'RAF-C1-01 / Sıra 3'),
(47, 2, 'BRK-2026-0078', 'İyi', 'Rafta', 'RAF-C1-01 / Sıra 3'),
(48, 1, 'BRK-2026-0079', 'Yeni', 'Rafta', 'RAF-C1-01 / Sıra 4'),
(48, 2, 'BRK-2026-0080', 'İyi', 'Rafta', 'RAF-C1-01 / Sıra 4'),
(49, 1, 'BRK-2026-0081', 'Yeni', 'Rafta', 'RAF-D1 / Sıra 5'),
(49, 2, 'BRK-2026-0082', 'İyi', 'Rafta', 'RAF-D1 / Sıra 5'),
(50, 1, 'BRK-2026-0083', 'İyi', 'Rafta', 'RAF-D1 / Sıra 6'),
(51, 1, 'BRK-2026-0084', 'İyi', 'Rafta', 'RAF-D1 / Sıra 7'),
(51, 2, 'BRK-2026-0085', 'Yeni', 'Rafta', 'RAF-D1 / Sıra 7'),
(52, 1, 'BRK-2026-0086', 'Orta', 'Rafta', 'RAF-D1 / Sıra 8'),
(52, 2, 'BRK-2026-0087', 'İyi', 'Rafta', 'RAF-D1 / Sıra 8'),
(53, 1, 'BRK-2026-0088', 'İyi', 'Rafta', 'RAF-C1 / Sıra 9'),
(54, 1, 'BRK-2026-0089', 'Yeni', 'Rafta', 'RAF-C1 / Sıra 1'),
(54, 2, 'BRK-2026-0090', 'İyi', 'Rafta', 'RAF-C1 / Sıra 1'),
(55, 1, 'BRK-2026-0091', 'İyi', 'Rafta', 'RAF-C1-01 / Sıra 2');

-- 21) Geçmiş ödünçler: zamanında ve gecikmeli iadeler (gecikmeli iadede cezayı trigger oluşturur)
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (6, 38, 1, 2, CURRENT_DATE - 100, CURRENT_DATE - 79, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 88, odunc_durumu = 'İade Edildi'
WHERE uye_id = 6 AND kitap_id = 38 AND odunc_tarihi = CURRENT_DATE - 100;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (2, 38, 2, 3, CURRENT_DATE - 95, CURRENT_DATE - 74, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 80, odunc_durumu = 'İade Edildi'
WHERE uye_id = 2 AND kitap_id = 38 AND odunc_tarihi = CURRENT_DATE - 95;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (10, 46, 1, 3, CURRENT_DATE - 90, CURRENT_DATE - 76, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 78, odunc_durumu = 'İade Edildi'
WHERE uye_id = 10 AND kitap_id = 46 AND odunc_tarihi = CURRENT_DATE - 90;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (9, 13, 1, 3, CURRENT_DATE - 110, CURRENT_DATE - 89, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 90, odunc_durumu = 'İade Edildi'
WHERE uye_id = 9 AND kitap_id = 13 AND odunc_tarihi = CURRENT_DATE - 110;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (6, 26, 1, 3, CURRENT_DATE - 80, CURRENT_DATE - 59, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 62, odunc_durumu = 'İade Edildi'
WHERE uye_id = 6 AND kitap_id = 26 AND odunc_tarihi = CURRENT_DATE - 80;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (9, 16, 1, 2, CURRENT_DATE - 70, CURRENT_DATE - 49, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 42, odunc_durumu = 'İade Edildi'
WHERE uye_id = 9 AND kitap_id = 16 AND odunc_tarihi = CURRENT_DATE - 70;
UPDATE cezalar SET odeme_durumu = TRUE, odeme_tarihi = CURRENT_DATE - 42, tahsil_eden_personel_id = 2
WHERE odunc_id = (SELECT odunc_id FROM odunc_islemleri WHERE uye_id = 9 AND kitap_id = 16 AND odunc_tarihi = CURRENT_DATE - 70);
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (7, 36, 1, 4, CURRENT_DATE - 70, CURRENT_DATE - 40, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 4, gercek_iade_tarihi = CURRENT_DATE - 45, odunc_durumu = 'İade Edildi'
WHERE uye_id = 7 AND kitap_id = 36 AND odunc_tarihi = CURRENT_DATE - 70;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (10, 43, 1, 4, CURRENT_DATE - 70, CURRENT_DATE - 56, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 4, gercek_iade_tarihi = CURRENT_DATE - 57, odunc_durumu = 'İade Edildi'
WHERE uye_id = 10 AND kitap_id = 43 AND odunc_tarihi = CURRENT_DATE - 70;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (12, 34, 1, 4, CURRENT_DATE - 65, CURRENT_DATE - 35, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 4, gercek_iade_tarihi = CURRENT_DATE - 40, odunc_durumu = 'İade Edildi'
WHERE uye_id = 12 AND kitap_id = 34 AND odunc_tarihi = CURRENT_DATE - 65;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (2, 35, 1, 2, CURRENT_DATE - 60, CURRENT_DATE - 39, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 36, odunc_durumu = 'İade Edildi'
WHERE uye_id = 2 AND kitap_id = 35 AND odunc_tarihi = CURRENT_DATE - 60;
UPDATE cezalar SET odeme_durumu = TRUE, odeme_tarihi = CURRENT_DATE - 36, tahsil_eden_personel_id = 2
WHERE odunc_id = (SELECT odunc_id FROM odunc_islemleri WHERE uye_id = 2 AND kitap_id = 35 AND odunc_tarihi = CURRENT_DATE - 60);
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (3, 45, 1, 2, CURRENT_DATE - 60, CURRENT_DATE - 30, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 35, odunc_durumu = 'İade Edildi'
WHERE uye_id = 3 AND kitap_id = 45 AND odunc_tarihi = CURRENT_DATE - 60;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (8, 18, 1, 4, CURRENT_DATE - 60, CURRENT_DATE - 30, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 4, gercek_iade_tarihi = CURRENT_DATE - 33, odunc_durumu = 'İade Edildi'
WHERE uye_id = 8 AND kitap_id = 18 AND odunc_tarihi = CURRENT_DATE - 60;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (11, 30, 1, 2, CURRENT_DATE - 55, CURRENT_DATE - 34, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 36, odunc_durumu = 'İade Edildi'
WHERE uye_id = 11 AND kitap_id = 30 AND odunc_tarihi = CURRENT_DATE - 55;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (3, 52, 1, 3, CURRENT_DATE - 50, CURRENT_DATE - 20, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 25, odunc_durumu = 'İade Edildi'
WHERE uye_id = 3 AND kitap_id = 52 AND odunc_tarihi = CURRENT_DATE - 50;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (6, 37, 1, 3, CURRENT_DATE - 50, CURRENT_DATE - 29, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 27, odunc_durumu = 'İade Edildi'
WHERE uye_id = 6 AND kitap_id = 37 AND odunc_tarihi = CURRENT_DATE - 50;
UPDATE cezalar SET odeme_durumu = TRUE, odeme_tarihi = CURRENT_DATE - 27, tahsil_eden_personel_id = 3
WHERE odunc_id = (SELECT odunc_id FROM odunc_islemleri WHERE uye_id = 6 AND kitap_id = 37 AND odunc_tarihi = CURRENT_DATE - 50);
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (1, 32, 1, 2, CURRENT_DATE - 45, CURRENT_DATE - 24, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 28, odunc_durumu = 'İade Edildi'
WHERE uye_id = 1 AND kitap_id = 32 AND odunc_tarihi = CURRENT_DATE - 45;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (8, 55, 1, 3, CURRENT_DATE - 45, CURRENT_DATE - 15, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 20, odunc_durumu = 'İade Edildi'
WHERE uye_id = 8 AND kitap_id = 55 AND odunc_tarihi = CURRENT_DATE - 45;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (7, 50, 1, 4, CURRENT_DATE - 52, CURRENT_DATE - 22, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 4, gercek_iade_tarihi = CURRENT_DATE - 22, odunc_durumu = 'İade Edildi'
WHERE uye_id = 7 AND kitap_id = 50 AND odunc_tarihi = CURRENT_DATE - 52;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (4, 42, 1, 2, CURRENT_DATE - 40, CURRENT_DATE - 26, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 28, odunc_durumu = 'İade Edildi'
WHERE uye_id = 4 AND kitap_id = 42 AND odunc_tarihi = CURRENT_DATE - 40;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (5, 41, 1, 3, CURRENT_DATE - 30, CURRENT_DATE - 16, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 3, gercek_iade_tarihi = CURRENT_DATE - 12, odunc_durumu = 'İade Edildi'
WHERE uye_id = 5 AND kitap_id = 41 AND odunc_tarihi = CURRENT_DATE - 30;
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
VALUES (11, 33, 1, 3, CURRENT_DATE - 25, CURRENT_DATE - 4, 'Ödünçte');
UPDATE odunc_islemleri SET teslim_alan_personel_id = 2, gercek_iade_tarihi = CURRENT_DATE - 3, odunc_durumu = 'İade Edildi'
WHERE uye_id = 11 AND kitap_id = 33 AND odunc_tarihi = CURRENT_DATE - 25;

-- 22) Devam eden ödünçler: zamanında, bugün/yarın teslim edilecek, süresi uzatılmış ve gecikmiş örnekler
INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, uzatma_sayisi, odunc_durumu) VALUES
(8, 19, 1, 4, CURRENT_DATE - 35, CURRENT_DATE + 25, 1, 'Ödünçte'),
(2, 29, 1, 3, CURRENT_DATE - 30, CURRENT_DATE + 12, 1, 'Ödünçte'),
(9, 15, 1, 3, CURRENT_DATE - 30, CURRENT_DATE - 9, 0, 'Gecikmiş'),
(7, 31, 1, 4, CURRENT_DATE - 29, CURRENT_DATE + 1, 0, 'Ödünçte'),
(9, 8, 1, 3, CURRENT_DATE - 25, CURRENT_DATE - 4, 0, 'Gecikmiş'),
(11, 25, 1, 2, CURRENT_DATE - 21, CURRENT_DATE + 0, 0, 'Ödünçte'),
(3, 17, 1, 4, CURRENT_DATE - 20, CURRENT_DATE + 10, 0, 'Ödünçte'),
(1, 13, 1, 3, CURRENT_DATE - 20, CURRENT_DATE + 1, 0, 'Ödünçte'),
(12, 50, 1, 4, CURRENT_DATE - 18, CURRENT_DATE + 12, 0, 'Ödünçte'),
(5, 23, 1, 3, CURRENT_DATE - 16, CURRENT_DATE - 2, 0, 'Gecikmiş'),
(7, 49, 1, 2, CURRENT_DATE - 15, CURRENT_DATE + 15, 0, 'Ödünçte'),
(12, 11, 1, 3, CURRENT_DATE - 14, CURRENT_DATE + 16, 0, 'Ödünçte'),
(3, 9, 1, 3, CURRENT_DATE - 12, CURRENT_DATE + 18, 0, 'Ödünçte'),
(2, 21, 1, 2, CURRENT_DATE - 10, CURRENT_DATE + 11, 0, 'Ödünçte'),
(8, 54, 1, 2, CURRENT_DATE - 9, CURRENT_DATE + 21, 0, 'Ödünçte'),
(1, 45, 1, 2, CURRENT_DATE - 8, CURRENT_DATE + 13, 0, 'Ödünçte'),
(3, 10, 1, 3, CURRENT_DATE - 8, CURRENT_DATE + 22, 0, 'Ödünçte'),
(11, 22, 1, 2, CURRENT_DATE - 7, CURRENT_DATE + 14, 0, 'Ödünçte'),
(6, 38, 1, 2, CURRENT_DATE - 6, CURRENT_DATE + 15, 0, 'Ödünçte'),
(8, 7, 1, 2, CURRENT_DATE - 4, CURRENT_DATE + 26, 0, 'Ödünçte'),
(6, 48, 1, 4, CURRENT_DATE - 3, CURRENT_DATE + 18, 0, 'Ödünçte'),
(7, 38, 2, 2, CURRENT_DATE - 2, CURRENT_DATE + 28, 0, 'Ödünçte'),
(12, 51, 1, 4, CURRENT_DATE - 2, CURRENT_DATE + 28, 0, 'Ödünçte'),
(8, 53, 1, 4, CURRENT_DATE - 1, CURRENT_DATE + 29, 0, 'Ödünçte');

-- 23) Rezervasyonlar: bekleme sıraları ve tamamlanmış / süresi dolmuş / iptal edilmiş talepler
INSERT INTO rezervasyonlar (uye_id, kitap_id, talep_tarihi, gecerlilik_bitis_tarihi, rezervasyon_durumu) VALUES
(11, 38, CURRENT_TIMESTAMP - INTERVAL '4 days', NULL, 'Beklemede'),
(12, 38, CURRENT_TIMESTAMP - INTERVAL '1 days', NULL, 'Beklemede'),
(4, 45, CURRENT_TIMESTAMP - INTERVAL '3 days', NULL, 'Beklemede'),
(8, 45, CURRENT_TIMESTAMP - INTERVAL '2 days', NULL, 'Beklemede'),
(8, 40, CURRENT_TIMESTAMP - INTERVAL '5 days', NULL, 'Beklemede'),
(12, 50, CURRENT_TIMESTAMP - INTERVAL '30 days', CURRENT_DATE - 15, 'Tamamlandı'),
(9, 45, CURRENT_TIMESTAMP - INTERVAL '45 days', CURRENT_DATE - 28, 'Süresi Doldu'),
(10, 45, CURRENT_TIMESTAMP - INTERVAL '40 days', NULL, 'İptal Edildi'),
(2, 15, CURRENT_TIMESTAMP - INTERVAL '20 days', NULL, 'İptal Edildi');

-- 24) Ek yorumlar ve oylar (yorumlar yalnızca üyenin ödünç geçmişindeki kitaplara yazılmıştır)
INSERT INTO kitap_yorumlari (kitap_id, uye_id, puan, yorum_metni, yorum_tarihi) VALUES
(32, 1, 5, 'Pamuk''un çok sesli anlatımı ve minyatür sanatına dair ayrıntılar büyüleyici. Polisiye kurgusu sonuna kadar merak uyandırıyor.', CURRENT_TIMESTAMP - INTERVAL '26 days'),
(35, 2, 5, 'Raskolnikov''un iç hesaplaşması o kadar gerçekçi anlatılmış ki kitabı bitirdikten sonra da günlerce düşündüm.', CURRENT_TIMESTAMP - INTERVAL '34 days'),
(38, 2, 4, 'Gözetim toplumu üzerine yazılmış en etkileyici distopya. Bugün bile şaşırtıcı derecede güncel.', CURRENT_TIMESTAMP - INTERVAL '78 days'),
(38, 6, 5, 'Yeniden okumak için tekrar ödünç aldım. Çiftdüşün ve Yenikonuş kavramları her okumada yeni bir anlam kazanıyor.', CURRENT_TIMESTAMP - INTERVAL '86 days'),
(52, 3, 4, 'Medeniyetlerin neden farklı hızlarda geliştiğini coğrafya üzerinden açıklayan, ufuk açıcı bir çalışma.', CURRENT_TIMESTAMP - INTERVAL '24 days'),
(42, 4, 4, 'Kısa ama derin bir roman. Meursault''nun kayıtsızlığı insanı rahatsız edecek kadar düşündürüyor.', CURRENT_TIMESTAMP - INTERVAL '27 days'),
(41, 5, 3, 'Fikri ilginç ama anlatımı bana fazla karanlık geldi. Yine de mutlaka okunması gereken bir klasik.', CURRENT_TIMESTAMP - INTERVAL '11 days'),
(26, 6, 5, 'Feride karakteri unutulmaz. Anadolu''yu ve dönemin öğretmenlik hayatını çok canlı anlatıyor.', CURRENT_TIMESTAMP - INTERVAL '60 days'),
(37, 6, 4, 'Uzun ama her sayfasına değen bir roman. Levin''in hikayesi en az Anna''nınki kadar etkileyici.', CURRENT_TIMESTAMP - INTERVAL '26 days'),
(36, 7, 5, 'İnanç, ahlak ve özgür irade üzerine yazılmış belki de en kapsamlı roman. Büyük Engizisyoncu bölümü başlı başına bir eser.', CURRENT_TIMESTAMP - INTERVAL '44 days'),
(18, 8, 5, 'Veritabanı tasarımını adım adım, vaka çalışmalarıyla anlatıyor. Derslerimde kaynak olarak öneriyorum.', CURRENT_TIMESTAMP - INTERVAL '32 days'),
(55, 8, 4, 'Einstein''ın kendi kaleminden göreliliğe sade bir giriş. Matematik bilgisi az olan okur için bile takip edilebilir.', CURRENT_TIMESTAMP - INTERVAL '19 days'),
(16, 9, 4, 'Kod kokuları ve yeniden düzenleme teknikleri çok pratik anlatılmış. Projelerimde hemen uygulamaya başladım.', CURRENT_TIMESTAMP - INTERVAL '41 days'),
(30, 11, 4, 'Sabahattin Ali''nin karakter tahlilleri yine çok başarılı. Ömer''in iç çatışmaları çok gerçekçi.', CURRENT_TIMESTAMP - INTERVAL '35 days'),
(34, 12, 5, 'İnce Memed''in yanında daha az bilinen ama Yaşar Kemal''in anlatı gücünü en iyi gösteren eserlerinden biri.', CURRENT_TIMESTAMP - INTERVAL '39 days'),
(45, 3, 5, 'Her yaşta okunması gereken, sade ama çok derin bir kitap. Kızıma da okumasını tavsiye ettim.', CURRENT_TIMESTAMP - INTERVAL '34 days');
INSERT INTO yorum_oylari (yorum_id, uye_id, begendi_mi) VALUES
(6, 2, TRUE),
(6, 6, TRUE),
(6, 7, TRUE),
(7, 1, TRUE),
(7, 8, TRUE),
(7, 11, TRUE),
(7, 5, FALSE),
(8, 6, TRUE),
(8, 12, TRUE),
(9, 2, TRUE),
(9, 1, TRUE),
(9, 9, TRUE),
(10, 8, TRUE),
(10, 12, TRUE),
(11, 1, TRUE),
(12, 2, FALSE),
(12, 6, FALSE),
(12, 4, TRUE),
(13, 11, TRUE),
(13, 2, TRUE),
(14, 7, TRUE),
(15, 3, TRUE),
(15, 8, TRUE),
(15, 12, TRUE),
(16, 3, TRUE),
(16, 9, TRUE),
(16, 1, TRUE),
(17, 12, TRUE),
(18, 1, TRUE),
(18, 8, TRUE),
(19, 6, TRUE),
(20, 3, TRUE),
(20, 7, TRUE),
(21, 4, TRUE),
(21, 8, TRUE),
(21, 11, TRUE);

-- 25) Örnek yorum engeli: görevli Zeynep Kaya, Mehmet Koç'u 5 günlüğüne yorum bölümünden engellemiştir
CALL sp_yorum_engelle(5, 2, 'Başka bir kitabın yorumunda hakaret içeren ifadeler kullandığı için (ilgili yorum kaldırıldı)', 5);
-- <<< GENİŞLETİLMİŞ DEMO VERİLERİ SONU
