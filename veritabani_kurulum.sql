-- =============================================================================
-- GAZİ ÜNİVERSİTESİ TEKNOLOJİ FAKÜLTESİ BİLGİSAYAR MÜHENDİSLİĞİ BÖLÜMÜ
-- BMT-311 VERİ TABANI YÖNETİM SİSTEMLERİ DÖNEM PROJESİ
-- PROJE KONUSU : KÜTÜPHANE YÖNETİM SİSTEMİ
-- VERİTABANI   : PostgreSQL 16 (pgAdmin 4 Uyumlu)
-- SÜRÜM        : 2.1 (Rol bazlı yetki, üye kaydı, yorum/oy sistemi, yorum engelleme, iş kuralları)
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
    yazar_id INTEGER NOT NULL REFERENCES yazarlar(yazar_id) ON UPDATE CASCADE ON DELETE CASCADE,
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
    CHECK (son_iade_tarihi > odunc_tarihi),
    CHECK (gercek_iade_tarihi IS NULL OR gercek_iade_tarihi >= odunc_tarihi),
    -- İade edilmiş bir kaydın iade tarihi olmak ZORUNDA, iade edilmemişin olamaz
    CHECK ((odunc_durumu = 'İade Edildi') = (gercek_iade_tarihi IS NOT NULL))
);

-- 14) CEZALAR (odunc_islemleri'ne bağımlı gecikme cezaları)
CREATE TABLE cezalar (
    ceza_id SERIAL PRIMARY KEY,
    odunc_id INTEGER NOT NULL UNIQUE REFERENCES odunc_islemleri(odunc_id) ON UPDATE CASCADE ON DELETE CASCADE,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE RESTRICT,
    gecikme_gun_sayisi INTEGER NOT NULL CHECK (gecikme_gun_sayisi > 0),
    gunluk_ceza_tutari NUMERIC(6, 2) NOT NULL DEFAULT 5.00 CHECK (gunluk_ceza_tutari >= 0),
    toplam_ceza_tutari NUMERIC(8, 2) NOT NULL CHECK (toplam_ceza_tutari >= 0),
    odeme_durumu BOOLEAN NOT NULL DEFAULT FALSE,
    odeme_tarihi TIMESTAMP,
    tahsil_eden_personel_id INTEGER REFERENCES personeller(personel_id) ON UPDATE CASCADE ON DELETE SET NULL,
    CHECK (odeme_durumu = (odeme_tarihi IS NOT NULL))
);

-- 15) REZERVASYONLAR (Güçlü Varlık - kitap için bekleme sırası)
CREATE TABLE rezervasyonlar (
    rezervasyon_id SERIAL PRIMARY KEY,
    uye_id INTEGER NOT NULL REFERENCES uyeler(uye_id) ON UPDATE CASCADE ON DELETE CASCADE,
    kitap_id INTEGER NOT NULL REFERENCES kitaplar(kitap_id) ON UPDATE CASCADE ON DELETE CASCADE,
    talep_tarihi TIMESTAMP NOT NULL DEFAULT CURRENT_TIMESTAMP,
    gecerlilik_bitis_tarihi DATE NOT NULL,
    rezervasyon_durumu VARCHAR(20) NOT NULL DEFAULT 'Beklemede' CHECK (rezervasyon_durumu IN ('Beklemede', 'Tamamlandı', 'İptal Edildi', 'Süresi Doldu'))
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
    SELECT encode(sha256(convert_to(lower(p_kullanici_adi) || ':' || p_sifre, 'UTF8')), 'hex');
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

-- =============================================================================
-- 3. TRIGGER VE TRIGGER FONKSİYONLARI
-- =============================================================================

-- TRIGGER 1: Nüsha eklendiğinde / silindiğinde / durumu değiştiğinde kitap ve şube stoklarını senkronize eder.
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


-- TRIGGER 2: Ödünç verildiğinde nüshayı 'Ödünçte' yapar; iade edildiğinde 'Rafta' yapar,
-- üyenin aktif ödünç sayısını günceller ve gecikme varsa OTOMATİK ceza tahakkuk ettirir.
CREATE OR REPLACE FUNCTION fn_odunc_islem_yonetimi()
RETURNS TRIGGER
LANGUAGE plpgsql
AS $$
DECLARE
    v_gecikme_gun INTEGER;
    v_gunluk_ceza NUMERIC(6, 2) := 5.00;
BEGIN
    IF (TG_OP = 'INSERT') THEN
        UPDATE kitap_kopyalari
        SET kopya_durumu = 'Ödünçte'
        WHERE kitap_id = NEW.kitap_id AND kopya_no = NEW.kopya_no;

    ELSIF (TG_OP = 'UPDATE' AND OLD.odunc_durumu <> 'İade Edildi' AND NEW.odunc_durumu = 'İade Edildi') THEN
        UPDATE kitap_kopyalari
        SET kopya_durumu = 'Rafta'
        WHERE kitap_id = NEW.kitap_id AND kopya_no = NEW.kopya_no;

        IF (NEW.gercek_iade_tarihi > NEW.son_iade_tarihi) THEN
            v_gecikme_gun := (NEW.gercek_iade_tarihi - NEW.son_iade_tarihi);
            INSERT INTO cezalar (odunc_id, uye_id, gecikme_gun_sayisi, gunluk_ceza_tutari, toplam_ceza_tutari, odeme_durumu)
            VALUES (NEW.odunc_id, NEW.uye_id, v_gecikme_gun, v_gunluk_ceza, v_gecikme_gun * v_gunluk_ceza, FALSE)
            ON CONFLICT (odunc_id) DO NOTHING;
        END IF;
    END IF;

    -- Türetilmiş alan: üyenin elindeki (iade edilmemiş) kitap sayısı
    UPDATE uyeler
    SET aktif_odunc_sayisi = (
        SELECT COUNT(*) FROM odunc_islemleri
        WHERE uye_id = NEW.uye_id AND odunc_durumu <> 'İade Edildi'
    )
    WHERE uye_id = NEW.uye_id;

    RETURN NEW;
END;
$$;

CREATE TRIGGER trg_odunc_durum_ve_stok
AFTER INSERT OR UPDATE ON odunc_islemleri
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
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('rezervasyon_id', 'rezervasyon_durumu');
CREATE TRIGGER trg_log_yorumlar AFTER INSERT OR UPDATE OR DELETE ON kitap_yorumlari
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('yorum_id', 'puan', 'begeni_sayisi', 'begenmeme_sayisi');
CREATE TRIGGER trg_log_yorum_engelleri AFTER INSERT OR UPDATE OR DELETE ON yorum_engelleri
    FOR EACH ROW EXECUTE FUNCTION fn_sistem_denetim_logla('engel_id', 'engel_turu');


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
            'UYE-' || to_char(CURRENT_DATE, 'YYYY') || '-' || lpad(v_uye_id::TEXT, 3, '0'),
            p_dogum_tarihi, p_il, p_ilce, p_adres, p_uyelik_tipi);
END;
$$;


-- SP 2: Kitap ödünç verme. Tüm iş kuralları veritabanında denetlenir.
--   * Hesap pasifse, ödenmemiş ceza varsa veya iade tarihi geçmiş kitabı varsa ödünç verilemez
--   * Ödünç limiti ve süresi üyelik türüne göre (uyelik_tipleri) belirlenir
--   * Aynı kitabın ikinci nüshası verilemez
--   * Rafta kalan nüshalar rezervasyon sırasındaki (daha önce talep etmiş) üyelere ayrılır
CREATE OR REPLACE PROCEDURE sp_kitap_odunc_ver(
    p_uye_id INTEGER,
    p_kitap_id INTEGER,
    p_kopya_no INTEGER,
    p_personel_id INTEGER
)
LANGUAGE plpgsql
AS $$
DECLARE
    v_aktif_odunc INTEGER;
    v_ceza_borcu NUMERIC(8, 2);
    v_uyelik_tipi VARCHAR(20);
    v_max_odunc SMALLINT;
    v_sure_gun SMALLINT;
    v_hesap_aktif BOOLEAN;
    v_geciken INTEGER;
    v_kopya_durumu VARCHAR(25);
    v_rafta INTEGER;
    v_kendi_talep TIMESTAMP;
    v_oncelikli_talep INTEGER;
BEGIN
    SELECT u.aktif_odunc_sayisi, u.toplam_ceza_borcu, u.uyelik_tipi, k.aktif_mi, t.max_odunc, t.odunc_suresi_gun
    INTO v_aktif_odunc, v_ceza_borcu, v_uyelik_tipi, v_hesap_aktif, v_max_odunc, v_sure_gun
    FROM uyeler u
    JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
    JOIN uyelik_tipleri t ON t.uyelik_tipi = u.uyelik_tipi
    WHERE u.uye_id = p_uye_id;

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Belirtilen üye (ID: %) bulunamadı!', p_uye_id;
    END IF;
    IF NOT v_hesap_aktif THEN
        RAISE EXCEPTION 'Üyelik hesabı pasif durumda olduğu için ödünç verilemez.';
    END IF;
    IF v_ceza_borcu > 0 THEN
        RAISE EXCEPTION 'Üyenin % TL ödenmemiş ceza borcu var. Borç ödenmeden yeni kitap verilemez.', to_char(v_ceza_borcu, 'FM999990.00');
    END IF;

    SELECT COUNT(*) INTO v_geciken
    FROM odunc_islemleri
    WHERE uye_id = p_uye_id AND odunc_durumu <> 'İade Edildi' AND son_iade_tarihi < CURRENT_DATE;
    IF v_geciken > 0 THEN
        RAISE EXCEPTION 'Üyenin iade tarihi geçmiş % kitabı var. Önce bu kitaplar iade edilmelidir.', v_geciken;
    END IF;

    IF v_aktif_odunc >= v_max_odunc THEN
        RAISE EXCEPTION '% üyeleri aynı anda en fazla % kitap ödünç alabilir.', v_uyelik_tipi, v_max_odunc;
    END IF;

    IF EXISTS (SELECT 1 FROM odunc_islemleri WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND odunc_durumu <> 'İade Edildi') THEN
        RAISE EXCEPTION 'Üye bu kitabın bir nüshasını zaten ödünç almış durumda.';
    END IF;

    SELECT kopya_durumu INTO v_kopya_durumu
    FROM kitap_kopyalari
    WHERE kitap_id = p_kitap_id AND kopya_no = p_kopya_no
    FOR UPDATE; -- Eşzamanlı iki ödünç işleminin aynı nüshayı almasını engeller (satır kilidi)

    IF NOT FOUND THEN
        RAISE EXCEPTION 'Kitap nüshası (Kitap ID: %, Nüsha No: %) bulunamadı!', p_kitap_id, p_kopya_no;
    END IF;
    IF v_kopya_durumu <> 'Rafta' THEN
        RAISE EXCEPTION 'Seçilen nüsha şu anda rafta değil (Durum: %)!', v_kopya_durumu;
    END IF;

    -- Rezervasyon sırası kontrolü
    SELECT talep_tarihi INTO v_kendi_talep
    FROM rezervasyonlar
    WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede';

    SELECT COUNT(*) INTO v_oncelikli_talep
    FROM rezervasyonlar
    WHERE kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede' AND uye_id <> p_uye_id
      AND (v_kendi_talep IS NULL OR talep_tarihi < v_kendi_talep);

    SELECT mevcut_adet INTO v_rafta FROM kitaplar WHERE kitap_id = p_kitap_id;
    IF v_oncelikli_talep >= v_rafta THEN
        RAISE EXCEPTION 'Raftaki nüsha(lar) rezervasyon sırasında bekleyen % üyeye ayrılmıştır.', v_oncelikli_talep;
    END IF;

    INSERT INTO odunc_islemleri (uye_id, kitap_id, kopya_no, teslim_eden_personel_id, odunc_tarihi, son_iade_tarihi, odunc_durumu)
    VALUES (p_uye_id, p_kitap_id, p_kopya_no, p_personel_id, CURRENT_DATE, CURRENT_DATE + v_sure_gun, 'Ödünçte');

    UPDATE rezervasyonlar
    SET rezervasyon_durumu = 'Tamamlandı'
    WHERE uye_id = p_uye_id AND kitap_id = p_kitap_id AND rezervasyon_durumu = 'Beklemede';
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
        RAISE EXCEPTION 'Ödünç kaydı (ID: %) bulunamadı!', p_odunc_id;
    END IF;
    IF v_durum = 'İade Edildi' THEN
        RAISE EXCEPTION 'Bu ödünç kaydı zaten iade edilmiş!';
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
        RAISE EXCEPTION 'Ödenmemiş ceza kaydı (ID: %) bulunamadı!', p_ceza_id;
    END IF;
END;
$$;


-- SP 5: Kıdeme göre yıllık maaş güncellemesi (3 yıla kadar %4, 3-6 yıl %6, 6+ yıl %8).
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
        WHEN EXTRACT(YEAR FROM AGE(CURRENT_DATE, ise_giris_tarihi)) <= 3 THEN ROUND(maas * 1.04, 2)
        WHEN EXTRACT(YEAR FROM AGE(CURRENT_DATE, ise_giris_tarihi)) <= 6 THEN ROUND(maas * 1.06, 2)
        ELSE ROUND(maas * 1.08, 2)
    END;
    GET DIAGNOSTICS v_adet = ROW_COUNT;

    INSERT INTO sistem_loglari (kullanici_id, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama)
    VALUES (fn_aktif_kullanici(), 'KIDEM_ZAMMI', 'personeller', 0,
            EXTRACT(YEAR FROM CURRENT_DATE) || ' yılı kıdem zammı uygulandı (' || v_adet || ' personel).');
END;
$$;


-- SP 6: Günlük bakım — süresi geçen ödünçleri 'Gecikmiş', süresi dolan rezervasyonları 'Süresi Doldu' yapar.
-- Uygulama her açılışta çağırır (gerçek sistemde pg_cron ile her gece çalıştırılabilir).
CREATE OR REPLACE PROCEDURE sp_gunluk_durum_guncelle()
LANGUAGE plpgsql
AS $$
BEGIN
    UPDATE odunc_islemleri
    SET odunc_durumu = 'Gecikmiş'
    WHERE odunc_durumu = 'Ödünçte' AND son_iade_tarihi < CURRENT_DATE;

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
        RAISE EXCEPTION 'Bu kitabı bekleyen başka üyeler (rezervasyon) olduğu için süre uzatılamaz.';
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
    v_bekleyen INTEGER;
    v_son_iade DATE;
BEGIN
    SELECT k.aktif_mi, u.toplam_ceza_borcu INTO v_hesap_aktif, v_borc
    FROM uyeler u JOIN kullanicilar k ON k.kullanici_id = u.kullanici_id
    WHERE u.uye_id = p_uye_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Üye bulunamadı!';
    END IF;
    IF NOT v_hesap_aktif THEN
        RAISE EXCEPTION 'Pasif hesaplar rezervasyon yapamaz.';
    END IF;
    IF v_borc > 0 THEN
        RAISE EXCEPTION 'Ödenmemiş ceza borcu bulunan üyeler rezervasyon yapamaz.';
    END IF;

    SELECT toplam_adet, mevcut_adet INTO v_toplam, v_rafta FROM kitaplar WHERE kitap_id = p_kitap_id;
    IF NOT FOUND THEN
        RAISE EXCEPTION 'Kitap bulunamadı!';
    END IF;
    IF v_toplam = 0 THEN
        RAISE EXCEPTION 'Bu kitabın kütüphanede kullanılabilir nüshası yok.';
    END IF;
    IF v_rafta > 0 THEN
        RAISE EXCEPTION 'Bu kitabın rafta % nüshası mevcut; rezervasyona gerek yok, kütüphaneden doğrudan ödünç alabilirsiniz.', v_rafta;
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

    -- Geçerlilik: ödünçteki nüshaların en geç iade tarihinden itibaren 7 gün
    SELECT MAX(son_iade_tarihi) INTO v_son_iade
    FROM odunc_islemleri WHERE kitap_id = p_kitap_id AND odunc_durumu <> 'İade Edildi';

    INSERT INTO rezervasyonlar (uye_id, kitap_id, gecerlilik_bitis_tarihi, rezervasyon_durumu)
    VALUES (p_uye_id, p_kitap_id, GREATEST(COALESCE(v_son_iade, CURRENT_DATE), CURRENT_DATE) + 7, 'Beklemede');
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

-- 14) Rezervasyonlar (Kürk Mantolu Madonna'nın tek nüshası ödünçte -> 2 kişilik bekleme sırası)
INSERT INTO rezervasyonlar (uye_id, kitap_id, talep_tarihi, gecerlilik_bitis_tarihi, rezervasyon_durumu) VALUES
(2, 5, CURRENT_TIMESTAMP - INTERVAL '2 days', CURRENT_DATE + 7, 'Beklemede'),
(1, 5, CURRENT_TIMESTAMP - INTERVAL '1 day', CURRENT_DATE + 7, 'Beklemede'),
(3, 2, CURRENT_TIMESTAMP - INTERVAL '10 days', CURRENT_DATE - 2, 'Tamamlandı');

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
