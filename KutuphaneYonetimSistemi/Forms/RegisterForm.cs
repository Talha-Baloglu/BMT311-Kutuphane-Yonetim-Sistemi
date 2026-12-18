using System;
using System.Drawing;
using System.Windows.Forms;
using KutuphaneYonetimSistemi.Database;

namespace KutuphaneYonetimSistemi.Forms
{
    /// <summary>
    /// Okuyucu üye kayıt (Sign Up) formu. Kayıt, CALL sp_uye_kayit(...) ile kullanicilar ve uyeler
    /// tablolarına tek transaction içinde eklenir. Kendi kendine kayıt olan kişi yalnızca 'Standart'
    /// veya 'Öğrenci' üyeliği seçebilir; Akademisyen/VIP gibi ayrıcalıklı türleri görevli atar.
    /// </summary>
    public class RegisterForm : Form
    {
        private readonly PgDatabaseService _db;
        private TextBox _txtAd, _txtSoyad, _txtTc, _txtTelefon, _txtEposta, _txtIl, _txtIlce, _txtAdres;
        private TextBox _txtKullaniciAdi, _txtSifre, _txtSifreTekrar;
        private DateTimePicker _dtpDogum;
        private ComboBox _cmbTip;
        private Label _lblTipBilgi;
        private CheckBox _chkSifreGoster, _chkKvkk;

        public string RegisteredUsername { get; private set; }

        public RegisterForm(PgDatabaseService db)
        {
            _db = db;
            BuildUi();
        }

        private void BuildUi()
        {
            Text = "Kütüphane Üyelik Başvurusu";
            ClientSize = new Size(600, 700);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            BackColor = ThemeState.CardBg;
            ForeColor = ThemeState.TextPrimary;
            Font = new Font("Segoe UI", 9.5F);
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;

            Controls.Add(new Label
            {
                Text = "Yeni Üye Kaydı",
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                Location = new Point(28, 16),
                AutoSize = true
            });
            Controls.Add(new Label
            {
                Text = "Bilgileriniz kimlik doğrulaması ve ödünç işlemleri için kullanılır. (*) zorunlu alan",
                ForeColor = ThemeState.TextMuted,
                Location = new Point(30, 52),
                AutoSize = true
            });

            int xL = 30, xR = 310, w = 260;
            int y = 86;

            Section("KİŞİSEL BİLGİLER", y); y += 24;
            _txtAd = Field("Ad *", xL, y, w);
            _txtSoyad = Field("Soyad *", xR, y, w); y += 54;
            _txtTc = Field("T.C. Kimlik No *", xL, y, w);
            _txtTc.MaxLength = 11;
            _txtTc.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
            Controls.Add(new Label { Text = "Doğum Tarihi *", Location = new Point(xR, y), AutoSize = true, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold) });
            _dtpDogum = new DateTimePicker
            {
                Location = new Point(xR, y + 20),
                Width = w,
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today,
                Value = DateTime.Today.AddYears(-20)
            };
            Controls.Add(_dtpDogum); y += 54;
            _txtTelefon = Field("Cep Telefonu (05XXXXXXXXX)", xL, y, w);
            _txtTelefon.MaxLength = 11;
            _txtEposta = Field("E-posta *", xR, y, w); y += 60;

            Section("ADRES BİLGİLERİ", y); y += 24;
            _txtIl = Field("İl *", xL, y, w);
            _txtIlce = Field("İlçe *", xR, y, w); y += 54;
            _txtAdres = Field("Açık Adres", xL, y, w + (xR - xL)); y += 60;

            Section("ÜYELİK VE HESAP BİLGİLERİ", y); y += 24;
            Controls.Add(new Label { Text = "Üyelik Türü *", Location = new Point(xL, y), AutoSize = true, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold) });
            _cmbTip = new ComboBox { Location = new Point(xL, y + 20), Width = w, DropDownStyle = ComboBoxStyle.DropDownList };
            _cmbTip.Items.AddRange(new object[] { "Standart", "Öğrenci" });
            _cmbTip.SelectedIndexChanged += (s, e) => UpdateTipBilgi();
            Controls.Add(_cmbTip);
            _lblTipBilgi = new Label { Location = new Point(xR, y + 4), Size = new Size(w, 44), ForeColor = ThemeState.TextMuted, Font = new Font("Segoe UI", 8.5F) };
            Controls.Add(_lblTipBilgi);
            _cmbTip.SelectedIndex = 0;
            y += 54;

            _txtKullaniciAdi = Field("Kullanıcı Adı * (harf, rakam, . _)", xL, y, w);
            _txtKullaniciAdi.MaxLength = 40;
            y += 54;
            _txtSifre = Field("Şifre * (en az 8 karakter, harf + rakam)", xL, y, w);
            _txtSifre.UseSystemPasswordChar = true;
            _txtSifreTekrar = Field("Şifre (Tekrar) *", xR, y, w);
            _txtSifreTekrar.UseSystemPasswordChar = true;
            y += 50;

            _chkSifreGoster = new CheckBox { Text = "Şifreyi göster", Location = new Point(xL, y), AutoSize = true };
            _chkSifreGoster.CheckedChanged += (s, e) =>
            {
                _txtSifre.UseSystemPasswordChar = !_chkSifreGoster.Checked;
                _txtSifreTekrar.UseSystemPasswordChar = !_chkSifreGoster.Checked;
            };
            Controls.Add(_chkSifreGoster);
            y += 26;
            _chkKvkk = new CheckBox
            {
                Text = "KVKK aydınlatma metnini okudum, verilerimin işlenmesini onaylıyorum. *",
                Location = new Point(xL, y),
                AutoSize = true
            };
            Controls.Add(_chkKvkk);
            y += 38;

            var btnKayit = new RoundedButton
            {
                Text = "Üyeliğimi Oluştur",
                CornerRadius = 10,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                BackColor = Color.FromArgb(109, 40, 217),
                ForeColor = Color.White,
                Location = new Point(xL, y),
                Size = new Size(w, 40)
            };
            btnKayit.Click += BtnKayit_Click;
            var btnIptal = new RoundedButton
            {
                Text = "Vazgeç",
                CornerRadius = 10,
                Font = new Font("Segoe UI", 10F, FontStyle.Bold),
                BackColor = Color.FromArgb(100, 116, 139),
                ForeColor = Color.White,
                Location = new Point(xR, y),
                Size = new Size(w, 40)
            };
            btnIptal.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnKayit);
            Controls.Add(btnIptal);
            AcceptButton = btnKayit;
            CancelButton = btnIptal;

            foreach (Control c in Controls)
            {
                if (c is TextBox t) { t.BackColor = ThemeState.InputBg; t.ForeColor = ThemeState.TextPrimary; }
                if (c is ComboBox cb) { cb.BackColor = ThemeState.InputBg; cb.ForeColor = ThemeState.TextPrimary; }
            }
        }

        private void Section(string title, int y)
        {
            Controls.Add(new Label
            {
                Text = title,
                Font = new Font("Segoe UI", 8.5F, FontStyle.Bold),
                ForeColor = Color.FromArgb(109, 40, 217),
                Location = new Point(30, y),
                AutoSize = true
            });
        }

        private TextBox Field(string label, int x, int y, int width)
        {
            Controls.Add(new Label { Text = label, Location = new Point(x, y), AutoSize = true, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold) });
            var t = new TextBox { Location = new Point(x, y + 20), Width = width };
            Controls.Add(t);
            return t;
        }

        private void UpdateTipBilgi()
        {
            var k = _db.GetUyelikKurali(_cmbTip.SelectedItem?.ToString() ?? "Standart");
            _lblTipBilgi.Text = $"Aynı anda en fazla {k.MaxOdunc} kitap, {k.SureGun} gün ödünç süresi.\n" +
                                (k.Tip == "Öğrenci" ? "İlk ödünçte öğrenci belgesi istenir." : "Akademisyen/VIP üyelik için bankoya başvurun.");
        }

        private void BtnKayit_Click(object sender, EventArgs e)
        {
            if (!_chkKvkk.Checked)
            {
                MessageBox.Show("Devam etmek için KVKK aydınlatma metnini onaylamalısınız.", "Onay Gerekli", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            if (_txtSifre.Text != _txtSifreTekrar.Text)
            {
                MessageBox.Show("Girdiğiniz şifreler birbiriyle eşleşmiyor.", "Şifre Uyuşmazlığı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                _txtSifreTekrar.Focus();
                return;
            }

            var bilgi = new UyeKayitBilgisi
            {
                Ad = _txtAd.Text,
                Soyad = _txtSoyad.Text,
                TcKimlikNo = _txtTc.Text,
                DogumTarihi = _dtpDogum.Value.Date,
                Telefon = _txtTelefon.Text,
                Eposta = _txtEposta.Text,
                Il = _txtIl.Text,
                Ilce = _txtIlce.Text,
                Adres = _txtAdres.Text,
                UyelikTipi = _cmbTip.SelectedItem?.ToString() ?? "Standart",
                KullaniciAdi = _txtKullaniciAdi.Text,
                Sifre = _txtSifre.Text
            };

            Cursor = Cursors.WaitCursor;
            var res = _db.RegisterMember(bilgi);
            Cursor = Cursors.Default;
            if (!res.Success)
            {
                MessageBox.Show(res.Message, "Kayıt Tamamlanamadı", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            MessageBox.Show(res.Message + "\n\nArtık kullanıcı adınız ve şifrenizle giriş yapabilirsiniz.", "Hoş Geldiniz!", MessageBoxButtons.OK, MessageBoxIcon.Information);
            RegisteredUsername = bilgi.KullaniciAdi.Trim();
            DialogResult = DialogResult.OK;
            Close();
        }
    }
}
