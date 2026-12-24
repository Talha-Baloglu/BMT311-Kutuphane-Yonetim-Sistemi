using System;
using System.Data;
using System.Linq;

namespace KutuphaneYonetimSistemi.Database
{
    /// <summary>
    /// Katalog tanım kayıtlarının (yazar, yayınevi, kategori, şube) ekleme / güncelleme / silme işlemleri.
    /// Yazar, yayınevi ve kategoriyi görevliler; şubeleri yalnızca yönetici yönetir. Kitaplarda kullanılan kayıt silinemez.
    /// </summary>
    public partial class PgDatabaseService
    {
        private static object Nul(string s) => string.IsNullOrWhiteSpace(s) ? DBNull.Value : s.Trim();
        private static bool AyniAd(object a, string b) => AramaMetni.Sadelestir(S(a)) == AramaMetni.Sadelestir(b);

        private string TanimYetkisi(bool yalnizcaYonetici = false)
        {
            if (CurrentUser?.IsStaff != true) return "Bu işlem yalnızca kütüphane görevlileri tarafından yapılabilir.";
            if (yalnizcaYonetici && !CurrentUser.IsAdmin) return "Şube kayıtlarını yalnızca yönetici değiştirebilir.";
            return null;
        }

        /// <summary>Tanım tablolarındaki metin sütunlarının uzunluk sınırları (veritabanındaki VARCHAR boyutlarıyla aynı).</summary>
        public static int MetinSiniri(string tablo, string sutun) => (tablo, sutun) switch
        {
            ("yazarlar", "biyografi") => 2000,
            ("yazarlar", _) => 50,
            ("yayinevleri", "yayinevi_adi" or "eposta") => 100,
            ("yayinevleri", "web_sitesi") => 120,
            ("yayinevleri", "merkez_sehir") => 40,
            ("kategoriler", "kategori_adi") => 60,
            ("kategoriler", "aciklama") => 200,
            ("kutuphane_subeleri", "sube_adi") => 100,
            ("kutuphane_subeleri", "acik_adres") => 250,
            ("kutuphane_subeleri", "sehir" or "ilce") => 40,
            _ => 20 // telefon, raf kodu
        };

        /// <summary>Ortak kaydetme: id verilmezse INSERT, verilirse UPDATE. Çevrimdışı modda aynı değerler satıra yazılır.</summary>
        private (bool Success, string Message) TanimKaydet(string tablo, string idSutunu, int? id, string etiket, string ad, string logAdi, params (string Sutun, object Deger)[] alanlar)
        {
            string Lit(object d) => d == null || d == DBNull.Value ? "NULL" : d is int i ? i.ToString(Inv) : Q(d.ToString());
            bool yeni = id == null;
            if (alanlar.Any(a => a.Deger is string m && m.Length > MetinSiniri(tablo, a.Sutun)))
                return (false, "Girilen metinlerden biri izin verilen uzunluğu aşıyor. Lütfen kısaltıp tekrar deneyin.");
            if (!yeni && Find(tablo, idSutunu, id.Value) == null) return (false, "Güncellenecek kayıt bulunamadı. Lütfen listeden bir kayıt seçin.");

            string sql = yeni
                ? $"INSERT INTO {tablo} ({string.Join(", ", alanlar.Select(a => a.Sutun))}) VALUES ({string.Join(", ", alanlar.Select(a => Lit(a.Deger)))});"
                : $"UPDATE {tablo} SET {string.Join(", ", alanlar.Select(a => $"{a.Sutun} = {Lit(a.Deger)}"))} WHERE {idSutunu} = {id};";
            return Persist(sql, () =>
            {
                DataRow r;
                if (yeni)
                {
                    r = Db.Tables[tablo].NewRow();
                    r[idSutunu] = NextId(tablo, idSutunu);
                    if (r.Table.Columns.Contains("toplam_kitap_sayisi")) r["toplam_kitap_sayisi"] = 0;
                    Db.Tables[tablo].Rows.Add(r);
                }
                else r = Find(tablo, idSutunu, id.Value);
                foreach (var (sutun, deger) in alanlar) r[sutun] = deger ?? DBNull.Value;
                AddAuditLog(yeni ? "INSERT" : "UPDATE", tablo, I(r[idSutunu]), $"{etiket} {(yeni ? "eklendi" : "güncellendi")} ({logAdi})");
            }, $"'{ad}' {(yeni ? "eklendi" : "bilgileri güncellendi")}.");
        }

        private (bool Success, string Message) TanimSil(string tablo, string idSutunu, int id, string etiket, string ad, string logAdi, Action onceden = null) =>
            Persist($"DELETE FROM {tablo} WHERE {idSutunu} = {id};", () =>
            {
                onceden?.Invoke();
                Find(tablo, idSutunu, id)?.Delete();
                Db.Tables[tablo].AcceptChanges();
                AddAuditLog("DELETE", tablo, id, $"{etiket} silindi ({logAdi})");
            }, $"'{ad}' silindi.");

        // ------------------------------------------------------------------ Yazar
        public (bool Success, string Message) SaveAuthor(int? id, string ad, string soyad, string ulke, string dogumYili, string biyografi)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) return (false, "Yazarın adı ve soyadı zorunludur.");
            object yil = DBNull.Value;
            if (!string.IsNullOrWhiteSpace(dogumYili))
            {
                if (!int.TryParse(dogumYili.Trim(), out int y) || y < -3000 || y > DateTime.Today.Year) return (false, "Doğum yılı geçerli bir yıl olmalıdır (örn. 1952). Bilinmiyorsa boş bırakın.");
                yil = y;
            }
            if (Rows("yazarlar").Any(r => I(r["yazar_id"]) != (id ?? 0) && AyniAd($"{r["yazar_ad"]} {r["yazar_soyad"]}", $"{ad.Trim()} {soyad.Trim()}")))
                return (false, $"'{ad.Trim()} {soyad.Trim()}' adlı yazar zaten kayıtlı.");
            return TanimKaydet("yazarlar", "yazar_id", id, "Yazar", $"{ad.Trim()} {soyad.Trim()}", soyad.Trim(),
                ("yazar_ad", ad.Trim()), ("yazar_soyad", soyad.Trim()), ("ulke", Nul(ulke)), ("dogum_yili", yil), ("biyografi", Nul(biyografi)));
        }

        public (bool Success, string Message) DeleteAuthor(int id)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            var r = Find("yazarlar", "yazar_id", id);
            if (r == null) return (false, "Lütfen listeden silinecek yazarı seçin.");
            int adet = Rows("kitap_yazarlari").Count(k => I(k["yazar_id"]) == id);
            if (adet > 0) return (false, $"Bu yazarın katalogda {adet} kitabı var; önce kitapların yazar bilgisi değiştirilmelidir.");
            return TanimSil("yazarlar", "yazar_id", id, "Yazar", $"{r["yazar_ad"]} {r["yazar_soyad"]}", S(r["yazar_soyad"]));
        }

        // ------------------------------------------------------------------ Yayınevi
        public (bool Success, string Message) SavePublisher(int? id, string ad, string telefon, string eposta, string sehir, string web)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            if (string.IsNullOrWhiteSpace(ad)) return (false, "Yayınevi adı zorunludur.");
            if (!string.IsNullOrWhiteSpace(eposta) && !IsValidEmail(eposta)) return (false, "Geçerli bir e-posta adresi girin veya alanı boş bırakın.");
            if (Rows("yayinevleri").Any(r => I(r["yayinevi_id"]) != (id ?? 0) && AyniAd(r["yayinevi_adi"], ad))) return (false, $"'{ad.Trim()}' adlı yayınevi zaten kayıtlı.");
            return TanimKaydet("yayinevleri", "yayinevi_id", id, "Yayınevi", ad.Trim(), ad.Trim(),
                ("yayinevi_adi", ad.Trim()), ("iletisim_tel", Nul(telefon)), ("eposta", Nul(eposta)), ("merkez_sehir", Nul(sehir)), ("web_sitesi", Nul(web)));
        }

        public (bool Success, string Message) DeletePublisher(int id)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            var r = Find("yayinevleri", "yayinevi_id", id);
            if (r == null) return (false, "Lütfen listeden silinecek yayınevini seçin.");
            int adet = Rows("kitaplar").Count(k => I(k["yayinevi_id"]) == id);
            if (adet > 0) return (false, $"Bu yayınevine ait {adet} kitap var; kitapları olan yayınevi silinemez.");
            return TanimSil("yayinevleri", "yayinevi_id", id, "Yayınevi", S(r["yayinevi_adi"]), S(r["yayinevi_adi"]));
        }

        // ------------------------------------------------------------------ Kategori
        public (bool Success, string Message) SaveCategory(int? id, int? ustKategoriId, string ad, string rafKodu, string aciklama)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            if (string.IsNullOrWhiteSpace(ad)) return (false, "Kategori adı zorunludur.");
            if (string.IsNullOrWhiteSpace(rafKodu)) return (false, "Raf kodu zorunludur (örn. RAF-A1).");
            if (Rows("kategoriler").Any(r => I(r["kategori_id"]) != (id ?? 0) && AyniAd(r["kategori_adi"], ad))) return (false, $"'{ad.Trim()}' adlı kategori zaten kayıtlı.");
            int? ust = ustKategoriId > 0 ? ustKategoriId : null;
            // Döngüsel üst kategori kontrolü (A → B → A)
            for (int? cur = ust, adim = 0; cur.HasValue && adim < 100; adim++)
            {
                if (cur == id) return (false, "Bir kategori kendisinin veya kendi alt kategorisinin altına taşınamaz.");
                var y = Find("kategoriler", "kategori_id", cur.Value);
                cur = y == null || y["ust_kategori_id"] == DBNull.Value ? null : I(y["ust_kategori_id"]);
            }
            return TanimKaydet("kategoriler", "kategori_id", id, "Kategori", ad.Trim(), ad.Trim(),
                ("ust_kategori_id", ust.HasValue ? ust.Value : DBNull.Value), ("kategori_adi", ad.Trim()), ("raf_kodu", rafKodu.Trim()), ("aciklama", Nul(aciklama)));
        }

        public (bool Success, string Message) DeleteCategory(int id)
        {
            string yetki = TanimYetkisi();
            if (yetki != null) return (false, yetki);
            var r = Find("kategoriler", "kategori_id", id);
            if (r == null) return (false, "Lütfen listeden silinecek kategoriyi seçin.");
            int adet = Rows("kitaplar").Count(k => I(k["kategori_id"]) == id);
            if (adet > 0) return (false, $"Bu kategoride {adet} kitap var; kitabı olan kategori silinemez.");
            int alt = Rows("kategoriler").Count(k => I(k["ust_kategori_id"]) == id);
            if (alt > 0) return (false, $"Bu kategorinin {alt} alt kategorisi var; önce alt kategoriler taşınmalı veya silinmelidir.");
            return TanimSil("kategoriler", "kategori_id", id, "Kategori", S(r["kategori_adi"]), S(r["kategori_adi"]));
        }

        // ------------------------------------------------------------------ Şube
        public (bool Success, string Message) SaveBranch(int? id, string ad, string sehir, string ilce, string adres, string telefon)
        {
            string yetki = TanimYetkisi(yalnizcaYonetici: true);
            if (yetki != null) return (false, yetki);
            if (string.IsNullOrWhiteSpace(ad)) return (false, "Şube adı zorunludur.");
            if (string.IsNullOrWhiteSpace(sehir) || string.IsNullOrWhiteSpace(ilce)) return (false, "Şehir ve ilçe alanları zorunludur.");
            if (Rows("kutuphane_subeleri").Any(r => I(r["sube_id"]) != (id ?? 0) && AyniAd(r["sube_adi"], ad))) return (false, $"'{ad.Trim()}' adlı şube zaten kayıtlı.");
            return TanimKaydet("kutuphane_subeleri", "sube_id", id, "Şube", ad.Trim(), ad.Trim(),
                ("sube_adi", ad.Trim()), ("sehir", sehir.Trim()), ("ilce", ilce.Trim()), ("acik_adres", Nul(adres)), ("telefon", Nul(telefon)));
        }

        public (bool Success, string Message) DeleteBranch(int id)
        {
            string yetki = TanimYetkisi(yalnizcaYonetici: true);
            if (yetki != null) return (false, yetki);
            var r = Find("kutuphane_subeleri", "sube_id", id);
            if (r == null) return (false, "Lütfen listeden silinecek şubeyi seçin.");
            int kitap = Rows("kitaplar").Count(k => I(k["sube_id"]) == id), personel = Rows("personeller").Count(p => I(p["sube_id"]) == id);
            if (kitap > 0 || personel > 0) return (false, $"Bu şubede {kitap} kitap ve {personel} personel kaydı var. Önce bunlar başka bir şubeye aktarılmalıdır.");
            return TanimSil("kutuphane_subeleri", "sube_id", id, "Şube", S(r["sube_adi"]), S(r["sube_adi"]));
        }
    }
}
