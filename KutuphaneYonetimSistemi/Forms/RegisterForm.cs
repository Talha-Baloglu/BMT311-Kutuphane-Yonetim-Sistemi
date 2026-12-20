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
        private Label _lblTitle, _lblSub, _lblTipBilgi;
        private CheckBox _chkSifreGoster, _chkKvkk;
        private RoundedCardPanel _card;
        private RoundedButton _btnThemeToggle, _btnIptal;
        private readonly List<Label> _alanEtiketleri = new();
        private readonly List<Label> _bolumEtiketleri = new();

        public string RegisteredUsername { get; private set; }

        public RegisterForm(PgDatabaseService db)
        {
            _db = db;
            DoubleBuffered = true;
            BuildUi();
            ApplyTheme();
        }

        private void BuildUi()
        {
            Text = "Kütüphane Üyelik Başvurusu";
            ClientSize = new Size(640, 770);
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            Font = new Font("Segoe UI", 9.5F);

            // Üst başlık: giriş ekranı ve panellerdeki gibi sayfa başlığı + tema düğmesi
            _lblTitle = new Label { Text = "Yeni Üye Kaydı", UseMnemonic = false, Font = new Font("Segoe UI", 18F, FontStyle.Bold), Location = new Point(26, 16), AutoSize = true };
            _lblSub = new Label
            {
                Text = "Bilgileriniz kimlik doğrulaması ve ödünç işlemleri için kullanılır. (*) zorunlu alan",
                UseMnemonic = false, Location = new Point(28, 54), AutoSize = true
            };
            _btnThemeToggle = new RoundedButton
            {
                CornerRadius = 12, BorderThickness = 1.2f, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold),
                Location = new Point(468, 18), Size = new Size(146, 32)
            };
            _btnThemeToggle.Click += (s, e) => { ThemeState.IsDarkMode = !ThemeState.IsDarkMode; ApplyTheme(); };
            Controls.AddRange(new Control[] { _lblTitle, _lblSub, _btnThemeToggle });

            _card = new RoundedCardPanel { CornerRadius = 18, Location = new Point(20, 86), Size = new Size(600, 666) };
            Controls.Add(_card);

            int xL = 26, xR = 310, w = 262;
            int y = 18;

            Section("KİŞİSEL BİLGİLER", xL, y); y += 24;
            _txtAd = Field("Ad *", xL, y, w);
            _txtSoyad = Field("Soyad *", xR, y, w); y += 54;
            _txtTc = Field("T.C. Kimlik No *", xL, y, w);
            _txtTc.MaxLength = 11;
            _txtTc.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
            FieldLabel("Doğum Tarihi *", xR, y);
            _dtpDogum = new DateTimePicker
            {
                Location = new Point(xR, y + 20),
                Width = w,
                Format = DateTimePickerFormat.Short,
                MaxDate = DateTime.Today,
                Value = DateTime.Today.AddYears(-20)
            };
            _card.Controls.Add(_dtpDogum); y += 54;
            _txtTelefon = Field("Cep Telefonu (05XXXXXXXXX)", xL, y, w);
            _txtTelefon.MaxLength = 11;
            _txtTelefon.KeyPress += (s, e) => { if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true; };
            _txtEposta = Field("E-posta *", xR, y, w); y += 62;

            Section("ADRES BİLGİLERİ", xL, y); y += 24;
            _txtIl = Field("İl *", xL, y, w);
            _txtIlce = Field("İlçe *", xR, y, w); y += 54;
            _txtAdres = Field("Açık Adres", xL, y, w + (xR - xL)); y += 62;

            Section("ÜYELİK VE HESAP BİLGİLERİ", xL, y); y += 24;
            FieldLabel("Üyelik Türü *", xL, y);
            _cmbTip = new ComboBox { Location = new Point(xL, y + 20), Width = w, DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat };
            _cmbTip.Items.AddRange(new object[] { "Standart", "Öğrenci" });
            _cmbTip.SelectedIndexChanged += (s, e) => UpdateTipBilgi();
            _card.Controls.Add(_cmbTip);
            _lblTipBilgi = new Label { Location = new Point(xR, y + 4), Size = new Size(w, 44), Font = new Font("Segoe UI", 8.5F), UseMnemonic = false };
            _card.Controls.Add(_lblTipBilgi);
            _cmbTip.SelectedIndex = 0;
            y += 54;

            _txtKullaniciAdi = Field("Kullanıcı Adı * (harf, rakam, . _)", xL, y, w);
            _txtKullaniciAdi.MaxLength = 40;
            y += 54;
            _txtSifre = Field("Şifre * (en az 8 karakter, harf + rakam)", xL, y, w);
            _txtSifre.UseSystemPasswordChar = true;
            _txtSifreTekrar = Field("Şifre (Tekrar) *", xR, y, w);
            _txtSifreTekrar.UseSystemPasswordChar = true;
            y += 52;

            _chkSifreGoster = new CheckBox { Text = "Şifreyi göster", Location = new Point(xL, y), AutoSize = true };
            _chkSifreGoster.CheckedChanged += (s, e) =>
            {
                _txtSifre.UseSystemPasswordChar = !_chkSifreGoster.Checked;
                _txtSifreTekrar.UseSystemPasswordChar = !_chkSifreGoster.Checked;
            };
            _card.Controls.Add(_chkSifreGoster);
            y += 26;
            _chkKvkk = new CheckBox
            {
                Text = "KVKK aydınlatma metnini okudum, verilerimin işlenmesini onaylıyorum. *",
                Location = new Point(xL, y),
                AutoSize = true
            };
            _card.Controls.Add(_chkKvkk);
            y += 40;

            var btnKayit = new RoundedButton
            {
                Text = "Üyeliğimi Oluştur",
                CornerRadius = 12,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                BackColor = Color.FromArgb(109, 40, 217),
                ForeColor = Color.White,
                Location = new Point(xL, y),
                Size = new Size(w, 42)
            };
            btnKayit.Click += BtnKayit_Click;
            _btnIptal = new RoundedButton
            {
                Text = "Vazgeç",
                CornerRadius = 12,
                BorderThickness = 1.2f,
                Font = new Font("Segoe UI", 10.5F, FontStyle.Bold),
                Location = new Point(xR, y),
                Size = new Size(w, 42)
            };
            _btnIptal.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            _card.Controls.Add(btnKayit);
            _card.Controls.Add(_btnIptal);
            AcceptButton = btnKayit;
            CancelButton = _btnIptal;
            ActiveControl = _txtAd;

            // Ölçekleme, tüm kontroller eklendikten sonra ayarlanır (giriş ekranıyla aynı): yüksek DPI ekranlarda içerik formla birlikte büyür
            AutoScaleDimensions = new SizeF(96F, 96F);
            AutoScaleMode = AutoScaleMode.Dpi;
        }

        /// <summary>Açık/koyu temayı formdaki tüm kontrollere uygular (giriş ekranı ve panellerle aynı renk paleti).</summary>
        private void ApplyTheme()
        {
            NativeRedraw.Suspend(this);
            try
            {
                bool dark = ThemeState.IsDarkMode;
                Color pageBg = ThemeState.PageBg, cardBg = ThemeState.CardBg;
                BackColor = pageBg;
                ForeColor = ThemeState.TextPrimary;

                _lblTitle.ForeColor = ThemeState.TextPrimary;
                _lblSub.ForeColor = ThemeState.TextMuted;
                _btnThemeToggle.Text = dark ? "☀️ Açık Tema" : "🌙 Karanlık Tema";
                _btnThemeToggle.BackColor = cardBg;
                _btnThemeToggle.ForeColor = ThemeState.TextPrimary;
                _btnThemeToggle.BorderColor = ThemeState.CardBorder;

                _card.BackColor = cardBg;
                _card.CardFillColor = cardBg;
                _card.CardBorderColor = ThemeState.CardBorder;
                _card.OuterBackgroundColor = pageBg;

                Color etiket = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
                foreach (var l in _alanEtiketleri) { l.BackColor = cardBg; l.ForeColor = etiket; }
                foreach (var l in _bolumEtiketleri) { l.BackColor = cardBg; l.ForeColor = dark ? Color.FromArgb(196, 181, 253) : Color.FromArgb(109, 40, 217); }
                _lblTipBilgi.BackColor = cardBg;
                _lblTipBilgi.ForeColor = ThemeState.TextMuted;

                foreach (Control c in _card.Controls)
                {
                    switch (c)
                    {
                        case TextBox t: t.BackColor = ThemeState.InputBg; t.ForeColor = ThemeState.TextPrimary; t.BorderStyle = BorderStyle.FixedSingle; break;
                        case ComboBox cb: cb.BackColor = ThemeState.InputBg; cb.ForeColor = ThemeState.TextPrimary; break;
                        case CheckBox ch: ch.BackColor = cardBg; ch.ForeColor = ThemeState.TextPrimary; break;
                        case DateTimePicker d:
                            d.CalendarMonthBackground = ThemeState.InputBg;
                            d.CalendarForeColor = ThemeState.TextPrimary;
                            break;
                    }
                }

                _btnIptal.BackColor = dark ? Color.FromArgb(51, 65, 85) : Color.FromArgb(241, 245, 249);
                _btnIptal.ForeColor = dark ? Color.FromArgb(226, 232, 240) : Color.FromArgb(51, 65, 85);
                _btnIptal.BorderColor = ThemeState.CardBorder;
            }
            finally
            {
                NativeRedraw.Resume(this);
                Invalidate(true);
            }
        }

        private void Section(string title, int x, int y)
        {
            var l = new Label { Text = title, Font = new Font("Segoe UI", 8.5F, FontStyle.Bold), Location = new Point(x, y), AutoSize = true, UseMnemonic = false };
            _bolumEtiketleri.Add(l);
            _card.Controls.Add(l);
        }

        private void FieldLabel(string text, int x, int y)
        {
            var l = new Label { Text = text, Location = new Point(x, y), AutoSize = true, Font = new Font("Segoe UI", 8.8F, FontStyle.Bold), UseMnemonic = false };
            _alanEtiketleri.Add(l);
            _card.Controls.Add(l);
        }

        private TextBox Field(string label, int x, int y, int width)
        {
            FieldLabel(label, x, y);
            var t = new TextBox { Location = new Point(x, y + 20), Width = width };
            _card.Controls.Add(t);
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
