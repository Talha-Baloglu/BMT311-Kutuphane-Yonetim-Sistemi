using System;
using System.Collections.Generic;
using System.Linq;

namespace KutuphaneYonetimSistemi.Forms
{
    /// <summary>Denetim kayıtlarındaki teknik adları (INSERT, odunc_islemleri, son_iade_tarihi...) ekranda Türkçe karşılıklarıyla gösterir.
    /// Veritabanındaki kayıtlar değişmez; yalnızca görünüm çevrilir.</summary>
    internal static class KayitMetinleri
    {
        private static readonly Dictionary<string, string> Islemler = new()
        {
            ["INSERT"] = "Ekleme", ["UPDATE"] = "Güncelleme", ["DELETE"] = "Silme",
            ["LOGIN"] = "Giriş", ["LOGOUT"] = "Çıkış", ["KIDEM_ZAMMI"] = "Kıdem Zammı"
        };

        private static readonly Dictionary<string, string> Bolumler = new()
        {
            ["roller"] = "Roller", ["kullanicilar"] = "Kullanıcılar", ["uyeler"] = "Üyeler", ["uyelik_tipleri"] = "Üyelik Türleri",
            ["personeller"] = "Personel", ["kutuphane_subeleri"] = "Şubeler", ["kategoriler"] = "Kategoriler", ["yayinevleri"] = "Yayınevleri",
            ["yazarlar"] = "Yazarlar", ["kitaplar"] = "Kitaplar", ["kitap_yazarlari"] = "Kitap Yazarları", ["kitap_kopyalari"] = "Kitap Nüshaları",
            ["odunc_islemleri"] = "Ödünç İşlemleri", ["cezalar"] = "Cezalar", ["rezervasyonlar"] = "Rezervasyonlar", ["sistem_loglari"] = "Sistem Kayıtları",
            ["kitap_yorumlari"] = "Kitap Yorumları", ["yorum_oylari"] = "Yorum Oyları", ["yorum_engelleri"] = "Yorum Engelleri"
        };

        private static readonly Dictionary<string, string> Alanlar = new()
        {
            ["ad"] = "ad", ["soyad"] = "soyad", ["eposta"] = "e-posta", ["telefon"] = "telefon", ["aktif_mi"] = "hesap durumu", ["sifre_hash"] = "şifre",
            ["kullanici_adi"] = "kullanıcı adı", ["tc_kimlik_no"] = "TC kimlik no", ["rol_id"] = "rol", ["son_giris_tarihi"] = "son giriş",
            ["adres_il"] = "il", ["adres_ilce"] = "ilçe", ["adres_detay"] = "açık adres", ["uyelik_tipi"] = "üyelik türü", ["dogum_tarihi"] = "doğum tarihi",
            ["aktif_odunc_sayisi"] = "ödünçteki kitap sayısı", ["toplam_ceza_borcu"] = "ceza borcu",
            ["sube_id"] = "şube", ["yonetici_id"] = "birim yöneticisi", ["sicil_no"] = "sicil no", ["unvan"] = "unvan", ["maas"] = "maaş", ["ise_giris_tarihi"] = "işe giriş tarihi",
            ["isbn"] = "ISBN", ["kitap_adi"] = "kitap adı", ["kategori_id"] = "kategori", ["yayinevi_id"] = "yayınevi", ["basim_yili"] = "basım yılı",
            ["sayfa_sayisi"] = "sayfa sayısı", ["dil"] = "dil", ["toplam_adet"] = "toplam nüsha", ["mevcut_adet"] = "raftaki nüsha",
            ["kopya_durumu"] = "nüsha durumu", ["kondisyon_durumu"] = "kondisyon", ["raf_konumu"] = "raf konumu", ["barkod_no"] = "barkod",
            ["odunc_durumu"] = "ödünç durumu", ["son_iade_tarihi"] = "son iade tarihi", ["gercek_iade_tarihi"] = "iade tarihi", ["uzatma_sayisi"] = "süre uzatma",
            ["teslim_alan_personel_id"] = "teslim alan görevli", ["teslim_eden_personel_id"] = "teslim eden görevli",
            ["odeme_durumu"] = "ödeme durumu", ["odeme_tarihi"] = "ödeme tarihi", ["tahsil_eden_personel_id"] = "tahsil eden görevli",
            ["gecikme_gun_sayisi"] = "gecikme günü", ["toplam_ceza_tutari"] = "ceza tutarı",
            ["rezervasyon_durumu"] = "rezervasyon durumu", ["gecerlilik_bitis_tarihi"] = "teslim alma son günü",
            ["puan"] = "puan", ["yorum_metni"] = "yorum metni", ["guncelleme_tarihi"] = "düzenlenme tarihi", ["begeni_sayisi"] = "beğeni", ["begenmeme_sayisi"] = "beğenmeme",
            ["engel_turu"] = "engel türü", ["bitis_tarihi"] = "bitiş tarihi", ["sebep"] = "sebep", ["kaldirilma_tarihi"] = "kaldırılma tarihi", ["kaldiran_personel_id"] = "kaldıran görevli",
            ["sube_adi"] = "şube adı", ["sehir"] = "şehir", ["ilce"] = "ilçe", ["acik_adres"] = "açık adres", ["toplam_kitap_sayisi"] = "toplam nüsha",
            ["kategori_adi"] = "kategori adı", ["ust_kategori_id"] = "üst kategori", ["raf_kodu"] = "raf kodu", ["aciklama"] = "açıklama",
            ["yayinevi_adi"] = "yayınevi adı", ["iletisim_tel"] = "telefon", ["merkez_sehir"] = "merkez şehir", ["web_sitesi"] = "web sitesi",
            ["yazar_ad"] = "ad", ["yazar_soyad"] = "soyad", ["ulke"] = "ülke", ["dogum_yili"] = "doğum yılı", ["biyografi"] = "biyografi"
        };

        public static string Islem(object tip) => Islemler.GetValueOrDefault(tip?.ToString() ?? "", tip?.ToString() ?? "");
        public static string Bolum(object tablo) => Bolumler.GetValueOrDefault(tablo?.ToString() ?? "", tablo?.ToString() ?? "");

        /// <summary>"... — değişen alanlar: son_iade_tarihi, uzatma_sayisi" metnindeki sütun adlarını Türkçeleştirir.</summary>
        public static string Aciklama(object metin)
        {
            const string isaret = "değişen alanlar: ";
            string s = metin?.ToString() ?? "";
            int i = s.IndexOf(isaret, StringComparison.Ordinal);
            if (i < 0) return s;
            i += isaret.Length;
            return s[..i] + string.Join(", ", s[i..].Split(',', StringSplitOptions.TrimEntries).Select(a => Alanlar.GetValueOrDefault(a, a.Replace('_', ' '))));
        }
    }
}
