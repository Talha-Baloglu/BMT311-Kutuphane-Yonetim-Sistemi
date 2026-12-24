using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;

namespace KutuphaneYonetimSistemi.Database
{
    /// <summary>
    /// "Raporlar ve Kayıtlar" sayfasının veri kaynağı. PostgreSQL bağlıyken raporlar veritabanındaki
    /// vw_rapor_* görünümlerinden (JOIN / GROUP BY sorguları) okunur; çevrimdışı modda aynı satırlar
    /// yerel tablolardan LINQ ile üretilir. Biçimlendirme her iki kaynak için ortaktır.
    /// </summary>
    public partial class PgDatabaseService
    {
        private sealed class RaporTanimi
        {
            public string Baslik;
            public string Sql;
            public Type[] HamTipler;
            public Func<IEnumerable<object[]>> Yerel;
            public (string Ad, Type Tip)[] Sutunlar;
            public Func<object[], int, object[]> Bicim;
        }

        private static readonly Type TI = typeof(int), TS = typeof(string), TD = typeof(DateTime), TM = typeof(decimal), TB = typeof(bool);

        /// <summary>Raporun başlığını ve tablosunu döndürür. 4 numaralı rapor maaş içerdiği için yalnızca yöneticiye açıktır.</summary>
        /// <param name="yerelKaynak">true ise PostgreSQL bağlı olsa bile yerel (LINQ) kaynak kullanılır; testlerde iki kaynağı karşılaştırmak içindir.</param>
        public (string Baslik, DataTable Tablo) GetReport(int raporNo, bool yerelKaynak = false)
        {
            if (raporNo == 4 && CurrentUser?.IsAdmin == false) return ("", new DataTable());
            var tanim = RaporTanimiGetir(raporNo);
            var tablo = new DataTable();
            foreach (var (ad, tip) in tanim.Sutunlar) tablo.Columns.Add(ad, tip);

            List<object[]> satirlar = null;
            if (IsPostgresLiveConnected && !yerelKaynak)
            {
                LastExecutedSql = tanim.Sql + ";";
                if (RunPsql(DatabaseName, $"COPY ({tanim.Sql}) TO STDOUT WITH (FORMAT csv);\n", 15000, out string csv, out _) == 0)
                    satirlar = ParseCsv(csv).Where(r => r.Count == tanim.HamTipler.Length)
                        .Select(r => r.Select((h, i) => ConvertCsvValue(h, tanim.HamTipler[i])).ToArray()).ToList();
            }
            satirlar ??= tanim.Yerel().ToList();

            int sira = 0;
            foreach (var satir in satirlar) tablo.Rows.Add(tanim.Bicim(satir, ++sira));
            return (tanim.Baslik, tablo);
        }

        private static string Gun(object tarih) => tarih == null || tarih == DBNull.Value ? "-" : Convert.ToDateTime(tarih).ToString("dd.MM.yyyy");
        private static object Bos(object deger, string yerine) => deger == null || deger == DBNull.Value || S(deger).Length == 0 ? yerine : deger;

        private RaporTanimi RaporTanimiGetir(int raporNo)
        {
            Dictionary<int, DataRow> Harita(string tablo, string anahtar) => Rows(tablo).ToDictionary(r => I(r[anahtar]));
            string AdSoyad(DataRow k) => k == null ? "" : $"{k["ad"]} {k["soyad"]}";

            switch (raporNo)
            {
                case 1:
                    return new RaporTanimi
                    {
                        Baslik = "Geciken Ödünçler ve Ödenmemiş Cezalar",
                        Sql = "SELECT odunc_id, uye, telefon, kitap_adi, son_iade_tarihi, gecikme_gun, ceza_tutari, tahmini_mi FROM vw_rapor_geciken_ve_cezali ORDER BY son_iade_tarihi, odunc_id",
                        HamTipler = new[] { TI, TS, TS, TS, TD, TI, TM, TB },
                        Yerel = () =>
                        {
                            var kul = Harita("kullanicilar", "kullanici_id"); var uye = Harita("uyeler", "uye_id"); var kit = Harita("kitaplar", "kitap_id");
                            var ceza = Harita("cezalar", "odunc_id");
                            return from o in Rows("odunc_islemleri")
                                   let c = ceza.GetValueOrDefault(I(o["odunc_id"]))
                                   let son = Convert.ToDateTime(o["son_iade_tarihi"])
                                   where (S(o["odunc_durumu"]) != "İade Edildi" && son < DateTime.Today) || (c != null && !B(c["odeme_durumu"]))
                                   orderby son, I(o["odunc_id"])
                                   let k = kul.GetValueOrDefault(I(uye[I(o["uye_id"])]["kullanici_id"]))
                                   let gun = c != null ? I(c["gecikme_gun_sayisi"]) : (DateTime.Today - son).Days
                                   select new object[] { I(o["odunc_id"]), AdSoyad(k), k?["telefon"], kit[I(o["kitap_id"])]["kitap_adi"], son, gun,
                                                         c != null ? M(c["toplam_ceza_tutari"]) : gun * GunlukCezaTutari, c == null };
                        },
                        Sutunlar = new[] { ("İşlem No", TI), ("Üye", TS), ("Telefon", TS), ("Kitap", TS), ("Son İade", TS), ("Gecikme (Gün)", TI), ("Ceza Tutarı", TS), ("Durum", TS) },
                        Bicim = (r, _) => new[] { r[0], r[1], Bos(r[2], "-"), r[3], Gun(r[4]), r[5], $"{M(r[6]):N2} TL" + (B(r[7]) ? " (tahmini)" : ""),
                                                  B(r[7]) ? "İade edilmedi — gecikmiş" : "İade edildi — ceza ödenmedi" }
                    };
                case 2:
                    return new RaporTanimi
                    {
                        Baslik = "Kitap ve Yazar Eşleşme Listesi",
                        Sql = "SELECT kitap_id, isbn, kitap_adi, yazar, ulke, katki_rolu FROM vw_rapor_kitap_yazar ORDER BY kitap_id, yazar_sirasi",
                        HamTipler = new[] { TI, TS, TS, TS, TS, TS },
                        Yerel = () =>
                        {
                            var kit = Harita("kitaplar", "kitap_id"); var yaz = Harita("yazarlar", "yazar_id");
                            return from ky in Rows("kitap_yazarlari")
                                   orderby I(ky["kitap_id"]), I(ky["yazar_sirasi"])
                                   let k = kit[I(ky["kitap_id"])]
                                   let y = yaz[I(ky["yazar_id"])]
                                   select new[] { k["kitap_id"], k["isbn"], k["kitap_adi"], $"{y["yazar_ad"]} {y["yazar_soyad"]}", y["ulke"], ky["katki_rolu"] };
                        },
                        Sutunlar = new[] { ("Kitap No", TI), ("ISBN", TS), ("Kitap Adı", TS), ("Yazar", TS), ("Ülke", TS), ("Katkı Rolü", TS) },
                        Bicim = (r, _) => new[] { r[0], r[1], r[2], r[3], Bos(r[4], "-"), r[5] }
                    };
                case 3:
                    return new RaporTanimi
                    {
                        Baslik = "Şube Bazlı Kitap, Nüsha ve Personel Özeti",
                        Sql = "SELECT sube_id, sube_adi, konum, kitap_sayisi, toplam_nusha, raftaki_nusha, aktif_personel FROM vw_rapor_sube_envanter ORDER BY sube_id",
                        HamTipler = new[] { TI, TS, TS, TI, TI, TI, TI },
                        Yerel = () =>
                        {
                            var kul = Harita("kullanicilar", "kullanici_id");
                            return from s in Rows("kutuphane_subeleri")
                                   orderby I(s["sube_id"])
                                   let kitaplar = Rows("kitaplar").Where(k => I(k["sube_id"]) == I(s["sube_id"])).ToList()
                                   select new object[] { s["sube_id"], s["sube_adi"], $"{s["sehir"]} / {s["ilce"]}", kitaplar.Count, s["toplam_kitap_sayisi"], kitaplar.Sum(k => I(k["mevcut_adet"])),
                                                         Rows("personeller").Count(p => I(p["sube_id"]) == I(s["sube_id"]) && B(kul[I(p["kullanici_id"])]["aktif_mi"])) };
                        },
                        Sutunlar = new[] { ("Şube No", TI), ("Şube Adı", TS), ("Şehir / İlçe", TS), ("Kitap Sayısı", TI), ("Toplam Nüsha", TI), ("Raftaki Nüsha", TI), ("Aktif Personel", TI) },
                        Bicim = (r, _) => r
                    };
                case 4:
                    return new RaporTanimi
                    {
                        Baslik = "Kütüphane Personelleri ve Yöneticileri",
                        Sql = "SELECT personel_id, sicil_no, ad_soyad, unvan, sube_adi, yonetici, maas, ise_giris_tarihi, hizmet_yili, aktif_mi FROM vw_rapor_personel ORDER BY personel_id",
                        HamTipler = new[] { TI, TS, TS, TS, TS, TS, TM, TD, TI, TB },
                        Yerel = () =>
                        {
                            var kul = Harita("kullanicilar", "kullanici_id"); var per = Harita("personeller", "personel_id"); var sube = Harita("kutuphane_subeleri", "sube_id");
                            return from p in Rows("personeller")
                                   orderby I(p["personel_id"])
                                   let k = kul[I(p["kullanici_id"])]
                                   let y = per.GetValueOrDefault(I(p["yonetici_id"]))
                                   select new[] { p["personel_id"], p["sicil_no"], AdSoyad(k), p["unvan"], sube[I(p["sube_id"])]["sube_adi"],
                                                  y == null ? DBNull.Value : AdSoyad(kul[I(y["kullanici_id"])]), p["maas"], p["ise_giris_tarihi"],
                                                  YasHesapla(Convert.ToDateTime(p["ise_giris_tarihi"])), k["aktif_mi"] };
                        },
                        Sutunlar = new[] { ("No", TI), ("Sicil No", TS), ("Ad Soyad", TS), ("Görev Unvanı", TS), ("Görev Şubesi", TS), ("Birim Yöneticisi", TS), ("Maaş", TS), ("İşe Giriş", TS), ("Hizmet", TS), ("Hesap", TS) },
                        Bicim = (r, _) => new[] { r[0], r[1], r[2], r[3], r[4], Bos(r[5], "—"), $"{M(r[6]):N2} TL", Gun(r[7]), $"{I(r[8])} yıl", B(r[9]) ? "Aktif" : "Pasif" }
                    };
                case 5:
                    return new RaporTanimi
                    {
                        Baslik = "Üst ve Alt Kitap Kategorileri",
                        Sql = "SELECT kategori_id, ust_kategori, kategori_adi, raf_kodu, aciklama FROM vw_rapor_kategori ORDER BY kategori_id",
                        HamTipler = new[] { TI, TS, TS, TS, TS },
                        Yerel = () =>
                        {
                            var kat = Harita("kategoriler", "kategori_id");
                            return from k in Rows("kategoriler")
                                   orderby I(k["kategori_id"])
                                   select new[] { k["kategori_id"], kat.GetValueOrDefault(I(k["ust_kategori_id"]))?["kategori_adi"], k["kategori_adi"], k["raf_kodu"], k["aciklama"] };
                        },
                        Sutunlar = new[] { ("Kategori No", TI), ("Üst Kategori", TS), ("Kategori Adı", TS), ("Raf Kodu", TS), ("Açıklama", TS) },
                        Bicim = (r, _) => new[] { r[0], Bos(r[1], "Ana Kategori"), r[2], r[3], Bos(r[4], "-") }
                    };
                case 6:
                    return new RaporTanimi
                    {
                        Baslik = "En Çok Ödünç Alınan ve En Beğenilen Kitaplar",
                        Sql = "SELECT kitap_adi, toplam_odunc, aktif_odunc, bekleyen_rezervasyon, ortalama_puan, yorum_sayisi FROM vw_rapor_populer_kitap ORDER BY toplam_odunc DESC, COALESCE(ortalama_puan, 0) DESC, kitap_id",
                        HamTipler = new[] { TS, TI, TI, TI, TM, TI },
                        Yerel = () =>
                        {
                            var odunc = Rows("odunc_islemleri").ToLookup(o => I(o["kitap_id"])); var rez = Rows("rezervasyonlar").ToLookup(r => I(r["kitap_id"]));
                            var yorum = Rows("kitap_yorumlari").ToLookup(y => I(y["kitap_id"]));
                            return from k in Rows("kitaplar")
                                   let id = I(k["kitap_id"])
                                   let puan = yorum[id].Any() ? Math.Round(yorum[id].Average(y => (decimal)I(y["puan"])), 2, MidpointRounding.AwayFromZero) : 0m
                                   orderby odunc[id].Count() descending, puan descending, id
                                   select new object[] { k["kitap_adi"], odunc[id].Count(), odunc[id].Count(o => S(o["odunc_durumu"]) != "İade Edildi"),
                                                         rez[id].Count(r => S(r["rezervasyon_durumu"]) == "Beklemede"), puan, yorum[id].Count() };
                        },
                        Sutunlar = new[] { ("Sıra", TI), ("Kitap Adı", TS), ("Toplam Ödünç", TI), ("Şu An Ödünçte", TI), ("Bekleyen Talep", TI), ("Ortalama Puan", TS), ("Yorum Sayısı", TI) },
                        Bicim = (r, sira) => new[] { sira, r[0], r[1], r[2], r[3], I(r[5]) > 0 ? $"⭐ {M(r[4]):F1}" : "-", r[5] }
                    };
                case 7:
                    return new RaporTanimi
                    {
                        Baslik = "Üyelerin Ödünç, Limit ve Borç Durumu",
                        Sql = "SELECT uyelik_no, ad_soyad, uyelik_tipi, aktif_odunc_sayisi, max_odunc, toplam_ceza_borcu, aktif_mi FROM vw_uye_ozet ORDER BY toplam_ceza_borcu DESC, aktif_odunc_sayisi DESC, uye_id",
                        HamTipler = new[] { TS, TS, TS, TI, TI, TM, TB },
                        Yerel = () =>
                        {
                            var kul = Harita("kullanicilar", "kullanici_id");
                            return from u in Rows("uyeler")
                                   orderby M(u["toplam_ceza_borcu"]) descending, I(u["aktif_odunc_sayisi"]) descending, I(u["uye_id"])
                                   let k = kul[I(u["kullanici_id"])]
                                   select new[] { u["uyelik_no"], AdSoyad(k), u["uyelik_tipi"], u["aktif_odunc_sayisi"], GetUyelikKurali(S(u["uyelik_tipi"])).MaxOdunc, u["toplam_ceza_borcu"], k["aktif_mi"] };
                        },
                        Sutunlar = new[] { ("Üyelik No", TS), ("Ad Soyad", TS), ("Üyelik Türü", TS), ("Ödünçteki", TI), ("Ödünç Limiti", TI), ("Ceza Borcu", TS), ("Hesap", TS) },
                        Bicim = (r, _) => new[] { r[0], r[1], r[2], r[3], r[4], $"{M(r[5]):N2} TL", B(r[6]) ? "Aktif" : "Pasif" }
                    };
                default:
                    throw new ArgumentOutOfRangeException(nameof(raporNo));
            }
        }
    }
}
