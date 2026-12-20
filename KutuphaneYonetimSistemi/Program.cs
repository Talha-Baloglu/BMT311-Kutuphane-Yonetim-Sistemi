using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;
using KutuphaneYonetimSistemi.Database;
using KutuphaneYonetimSistemi.Forms;

namespace KutuphaneYonetimSistemi
{
    internal static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            ApplicationConfiguration.Initialize();
            var dbService = new PgDatabaseService();

            // Rapor için otomatik ekran görüntüsü alma modu (--screenshots <klasor_yolu>)
            if (args != null && args.Length >= 2 && args[0] == "--screenshots")
            {
                string outDir = args[1];
                Directory.CreateDirectory(outDir);
                GenerateApplicationScreenshots(dbService, outDir);
                return;
            }

            while (true)
            {
                using var loginForm = new LoginForm(dbService);
                if (loginForm.ShowDialog() != DialogResult.OK || dbService.CurrentUser == null)
                {
                    break;
                }

                using var mainForm = new MainForm(dbService);
                Application.Run(mainForm);

                if (!mainForm.ReturnToLoginRequested)
                {
                    break;
                }
                dbService.Logout();
            }
        }

        private static void GenerateApplicationScreenshots(PgDatabaseService dbService, string outDir)
        {
            // 1. Ekran Görüntüsü: Kullanıcı Giriş Paneli (LoginForm)
            using (var login = new LoginForm(dbService))
            {
                login.StartPosition = FormStartPosition.Manual;
                login.Location = new Point(50, 50);
                login.Show();
                Application.DoEvents();
                CaptureControlBitmap(login, Path.Combine(outDir, "ekran1_giris_paneli.png"));
                login.Close();
            }

            // 2. Ekran Görüntüsü: Üye Kayıt (Sign Up) Formu
            using (var register = new RegisterForm(dbService))
            {
                register.StartPosition = FormStartPosition.Manual;
                register.Location = new Point(50, 50);
                register.Show();
                Application.DoEvents();
                CaptureControlBitmap(register, Path.Combine(outDir, "ekran_kayit_ol.png"));
                register.Close();
            }
            ThemeState.IsDarkMode = true;
            using (var register = new RegisterForm(dbService))
            {
                register.StartPosition = FormStartPosition.Manual;
                register.Location = new Point(50, 50);
                register.Show();
                Application.DoEvents();
                CaptureControlBitmap(register, Path.Combine(outDir, "ekran_kayit_ol_karanlik.png"));
                register.Close();
            }
            ThemeState.IsDarkMode = false;

            // Her rol için ana ekranların görüntüsü (rol bazlı yetkilendirme raporda gösterilebilsin)
            CaptureRole(dbService, outDir, "admin", "yonetici", darkTheme: true);
            CaptureRole(dbService, outDir, "personel1", "gorevli", darkTheme: false);
            CaptureRole(dbService, outDir, "uye1", "uye", darkTheme: false);
        }

        private static void CaptureRole(PgDatabaseService dbService, string outDir, string kullaniciAdi, string onEk, bool darkTheme)
        {
            if (dbService.Authenticate(kullaniciAdi, "123456", out string hata) == null)
            {
                File.WriteAllText(Path.Combine(outDir, $"{onEk}_HATA.txt"), hata ?? "Giriş başarısız");
                return;
            }

            using (var main = new MainForm(dbService) { IsScreenshotMode = true })
            {
                main.WindowState = FormWindowState.Normal;
                main.StartPosition = FormStartPosition.Manual;
                main.Location = new Point(20, 20);
                main.Show();
                Application.DoEvents();

                for (int i = 0; i < main.PageCount; i++)
                {
                    main.SelectNavigationTab(i);
                    Application.DoEvents();
                    CaptureControlBitmap(main, Path.Combine(outDir, $"{onEk}_{i + 1}.png"));
                }

                if (darkTheme)
                {
                    ThemeState.IsDarkMode = true;
                    main.ApplyTheme();
                    main.SelectNavigationTab(0);
                    Application.DoEvents();
                    CaptureControlBitmap(main, Path.Combine(outDir, $"{onEk}_karanlik_tema.png"));
                    ThemeState.IsDarkMode = false;
                }
                main.Close();
            }
            dbService.Logout();
        }

        private static void CaptureControlBitmap(Form form, string filePath)
        {
            using var bmp = new Bitmap(form.Width, form.Height);
            form.DrawToBitmap(bmp, new Rectangle(0, 0, form.Width, form.Height));
            bmp.Save(filePath, ImageFormat.Png);
        }
    }
}
