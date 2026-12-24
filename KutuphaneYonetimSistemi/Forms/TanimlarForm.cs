using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;
using KutuphaneYonetimSistemi.Database;

namespace KutuphaneYonetimSistemi.Forms
{
    /// <summary>Katalog tanım kayıtlarının yönetildiği pencere: yazar, yayınevi, kategori ve (yalnızca yönetici) şube ekleme, güncelleme, silme.</summary>
    public class TanimlarForm : ThemedDialog
    {
        public enum Bolum { Yazar, Yayinevi, Kategori, Sube }

        private readonly PgDatabaseService _db;
        private readonly DataGridView _dgv;
        private readonly TextBox _txtAra;
        private readonly Panel _pnlForm;
        private readonly Dictionary<Bolum, RoundedButton> _sekmeler = new();
        private readonly Dictionary<string, Control> _alanlar = new();
        private Bolum _bolum;
        private int _seciliId;
        private bool _yukleniyor;

        /// <summary>Pencere açıkken en az bir kayıt değiştiyse true olur; ana ekran buna göre yenilenir.</summary>
        public bool Degisti { get; private set; }

        public TanimlarForm(PgDatabaseService db, Bolum ilkBolum, Func<DataGridView> tabloUret) : base("Katalog Tanım Kayıtları", 980, 560)
        {
            _db = db;
            var adlar = new List<(Bolum B, string Ad)> { (Bolum.Yazar, "✍️  Yazarlar"), (Bolum.Yayinevi, "🏢  Yayınevleri"), (Bolum.Kategori, "🗂️  Kategoriler") };
            if (db.CurrentUser?.IsAdmin == true) adlar.Add((Bolum.Sube, "🏛️  Şubeler"));
            int x = 20;
            foreach (var (b, ad) in adlar)
            {
                _sekmeler[b] = Dugme(ad, x, 16, 150, null, () => BolumAc(b));
                x += 158;
            }

            Etiket("🔍 Ara:", 20, 70, kalin: true);
            _txtAra = new TextBox { Location = new Point(76, 66), Width = 260 };
            _txtAra.TextChanged += (s, e) => TabloyuDoldur();
            Controls.Add(_txtAra);

            var pnlTablo = new Panel { Location = new Point(20, 102), Size = new Size(560, 436) };
            _dgv = tabloUret();
            _dgv.MultiSelect = false;
            _dgv.SelectionChanged += (s, e) => { if (!_yukleniyor) FormuDoldur(); };
            pnlTablo.Controls.Add(_dgv);
            Controls.Add(pnlTablo);

            _pnlForm = new Panel { Location = new Point(600, 102), Size = new Size(360, 436) };
            Controls.Add(_pnlForm);
            BolumAc(ilkBolum);
        }

        private IEnumerable<DataRow> T(string ad) => _db.Db.Tables[ad].AsEnumerable();
        private static int Int(object v) => v == null || v == DBNull.Value ? 0 : Convert.ToInt32(v);

        private (string Tablo, string Id, (string Etiket, string Sutun)[] Alanlar) Tanim => _bolum switch
        {
            Bolum.Yazar => ("yazarlar", "yazar_id", new[] { ("Adı *", "yazar_ad"), ("Soyadı *", "yazar_soyad"), ("Ülke", "ulke"), ("Doğum Yılı", "dogum_yili"), ("Biyografi", "biyografi") }),
            Bolum.Yayinevi => ("yayinevleri", "yayinevi_id", new[] { ("Yayınevi Adı *", "yayinevi_adi"), ("Telefon", "iletisim_tel"), ("E-Posta", "eposta"), ("Merkez Şehir", "merkez_sehir"), ("Web Sitesi", "web_sitesi") }),
            Bolum.Kategori => ("kategoriler", "kategori_id", new[] { ("Kategori Adı *", "kategori_adi"), ("Üst Kategori", "ust_kategori_id"), ("Raf Kodu *", "raf_kodu"), ("Açıklama", "aciklama") }),
            _ => ("kutuphane_subeleri", "sube_id", new[] { ("Şube Adı *", "sube_adi"), ("Şehir *", "sehir"), ("İlçe *", "ilce"), ("Açık Adres", "acik_adres"), ("Telefon", "telefon") })
        };

        private void BolumAc(Bolum b)
        {
            _bolum = b;
            _seciliId = 0;
            foreach (var (k, btn) in _sekmeler)
            {
                btn.BackColor = k == b ? Color.FromArgb(37, 99, 235) : ThemeState.IsDarkMode ? Color.FromArgb(51, 65, 85) : Color.FromArgb(226, 232, 240);
                btn.ForeColor = k == b || ThemeState.IsDarkMode ? Color.White : Color.FromArgb(51, 65, 85);
            }

            float o = _pnlForm.Width / 360f; // pencere ölçeklendikten sonra bölüm değiştirilirse alanlar da aynı oranda büyür
            int P(int v) => (int)Math.Round(v * o);
            _pnlForm.SuspendLayout();
            foreach (Control c in _pnlForm.Controls.Cast<Control>().ToList()) c.Dispose();
            _alanlar.Clear();
            int y = 4;
            foreach (var (etiket, sutun) in Tanim.Alanlar)
            {
                _pnlForm.Controls.Add(new Label { Text = etiket, UseMnemonic = false, Font = new Font("Segoe UI", 9F, FontStyle.Bold), Location = new Point(0, P(y + 4)), AutoSize = true });
                bool cokSatir = sutun is "biyografi" or "aciklama" or "acik_adres";
                Control giris = sutun == "ust_kategori_id"
                    ? new ThemedComboBox { Location = new Point(P(118), P(y)), Width = P(240) }
                    : new TextBox { Location = new Point(P(118), P(y)), Width = P(240), Multiline = cokSatir, ScrollBars = cokSatir ? ScrollBars.Vertical : ScrollBars.None, MaxLength = PgDatabaseService.MetinSiniri(Tanim.Tablo, sutun) };
                if (cokSatir) giris.Height = P(70);
                _alanlar[sutun] = giris;
                _pnlForm.Controls.Add(giris);
                y += cokSatir ? 80 : 36;
            }
            y += 6;
            RoundedButton B(string metin, int x, int yy, int w, Color renk, Action t)
            {
                var d = new RoundedButton { Text = metin, CornerRadius = 10, Font = new Font("Segoe UI", 9F, FontStyle.Bold), BackColor = renk, ForeColor = Color.White, Location = new Point(P(x), P(yy)), Size = new Size(P(w), P(36)) };
                d.Click += (s, e) => t();
                _pnlForm.Controls.Add(d);
                return d;
            }
            B("Yeni Ekle", 0, y, 114, Color.FromArgb(22, 163, 74), () => Kaydet(null));
            B("Güncelle", 122, y, 114, Color.FromArgb(37, 99, 235), () => { if (SeciliVarMi()) Kaydet(_seciliId); });
            B("Sil", 244, y, 114, Color.FromArgb(220, 38, 38), Sil);
            y += 44;
            B("Formu Temizle", 0, y, 358, Color.FromArgb(100, 116, 139), Temizle);
            y += 46;
            _pnlForm.Controls.Add(new Label
            {
                Text = "* zorunlu alan. Kitabı veya personeli bulunan kayıtlar silinemez.",
                Tag = "muted", UseMnemonic = false, Font = new Font("Segoe UI", 8.5F), Location = new Point(0, P(y)), Size = new Size(P(358), P(36))
            });
            ThemeApplier.Apply(_pnlForm);
            _pnlForm.ResumeLayout();

            _yukleniyor = true;
            _txtAra.Text = "";
            _yukleniyor = false;
            TabloyuDoldur();
        }

        private void TabloyuDoldur()
        {
            if (_yukleniyor || _dgv == null) return;
            var dt = new DataTable();
            dt.Columns.Add("No", typeof(int));
            void Kolon(params string[] adlar) { foreach (var a in adlar) dt.Columns.Add(a, a is "Kitap" or "Personel" ? typeof(int) : typeof(string)); }
            int Say(string tablo, string sutun, int id) => T(tablo).Count(r => Int(r[sutun]) == id);
            switch (_bolum)
            {
                case Bolum.Yazar:
                    Kolon("Yazar", "Ülke", "Doğum Yılı", "Kitap");
                    foreach (var r in T("yazarlar"))
                        dt.Rows.Add(r["yazar_id"], $"{r["yazar_ad"]} {r["yazar_soyad"]}", r["ulke"], r["dogum_yili"].ToString(), Say("kitap_yazarlari", "yazar_id", Int(r["yazar_id"])));
                    break;
                case Bolum.Yayinevi:
                    Kolon("Yayınevi", "Merkez Şehir", "Telefon", "Kitap");
                    foreach (var r in T("yayinevleri"))
                        dt.Rows.Add(r["yayinevi_id"], r["yayinevi_adi"], r["merkez_sehir"], r["iletisim_tel"], Say("kitaplar", "yayinevi_id", Int(r["yayinevi_id"])));
                    break;
                case Bolum.Kategori:
                    Kolon("Kategori", "Üst Kategori", "Raf Kodu", "Kitap");
                    var adlar = T("kategoriler").ToDictionary(r => Int(r["kategori_id"]), r => r["kategori_adi"].ToString());
                    foreach (var r in T("kategoriler"))
                        dt.Rows.Add(r["kategori_id"], r["kategori_adi"], adlar.GetValueOrDefault(Int(r["ust_kategori_id"]), "—"), r["raf_kodu"], Say("kitaplar", "kategori_id", Int(r["kategori_id"])));
                    break;
                default:
                    Kolon("Şube", "Şehir / İlçe", "Telefon", "Kitap", "Personel");
                    foreach (var r in T("kutuphane_subeleri"))
                        dt.Rows.Add(r["sube_id"], r["sube_adi"], $"{r["sehir"]} / {r["ilce"]}", r["telefon"], Say("kitaplar", "sube_id", Int(r["sube_id"])), Say("personeller", "sube_id", Int(r["sube_id"])));
                    break;
            }
            foreach (var r in dt.AsEnumerable().Where(r => !AramaMetni.Eslesir(_txtAra.Text, r.ItemArray.Skip(1).Select(v => v.ToString()).ToArray())).ToList())
                dt.Rows.Remove(r);

            _yukleniyor = true;
            _dgv.DataSource = dt;
            MainForm.AutoFitColumns(_dgv);
            foreach (DataGridViewRow r in _dgv.Rows)
                if (Int(r.Cells[0].Value) == _seciliId) { _dgv.CurrentCell = r.Cells[1]; break; }
            _yukleniyor = false;
            FormuDoldur();
        }

        private void FormuDoldur()
        {
            _seciliId = _dgv.CurrentRow == null ? 0 : Int(_dgv.CurrentRow.Cells[0].Value);
            var t = Tanim;
            var kayit = T(t.Tablo).FirstOrDefault(r => Int(r[t.Id]) == _seciliId);
            if (_alanlar.GetValueOrDefault("ust_kategori_id") is ComboBox cmb)
            {
                var dt = new DataTable();
                dt.Columns.Add("id", typeof(int));
                dt.Columns.Add("ad", typeof(string));
                dt.Rows.Add(0, "— Ana kategori —");
                foreach (var r in T("kategoriler").Where(r => Int(r["kategori_id"]) != _seciliId)) dt.Rows.Add(r["kategori_id"], r["kategori_adi"]);
                cmb.DataSource = dt;
                cmb.DisplayMember = "ad";
                cmb.ValueMember = "id";
                cmb.SelectedValue = kayit == null ? 0 : Int(kayit["ust_kategori_id"]);
            }
            foreach (var (sutun, giris) in _alanlar)
                if (giris is TextBox txt) txt.Text = kayit?[sutun].ToString() ?? "";
        }

        private void Temizle()
        {
            _yukleniyor = true;
            _dgv.ClearSelection();
            _yukleniyor = false;
            _seciliId = 0;
            foreach (var giris in _alanlar.Values)
                if (giris is TextBox txt) txt.Text = ""; else if (giris is ComboBox c && c.Items.Count > 0) c.SelectedIndex = 0;
            _alanlar.Values.FirstOrDefault()?.Focus();
        }

        private bool SeciliVarMi()
        {
            if (_seciliId > 0) return true;
            MessageBox.Show(this, "Lütfen listeden bir kayıt seçin.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        private void Kaydet(int? id)
        {
            string M(string sutun) => _alanlar[sutun].Text;
            var res = _bolum switch
            {
                Bolum.Yazar => _db.SaveAuthor(id, M("yazar_ad"), M("yazar_soyad"), M("ulke"), M("dogum_yili"), M("biyografi")),
                Bolum.Yayinevi => _db.SavePublisher(id, M("yayinevi_adi"), M("iletisim_tel"), M("eposta"), M("merkez_sehir"), M("web_sitesi")),
                Bolum.Kategori => _db.SaveCategory(id, Int(((ComboBox)_alanlar["ust_kategori_id"]).SelectedValue), M("kategori_adi"), M("raf_kodu"), M("aciklama")),
                _ => _db.SaveBranch(id, M("sube_adi"), M("sehir"), M("ilce"), M("acik_adres"), M("telefon"))
            };
            if (res.Success && id == null)
            {
                var t = Tanim;
                _seciliId = T(t.Tablo).Max(r => Int(r[t.Id])); // yeni eklenen kayıt seçili gelsin
                _yukleniyor = true;
                _txtAra.Text = "";
                _yukleniyor = false;
            }
            Sonuc(res);
        }

        private void Sil()
        {
            if (!SeciliVarMi()) return;
            string ad = _dgv.CurrentRow?.Cells[1].Value?.ToString();
            if (MessageBox.Show(this, $"'{ad}' kaydı silinecek. Emin misiniz?", "Kayıt Silme", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
            Sonuc(_bolum switch
            {
                Bolum.Yazar => _db.DeleteAuthor(_seciliId),
                Bolum.Yayinevi => _db.DeletePublisher(_seciliId),
                Bolum.Kategori => _db.DeleteCategory(_seciliId),
                _ => _db.DeleteBranch(_seciliId)
            });
        }

        private void Sonuc((bool Success, string Message) res)
        {
            if (res.Success) { Degisti = true; TabloyuDoldur(); }
            MessageBox.Show(this, res.Message, Text, MessageBoxButtons.OK, res.Success ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
    }

    /// <summary>Kitabın yazarlarının sırasıyla seçildiği pencere. Birden fazla yazarda ilk sıradaki "Baş Yazar" olur.</summary>
    public class YazarSecForm : ThemedDialog
    {
        private sealed record Yazar(int Id, string Ad) { public override string ToString() => Ad; }

        private readonly List<Yazar> _tumu;
        private readonly ListBox _lstTumu, _lstSecili;
        private readonly TextBox _txtAra;

        public List<int> SeciliIdler => _lstSecili.Items.Cast<Yazar>().Select(y => y.Id).ToList();

        public YazarSecForm(IEnumerable<(int Id, string Ad)> yazarlar, IEnumerable<int> secili) : base("Kitabın Yazarlarını Seçin", 640, 420)
        {
            _tumu = yazarlar.Select(y => new Yazar(y.Id, y.Ad)).ToList();
            Etiket("Kayıtlı Yazarlar", 20, 16, kalin: true);
            _txtAra = new TextBox { Location = new Point(20, 40), Width = 250, PlaceholderText = "Yazar ara..." };
            _lstTumu = new ListBox { Location = new Point(20, 72), Size = new Size(250, 270), IntegralHeight = false };
            Etiket("Kitabın Yazarları (sırasıyla)", 370, 16, kalin: true);
            _lstSecili = new ListBox { Location = new Point(370, 40), Size = new Size(250, 302), IntegralHeight = false };
            Controls.AddRange(new Control[] { _txtAra, _lstTumu, _lstSecili });
            foreach (int id in secili) if (_tumu.FirstOrDefault(y => y.Id == id) is { } y) _lstSecili.Items.Add(y);

            Dugme("Ekle  ▶", 280, 120, 80, Color.FromArgb(22, 163, 74), Ekle);
            Dugme("◀  Çıkar", 280, 164, 80, Color.FromArgb(220, 38, 38), Cikar);
            Dugme("▲ Yukarı", 280, 208, 80, Color.FromArgb(71, 85, 105), Yukari);
            Dugme("Tamam", 370, 364, 150, Color.FromArgb(37, 99, 235), () =>
            {
                if (_lstSecili.Items.Count == 0)
                {
                    MessageBox.Show(this, "Kitabın en az bir yazarı olmalıdır.", "Uyarı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
            });
            CancelButton = Dugme("Vazgeç", 528, 364, 92, null, () => DialogResult = DialogResult.Cancel);
            Etiket("Listede olmayan yazarı 'Yazar, Yayınevi ve Kategori Kayıtları' penceresinden ekleyebilirsiniz.", 20, 362, tag: "muted", boyut: new Size(330, 40));
            _txtAra.TextChanged += (s, e) => Doldur();
            _lstTumu.DoubleClick += (s, e) => Ekle();
            _lstSecili.DoubleClick += (s, e) => Cikar();
            Doldur();
        }

        private void Doldur()
        {
            var secili = SeciliIdler;
            _lstTumu.BeginUpdate();
            _lstTumu.Items.Clear();
            _lstTumu.Items.AddRange(_tumu.Where(y => !secili.Contains(y.Id) && AramaMetni.Eslesir(_txtAra.Text, y.Ad)).ToArray<object>());
            _lstTumu.EndUpdate();
        }

        private void Ekle() { if (_lstTumu.SelectedItem is Yazar y) { _lstSecili.Items.Add(y); Doldur(); } }
        private void Cikar() { if (_lstSecili.SelectedItem is Yazar y) { _lstSecili.Items.Remove(y); Doldur(); } }
        private void Yukari()
        {
            int i = _lstSecili.SelectedIndex;
            if (i <= 0) return;
            var y = _lstSecili.Items[i];
            _lstSecili.Items.RemoveAt(i);
            _lstSecili.Items.Insert(i - 1, y);
            _lstSecili.SelectedIndex = i - 1;
        }
    }
}
