using System;
using System.Collections.Generic;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace KutuphaneYonetimSistemi.Database
{
    public class classAktifKullanici
    {
        public int KullaniciId { get; set; }
        public int RolId { get; set; }
        public string RolAdi { get; set; }
        public int YetkiSeviyesi { get; set; }
        public string KullaniciAdi { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string AdSoyad { get; set; }
        public string Eposta { get; set; }
        public int? UyeId { get; set; }
        public int? PersonelId { get; set; }

        public bool IsAdmin => RolId == 1;
        public bool IsStaff => RolId == 1 || RolId == 2;
        public bool IsMember => RolId == 3 && UyeId.HasValue;

        public string RolBasligi => RolId switch
        {
            1 => "Sistem Yöneticisi",
            2 => "Kütüphane Görevlisi",
            _ => "Okuyucu Üye"
        };
    }

    public class UyeKayitBilgisi
    {
        public string KullaniciAdi { get; set; }
        public string Sifre { get; set; }
        public string Ad { get; set; }
        public string Soyad { get; set; }
        public string TcKimlikNo { get; set; }
        public string Eposta { get; set; }
        public string Telefon { get; set; }
        public DateTime DogumTarihi { get; set; }
        public string Il { get; set; }
        public string Ilce { get; set; }
        public string Adres { get; set; }
        public string UyelikTipi { get; set; } = "Standart";
    }

    public class UyelikKurali
    {
        public string Tip { get; set; }
        public int MaxOdunc { get; set; }
        public int SureGun { get; set; }
    }

    public class DemoHesap
    {
        public string KullaniciAdi { get; set; }
        public string AdSoyad { get; set; }
        public int RolId { get; set; }
    }

    /// <summary>
    /// Veri erişim katmanı.
    /// • PostgreSQL bağlıysa: Tüm yazma işlemleri psql üzerinden stored procedure / SQL olarak çalıştırılır
    ///   (iş kurallarını trigger ve SP'ler uygular), ardından tablolar PostgreSQL'den yeniden okunur.
    ///   Yani tek doğru kaynak PostgreSQL'dir.
    /// • PostgreSQL yoksa: Aynı şema ve iş kuralları yerel DataSet üzerinde simüle edilir (çevrimdışı mod).
    /// </summary>
    public partial class PgDatabaseService
    {
        public const string SemaSurumu = "2.2";
        /// <summary>Çevrimdışı önbellek sürümü: şema veya başlangıç verileri değiştiğinde artırılır.</summary>
        private const string OnbellekSurumu = SemaSurumu + "-veri3";
        public const decimal GunlukCezaTutari = 5.00m;
        public const int MaxBekleyenRezervasyon = 3;
        /// <summary>Rafa dönen kitap sıradaki üyeye ayrıldığında, üyenin kitabı teslim alabileceği gün sayısı.</summary>
        public const int RezervasyonTeslimGun = 7;

        public string Host { get; set; } = "localhost";
        public string Port { get; set; } = "5432";
        public string DatabaseName { get; set; } = "kutuphane_db";
        public string Username { get; set; } = "postgres";
        public string Password { get; set; } = "postgres";
        public bool IsPostgresLiveConnected { get; private set; } = false;
        /// <summary>PostgreSQL oturumu çalışırken bağlantı koptu. Bu durumda YEREL VERİYE YAZILMAZ: aksi halde
        /// işlem yapılmış gibi görünür ama bağlantı geri geldiğinde kaybolurdu.</summary>
        public bool IsConnectionLost { get; private set; } = false;
        /// <summary>Bağlantı koptuğunda veya yeniden kurulduğunda tetiklenir (ana ekrandaki bağlantı etiketi için).</summary>
        public event Action ConnectionStateChanged;
        /// <summary>Sunucuya bağlanıldı ama veritabanı eski sürüm (yeniden kurulum gerekli).</summary>
        public bool IsPostgresSchemaOutdated { get; private set; } = false;
        public string LastExecutedSql { get; private set; } = "";

        public DataSet Db { get; private set; }
        public classAktifKullanici CurrentUser { get; set; }

        private readonly string _xmlStorePath;
        private readonly string _sqlScriptPath;
        private readonly string _connConfigPath;
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        public PgDatabaseService()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            _xmlStorePath = Path.Combine(baseDir, "kutuphane_db_cache.xml");
            _connConfigPath = Path.Combine(baseDir, "pg_baglanti.cfg");
            _sqlScriptPath = FindSqlScriptPath(baseDir);
            LoadConnectionConfig();
            InitializeRelationalSchemaAndSeed();
            TryAutoConnectPostgres();
            RunDailyMaintenance();
        }

        // =========================================================================
        // BAĞLANTI AYARLARI
        // =========================================================================
        private void LoadConnectionConfig()
        {
            try
            {
                if (!File.Exists(_connConfigPath)) return;
                var lines = File.ReadAllLines(_connConfigPath, Encoding.UTF8);
                if (lines.Length >= 5)
                {
                    Host = lines[0].Trim().Trim('\uFEFF');
                    Port = lines[1].Trim();
                    DatabaseName = lines[2].Trim();
                    Username = lines[3].Trim();
                    Password = lines[4];
                }
            }
            catch { }
        }

        private void SaveConnectionConfig()
        {
            try
            {
                File.WriteAllLines(_connConfigPath, new[] { Host, Port, DatabaseName, Username, Password }, new UTF8Encoding(false));
            }
            catch { }
        }

        private string FindSqlScriptPath(string startDir)
        {
            DirectoryInfo dir = new DirectoryInfo(startDir);
            while (dir != null)
            {
                string candidate = Path.Combine(dir.FullName, "veritabani_kurulum.sql");
                if (File.Exists(candidate)) return candidate;
                dir = dir.Parent;
            }
            return Path.Combine(startDir, "veritabani_kurulum.sql");
        }

        public string GetPsqlPath()
        {
            foreach (var v in new[] { "17", "16", "15", "14", "18" })
            {
                string c = $@"C:\Program Files\PostgreSQL\{v}\bin\psql.exe";
                if (File.Exists(c)) return c;
            }
            return "psql";
        }

        // =========================================================================
        // PSQL ÇALIŞTIRICI
        // =========================================================================
        /// <summary>psql'i çalıştırır, SQL'i standart girişten (UTF-8) verir. Dönüş: psql çıkış kodu
        /// (0 = başarılı, 2 = bağlantı hatası, 3 = SQL hatası, negatif = süreç başlatılamadı / zaman aşımı).</summary>
        private int RunPsql(string database, string sql, int timeoutMs, out string stdout, out string stderr, bool stopOnError = true)
        {
            stdout = "";
            stderr = "";
            string psql = GetPsqlPath();
            if (!File.Exists(psql))
            {
                stderr = "psql.exe bulunamadı.";
                return -1;
            }

            try
            {
                var utf8NoBom = new UTF8Encoding(false);
                var psi = new ProcessStartInfo
                {
                    FileName = psql,
                    Arguments = $"-w -X -q -t -A -h {Host} -p {Port} -U {Username} -d {database} -v ON_ERROR_STOP={(stopOnError ? 1 : 0)} -v VERBOSITY=verbose",
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    StandardInputEncoding = utf8NoBom,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8
                };
                psi.EnvironmentVariables["PGPASSWORD"] = Password;
                psi.EnvironmentVariables["PGCLIENTENCODING"] = "UTF8";
                psi.EnvironmentVariables["PGCONNECT_TIMEOUT"] = "3";

                using var proc = Process.Start(psi);
                if (proc == null) return -1;
                var outTask = proc.StandardOutput.ReadToEndAsync();
                var errTask = proc.StandardError.ReadToEndAsync();
                proc.StandardInput.Write(sql);
                proc.StandardInput.Close();

                if (!proc.WaitForExit(timeoutMs))
                {
                    try { proc.Kill(true); } catch { }
                    stderr = "Veritabanı işlemi zaman aşımına uğradı.";
                    return -2;
                }
                stdout = outTask.Result;
                stderr = errTask.Result;
                return proc.ExitCode;
            }
            catch (Exception ex)
            {
                stderr = ex.Message;
                return -1;
            }
        }

        /// <summary>psql hata çıktısından kullanıcıya gösterilecek mesajı ayıklar (Türkçe/İngilizce sunucu yereli).</summary>
        private static string ExtractPgError(string stderr)
        {
            const string genel = "İşlem tamamlanamadı. Lütfen bilgileri kontrol edip tekrar deneyin.";
            if (string.IsNullOrWhiteSpace(stderr)) return genel;
            foreach (var raw in stderr.Split('\n'))
            {
                var m = Regex.Match(raw, @"(?:ERROR|HATA|FATAL|ÖLÜMCÜL|PANIC)\s*:\s*(?:([0-9A-Z]{5}):\s*)?(.+)$", RegexOptions.IgnoreCase);
                if (!m.Success) continue;
                string kod = m.Groups[1].Value, mesaj = m.Groups[2].Value.Trim();
                // İş kuralı mesajları (RAISE EXCEPTION) zaten kullanıcıya yöneliktir; sistem hataları sade bir dille anlatılır.
                return kod switch
                {
                    "23505" => "Bu bilgilerle kayıtlı başka bir kayıt zaten var.",
                    "23503" => "Bu kayıt başka kayıtlarla ilişkili olduğu için işlem tamamlanamadı.",
                    "23514" or "22003" or "22007" or "22008" => "Girilen değerlerden biri geçerli değil. Lütfen bilgileri kontrol edin.",
                    "23502" => "Zorunlu alanlardan biri boş bırakılmış.",
                    "22001" => "Girilen metinlerden biri izin verilen uzunluğu aşıyor. Lütfen kısaltıp tekrar deneyin.",
                    "40001" or "40P01" or "55P03" => "Kayıt şu anda başka bir işlem tarafından kullanılıyor. Lütfen birkaç saniye sonra tekrar deneyin.",
                    "" or "P0001" => mesaj,
                    _ when kod.StartsWith("08") || kod.StartsWith("28") || kod == "3D000" => "Veritabanı sunucusuna bağlanılamadı. Bağlantı ayarlarını kontrol edin.",
                    _ => genel
                };
            }
            return stderr.Split('\n').Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0) ?? genel;
        }

        /// <summary>SQL'i tek bir transaction içinde çalıştırır (hata olursa tamamı geri alınır) ve
        /// ardından tüm tabloları PostgreSQL'den yeniden okur. app.kullanici_id oturum değişkeni,
        /// audit trigger'ının işlemi yapan kullanıcıyı kaydedebilmesi için ayarlanır.</summary>
        private (bool Ok, string Error) ExecLive(string sql)
        {
            string uid = CurrentUser?.KullaniciId.ToString(Inv) ?? "";
            string script = $"SET app.kullanici_id = '{uid}';\nBEGIN;\n{sql}\nCOMMIT;\n";
            int code = RunPsql(DatabaseName, script, 20000, out _, out string err);

            if (code == 2 || code == -1)
            {
                IsPostgresLiveConnected = false;
                IsConnectionLost = true;
                ConnectionStateChanged?.Invoke();
                return (false, BaglantiKoptuMesaji);
            }
            ReloadFromPostgres();
            SaveState();
            return code == 0 ? (true, null) : (false, ExtractPgError(err));
        }

        private const string BaglantiKoptuMesaji =
            "PostgreSQL sunucusuyla bağlantı kesildi, bu nedenle işlem yapılmadı.\n\n" +
            "Sunucunun çalıştığını kontrol edip işlemi tekrar deneyin; bağlantı geri geldiğinde kaldığınız yerden devam edebilirsiniz.";

        /// <summary>Kopan PostgreSQL oturumunu aynı ayarlarla yeniden kurmayı dener.</summary>
        public bool TryReconnect()
        {
            if (IsPostgresLiveConnected) return true;
            if (!IsConnectionLost) return false;
            if (SemaKontrol() != 0 || !ReloadFromPostgres()) return false;
            IsPostgresLiveConnected = true;
            IsConnectionLost = false;
            SaveState();
            ConnectionStateChanged?.Invoke();
            return true;
        }

        /// <summary>Canlı modda SQL'i çalıştırır; çevrimdışı modda simülasyonu uygular. Canlı oturumun bağlantısı
        /// koptuysa önce yeniden bağlanmayı dener, olmazsa işlemi reddeder (yerel veriye yazmaz).</summary>
        private (bool Success, string Message) Persist(string sql, Action offlineSimulation, string successMessage)
        {
            LastExecutedSql = sql;
            if (IsConnectionLost && !TryReconnect()) return (false, BaglantiKoptuMesaji);
            if (IsPostgresLiveConnected)
            {
                var r = ExecLive(sql);
                if (!r.Ok) return (false, r.Error);
            }
            else
            {
                offlineSimulation();
                FireTriggerRezervasyonSira();
                SaveState();
            }
            return (true, successMessage);
        }

        // =========================================================================
        // POSTGRESQL BAĞLANTISI, KURULUM VE OKUMA
        // =========================================================================
        /// <summary>Sunucuya bağlanır ve veritabanının bu sürüme ait olup olmadığını denetler
        /// (0 = uygun, 3 = tablolar eski/eksik, diğer = bağlanılamadı).</summary>
        private int SemaKontrol() => RunPsql(DatabaseName,
            "SELECT 1 FROM roller LIMIT 1;\nSELECT 1 FROM yorum_engelleri LIMIT 1;\nSELECT 1 FROM vw_rapor_populer_kitap LIMIT 1;\nSELECT fn_uye_odunc_engeli(0);\n",
            6000, out _, out _);

        public bool TryAutoConnectPostgres()
        {
            IsPostgresLiveConnected = false;
            IsPostgresSchemaOutdated = false;
            IsConnectionLost = false;
            int code = SemaKontrol();
            if (code == 0)
            {
                IsPostgresLiveConnected = ReloadFromPostgres();
                if (IsPostgresLiveConnected) SaveState();
            }
            else if (code == 3)
            {
                IsPostgresSchemaOutdated = true; // Sunucu var ama tablolar eski / eksik
            }
            ConnectionStateChanged?.Invoke();
            return IsPostgresLiveConnected;
        }

        /// <summary>Verilen bağlantı bilgileriyle bir işlem dener; başarısız olursa önceki ayarlar aynen geri yüklenir.
        /// Böylece hatalı bir deneme çalışan bağlantıyı veya kayıtlı ayarları bozmaz.</summary>
        private (bool Success, string Message) AyarlarlaDene(string host, string port, string dbName, string user, string pass, Func<(bool, string)> islem)
        {
            var eski = (Host, Port, DatabaseName, Username, Password);
            (Host, Port, DatabaseName, Username, Password) = ((host ?? "").Trim(), (port ?? "").Trim(), (dbName ?? "").Trim(), (user ?? "").Trim(), pass ?? "");
            (bool Ok, string Mesaj) sonuc;
            if (!Regex.IsMatch(Host, @"^[A-Za-z0-9_.:\-]+$") || !Regex.IsMatch(Port, @"^\d{1,5}$") || !Regex.IsMatch(Username, @"^[A-Za-z0-9_.\-]+$"))
                sonuc = (false, "Sunucu adresi, port ve kullanıcı adı alanlarını kontrol edin (port yalnızca rakamlardan oluşur, örn. 5432).");
            else if (!Regex.IsMatch(DatabaseName, @"^[a-z_][a-z0-9_]*$"))
                sonuc = (false, "Veritabanı adı yalnızca küçük harf, rakam ve alt çizgi içerebilir (örn. kutuphane_db).");
            else if (!File.Exists(GetPsqlPath()))
                sonuc = (false, "Bu bilgisayarda PostgreSQL istemci aracı (psql) bulunamadı.");
            else
                sonuc = islem();

            if (!sonuc.Ok)
                (Host, Port, DatabaseName, Username, Password) = eski;
            else
                SaveConnectionConfig();
            ConnectionStateChanged?.Invoke();
            return sonuc;
        }

        private const string SunucuyaBaglanilamadi = "Veritabanı sunucusuna bağlanılamadı.\n\nSunucu adresi, port, kullanıcı adı ve şifreyi kontrol edin. Önceki bağlantı ayarlarınız korundu.";

        /// <summary>Var olan veritabanına yalnızca bağlanır; hiçbir tabloyu veya kaydı değiştirmez.</summary>
        public (bool Success, string Message) ConnectPostgres(string host, string port, string dbName, string user, string pass) =>
            AyarlarlaDene(host, port, dbName, user, pass, () =>
            {
                int code = SemaKontrol();
                if (code == 3)
                    return (false, $"'{DatabaseName}' veritabanına ulaşıldı ancak tabloları bu sürümle uyumlu değil.\n\nTabloları oluşturmak için 'Veritabanını Kur' seçeneğini kullanın.");
                if (code != 0)
                    return RunPsql("postgres", "SELECT 1;", 6000, out _, out _) == 0
                        ? (false, $"Sunucuya ulaşıldı ancak '{DatabaseName}' adında bir veritabanı bulunamadı.\n\nYeni veritabanı oluşturmak için 'Veritabanını Kur' seçeneğini kullanın.")
                        : (false, SunucuyaBaglanilamadi);
                if (!ReloadFromPostgres())
                    return (false, "Bağlantı kuruldu ancak tablolar okunamadı.");

                IsPostgresLiveConnected = true;
                IsPostgresSchemaOutdated = false;
                IsConnectionLost = false;
                SaveState();
                RunDailyMaintenance();
                return (true, $"'{DatabaseName}' veritabanına bağlanıldı. Mevcut kayıtlar değiştirilmedi.");
            });

        /// <summary>Veritabanını kurulum betiğiyle sıfırdan kurar ve bağlanır. Betik tek transaction'dır:
        /// bir hata olursa hiçbir tablo silinmemiş olur.</summary>
        public (bool Success, string Message) SetupAndConnectPostgres(string host, string port, string dbName, string user, string pass) =>
            AyarlarlaDene(host, port, dbName, user, pass, () =>
            {
                if (!File.Exists(_sqlScriptPath))
                    return (false, "Veritabanı kurulum dosyası (veritabani_kurulum.sql) bulunamadı.");
                if (RunPsql("postgres", "SELECT 1;", 6000, out _, out _) != 0)
                    return (false, SunucuyaBaglanilamadi);

                // Veritabanı yoksa oluştur (varsa hata verir, yok sayılır)
                RunPsql("postgres", $"CREATE DATABASE {DatabaseName} ENCODING 'UTF8';", 10000, out _, out _, stopOnError: false);

                string script = "BEGIN;\n" + File.ReadAllText(_sqlScriptPath, Encoding.UTF8) + "\nCOMMIT;\n";
                int code = RunPsql(DatabaseName, script, 60000, out _, out string err);
                if (code != 0)
                    return (false, "Veritabanı kurulumu tamamlanamadı, mevcut kayıtlar olduğu gibi bırakıldı:\n" + ExtractPgError(err));

                InitializeRelationalSchemaAndSeed(forceReset: true);
                if (!ReloadFromPostgres())
                    return (false, "Kurulum tamamlandı ancak tablolar okunamadı. Uygulamayı yeniden başlatın.");
                IsPostgresLiveConnected = true;
                IsPostgresSchemaOutdated = false;
                IsConnectionLost = false;

                RunDailyMaintenance();
                LastExecutedSql = $"-- veritabani_kurulum.sql çalıştırıldı ({Host}:{Port}/{DatabaseName})";
                return (true, $"'{DatabaseName}' veritabanı kuruldu, başlangıç verileri yüklendi ve bağlantı ayarlarınız kaydedildi.");
            });

        /// <summary>Tüm tabloları COPY ... TO STDOUT (CSV) ile tek psql çağrısında okur ve DataSet'e yükler.</summary>
        public bool ReloadFromPostgres()
        {
            var tables = Db.Tables.Cast<DataTable>().Where(t => !t.TableName.StartsWith("_")).ToList();
            var sb = new StringBuilder();
            foreach (var t in tables)
            {
                string cols = string.Join(", ", t.Columns.Cast<DataColumn>().Select(c => c.ColumnName));
                sb.Append("\\echo @@TABLO ").Append(t.TableName).Append('\n');
                sb.Append($"COPY (SELECT {cols} FROM {t.TableName} ORDER BY 1, 2) TO STDOUT WITH (FORMAT csv);\n");
            }

            int code = RunPsql(DatabaseName, sb.ToString(), 20000, out string output, out _);
            if (code != 0) return false;

            var parsed = new Dictionary<string, List<object[]>>();
            List<object[]> current = null;
            DataTable currentTable = null;
            try
            {
                foreach (var rec in ParseCsv(output))
                {
                    if (rec.Count == 1 && !rec[0].Quoted && rec[0].Value != null && rec[0].Value.StartsWith("@@TABLO "))
                    {
                        string name = rec[0].Value.Substring(8).Trim();
                        currentTable = Db.Tables[name];
                        current = new List<object[]>();
                        parsed[name] = current;
                        continue;
                    }
                    if (currentTable == null || rec.Count != currentTable.Columns.Count) continue;

                    var values = new object[rec.Count];
                    for (int i = 0; i < rec.Count; i++)
                        values[i] = ConvertCsvValue(rec[i], currentTable.Columns[i].DataType);
                    current.Add(values);
                }
            }
            catch
            {
                return false;
            }

            if (parsed.Count != tables.Count) return false;

            foreach (var t in tables)
            {
                t.BeginLoadData();
                t.Rows.Clear();
                foreach (var v in parsed[t.TableName]) t.Rows.Add(v);
                t.EndLoadData();
                t.AcceptChanges();
            }
            return true;
        }

        private static object ConvertCsvValue((string Value, bool Quoted) cell, Type type)
        {
            if (cell.Value == null || (!cell.Quoted && cell.Value.Length == 0))
                return DBNull.Value;
            string v = cell.Value;
            if (type == typeof(string)) return v.TrimEnd();
            if (type == typeof(int)) return int.Parse(v, Inv);
            if (type == typeof(decimal)) return decimal.Parse(v, Inv);
            if (type == typeof(bool)) return v == "t" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
            if (type == typeof(DateTime)) return DateTime.Parse(v, Inv, DateTimeStyles.None);
            return v;
        }

        /// <summary>RFC 4180 CSV ayrıştırıcı. Tırnaklı boş alan ("") ile NULL (boş, tırnaksız) ayrımını korur.</summary>
        private static IEnumerable<List<(string Value, bool Quoted)>> ParseCsv(string text)
        {
            var record = new List<(string, bool)>();
            var field = new StringBuilder();
            bool inQuotes = false, quoted = false, any = false;
            int i = 0;
            while (i < text.Length)
            {
                char c = text[i];
                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"') { field.Append('"'); i += 2; continue; }
                        inQuotes = false; i++; continue;
                    }
                    field.Append(c); i++; continue;
                }
                if (c == '"') { inQuotes = true; quoted = true; any = true; i++; continue; }
                if (c == ',') { record.Add((field.ToString(), quoted)); field.Clear(); quoted = false; any = true; i++; continue; }
                if (c == '\r') { i++; continue; }
                if (c == '\n')
                {
                    if (any || field.Length > 0)
                    {
                        record.Add((field.ToString(), quoted));
                        yield return record;
                    }
                    record = new List<(string, bool)>();
                    field.Clear(); quoted = false; any = false; i++; continue;
                }
                field.Append(c); any = true; i++;
            }
            if (any || field.Length > 0)
            {
                record.Add((field.ToString(), quoted));
                yield return record;
            }
        }

        private void SaveState()
        {
            try { Db.WriteXml(_xmlStorePath, XmlWriteMode.WriteSchema); } catch { }
        }

        // =========================================================================
        // SQL YARDIMCILARI (SQL Injection'a karşı güvenli literal üretimi)
        // =========================================================================
        private static string Q(string s) => s == null ? "NULL" : "'" + s.Replace("'", "''") + "'";
        private static string QN(string s) => string.IsNullOrWhiteSpace(s) ? "NULL" : Q(s.Trim());
        private static string D(DateTime d) => "'" + d.ToString("yyyy-MM-dd", Inv) + "'";
        private static string N(decimal d) => d.ToString(Inv);
        private static string IntOrNull(int? v) => v.HasValue ? v.Value.ToString(Inv) : "NULL";

        private IEnumerable<DataRow> Rows(string table) => Db.Tables[table].AsEnumerable();
        private static int I(object o) => o == null || o == DBNull.Value ? 0 : Convert.ToInt32(o);
        private static decimal M(object o) => o == null || o == DBNull.Value ? 0m : Convert.ToDecimal(o);
        private static bool B(object o) => o != null && o != DBNull.Value && Convert.ToBoolean(o);
        private static string S(object o) => o == null || o == DBNull.Value ? "" : o.ToString();
        private DataRow Find(string table, string col, int id) => Rows(table).FirstOrDefault(r => I(r[col]) == id);

        private int NextId(string table, string col)
        {
            var seq = Db.Tables["_sekanslar"];
            var row = seq.AsEnumerable().FirstOrDefault(r => S(r["tablo"]) == table);
            int maxExisting = Rows(table).Select(r => I(r[col])).DefaultIfEmpty(0).Max();
            int next = Math.Max(row != null ? I(row["son_deger"]) : 0, maxExisting) + 1;
            if (row == null) seq.Rows.Add(table, next); else row["son_deger"] = next;
            return next;
        }

        // =========================================================================
        // DOĞRULAMA YARDIMCILARI
        // =========================================================================
        public static string HashPassword(string kullaniciAdi, string sifre)
        {
            byte[] bytes = SHA256.HashData(Encoding.UTF8.GetBytes((kullaniciAdi ?? "").Trim().ToLowerInvariant() + ":" + sifre));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }

        /// <summary>
        /// T.C. Kimlik No biçim kontrolü: 11 hane, yalnızca rakam, ilk hane 0 olamaz
        /// (veritabanındaki CHECK (tc_kimlik_no ~ '^[1-9][0-9]{10}$') kısıtıyla birebir aynı).
        /// Ders/demo ortamında rastgele numarayla üye oluşturulabilsin diye resmi kontrol basamağı
        /// algoritması uygulanmaz; gerçek kurulumda IsTcKimlikChecksumValid de çağrılabilir.
        /// </summary>
        public static bool IsValidTcKimlik(string tc)
        {
            tc = (tc ?? "").Trim();
            return tc.Length == 11 && tc.All(char.IsDigit) && tc[0] != '0';
        }

        /// <summary>T.C. Kimlik No resmi algoritma kontrolü (10. ve 11. hane kontrol basamaklarıdır). Şu an zorunlu değildir.</summary>
        public static bool IsTcKimlikChecksumValid(string tc)
        {
            if (!IsValidTcKimlik(tc)) return false;
            int[] d = tc.Trim().Select(ch => ch - '0').ToArray();
            int tek = d[0] + d[2] + d[4] + d[6] + d[8];
            int cift = d[1] + d[3] + d[5] + d[7];
            int d10 = ((tek * 7 - cift) % 10 + 10) % 10;
            int d11 = d.Take(10).Sum() % 10;
            return d[9] == d10 && d[10] == d11;
        }

        public static bool IsValidEmail(string e) => Regex.IsMatch((e ?? "").Trim(), @"^[^@\s]+@[^@\s]+\.[^@\s]+$");
        public static bool IsValidPhone(string p) => string.IsNullOrWhiteSpace(p) || Regex.IsMatch(p.Trim(), @"^0[0-9]{10}$");
        public static bool IsValidUsername(string u) => Regex.IsMatch((u ?? "").Trim(), @"^[A-Za-z0-9_.]{3,40}$");

        /// <summary>Şifre politikası: en az 8 karakter, en az bir harf ve bir rakam. Uygunsa null döner.</summary>
        public static string CheckPasswordPolicy(string sifre)
        {
            if (string.IsNullOrEmpty(sifre) || sifre.Length < 8) return "Şifre en az 8 karakter olmalıdır.";
            if (!sifre.Any(char.IsLetter) || !sifre.Any(char.IsDigit)) return "Şifre en az bir harf ve bir rakam içermelidir.";
            return null;
        }

        private static string GenerateTemporaryPassword()
        {
            const string harf = "abcdefghjkmnpqrstuvwxyzABCDEFGHJKLMNPQRSTUVWXYZ";
            const string rakam = "23456789";
            var chars = new char[8];
            for (int i = 0; i < 8; i++)
            {
                string havuz = i % 3 == 2 ? rakam : harf;
                chars[i] = havuz[RandomNumberGenerator.GetInt32(havuz.Length)];
            }
            return new string(chars);
        }

        private bool UsernameExists(string ka, int? haricKullaniciId = null) =>
            Rows("kullanicilar").Any(r => S(r["kullanici_adi"]).Equals(ka.Trim(), StringComparison.OrdinalIgnoreCase) && I(r["kullanici_id"]) != (haricKullaniciId ?? -1));
        private bool EmailExists(string e, int? haricKullaniciId = null) =>
            Rows("kullanicilar").Any(r => S(r["eposta"]).Equals(e.Trim(), StringComparison.OrdinalIgnoreCase) && I(r["kullanici_id"]) != (haricKullaniciId ?? -1));
        private bool TcExists(string tc) => Rows("kullanicilar").Any(r => S(r["tc_kimlik_no"]) == tc.Trim());

        public static int YasHesapla(DateTime dogum)
        {
            int yas = DateTime.Today.Year - dogum.Year;
            if (dogum.Date > DateTime.Today.AddYears(-yas)) yas--;
            return yas;
        }

        // =========================================================================
        // ŞEMA (PostgreSQL ile birebir aynı 19 tablo) VE ÇEVRİMDIŞI BAŞLANGIÇ VERİLERİ
        // =========================================================================
        private void AddTable(string name, params (string Col, Type Type)[] cols)
        {
            var t = new DataTable(name);
            foreach (var c in cols) t.Columns.Add(c.Col, c.Type);
            Db.Tables.Add(t);
        }

        public void InitializeRelationalSchemaAndSeed(bool forceReset = false)
        {
            if (!forceReset && File.Exists(_xmlStorePath))
            {
                try
                {
                    var cached = new DataSet("kutuphane_db");
                    cached.ReadXml(_xmlStorePath, XmlReadMode.ReadSchema);
                    bool surumUygun = cached.Tables.Contains("_meta") &&
                        cached.Tables["_meta"].AsEnumerable().Any(r => S(r["anahtar"]) == "surum" && S(r["deger"]) == OnbellekSurumu);
                    if (surumUygun && cached.Tables.Contains("kitaplar") && cached.Tables["kitaplar"].Rows.Count > 0)
                    {
                        Db = cached;
                        return;
                    }
                }
                catch { }
            }

            Db = new DataSet("kutuphane_db");
            Type I32 = typeof(int), STR = typeof(string), DT = typeof(DateTime), DEC = typeof(decimal), BOOL = typeof(bool);

            AddTable("roller", ("rol_id", I32), ("rol_adi", STR), ("yetki_seviyesi", I32), ("aciklama", STR));
            AddTable("kullanicilar", ("kullanici_id", I32), ("rol_id", I32), ("kullanici_adi", STR), ("sifre_hash", STR), ("ad", STR), ("soyad", STR),
                ("tc_kimlik_no", STR), ("eposta", STR), ("telefon", STR), ("kayit_tarihi", DT), ("son_giris_tarihi", DT), ("aktif_mi", BOOL));
            AddTable("kutuphane_subeleri", ("sube_id", I32), ("sube_adi", STR), ("sehir", STR), ("ilce", STR), ("acik_adres", STR), ("telefon", STR), ("toplam_kitap_sayisi", I32));
            AddTable("uyelik_tipleri", ("uyelik_tipi", STR), ("max_odunc", I32), ("odunc_suresi_gun", I32), ("aciklama", STR));
            AddTable("uyeler", ("uye_id", I32), ("kullanici_id", I32), ("uyelik_no", STR), ("dogum_tarihi", DT), ("adres_il", STR), ("adres_ilce", STR),
                ("adres_detay", STR), ("uyelik_tipi", STR), ("aktif_odunc_sayisi", I32), ("toplam_ceza_borcu", DEC));
            AddTable("personeller", ("personel_id", I32), ("kullanici_id", I32), ("sube_id", I32), ("yonetici_id", I32), ("sicil_no", STR), ("unvan", STR), ("maas", DEC), ("ise_giris_tarihi", DT));
            AddTable("kategoriler", ("kategori_id", I32), ("ust_kategori_id", I32), ("kategori_adi", STR), ("raf_kodu", STR), ("aciklama", STR));
            AddTable("yayinevleri", ("yayinevi_id", I32), ("yayinevi_adi", STR), ("iletisim_tel", STR), ("eposta", STR), ("merkez_sehir", STR), ("web_sitesi", STR));
            AddTable("yazarlar", ("yazar_id", I32), ("yazar_ad", STR), ("yazar_soyad", STR), ("ulke", STR), ("dogum_yili", I32), ("biyografi", STR));
            AddTable("kitaplar", ("kitap_id", I32), ("isbn", STR), ("kitap_adi", STR), ("kategori_id", I32), ("yayinevi_id", I32), ("sube_id", I32),
                ("basim_yili", I32), ("sayfa_sayisi", I32), ("dil", STR), ("toplam_adet", I32), ("mevcut_adet", I32));
            AddTable("kitap_yazarlari", ("kitap_id", I32), ("yazar_id", I32), ("yazar_sirasi", I32), ("katki_rolu", STR));
            AddTable("kitap_kopyalari", ("kitap_id", I32), ("kopya_no", I32), ("barkod_no", STR), ("kondisyon_durumu", STR), ("kopya_durumu", STR), ("raf_konumu", STR));
            AddTable("odunc_islemleri", ("odunc_id", I32), ("uye_id", I32), ("kitap_id", I32), ("kopya_no", I32), ("teslim_eden_personel_id", I32), ("teslim_alan_personel_id", I32),
                ("odunc_tarihi", DT), ("son_iade_tarihi", DT), ("gercek_iade_tarihi", DT), ("uzatma_sayisi", I32), ("odunc_durumu", STR));
            AddTable("cezalar", ("ceza_id", I32), ("odunc_id", I32), ("uye_id", I32), ("gecikme_gun_sayisi", I32), ("gunluk_ceza_tutari", DEC), ("toplam_ceza_tutari", DEC),
                ("odeme_durumu", BOOL), ("odeme_tarihi", DT), ("tahsil_eden_personel_id", I32));
            AddTable("rezervasyonlar", ("rezervasyon_id", I32), ("uye_id", I32), ("kitap_id", I32), ("talep_tarihi", DT), ("gecerlilik_bitis_tarihi", DT), ("rezervasyon_durumu", STR));
            AddTable("sistem_loglari", ("log_id", I32), ("kullanici_id", I32), ("islem_tipi", STR), ("ilgili_tablo", STR), ("ilgili_kayit_id", I32), ("aciklama", STR), ("islem_zamani", DT));
            AddTable("kitap_yorumlari", ("yorum_id", I32), ("kitap_id", I32), ("uye_id", I32), ("puan", I32), ("yorum_metni", STR), ("begeni_sayisi", I32),
                ("begenmeme_sayisi", I32), ("yorum_tarihi", DT), ("guncelleme_tarihi", DT));
            AddTable("yorum_oylari", ("yorum_id", I32), ("uye_id", I32), ("begendi_mi", BOOL), ("oy_tarihi", DT));
            AddTable("yorum_engelleri", ("engel_id", I32), ("uye_id", I32), ("engelleyen_personel_id", I32), ("engel_turu", STR), ("sebep", STR),
                ("baslangic_tarihi", DT), ("bitis_tarihi", DT), ("kaldirilma_tarihi", DT), ("kaldiran_personel_id", I32));

            // Uygulama içi yardımcı tablolar (PostgreSQL'de karşılığı SERIAL dizileridir)
            AddTable("_sekanslar", ("tablo", STR), ("son_deger", I32));
            AddTable("_meta", ("anahtar", STR), ("deger", STR));
            Db.Tables["_meta"].Rows.Add("surum", OnbellekSurumu);

            SeedInitialData();
            SaveState();
        }

        private void SeedInitialData()
        {
            DateTime T = DateTime.Today, N0 = DateTime.Now;
            var r = Db.Tables["roller"];
            r.Rows.Add(1, "Yönetici", 10, "Sistem, personel ve şubeler üzerinde tam yetkili yönetici");
            r.Rows.Add(2, "Personel", 5, "Kitap, üye, ödünç/iade, rezervasyon ve ceza işlemlerini yürüten kütüphane görevlisi");
            r.Rows.Add(3, "Üye", 1, "Katalog arama, rezervasyon, süre uzatma, kendi ödünç/ceza geçmişini görme ve yorum yazma yetkili okuyucu");

            var ut = Db.Tables["uyelik_tipleri"];
            ut.Rows.Add("Standart", 3, 14, "Genel okuyucu üyeliği");
            ut.Rows.Add("Öğrenci", 5, 21, "Öğrenci belgesi ile doğrulanan üyelik");
            ut.Rows.Add("Akademisyen", 10, 30, "Akademik personel üyeliği");
            ut.Rows.Add("VIP", 7, 30, "Bağışçı / onur üyeliği");

            var k = Db.Tables["kullanicilar"];
            void K(int id, int rol, string ka, string ad, string soyad, string tc, string ep, string tel, DateTime kayit) =>
                k.Rows.Add(id, rol, ka, HashPassword(ka, "123456"), ad, soyad, tc, ep, tel, kayit, DBNull.Value, true);
            K(1, 1, "admin", "Kemal", "Öztürk", "10293847561", "kemal.ozturk@kutuphane.edu.tr", "05321112233", N0.AddMonths(-24));
            K(2, 2, "personel1", "Zeynep", "Kaya", "21394857612", "zeynep.kaya@kutuphane.edu.tr", "05332223344", N0.AddMonths(-18));
            K(3, 2, "personel2", "Murat", "Çelik", "32495867123", "murat.celik@kutuphane.edu.tr", "05443334455", N0.AddMonths(-10));
            K(4, 3, "uye1", "Ahmet", "Yılmaz", "43596871234", "ahmet.yilmaz@ogrenci.gazi.edu.tr", "05054445566", N0.AddMonths(-6));
            K(5, 3, "uye2", "Elif", "Demir", "54697812345", "elif.demir@ogrenci.gazi.edu.tr", "05065556677", N0.AddMonths(-5));
            K(6, 3, "uye3", "Burak", "Şahin", "65798123456", "burak.sahin@gazi.edu.tr", "05356667788", N0.AddMonths(-4));
            K(7, 3, "uye4", "Selin", "Aydın", "76891234567", "selin.aydin@ogrenci.gazi.edu.tr", "05427778899", N0.AddMonths(-2));

            var s = Db.Tables["kutuphane_subeleri"];
            s.Rows.Add(1, "Gazi Merkez Kütüphanesi", "Ankara", "Yenimahalle", "Emniyet Mah. Bandırma Cad. No:6/1 Yenimahalle/Ankara", "03122022000", 0);
            s.Rows.Add(2, "Teknoloji Fakültesi Şubesi", "Ankara", "Yenimahalle", "Teknoloji Fakültesi B Blok Giriş Kat Beşevler/Ankara", "03122028500", 0);
            s.Rows.Add(3, "Çankaya Araştırma Kütüphanesi", "Ankara", "Çankaya", "Atatürk Bulvarı No:142 Kızılay/Ankara", "03124181020", 0);

            var u = Db.Tables["uyeler"];
            u.Rows.Add(1, 4, "UYE-2026-001", new DateTime(2003, 4, 15), "Ankara", "Yenimahalle", "Beşevler Mah. Dögol Cad. No:18/4", "Öğrenci", 0, 0m);
            u.Rows.Add(2, 5, "UYE-2026-002", new DateTime(2004, 8, 22), "Ankara", "Çankaya", "Bahçelievler 7. Cad. No:45/9", "Öğrenci", 0, 0m);
            u.Rows.Add(3, 6, "UYE-2026-003", new DateTime(1988, 11, 3), "Ankara", "Gölbaşı", "İncek Mah. Akademi Sok. No:12", "Akademisyen", 0, 0m);
            u.Rows.Add(4, 7, "UYE-2026-004", new DateTime(2002, 1, 29), "Ankara", "Keçiören", "Etlik Cad. No:92/11", "Standart", 0, 0m);

            var p = Db.Tables["personeller"];
            p.Rows.Add(1, 1, 1, DBNull.Value, "PER-1001", "Kütüphane Müdürü", 62500.00m, new DateTime(2017, 2, 15));
            p.Rows.Add(2, 2, 1, 1, "PER-1002", "Kıdemli Kütüphaneci", 44000.00m, new DateTime(2021, 9, 1));
            p.Rows.Add(3, 3, 2, 1, "PER-1003", "Kütüphane Memuru", 38500.00m, new DateTime(2024, 3, 10));

            var kat = Db.Tables["kategoriler"];
            kat.Rows.Add(1, DBNull.Value, "Bilgisayar ve Bilişim Bilimleri", "RAF-A1", "Yazılım, donanım, veritabanı ve yapay zeka eserleri");
            kat.Rows.Add(2, 1, "Veritabanı Yönetim Sistemleri", "RAF-A1-01", "SQL, PostgreSQL, Oracle, İlişkisel Veritabanı Tasarımı");
            kat.Rows.Add(3, 1, "Yazılım Mühendisliği ve Algoritmalar", "RAF-A1-02", "Veri yapıları, algoritmalar ve nesne yönelimli programlama");
            kat.Rows.Add(4, DBNull.Value, "Türk ve Dünya Edebiyatı", "RAF-B1", "Roman, öykü, şiir ve edebi inceleme eserleri");
            kat.Rows.Add(5, DBNull.Value, "Bilim Tarihi ve Felsefe", "RAF-C1", "Bilim tarihi, mantık ve felsefi eserler");

            var yay = Db.Tables["yayinevleri"];
            yay.Rows.Add(1, "Palme Yayıncılık", "03124333757", "bilgi@palmeyayinevi.com", "Ankara", "www.palmeyayinevi.com");
            yay.Rows.Add(2, "Papatya Bilim Yayınevi", "02125275253", "iletisim@papatyabilim.com.tr", "İstanbul", "www.papatyabilim.com.tr");
            yay.Rows.Add(3, "İş Bankası Kültür Yayınları", "02122523991", "info@iskultur.com.tr", "İstanbul", "www.iskultur.com.tr");
            yay.Rows.Add(4, "TÜBİTAK Popüler Bilim Yayınları", "03124685300", "kitap@tubitak.gov.tr", "Ankara", "yayinlar.tubitak.gov.tr");

            var yaz = Db.Tables["yazarlar"];
            yaz.Rows.Add(1, "Ramez", "Elmasri", "ABD", 1950, "Veritabanı sistemleri alanında dünyaca ünlü akademisyen ve yazar.");
            yaz.Rows.Add(2, "Shamkant", "Navathe", "ABD", 1948, "Georgia Tech Bilgisayar Bilimleri profesörü, veritabanı uzmanı.");
            yaz.Rows.Add(3, "Thomas", "Connolly", "İskoçya", 1957, "Database Systems: A Practical Approach to Design kitabının başyazarı.");
            yaz.Rows.Add(4, "Yaşar", "Kemal", "Türkiye", 1923, "Türk edebiyatının en önemli roman ve öykü yazarlarından biri.");
            yaz.Rows.Add(5, "Sabahattin", "Ali", "Türkiye", 1907, "Kürk Mantolu Madonna ve Kuyucaklı Yusuf eserlerinin yazarı.");
            yaz.Rows.Add(6, "Cahit", "Arf", "Türkiye", 1910, "Arf değişmezi ve Hasse-Arf teoremi ile tanınan dünyaca ünlü Türk matematikçi.");

            var kit = Db.Tables["kitaplar"];
            kit.Rows.Add(1, "978-605-355-412-1", "Veritabanı Sistemlerinin Temelleri (Fundamentals of Database Systems)", 2, 1, 1, 2021, 1180, "Türkçe", 0, 0);
            kit.Rows.Add(2, "978-605-420-819-4", "Veritabanı Sistemleri: Tasarım, Uygulama ve Yönetim", 2, 2, 1, 2022, 960, "Türkçe", 0, 0);
            kit.Rows.Add(3, "978-605-420-905-4", "Algoritmalar ve Veri Yapıları: C# ve Java Uygulamalı", 3, 2, 2, 2023, 540, "Türkçe", 0, 0);
            kit.Rows.Add(4, "978-975-080-714-5", "İnce Memed 1", 4, 3, 1, 2020, 436, "Türkçe", 0, 0);
            kit.Rows.Add(5, "978-975-363-802-9", "Kürk Mantolu Madonna", 4, 3, 2, 2022, 160, "Türkçe", 0, 0);
            kit.Rows.Add(6, "978-975-403-411-0", "Matematik ve Bilim Üzerine Denemeler", 5, 4, 3, 2019, 248, "Türkçe", 0, 0);

            var ky = Db.Tables["kitap_yazarlari"];
            ky.Rows.Add(1, 1, 1, "Baş Yazar");
            ky.Rows.Add(1, 2, 2, "Ortak Yazar");
            ky.Rows.Add(2, 3, 1, "Baş Yazar");
            ky.Rows.Add(3, 2, 1, "Baş Yazar");
            ky.Rows.Add(4, 4, 1, "Ana Yazar");
            ky.Rows.Add(5, 5, 1, "Ana Yazar");
            ky.Rows.Add(6, 6, 1, "Ana Yazar");

            var kop = Db.Tables["kitap_kopyalari"];
            kop.Rows.Add(1, 1, "BRK-2026-0001", "Yeni", "Ödünçte", "RAF-A1-01 / Sıra 1");
            kop.Rows.Add(1, 2, "BRK-2026-0002", "İyi", "Rafta", "RAF-A1-01 / Sıra 1");
            kop.Rows.Add(1, 3, "BRK-2026-0003", "İyi", "Rafta", "RAF-A1-01 / Sıra 2");
            kop.Rows.Add(2, 1, "BRK-2026-0004", "Yeni", "Rafta", "RAF-A1-01 / Sıra 3");
            kop.Rows.Add(2, 2, "BRK-2026-0005", "İyi", "Rafta", "RAF-A1-01 / Sıra 3");
            kop.Rows.Add(3, 1, "BRK-2026-0006", "Yeni", "Rafta", "RAF-A1-02 / Sıra 1");
            kop.Rows.Add(3, 2, "BRK-2026-0007", "İyi", "Rafta", "RAF-A1-02 / Sıra 2");
            kop.Rows.Add(4, 1, "BRK-2026-0008", "İyi", "Rafta", "RAF-B1 / Sıra 4");
            kop.Rows.Add(4, 2, "BRK-2026-0009", "Orta", "Rafta", "RAF-B1 / Sıra 4");
            kop.Rows.Add(5, 1, "BRK-2026-0010", "Yeni", "Ödünçte", "RAF-B1 / Sıra 7");
            kop.Rows.Add(6, 1, "BRK-2026-0011", "Yeni", "Rafta", "RAF-C1 / Sıra 2");

            var od = Db.Tables["odunc_islemleri"];
            od.Rows.Add(1, 1, 1, 1, 2, DBNull.Value, T.AddDays(-5), T.AddDays(16), DBNull.Value, 0, "Ödünçte");
            od.Rows.Add(2, 2, 2, 1, 2, 2, T.AddDays(-27), T.AddDays(-6), T.AddDays(-8), 0, "İade Edildi");
            od.Rows.Add(3, 3, 4, 1, 2, 3, T.AddDays(-41), T.AddDays(-11), T.AddDays(-5), 0, "İade Edildi");
            od.Rows.Add(4, 4, 5, 1, 3, DBNull.Value, T.AddDays(-18), T.AddDays(-4), DBNull.Value, 0, "Gecikmiş");
            od.Rows.Add(5, 1, 3, 1, 3, 3, T.AddDays(-40), T.AddDays(-19), T.AddDays(-22), 0, "İade Edildi");

            Db.Tables["cezalar"].Rows.Add(1, 3, 3, 6, 5.00m, 30.00m, false, DBNull.Value, DBNull.Value);

            var rez = Db.Tables["rezervasyonlar"];
            rez.Rows.Add(1, 2, 5, N0.AddDays(-2), DBNull.Value, "Beklemede");
            rez.Rows.Add(2, 1, 5, N0.AddDays(-1), DBNull.Value, "Beklemede");
            rez.Rows.Add(3, 3, 5, N0.AddDays(-10), DBNull.Value, "İptal Edildi");

            var yor = Db.Tables["kitap_yorumlari"];
            yor.Rows.Add(1, 1, 1, 5, "Veritabanı dersi ve ER modelleme için okuduğum en kapsamlı başucu kitabı. Normalizasyon örnekleri çok anlaşılır.", 0, 0, N0.AddDays(-4), DBNull.Value);
            yor.Rows.Add(2, 2, 2, 5, "SQL, Trigger ve Stored Procedure konularını adım adım vaka çalışmalarıyla anlatıyor. Kesinlikle tavsiye ederim.", 0, 0, N0.AddDays(-8), DBNull.Value);
            yor.Rows.Add(3, 4, 3, 5, "Yaşar Kemal'in betimlemeleri ve Çukurova atmosferi olağanüstü. Bir solukta okunuyor.", 0, 0, N0.AddDays(-5), DBNull.Value);
            yor.Rows.Add(4, 5, 4, 4, "Karakter analizleri çok derin ve etkileyici, kısa sürede bitirilebilecek harika bir klasik eser.", 0, 0, N0.AddDays(-3), DBNull.Value);
            yor.Rows.Add(5, 3, 1, 4, "C# ile veri yapıları ve algoritma mantığını pekiştirmek isteyenler için kod örnekleri oldukça faydalı.", 0, 0, N0.AddDays(-20), DBNull.Value);

            var oy = Db.Tables["yorum_oylari"];
            foreach (var (yid, uid, b) in new[] { (1, 2, true), (1, 3, true), (1, 4, true), (2, 1, true), (2, 3, true), (3, 1, true), (3, 2, true), (3, 4, false), (4, 1, true), (4, 2, false), (5, 2, true), (5, 4, true) })
                oy.Rows.Add(yid, uid, b, N0.AddDays(-1));

            SeedDemoData();

            FireTriggerStokSenkronize();
            FireTriggerUyeSayacVeCezaSenkronize();
            FireTriggerYorumOySayac();
            FireTriggerRezervasyonSira();

            AddAuditLog("INSERT", "kitap_kopyalari", 1, "Başlangıç katalog ve nüsha verileri yüklendi");
            AddAuditLog("INSERT", "cezalar", 1, "Gecikmeli iade nedeniyle 30.00 TL ceza oluşturuldu");
        }

        // =========================================================================
        // ÇEVRİMDIŞI MOD TRIGGER SİMÜLASYONLARI (PostgreSQL'deki trigger'ların birebir karşılığı)
        // =========================================================================
        public void FireTriggerStokSenkronize()
        {
            var kop = Rows("kitap_kopyalari").ToList();
            foreach (DataRow kr in Db.Tables["kitaplar"].Rows)
            {
                int kid = I(kr["kitap_id"]);
                kr["toplam_adet"] = kop.Count(x => I(x["kitap_id"]) == kid && S(x["kopya_durumu"]) != "Kayıp");
                kr["mevcut_adet"] = kop.Count(x => I(x["kitap_id"]) == kid && S(x["kopya_durumu"]) == "Rafta");
            }
            foreach (DataRow sr in Db.Tables["kutuphane_subeleri"].Rows)
            {
                int sid = I(sr["sube_id"]);
                sr["toplam_kitap_sayisi"] = Rows("kitaplar").Where(x => I(x["sube_id"]) == sid).Sum(x => I(x["toplam_adet"]));
            }
        }

        public void FireTriggerUyeSayacVeCezaSenkronize()
        {
            var od = Rows("odunc_islemleri").ToList();
            var cz = Rows("cezalar").ToList();
            foreach (DataRow ur in Db.Tables["uyeler"].Rows)
            {
                int uid = I(ur["uye_id"]);
                ur["aktif_odunc_sayisi"] = od.Count(x => I(x["uye_id"]) == uid && S(x["odunc_durumu"]) != "İade Edildi");
                ur["toplam_ceza_borcu"] = cz.Where(x => I(x["uye_id"]) == uid && !B(x["odeme_durumu"])).Sum(x => M(x["toplam_ceza_tutari"]));
            }
        }

        /// <summary>fn_rezervasyon_sira_guncelle karşılığı: raftaki her nüsha sıradaki ilk uygun üyeye ayrılır ve
        /// 7 günlük teslim alma süresi başlar. Şu anda kitap alamayan üye sırasını korur ama arkasındakileri bekletmez.</summary>
        public void FireTriggerRezervasyonSira()
        {
            foreach (var grup in Rows("rezervasyonlar").Where(r => S(r["rezervasyon_durumu"]) == "Beklemede").GroupBy(r => I(r["kitap_id"])).ToList())
            {
                int rafta = I(Find("kitaplar", "kitap_id", grup.Key)?["mevcut_adet"]);
                var ayrilan = grup.Where(r => UyeOduncEngeli(I(r["uye_id"])) == null)
                    .OrderBy(r => r["gecerlilik_bitis_tarihi"] == DBNull.Value ? 1 : 0)
                    .ThenBy(r => Convert.ToDateTime(r["talep_tarihi"])).ThenBy(r => I(r["rezervasyon_id"]))
                    .Take(rafta).ToHashSet();
                foreach (var r in grup)
                {
                    if (!ayrilan.Contains(r)) { if (r["gecerlilik_bitis_tarihi"] != DBNull.Value) r["gecerlilik_bitis_tarihi"] = DBNull.Value; }
                    else if (r["gecerlilik_bitis_tarihi"] == DBNull.Value) r["gecerlilik_bitis_tarihi"] = DateTime.Today.AddDays(RezervasyonTeslimGun);
                }
            }
        }

        /// <summary>trg_kullanici_pasif_rezervasyon karşılığı: pasife alınan üyenin bekleyen talepleri iptal edilir.</summary>
        private void PasifUyeRezervasyonIptal(int kullaniciId)
        {
            var u = Find("uyeler", "kullanici_id", kullaniciId);
            if (u == null) return;
            foreach (var r in Rows("rezervasyonlar").Where(r => I(r["uye_id"]) == I(u["uye_id"]) && S(r["rezervasyon_durumu"]) == "Beklemede").ToList())
            {
                r["rezervasyon_durumu"] = "İptal Edildi";
                AddAuditLog("UPDATE", "rezervasyonlar", I(r["rezervasyon_id"]), "Rezervasyon güncellendi (İptal Edildi) — değişen alanlar: rezervasyon_durumu");
            }
        }

        public void FireTriggerYorumOySayac()
        {
            var oylar = Rows("yorum_oylari").ToList();
            foreach (DataRow yr in Db.Tables["kitap_yorumlari"].Rows)
            {
                int yid = I(yr["yorum_id"]);
                yr["begeni_sayisi"] = oylar.Count(o => I(o["yorum_id"]) == yid && B(o["begendi_mi"]));
                yr["begenmeme_sayisi"] = oylar.Count(o => I(o["yorum_id"]) == yid && !B(o["begendi_mi"]));
            }
        }

        public void AddAuditLog(string islemTipi, string tablo, int kayitId, string aciklama)
        {
            int nextId = NextId("sistem_loglari", "log_id");
            object kulId = CurrentUser != null ? CurrentUser.KullaniciId : DBNull.Value;
            Db.Tables["sistem_loglari"].Rows.Add(nextId, kulId, islemTipi, tablo, kayitId, aciklama.Length > 255 ? aciklama.Substring(0, 255) : aciklama, DateTime.Now);
        }

        /// <summary>Süresi geçen ödünçleri 'Gecikmiş', kendisine ayrılan kitabı süresinde almayan üyenin talebini 'Süresi Doldu' yapar (CALL sp_gunluk_durum_guncelle).</summary>
        public void RunDailyMaintenance()
        {
            if (IsPostgresLiveConnected)
            {
                LastExecutedSql = "CALL sp_gunluk_durum_guncelle();";
                ExecLive(LastExecutedSql);
                return;
            }
            bool degisti = false;
            foreach (var o in Rows("odunc_islemleri").Where(o => S(o["odunc_durumu"]) == "Ödünçte" && Convert.ToDateTime(o["son_iade_tarihi"]) < DateTime.Today))
            {
                o["odunc_durumu"] = "Gecikmiş";
                AddAuditLog("UPDATE", "odunc_islemleri", I(o["odunc_id"]), "Ödünç işlemi güncellendi (Gecikmiş) — değişen alanlar: odunc_durumu");
                degisti = true;
            }
            FireTriggerRezervasyonSira();
            foreach (var r in Rows("rezervasyonlar").Where(r => S(r["rezervasyon_durumu"]) == "Beklemede" && r["gecerlilik_bitis_tarihi"] != DBNull.Value
                                                                && Convert.ToDateTime(r["gecerlilik_bitis_tarihi"]) < DateTime.Today).ToList())
            {
                r["rezervasyon_durumu"] = "Süresi Doldu";
                AddAuditLog("UPDATE", "rezervasyonlar", I(r["rezervasyon_id"]), "Rezervasyon güncellendi (Süresi Doldu) — değişen alanlar: rezervasyon_durumu");
                degisti = true;
            }
            if (!degisti) return;
            FireTriggerRezervasyonSira();
            SaveState();
        }

        // =========================================================================
        // KİMLİK DOĞRULAMA, KAYIT VE HESAP İŞLEMLERİ
        // =========================================================================
        public classAktifKullanici Authenticate(string kullaniciAdi, string sifre) => Authenticate(kullaniciAdi, sifre, out _);

        public classAktifKullanici Authenticate(string kullaniciAdi, string sifre, out string hata)
        {
            hata = null;
            string ka = (kullaniciAdi ?? "").Trim();
            if (ka.Length == 0 || string.IsNullOrEmpty(sifre))
            {
                hata = "Kullanıcı adı ve şifre boş bırakılamaz.";
                return null;
            }

            if (IsConnectionLost && !TryReconnect())
            {
                hata = "PostgreSQL sunucusuyla bağlantı kesildi. Sunucuyu kontrol edip tekrar deneyin.";
                return null;
            }

            LastExecutedSql = $"SELECT k.*, r.rol_adi FROM kullanicilar k JOIN roller r USING (rol_id) WHERE lower(k.kullanici_adi) = lower({Q(ka)}) AND k.sifre_hash = fn_sifre_hash({Q(ka)}, '******');";
            var row = Rows("kullanicilar").FirstOrDefault(r => S(r["kullanici_adi"]).Equals(ka, StringComparison.OrdinalIgnoreCase));
            if (row == null || !S(row["sifre_hash"]).Trim().Equals(HashPassword(S(row["kullanici_adi"]), sifre), StringComparison.OrdinalIgnoreCase))
            {
                hata = "Kullanıcı adı veya şifre hatalı.";
                return null;
            }
            if (!B(row["aktif_mi"]))
            {
                hata = "Hesabınız pasif durumdadır. Lütfen kütüphane görevlisiyle iletişime geçin.";
                return null;
            }

            int rolId = I(row["rol_id"]);
            int kulId = I(row["kullanici_id"]);
            var rolRow = Find("roller", "rol_id", rolId);
            var uyeRow = Find("uyeler", "kullanici_id", kulId);
            var perRow = Find("personeller", "kullanici_id", kulId);

            if ((rolId == 3 && uyeRow == null) || (rolId != 3 && perRow == null))
            {
                hata = "Hesabınıza bağlı üye/personel kaydı bulunamadı. Lütfen sistem yöneticisine başvurun.";
                return null;
            }

            CurrentUser = new classAktifKullanici
            {
                KullaniciId = kulId,
                RolId = rolId,
                RolAdi = S(rolRow?["rol_adi"]),
                YetkiSeviyesi = I(rolRow?["yetki_seviyesi"]),
                KullaniciAdi = S(row["kullanici_adi"]),
                Ad = S(row["ad"]),
                Soyad = S(row["soyad"]),
                AdSoyad = $"{row["ad"]} {row["soyad"]}",
                Eposta = S(row["eposta"]),
                UyeId = rolId == 3 ? I(uyeRow["uye_id"]) : (int?)null,
                PersonelId = perRow != null ? I(perRow["personel_id"]) : (int?)null
            };

            string aciklama = $"{CurrentUser.AdSoyad} ({CurrentUser.RolBasligi}) sisteme giriş yaptı.";
            if (IsPostgresLiveConnected)
            {
                ExecLive($"UPDATE kullanicilar SET son_giris_tarihi = CURRENT_TIMESTAMP WHERE kullanici_id = {kulId};\n" +
                         $"INSERT INTO sistem_loglari (kullanici_id, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama) VALUES ({kulId}, 'LOGIN', 'kullanicilar', {kulId}, {Q(aciklama)});");
            }
            else
            {
                row["son_giris_tarihi"] = DateTime.Now;
                AddAuditLog("LOGIN", "kullanicilar", kulId, aciklama);
                SaveState();
            }
            return CurrentUser;
        }

        public void Logout()
        {
            if (CurrentUser == null) return;
            string aciklama = $"{CurrentUser.AdSoyad} oturumu kapattı.";
            if (IsPostgresLiveConnected)
                ExecLive($"INSERT INTO sistem_loglari (kullanici_id, islem_tipi, ilgili_tablo, ilgili_kayit_id, aciklama) VALUES ({CurrentUser.KullaniciId}, 'LOGOUT', 'kullanicilar', {CurrentUser.KullaniciId}, {Q(aciklama)});");
            else if (!IsConnectionLost)
            {
                AddAuditLog("LOGOUT", "kullanicilar", CurrentUser.KullaniciId, aciklama);
                SaveState();
            }
            CurrentUser = null;
        }

        /// <summary>Giriş ekranındaki hızlı demo hesap butonları için her rolden ilk aktif hesabı döndürür.</summary>
        public List<DemoHesap> GetDemoAccounts()
        {
            var list = new List<DemoHesap>();
            foreach (int rol in new[] { 1, 2, 3 })
            {
                var k = Rows("kullanicilar").Where(r => I(r["rol_id"]) == rol && B(r["aktif_mi"])).OrderBy(r => I(r["kullanici_id"])).FirstOrDefault();
                if (k != null)
                    list.Add(new DemoHesap { KullaniciAdi = S(k["kullanici_adi"]), AdSoyad = $"{k["ad"]} {k["soyad"]}", RolId = rol });
            }
            return list;
        }

        private string ValidateMemberInfo(UyeKayitBilgisi b, bool sifreKontrol)
        {
            if (string.IsNullOrWhiteSpace(b.Ad) || string.IsNullOrWhiteSpace(b.Soyad)) return "Ad ve soyad alanları zorunludur.";
            if (!IsValidUsername(b.KullaniciAdi)) return "Kullanıcı adı 3-40 karakter olmalı ve yalnızca İngilizce harf, rakam, nokta (.) ve alt çizgi (_) içermelidir.";
            if (UsernameExists(b.KullaniciAdi)) return "Bu kullanıcı adı başka bir hesap tarafından kullanılıyor.";
            if (sifreKontrol)
            {
                string pErr = CheckPasswordPolicy(b.Sifre);
                if (pErr != null) return pErr;
            }
            if (!IsValidTcKimlik(b.TcKimlikNo)) return "Geçersiz T.C. Kimlik Numarası. 11 haneli olmalı, yalnızca rakam içermeli ve 0 ile başlamamalıdır.";
            if (TcExists(b.TcKimlikNo)) return "Bu T.C. Kimlik Numarası ile kayıtlı bir hesap zaten var.";
            if (!IsValidEmail(b.Eposta)) return "Geçerli bir e-posta adresi girin (örn. ad.soyad@ornek.com).";
            if (EmailExists(b.Eposta)) return "Bu e-posta adresi ile kayıtlı bir hesap zaten var.";
            if (!IsValidPhone(b.Telefon)) return "Telefon numarası 0 ile başlayan 11 haneli olmalıdır (örn. 05321234567).";
            if (b.DogumTarihi.Date > DateTime.Today) return "Doğum tarihi gelecekte olamaz.";
            if (YasHesapla(b.DogumTarihi) < 7) return "Kütüphaneye üye olabilmek için en az 7 yaşında olmalısınız.";
            if (string.IsNullOrWhiteSpace(b.Il) || string.IsNullOrWhiteSpace(b.Ilce)) return "İl ve ilçe alanları zorunludur.";
            if (!Rows("uyelik_tipleri").Any(r => S(r["uyelik_tipi"]) == b.UyelikTipi)) return "Geçersiz üyelik türü.";
            return null;
        }

        /// <summary>Yeni üye kaydı (CALL sp_uye_kayit). Kullanıcı ve üye kaydı tek transaction'da oluşturulur.</summary>
        public (bool Success, string Message) RegisterMember(UyeKayitBilgisi b)
        {
            string err = ValidateMemberInfo(b, sifreKontrol: true);
            if (err != null) return (false, err);
            // Öğrenci dışındaki ayrıcalıklı türler (Akademisyen, VIP) belge kontrolü gerektirir: yalnızca görevli atayabilir
            if (CurrentUser?.IsStaff != true && b.UyelikTipi != "Standart" && b.UyelikTipi != "Öğrenci")
                return (false, "Kendi kaydınızda yalnızca Standart veya Öğrenci üyelik seçilebilir. Akademisyen/VIP üyelik için kütüphane görevlisine başvurun.");

            string ka = b.KullaniciAdi.Trim();
            string hash = HashPassword(ka, b.Sifre);
            string sql = $"CALL sp_uye_kayit({Q(ka)}, {Q(hash)}, {Q(b.Ad.Trim())}, {Q(b.Soyad.Trim())}, {Q(b.TcKimlikNo.Trim())}, {Q(b.Eposta.Trim())}, " +
                         $"{Q((b.Telefon ?? "").Trim())}, {D(b.DogumTarihi)}, {Q(b.Il.Trim())}, {Q(b.Ilce.Trim())}, {QN(b.Adres)}, {Q(b.UyelikTipi)});";

            var res = Persist(sql, () =>
            {
                int kulId = NextId("kullanicilar", "kullanici_id");
                Db.Tables["kullanicilar"].Rows.Add(kulId, 3, ka, hash, b.Ad.Trim(), b.Soyad.Trim(), b.TcKimlikNo.Trim(), b.Eposta.Trim(),
                    string.IsNullOrWhiteSpace(b.Telefon) ? DBNull.Value : b.Telefon.Trim(), DateTime.Now, DBNull.Value, true);
                int uyeId = NextId("uyeler", "uye_id");
                Db.Tables["uyeler"].Rows.Add(uyeId, kulId, $"UYE-{DateTime.Today.Year}-{uyeId:D3}", b.DogumTarihi.Date, b.Il.Trim(), b.Ilce.Trim(),
                    string.IsNullOrWhiteSpace(b.Adres) ? DBNull.Value : b.Adres.Trim(), b.UyelikTipi, 0, 0m);
                AddAuditLog("INSERT", "uyeler", uyeId, $"Üye eklendi (UYE-{DateTime.Today.Year}-{uyeId:D3})");
            }, "");
            if (!res.Success) return res;

            var kRow = Rows("kullanicilar").FirstOrDefault(r => S(r["kullanici_adi"]).Equals(ka, StringComparison.OrdinalIgnoreCase));
            var uRow = kRow != null ? Find("uyeler", "kullanici_id", I(kRow["kullanici_id"])) : null;
            var kural = GetUyelikKurali(b.UyelikTipi);
            return (true, $"Üyelik kaydı oluşturuldu.\n\n• Üyelik No: {S(uRow?["uyelik_no"])}\n• Kullanıcı Adı: {ka}\n• Üyelik Türü: {b.UyelikTipi} " +
                          $"(aynı anda {kural.MaxOdunc} kitap, {kural.SureGun} gün ödünç süresi)");
        }

        /// <summary>Görevlinin kütüphane bankosunda üye kaydı açması. Geçici şifre üretilir ve görevliye gösterilir.</summary>
        public (bool Success, string Message) AddMemberByStaff(UyeKayitBilgisi b)
        {
            b.Sifre = GenerateTemporaryPassword();
            var res = RegisterMember(b);
            if (!res.Success) return res;
            return (true, res.Message + $"\n\n• Geçici Şifre: {b.Sifre}\nBu şifreyi üyeye iletin; üye ilk girişinden sonra 'Şifre Değiştir' ile değiştirmelidir.");
        }

        public (bool Success, string Message) ChangePassword(string mevcutSifre, string yeniSifre, string yeniSifreTekrar)
        {
            if (CurrentUser == null) return (false, "Oturum bulunamadı.");
            var row = Find("kullanicilar", "kullanici_id", CurrentUser.KullaniciId);
            if (row == null) return (false, "Kullanıcı kaydı bulunamadı.");
            if (!S(row["sifre_hash"]).Trim().Equals(HashPassword(CurrentUser.KullaniciAdi, mevcutSifre ?? ""), StringComparison.OrdinalIgnoreCase))
                return (false, "Mevcut şifreniz hatalı.");
            if (yeniSifre != yeniSifreTekrar) return (false, "Yeni şifre ile tekrarı eşleşmiyor.");
            if (yeniSifre == mevcutSifre) return (false, "Yeni şifre mevcut şifrenizle aynı olamaz.");
            string pErr = CheckPasswordPolicy(yeniSifre);
            if (pErr != null) return (false, pErr);

            string hash = HashPassword(CurrentUser.KullaniciAdi, yeniSifre);
            return Persist($"UPDATE kullanicilar SET sifre_hash = {Q(hash)} WHERE kullanici_id = {CurrentUser.KullaniciId};", () =>
            {
                row["sifre_hash"] = hash;
                AddAuditLog("UPDATE", "kullanicilar", CurrentUser.KullaniciId, $"Kullanıcı hesabı güncellendi ({CurrentUser.KullaniciAdi}) — değişen alanlar: sifre_hash");
            }, "Şifreniz başarıyla değiştirildi.");
        }

        /// <summary>Şifresini unutan üyeye (görevli) veya personele (yalnızca yönetici) geçici şifre üretir.</summary>
        public (bool Success, string Message) ResetPassword(int kullaniciId)
        {
            var k = Find("kullanicilar", "kullanici_id", kullaniciId);
            if (k == null) return (false, "Kullanıcı bulunamadı.");
            if (CurrentUser?.IsStaff != true) return (false, "Şifre sıfırlama yalnızca kütüphane görevlileri tarafından yapılabilir.");
            if (kullaniciId == CurrentUser.KullaniciId) return (false, "Kendi şifrenizi 'Şifremi Değiştir' penceresinden değiştirebilirsiniz.");
            if (I(k["rol_id"]) != 3 && !CurrentUser.IsAdmin) return (false, "Personel şifrelerini yalnızca yönetici sıfırlayabilir.");

            string ka = S(k["kullanici_adi"]), adSoyad = $"{k["ad"]} {k["soyad"]}";
            string gecici = GenerateTemporaryPassword();
            string hash = HashPassword(ka, gecici);
            return Persist($"UPDATE kullanicilar SET sifre_hash = {Q(hash)} WHERE kullanici_id = {kullaniciId};", () =>
            {
                k["sifre_hash"] = hash;
                AddAuditLog("UPDATE", "kullanicilar", kullaniciId, $"Kullanıcı hesabı güncellendi ({ka}) — değişen alanlar: sifre_hash");
            }, $"{adSoyad} için geçici şifre oluşturuldu.\n\n• Kullanıcı Adı: {ka}\n• Geçici Şifre: {gecici}\n\nEski şifre artık geçersizdir. Bu şifreyi kullanıcıya iletin; ilk girişinden sonra 'Şifremi Değiştir' ile değiştirmelidir.");
        }

        /// <summary>Üyenin kendi iletişim/adres bilgilerini güncellemesi (ad, soyad, TC ve üyelik türü değiştirilemez).</summary>
        public (bool Success, string Message) UpdateOwnProfile(string eposta, string telefon, string il, string ilce, string adres)
        {
            if (CurrentUser?.UyeId == null) return (false, "Bu işlem yalnızca üyeler içindir.");
            if (!IsValidEmail(eposta)) return (false, "Geçerli bir e-posta adresi girin.");
            if (EmailExists(eposta, CurrentUser.KullaniciId)) return (false, "Bu e-posta adresi başka bir hesapta kayıtlı.");
            if (!IsValidPhone(telefon)) return (false, "Telefon numarası 0 ile başlayan 11 haneli olmalıdır.");
            if (string.IsNullOrWhiteSpace(il) || string.IsNullOrWhiteSpace(ilce)) return (false, "İl ve ilçe zorunludur.");

            int uyeId = CurrentUser.UyeId.Value;
            string sql = $"UPDATE kullanicilar SET eposta = {Q(eposta.Trim())}, telefon = {QN(telefon)} WHERE kullanici_id = {CurrentUser.KullaniciId};\n" +
                         $"UPDATE uyeler SET adres_il = {Q(il.Trim())}, adres_ilce = {Q(ilce.Trim())}, adres_detay = {QN(adres)} WHERE uye_id = {uyeId};";
            return Persist(sql, () =>
            {
                var k = Find("kullanicilar", "kullanici_id", CurrentUser.KullaniciId);
                k["eposta"] = eposta.Trim();
                k["telefon"] = string.IsNullOrWhiteSpace(telefon) ? DBNull.Value : telefon.Trim();
                var u = Find("uyeler", "uye_id", uyeId);
                u["adres_il"] = il.Trim(); u["adres_ilce"] = ilce.Trim();
                u["adres_detay"] = string.IsNullOrWhiteSpace(adres) ? DBNull.Value : adres.Trim();
                AddAuditLog("UPDATE", "uyeler", uyeId, $"Üye kendi profil bilgilerini güncelledi ({S(u["uyelik_no"])})");
            }, "Profil bilgileriniz güncellendi.");
        }

        // =========================================================================
        // ÜYELİK KURALLARI
        // =========================================================================
        public UyelikKurali GetUyelikKurali(string tip)
        {
            var r = Rows("uyelik_tipleri").FirstOrDefault(x => S(x["uyelik_tipi"]) == tip);
            return r == null
                ? new UyelikKurali { Tip = tip, MaxOdunc = 3, SureGun = 14 }
                : new UyelikKurali { Tip = tip, MaxOdunc = I(r["max_odunc"]), SureGun = I(r["odunc_suresi_gun"]) };
        }

        public UyelikKurali GetUyelikKuraliByUye(int uyeId) => GetUyelikKurali(S(Find("uyeler", "uye_id", uyeId)?["uyelik_tipi"]));

        private bool IsUserActiveByUye(int uyeId)
        {
            var u = Find("uyeler", "uye_id", uyeId);
            var k = u != null ? Find("kullanicilar", "kullanici_id", I(u["kullanici_id"])) : null;
            return k != null && B(k["aktif_mi"]);
        }

        // =========================================================================
        // STORED PROCEDURE ÇAĞRILARI: ÖDÜNÇ / İADE / CEZA / SÜRE UZATMA
        // =========================================================================
        /// <summary>Üye şu anda kitap ödünç alamıyorsa sebebini, alabiliyorsa null döndürür (fn_uye_odunc_engeli karşılığı).</summary>
        public string UyeOduncEngeli(int uyeId)
        {
            var uyeRow = Find("uyeler", "uye_id", uyeId);
            if (uyeRow == null) return "Üye kaydı bulunamadı.";
            if (!IsUserActiveByUye(uyeId)) return "Üyelik hesabı pasif durumda olduğu için ödünç verilemez.";

            decimal borc = M(uyeRow["toplam_ceza_borcu"]);
            if (borc > 0) return $"Üyenin {borc:N2} TL ödenmemiş ceza borcu var. Borç ödenmeden yeni kitap verilemez.";

            int geciken = Rows("odunc_islemleri").Count(o => I(o["uye_id"]) == uyeId && S(o["odunc_durumu"]) != "İade Edildi" && Convert.ToDateTime(o["son_iade_tarihi"]) < DateTime.Today);
            if (geciken > 0) return $"Üyenin iade tarihi geçmiş {geciken} kitabı var. Önce bu kitaplar iade edilmelidir.";

            var kural = GetUyelikKurali(S(uyeRow["uyelik_tipi"]));
            if (I(uyeRow["aktif_odunc_sayisi"]) >= kural.MaxOdunc) return $"{kural.Tip} üyeleri aynı anda en fazla {kural.MaxOdunc} kitap ödünç alabilir.";
            return null;
        }

        /// <summary>Kitabın rafta olup sıradaki üyelere ayrılmış (teslim alma süresi başlamış) nüsha sayısı.</summary>
        public int AyrilanNushaSayisi(int kitapId, int? haricUyeId = null) =>
            Rows("rezervasyonlar").Count(r => I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede"
                                              && r["gecerlilik_bitis_tarihi"] != DBNull.Value && I(r["uye_id"]) != (haricUyeId ?? -1));

        /// <summary>Ödünç verme ön kontrolü (CALL sp_kitap_odunc_ver ile aynı kurallar). Uygunsa null döner.</summary>
        public string CheckLoanEligibility(int uyeId, int kitapId)
        {
            string engel = UyeOduncEngeli(uyeId);
            if (engel != null) return engel;

            if (Rows("odunc_islemleri").Any(o => I(o["uye_id"]) == uyeId && I(o["kitap_id"]) == kitapId && S(o["odunc_durumu"]) != "İade Edildi"))
                return "Üye bu kitabın bir nüshasını zaten ödünç almış durumda.";

            // Rezervasyon sırası: teslim alma süresi başlamış üyelere ayrılan nüshalar başkasına verilemez
            int ayrilan = AyrilanNushaSayisi(kitapId, uyeId);
            bool kendisineAyrildi = AyrilanNushaSayisi(kitapId) > ayrilan;
            int rafta = I(Find("kitaplar", "kitap_id", kitapId)?["mevcut_adet"]);
            if (!kendisineAyrildi && ayrilan >= rafta && rafta > 0) return $"Raftaki nüshalar, bu kitabı daha önce rezerve eden {ayrilan} üye için ayrılmıştır.";
            return null;
        }

        /// <summary>Nüsha rafa döndüğünde görevliye gösterilecek "sıradaki üye" notu; kitabı bekleyen yoksa boş metin.</summary>
        private string SiradakiUyeNotu(int kitapId)
        {
            var bekleyen = Rows("rezervasyonlar").Where(r => I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede").ToList();
            if (bekleyen.Count == 0) return "";
            var siradaki = bekleyen.Where(r => r["gecerlilik_bitis_tarihi"] != DBNull.Value)
                .OrderByDescending(r => Convert.ToDateTime(r["gecerlilik_bitis_tarihi"])).ThenByDescending(r => Convert.ToDateTime(r["talep_tarihi"])).FirstOrDefault();
            if (siradaki == null)
                return "\n\n📌 Bu kitabı bekleyen üyeler var ancak şu anda hiçbiri kitap alabilecek durumda değil (borç, gecikme veya dolu limit). Nüsha rafta serbesttir.";
            var kul = UyeKullaniciRow(I(siradaki["uye_id"]));
            return $"\n\n📌 DİKKAT: Bu kitap için rezervasyon sırası var.\nNüshayı sıradaki üyeye ayırın: {kul?["ad"]} {kul?["soyad"]} (Tel: {S(kul?["telefon"])})\n" +
                   $"Üye kitabı {Convert.ToDateTime(siradaki["gecerlilik_bitis_tarihi"]):dd.MM.yyyy} tarihine kadar teslim alabilir.";
        }

        public (bool Success, string Message) CallSpKitapOduncVer(int uyeId, int kitapId, int kopyaNo, int personelId)
        {
            string err = CheckLoanEligibility(uyeId, kitapId);
            if (err != null) return (false, err);

            var kopyaRow = Rows("kitap_kopyalari").FirstOrDefault(r => I(r["kitap_id"]) == kitapId && I(r["kopya_no"]) == kopyaNo);
            if (kopyaRow == null) return (false, "Seçilen kitap nüshası bulunamadı.");
            if (S(kopyaRow["kopya_durumu"]) != "Rafta") return (false, $"Seçilen nüsha şu anda rafta değil (Durum: {kopyaRow["kopya_durumu"]}).");

            var kural = GetUyelikKuraliByUye(uyeId);
            DateTime sonIade = DateTime.Today.AddDays(kural.SureGun);
            var res = Persist($"CALL sp_kitap_odunc_ver({uyeId}, {kitapId}, {kopyaNo}, {personelId});", () =>
            {
                int nextId = NextId("odunc_islemleri", "odunc_id");
                Db.Tables["odunc_islemleri"].Rows.Add(nextId, uyeId, kitapId, kopyaNo, personelId, DBNull.Value, DateTime.Today, sonIade, DBNull.Value, 0, "Ödünçte");
                kopyaRow["kopya_durumu"] = "Ödünçte";
                foreach (var rez in Rows("rezervasyonlar").Where(r => I(r["uye_id"]) == uyeId && I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede"))
                    rez["rezervasyon_durumu"] = "Tamamlandı";
                FireTriggerStokSenkronize();
                FireTriggerUyeSayacVeCezaSenkronize();
                AddAuditLog("INSERT", "odunc_islemleri", nextId, "Ödünç işlemi eklendi (Ödünçte)");
            }, "");
            if (!res.Success) return res;

            var yeni = Rows("odunc_islemleri").Where(o => I(o["kitap_id"]) == kitapId && I(o["kopya_no"]) == kopyaNo && S(o["odunc_durumu"]) != "İade Edildi")
                                              .OrderByDescending(o => I(o["odunc_id"])).FirstOrDefault();
            return (true, $"Kitap ödünç verildi.\n• İşlem No: #{I(yeni?["odunc_id"])}\n• Son İade Tarihi: {sonIade:dd.MM.yyyy} ({kural.SureGun} gün — {kural.Tip} üyeliği)");
        }

        public (bool Success, string Message) CallSpKitapIadeAl(int oduncId, int teslimAlanPersonelId, string yeniKondisyon)
        {
            var oduncRow = Find("odunc_islemleri", "odunc_id", oduncId);
            if (oduncRow == null) return (false, "Ödünç kaydı bulunamadı.");
            if (S(oduncRow["odunc_durumu"]) == "İade Edildi") return (false, "Bu kitap zaten iade alınmış.");

            int kitapId = I(oduncRow["kitap_id"]);
            int kopyaNo = I(oduncRow["kopya_no"]);
            int uyeId = I(oduncRow["uye_id"]);
            DateTime sonIade = Convert.ToDateTime(oduncRow["son_iade_tarihi"]);
            int gecikme = Math.Max(0, (DateTime.Today - sonIade.Date).Days);

            var res = Persist($"CALL sp_kitap_iade_al({oduncId}, {teslimAlanPersonelId}, {Q(yeniKondisyon)});", () =>
            {
                oduncRow["teslim_alan_personel_id"] = teslimAlanPersonelId;
                oduncRow["gercek_iade_tarihi"] = DateTime.Today;
                oduncRow["odunc_durumu"] = "İade Edildi";
                var kopyaRow = Rows("kitap_kopyalari").FirstOrDefault(r => I(r["kitap_id"]) == kitapId && I(r["kopya_no"]) == kopyaNo);
                if (kopyaRow != null)
                {
                    kopyaRow["kopya_durumu"] = "Rafta";
                    kopyaRow["kondisyon_durumu"] = yeniKondisyon;
                }
                if (gecikme > 0)
                {
                    int cezaId = NextId("cezalar", "ceza_id");
                    Db.Tables["cezalar"].Rows.Add(cezaId, oduncId, uyeId, gecikme, GunlukCezaTutari, gecikme * GunlukCezaTutari, false, DBNull.Value, DBNull.Value);
                    AddAuditLog("INSERT", "cezalar", cezaId, $"Ceza kaydı eklendi ({gecikme * GunlukCezaTutari:N2})");
                }
                FireTriggerStokSenkronize();
                FireTriggerUyeSayacVeCezaSenkronize();
                AddAuditLog("UPDATE", "odunc_islemleri", oduncId, "Ödünç işlemi güncellendi (İade Edildi) — değişen alanlar: gercek_iade_tarihi, odunc_durumu, teslim_alan_personel_id");
            }, "");
            if (!res.Success) return res;

            var sb = new StringBuilder("Kitap iade alındı ve nüsha rafa geri kondu.\n");
            sb.Append(gecikme > 0
                ? $"• {gecikme} gün gecikme nedeniyle üyenin hesabına {gecikme * GunlukCezaTutari:N2} TL gecikme cezası yansıtıldı."
                : "• Kitap zamanında teslim edildi, ceza yok.");

            sb.Append(SiradakiUyeNotu(kitapId));
            return (true, sb.ToString());
        }

        public (bool Success, string Message) CallSpCezaTahsilEt(int cezaId, int personelId)
        {
            var cezaRow = Find("cezalar", "ceza_id", cezaId);
            if (cezaRow == null) return (false, "Ceza kaydı bulunamadı.");
            if (B(cezaRow["odeme_durumu"])) return (false, "Bu ceza zaten tahsil edilmiş.");
            decimal tutar = M(cezaRow["toplam_ceza_tutari"]);

            int cezaUyeId = I(cezaRow["uye_id"]);
            var res = Persist($"CALL sp_ceza_tahsil_et({cezaId}, {personelId});", () =>
            {
                cezaRow["odeme_durumu"] = true;
                cezaRow["odeme_tarihi"] = DateTime.Now;
                cezaRow["tahsil_eden_personel_id"] = personelId;
                FireTriggerUyeSayacVeCezaSenkronize();
                AddAuditLog("UPDATE", "cezalar", cezaId, $"Ceza kaydı güncellendi ({tutar:N2}) — değişen alanlar: odeme_durumu, odeme_tarihi");
            }, "");
            if (!res.Success) return res;
            decimal kalan = M(Find("uyeler", "uye_id", cezaUyeId)?["toplam_ceza_borcu"]);
            return (true, $"{UyeAdSoyad(cezaUyeId)} adlı üyeden {tutar:N2} TL gecikme cezası tahsil edildi.\n" +
                          (kalan > 0 ? $"Üyenin kalan borcu: {kalan:N2} TL" : "Üyenin ödenmemiş borcu kalmadı."));
        }

        /// <summary>Ödüncün süresi uzatılamıyorsa sebebini, uzatılabiliyorsa null döndürür (sp_odunc_sure_uzat kuralları).</summary>
        public string UzatmaEngeli(int oduncId, int uyeId)
        {
            var o = Find("odunc_islemleri", "odunc_id", oduncId);
            if (o == null || I(o["uye_id"]) != uyeId) return "Size ait böyle bir ödünç kaydı bulunamadı.";
            if (S(o["odunc_durumu"]) == "İade Edildi") return "İade edilmiş bir kitabın süresi uzatılamaz.";
            if (S(o["odunc_durumu"]) == "Gecikmiş" || Convert.ToDateTime(o["son_iade_tarihi"]) < DateTime.Today)
                return "İade tarihi geçmiş kitapların süresi uzatılamaz. Lütfen kitabı kütüphaneye iade edin.";
            if (I(o["uzatma_sayisi"]) >= 1) return "Bu ödünç işleminin süresi daha önce uzatılmış. Bir ödünç yalnızca bir kez uzatılabilir.";
            int kitapId = I(o["kitap_id"]);
            if (Rows("rezervasyonlar").Any(r => I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede"))
                return "Bu kitabı sırada bekleyen başka üyeler olduğu için süre uzatılamaz.";
            if (M(Find("uyeler", "uye_id", uyeId)?["toplam_ceza_borcu"]) > 0) return "Ödenmemiş ceza borcunuz olduğu için süre uzatılamaz.";
            return null;
        }

        public (bool Success, string Message) ExtendLoan(int oduncId, int uyeId)
        {
            string engel = UzatmaEngeli(oduncId, uyeId);
            if (engel != null) return (false, engel);
            var o = Find("odunc_islemleri", "odunc_id", oduncId);

            var kural = GetUyelikKuraliByUye(uyeId);
            DateTime yeniTarih = Convert.ToDateTime(o["son_iade_tarihi"]).AddDays(kural.SureGun);
            return Persist($"CALL sp_odunc_sure_uzat({oduncId}, {uyeId});", () =>
            {
                o["son_iade_tarihi"] = yeniTarih;
                o["uzatma_sayisi"] = I(o["uzatma_sayisi"]) + 1;
                AddAuditLog("UPDATE", "odunc_islemleri", oduncId, "Ödünç işlemi güncellendi (Ödünçte) — değişen alanlar: son_iade_tarihi, uzatma_sayisi");
            }, $"Ödünç süreniz {kural.SureGun} gün uzatıldı.\nYeni son iade tarihi: {yeniTarih:dd.MM.yyyy}");
        }

        public (bool Success, string Message) CallSpPersonelKidemZammi()
        {
            if (Rows("sistem_loglari").Any(l => S(l["islem_tipi"]) == "KIDEM_ZAMMI" && Convert.ToDateTime(l["islem_zamani"]).Year == DateTime.Today.Year))
                return (false, $"{DateTime.Today.Year} yılı kıdem zammı zaten uygulanmış. Aynı yıl içinde ikinci kez uygulanamaz.");

            var aktifler = Rows("personeller").Where(p => B(Find("kullanicilar", "kullanici_id", I(p["kullanici_id"]))?["aktif_mi"])).ToList();
            int adet = aktifler.Count;
            return Persist("CALL sp_personel_kidem_zammi();", () =>
            {
                foreach (DataRow pr in aktifler)
                {
                    DateTime giris = Convert.ToDateTime(pr["ise_giris_tarihi"]);
                    int kidem = YasHesapla(giris);
                    decimal oran = kidem < 3 ? 1.04m : (kidem < 6 ? 1.06m : 1.08m);
                    pr["maas"] = Math.Round(M(pr["maas"]) * oran, 2);
                }
                AddAuditLog("KIDEM_ZAMMI", "personeller", 0, $"{DateTime.Today.Year} yılı kıdem zammı uygulandı ({adet} personel).");
            }, $"{DateTime.Today.Year} yılı kıdem zammı uygulandı.\n• 3 yıldan az: %4\n• 3 yıl ve üzeri: %6\n• 6 yıl ve üzeri: %8\nToplam {adet} aktif personel. (Bu işlem yılda bir kez yapılabilir.)");
        }

        // =========================================================================
        // KİTAP / NÜSHA CRUD
        // =========================================================================
        private static string NormalizeIsbn(string isbn) => new string((isbn ?? "").Where(c => char.IsDigit(c) || c == 'X' || c == 'x').ToArray()).ToUpperInvariant();

        private string ValidateBook(string isbn, string kitapAdi, int basimYili, int sayfaSayisi, string dil, int? haricKitapId)
        {
            string n = NormalizeIsbn(isbn);
            if (n.Length != 10 && n.Length != 13) return "ISBN 10 veya 13 haneli olmalıdır (tireler dahil edilmez).";
            if (Rows("kitaplar").Any(r => NormalizeIsbn(S(r["isbn"])) == n && I(r["kitap_id"]) != (haricKitapId ?? -1)))
                return "Bu ISBN numarasına sahip bir kitap zaten kayıtlı.";
            if (string.IsNullOrWhiteSpace(kitapAdi)) return "Kitap adı zorunludur.";
            if (kitapAdi.Trim().Length > 150) return "Kitap adı en fazla 150 karakter olabilir.";
            if (basimYili < 1450 || basimYili > DateTime.Today.Year) return $"Basım yılı 1450 ile {DateTime.Today.Year} arasında olmalıdır.";
            if (sayfaSayisi <= 0) return "Sayfa sayısı pozitif bir sayı olmalıdır.";
            if (string.IsNullOrWhiteSpace(dil)) return "Dil alanı zorunludur.";
            return null;
        }

        /// <summary>Tek yazar 'Ana Yazar'; birden fazla yazarda ilki 'Baş Yazar', diğerleri 'Ortak Yazar' olur.</summary>
        private static string YazarRolu(int sira, int toplam) => toplam == 1 ? "Ana Yazar" : (sira == 0 ? "Baş Yazar" : "Ortak Yazar");

        /// <summary>Kitabın yazarları, yazar sırasına göre.</summary>
        public List<int> GetBookAuthorIds(int kitapId) =>
            Rows("kitap_yazarlari").Where(r => I(r["kitap_id"]) == kitapId).OrderBy(r => I(r["yazar_sirasi"])).Select(r => I(r["yazar_id"])).ToList();

        private int _barkodOfset = 0;
        private string NextBarcode()
        {
            int max = Rows("kitap_kopyalari")
                .Select(r => Regex.Match(S(r["barkod_no"]), @"^BRK-\d{4}-(\d+)$"))
                .Where(m => m.Success)
                .Select(m => int.Parse(m.Groups[1].Value, Inv))
                .DefaultIfEmpty(0).Max();
            _barkodOfset++;
            return $"BRK-{DateTime.Today.Year}-{max + _barkodOfset:D4}";
        }

        public (bool Success, string Message) AddBook(string isbn, string kitapAdi, int kategoriId, int yayineviId, int subeId, int basimYili, int sayfaSayisi, string dil, IReadOnlyList<int> yazarIds, int kopyaAdedi, string rafKonumu)
        {
            string err = ValidateBook(isbn, kitapAdi, basimYili, sayfaSayisi, dil, null);
            if (err != null) return (false, err);
            if (kopyaAdedi < 1 || kopyaAdedi > 50) return (false, "Eklenecek nüsha adedi 1 ile 50 arasında olmalıdır.");
            var yazarlar = (yazarIds ?? Array.Empty<int>()).Where(y => y > 0).Distinct().ToList();
            if (yazarlar.Count == 0) return (false, "Lütfen kitabın en az bir yazarını seçin.");
            if (kategoriId <= 0 || yayineviId <= 0 || subeId <= 0) return (false, "Lütfen kategori, yayınevi ve şube seçin.");

            string raf = string.IsNullOrWhiteSpace(rafKonumu) ? S(Find("kategoriler", "kategori_id", kategoriId)?["raf_kodu"]) : rafKonumu.Trim();
            _barkodOfset = 0;
            var barkodlar = Enumerable.Range(1, kopyaAdedi).Select(_ => NextBarcode()).ToList();
            _barkodOfset = 0;

            const string kid = "currval(pg_get_serial_sequence('kitaplar', 'kitap_id'))";
            var sb = new StringBuilder();
            sb.AppendLine($"INSERT INTO kitaplar (isbn, kitap_adi, kategori_id, yayinevi_id, sube_id, basim_yili, sayfa_sayisi, dil) VALUES ({Q(isbn.Trim())}, {Q(kitapAdi.Trim())}, {kategoriId}, {yayineviId}, {subeId}, {basimYili}, {sayfaSayisi}, {Q(dil.Trim())});");
            for (int i = 0; i < yazarlar.Count; i++)
                sb.AppendLine($"INSERT INTO kitap_yazarlari (kitap_id, yazar_id, yazar_sirasi, katki_rolu) VALUES ({kid}, {yazarlar[i]}, {i + 1}, {Q(YazarRolu(i, yazarlar.Count))});");
            for (int i = 0; i < kopyaAdedi; i++)
                sb.AppendLine($"INSERT INTO kitap_kopyalari (kitap_id, kopya_no, barkod_no, kondisyon_durumu, kopya_durumu, raf_konumu) VALUES ({kid}, {i + 1}, {Q(barkodlar[i])}, 'Yeni', 'Rafta', {QN(raf)});");

            return Persist(sb.ToString(), () =>
            {
                int nextId = NextId("kitaplar", "kitap_id");
                Db.Tables["kitaplar"].Rows.Add(nextId, isbn.Trim(), kitapAdi.Trim(), kategoriId, yayineviId, subeId, basimYili, sayfaSayisi, dil.Trim(), 0, 0);
                for (int i = 0; i < yazarlar.Count; i++)
                    Db.Tables["kitap_yazarlari"].Rows.Add(nextId, yazarlar[i], i + 1, YazarRolu(i, yazarlar.Count));
                for (int i = 0; i < kopyaAdedi; i++)
                    Db.Tables["kitap_kopyalari"].Rows.Add(nextId, i + 1, barkodlar[i], "Yeni", "Rafta", raf);
                FireTriggerStokSenkronize();
                AddAuditLog("INSERT", "kitaplar", nextId, $"Kitap eklendi ({kitapAdi.Trim()})");
            }, $"'{kitapAdi.Trim()}' kitabı {kopyaAdedi} nüsha ile kataloğa eklendi.\nBarkodlar: {barkodlar.First()} … {barkodlar.Last()}");
        }

        public (bool Success, string Message) UpdateBook(int kitapId, string isbn, string kitapAdi, int kategoriId, int yayineviId, int subeId, int basimYili, int sayfaSayisi, string dil, IReadOnlyList<int> yazarIds)
        {
            var row = Find("kitaplar", "kitap_id", kitapId);
            if (row == null) return (false, "Güncellenecek kitap bulunamadı. Lütfen listeden bir kitap seçin.");
            string err = ValidateBook(isbn, kitapAdi, basimYili, sayfaSayisi, dil, kitapId);
            if (err != null) return (false, err);

            var yazarlar = (yazarIds ?? Array.Empty<int>()).Where(y => y > 0).Distinct().ToList();
            if (yazarlar.Count == 0) return (false, "Lütfen kitabın en az bir yazarını seçin.");
            if (kategoriId <= 0 || yayineviId <= 0 || subeId <= 0) return (false, "Lütfen kategori, yayınevi ve şube seçin.");
            var sb = new StringBuilder();
            sb.AppendLine($"UPDATE kitaplar SET isbn = {Q(isbn.Trim())}, kitap_adi = {Q(kitapAdi.Trim())}, kategori_id = {kategoriId}, yayinevi_id = {yayineviId}, sube_id = {subeId}, basim_yili = {basimYili}, sayfa_sayisi = {sayfaSayisi}, dil = {Q(dil.Trim())} WHERE kitap_id = {kitapId};");
            bool yazarDegisir = !GetBookAuthorIds(kitapId).SequenceEqual(yazarlar);
            if (yazarDegisir)
            {
                sb.AppendLine($"DELETE FROM kitap_yazarlari WHERE kitap_id = {kitapId};");
                for (int i = 0; i < yazarlar.Count; i++)
                    sb.AppendLine($"INSERT INTO kitap_yazarlari (kitap_id, yazar_id, yazar_sirasi, katki_rolu) VALUES ({kitapId}, {yazarlar[i]}, {i + 1}, {Q(YazarRolu(i, yazarlar.Count))});");
            }

            return Persist(sb.ToString(), () =>
            {
                row["isbn"] = isbn.Trim(); row["kitap_adi"] = kitapAdi.Trim(); row["kategori_id"] = kategoriId;
                row["yayinevi_id"] = yayineviId; row["sube_id"] = subeId; row["basim_yili"] = basimYili;
                row["sayfa_sayisi"] = sayfaSayisi; row["dil"] = dil.Trim();
                if (yazarDegisir)
                {
                    foreach (var y in Rows("kitap_yazarlari").Where(r => I(r["kitap_id"]) == kitapId).ToList()) y.Delete();
                    Db.Tables["kitap_yazarlari"].AcceptChanges();
                    for (int i = 0; i < yazarlar.Count; i++)
                        Db.Tables["kitap_yazarlari"].Rows.Add(kitapId, yazarlar[i], i + 1, YazarRolu(i, yazarlar.Count));
                }
                FireTriggerStokSenkronize();
                AddAuditLog("UPDATE", "kitaplar", kitapId, $"Kitap güncellendi ({kitapAdi.Trim()})");
            }, $"'{kitapAdi.Trim()}' kitabının bilgileri güncellendi.");
        }

        public (bool Success, string Message) DeleteBook(int kitapId)
        {
            var row = Find("kitaplar", "kitap_id", kitapId);
            if (row == null) return (false, "Silinecek kitap bulunamadı.");
            if (Rows("odunc_islemleri").Any(r => I(r["kitap_id"]) == kitapId))
                return (false, "Bu kitap daha önce ödünç verildiği için katalogdan silinemez; geçmiş ödünç kayıtları korunmalıdır.\n\n" +
                               "Kitap artık kullanılmayacaksa nüshalarını 'Kayıp' veya 'Bakımda' olarak işaretleyebilirsiniz.");
            if (Rows("rezervasyonlar").Any(r => I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede"))
                return (false, "Bu kitabı bekleyen rezervasyonlar var. Önce rezervasyonları iptal edin.");

            string ad = S(row["kitap_adi"]);
            return Persist($"DELETE FROM kitaplar WHERE kitap_id = {kitapId};", () =>
            {
                foreach (var t in new[] { "kitap_kopyalari", "kitap_yazarlari", "rezervasyonlar" })
                    foreach (var r in Rows(t).Where(r => I(r["kitap_id"]) == kitapId).ToList()) r.Delete();
                var yorumIds = Rows("kitap_yorumlari").Where(r => I(r["kitap_id"]) == kitapId).Select(r => I(r["yorum_id"])).ToList();
                foreach (var r in Rows("yorum_oylari").Where(r => yorumIds.Contains(I(r["yorum_id"]))).ToList()) r.Delete();
                foreach (var r in Rows("kitap_yorumlari").Where(r => I(r["kitap_id"]) == kitapId).ToList()) r.Delete();
                row.Delete();
                Db.AcceptChanges();
                FireTriggerStokSenkronize();
                AddAuditLog("DELETE", "kitaplar", kitapId, $"Kitap silindi ({ad})");
            }, $"'{ad}' kitabı ve tüm nüshaları katalogdan kaldırıldı.");
        }

        public (bool Success, string Message) AddBookCopy(int kitapId, string kondisyon, string rafKonumu)
        {
            var kitap = Find("kitaplar", "kitap_id", kitapId);
            if (kitap == null) return (false, "Lütfen önce listeden bir kitap seçin.");

            var mevcut = Rows("kitap_kopyalari").Where(r => I(r["kitap_id"]) == kitapId).ToList();
            int nextNo = mevcut.Count == 0 ? 1 : mevcut.Max(r => I(r["kopya_no"])) + 1;
            _barkodOfset = 0;
            string barkod = NextBarcode();
            _barkodOfset = 0;
            string raf = !string.IsNullOrWhiteSpace(rafKonumu) ? rafKonumu.Trim()
                       : mevcut.Select(r => S(r["raf_konumu"])).FirstOrDefault(x => x.Length > 0) ?? "";

            string kitapAdi = S(kitap["kitap_adi"]);
            var res = Persist($"INSERT INTO kitap_kopyalari (kitap_id, kopya_no, barkod_no, kondisyon_durumu, kopya_durumu, raf_konumu) VALUES ({kitapId}, {nextNo}, {Q(barkod)}, {Q(kondisyon)}, 'Rafta', {QN(raf)});", () =>
            {
                Db.Tables["kitap_kopyalari"].Rows.Add(kitapId, nextNo, barkod, kondisyon, "Rafta", raf);
                FireTriggerStokSenkronize();
                AddAuditLog("INSERT", "kitap_kopyalari", kitapId, $"Nüsha eklendi ({barkod})");
            }, $"'{kitapAdi}' için yeni nüsha eklendi.\n• Nüsha No: {nextNo}\n• Barkod: {barkod}\nNüsha rafa eklendi ve stok bilgisi güncellendi.");
            return res.Success ? (true, res.Message + SiradakiUyeNotu(kitapId)) : res;
        }

        /// <summary>Nüshanın Rafta / Bakımda / Kayıp durumunu değiştirir. Ödünçteki nüsha ancak iade ile rafa döner.</summary>
        public (bool Success, string Message) UpdateCopyStatus(int kitapId, int kopyaNo, string yeniDurum)
        {
            if (!new[] { "Rafta", "Bakımda", "Kayıp" }.Contains(yeniDurum)) return (false, "Geçersiz nüsha durumu.");
            var k = Rows("kitap_kopyalari").FirstOrDefault(r => I(r["kitap_id"]) == kitapId && I(r["kopya_no"]) == kopyaNo);
            if (k == null) return (false, "Lütfen alttaki nüsha listesinden bir nüsha seçin.");
            string eski = S(k["kopya_durumu"]);
            if (eski == "Ödünçte") return (false, "Ödünçteki bir nüshanın durumu değiştirilemez. Önce iade alınmalıdır.");
            if (eski == yeniDurum) return (false, $"Nüsha zaten '{yeniDurum}' durumunda.");

            string barkod = S(k["barkod_no"]);
            var res = Persist($"UPDATE kitap_kopyalari SET kopya_durumu = {Q(yeniDurum)} WHERE kitap_id = {kitapId} AND kopya_no = {kopyaNo};", () =>
            {
                k["kopya_durumu"] = yeniDurum;
                FireTriggerStokSenkronize();
                AddAuditLog("UPDATE", "kitap_kopyalari", kitapId, $"Nüsha güncellendi ({k["barkod_no"]}) — değişen alanlar: kopya_durumu");
            }, $"{barkod} barkodlu nüshanın durumu '{eski}' → '{yeniDurum}' olarak güncellendi. Kitabın stok bilgisi de güncellendi.");
            return res.Success && yeniDurum == "Rafta" ? (true, res.Message + SiradakiUyeNotu(kitapId)) : res;
        }

        // =========================================================================
        // ÜYE YÖNETİMİ (GÖREVLİ)
        // =========================================================================
        private DataRow UyeKullaniciRow(int uyeId)
        {
            var u = Find("uyeler", "uye_id", uyeId);
            return u == null ? null : Find("kullanicilar", "kullanici_id", I(u["kullanici_id"]));
        }

        public (bool Success, string Message) UpdateMember(int uyeId, string ad, string soyad, string telefon, string eposta, string il, string ilce, string adresDetay, string uyelikTipi, DateTime dogumTarihi)
        {
            var uRow = Find("uyeler", "uye_id", uyeId);
            if (uRow == null) return (false, "Lütfen listeden bir üye seçin.");
            int kulId = I(uRow["kullanici_id"]);
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) return (false, "Ad ve soyad zorunludur.");
            if (!IsValidEmail(eposta)) return (false, "Geçerli bir e-posta adresi girin.");
            if (EmailExists(eposta, kulId)) return (false, "Bu e-posta adresi başka bir hesapta kayıtlı.");
            if (!IsValidPhone(telefon)) return (false, "Telefon numarası 0 ile başlayan 11 haneli olmalıdır.");
            if (string.IsNullOrWhiteSpace(il) || string.IsNullOrWhiteSpace(ilce)) return (false, "İl ve ilçe zorunludur.");

            if (dogumTarihi.Date > DateTime.Today) return (false, "Doğum tarihi gelecekte olamaz.");
            if (YasHesapla(dogumTarihi) < 7) return (false, "Kütüphane üyesi en az 7 yaşında olmalıdır. Doğum tarihini kontrol edin.");

            var yeniKural = GetUyelikKurali(uyelikTipi);
            if (I(uRow["aktif_odunc_sayisi"]) > yeniKural.MaxOdunc)
                return (false, $"Üyenin elinde {uRow["aktif_odunc_sayisi"]} kitap var; {uyelikTipi} limiti ({yeniKural.MaxOdunc}) bunun altında. Önce iadeler alınmalı.");

            string sql = $"UPDATE kullanicilar SET ad = {Q(ad.Trim())}, soyad = {Q(soyad.Trim())}, telefon = {QN(telefon)}, eposta = {Q(eposta.Trim())} WHERE kullanici_id = {kulId};\n" +
                         $"UPDATE uyeler SET adres_il = {Q(il.Trim())}, adres_ilce = {Q(ilce.Trim())}, adres_detay = {QN(adresDetay)}, uyelik_tipi = {Q(uyelikTipi)}, dogum_tarihi = {D(dogumTarihi)} WHERE uye_id = {uyeId};";
            return Persist(sql, () =>
            {
                var kRow = Find("kullanicilar", "kullanici_id", kulId);
                kRow["ad"] = ad.Trim(); kRow["soyad"] = soyad.Trim(); kRow["eposta"] = eposta.Trim();
                kRow["telefon"] = string.IsNullOrWhiteSpace(telefon) ? DBNull.Value : telefon.Trim();
                uRow["adres_il"] = il.Trim(); uRow["adres_ilce"] = ilce.Trim();
                uRow["adres_detay"] = string.IsNullOrWhiteSpace(adresDetay) ? DBNull.Value : adresDetay.Trim();
                uRow["uyelik_tipi"] = uyelikTipi;
                uRow["dogum_tarihi"] = dogumTarihi.Date;
                AddAuditLog("UPDATE", "uyeler", uyeId, $"Üye güncellendi ({uRow["uyelik_no"]})");
            }, $"{ad.Trim()} {soyad.Trim()} adlı üyenin bilgileri güncellendi.");
        }

        /// <summary>Üyelik sonlandırma: Geçmişi olmayan üye tamamen silinir; geçmişi olan üyenin kaydı
        /// (ödünç/ceza bütünlüğü için) silinmez, hesabı pasifleştirilir ve bekleyen rezervasyonları iptal edilir.</summary>
        public (bool Success, string Message) DeleteMember(int uyeId)
        {
            var uRow = Find("uyeler", "uye_id", uyeId);
            if (uRow == null) return (false, "Lütfen listeden bir üye seçin.");
            if (I(uRow["aktif_odunc_sayisi"]) > 0) return (false, "Üyenin elinde iade edilmemiş kitap var. Önce kitaplar iade alınmalıdır.");
            if (M(uRow["toplam_ceza_borcu"]) > 0) return (false, "Üyenin ödenmemiş ceza borcu var. Önce borç tahsil edilmelidir.");

            int kulId = I(uRow["kullanici_id"]);
            string uNo = S(uRow["uyelik_no"]);
            bool gecmisVar = Rows("odunc_islemleri").Any(r => I(r["uye_id"]) == uyeId) || Rows("cezalar").Any(r => I(r["uye_id"]) == uyeId);

            if (gecmisVar)
            {
                var kRow = Find("kullanicilar", "kullanici_id", kulId);
                if (!B(kRow["aktif_mi"])) return (false, "Bu üyenin hesabı zaten pasif durumda.");
                return Persist($"UPDATE kullanicilar SET aktif_mi = FALSE WHERE kullanici_id = {kulId};", () => // bekleyen rezervasyonları trg_kullanici_pasif_rezervasyon iptal eder
                {
                    kRow["aktif_mi"] = false;
                    PasifUyeRezervasyonIptal(kulId);
                    AddAuditLog("UPDATE", "kullanicilar", kulId, $"Kullanıcı hesabı güncellendi ({kRow["kullanici_adi"]}) — değişen alanlar: aktif_mi");
                }, $"Üyenin ({uNo}) geçmiş ödünç kayıtları bulunduğu için üyelik kaydı arşivde tutuldu.\n" +
                   "Hesap pasif duruma alındı ve bekleyen rezervasyonları iptal edildi.");
            }

            return Persist($"DELETE FROM kullanicilar WHERE kullanici_id = {kulId};", () =>
            {
                var yorumIds = Rows("kitap_yorumlari").Where(r => I(r["uye_id"]) == uyeId).Select(r => I(r["yorum_id"])).ToList();
                foreach (var r in Rows("yorum_oylari").Where(r => I(r["uye_id"]) == uyeId || yorumIds.Contains(I(r["yorum_id"]))).ToList()) r.Delete();
                foreach (var t in new[] { "kitap_yorumlari", "rezervasyonlar", "yorum_engelleri" })
                    foreach (var r in Rows(t).Where(r => I(r["uye_id"]) == uyeId).ToList()) r.Delete();
                uRow.Delete();
                Find("kullanicilar", "kullanici_id", kulId)?.Delete();
                Db.AcceptChanges();
                FireTriggerYorumOySayac();
                AddAuditLog("DELETE", "uyeler", uyeId, $"Üye silindi ({uNo})");
            }, $"Üye ({uNo}) ve kullanıcı hesabı kalıcı olarak silindi.");
        }

        /// <summary>Kullanıcı hesabını aktif/pasif yapar (üye veya personel).</summary>
        public (bool Success, string Message) ToggleUserActive(int kullaniciId)
        {
            var k = Find("kullanicilar", "kullanici_id", kullaniciId);
            if (k == null) return (false, "Kullanıcı bulunamadı.");
            if (CurrentUser != null && kullaniciId == CurrentUser.KullaniciId) return (false, "Kendi hesabınızı pasifleştiremezsiniz.");
            if (I(k["rol_id"]) != 3 && CurrentUser?.IsAdmin == false) return (false, "Personel hesaplarının durumunu yalnızca yönetici değiştirebilir.");
            bool yeni = !B(k["aktif_mi"]);
            int iptalEdilecek = 0;
            if (!yeni)
            {
                var u = Find("uyeler", "kullanici_id", kullaniciId);
                if (u != null && I(u["aktif_odunc_sayisi"]) > 0) return (false, "Elinde iade edilmemiş kitap bulunan üyenin hesabı pasifleştirilemez.");
                if (I(k["rol_id"]) == 1) return (false, "Yönetici hesapları pasifleştirilemez.");
                if (u != null) iptalEdilecek = Rows("rezervasyonlar").Count(r => I(r["uye_id"]) == I(u["uye_id"]) && S(r["rezervasyon_durumu"]) == "Beklemede");
            }
            return Persist($"UPDATE kullanicilar SET aktif_mi = {(yeni ? "TRUE" : "FALSE")} WHERE kullanici_id = {kullaniciId};", () =>
            {
                k["aktif_mi"] = yeni;
                if (!yeni) PasifUyeRezervasyonIptal(kullaniciId);
                AddAuditLog("UPDATE", "kullanicilar", kullaniciId, $"Kullanıcı hesabı güncellendi ({k["kullanici_adi"]}) — değişen alanlar: aktif_mi");
            }, $"{k["ad"]} {k["soyad"]} adlı kullanıcının hesabı {(yeni ? "yeniden aktif edildi" : "pasif duruma alındı; bu hesapla giriş yapılamaz")}." +
               (iptalEdilecek > 0 ? $"\nBekleyen {iptalEdilecek} rezervasyonu iptal edildi; sıra sonraki üyelere geçti." : ""));
        }

        // =========================================================================
        // PERSONEL YÖNETİMİ (YALNIZCA YÖNETİCİ)
        // =========================================================================
        public (bool Success, string Message) AddStaff(string kullaniciAdi, string ad, string soyad, string tc, string eposta, string telefon, int subeId, int? yoneticiId, string sicilNo, string unvan, decimal maas, DateTime iseGiris)
        {
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) return (false, "Ad ve soyad zorunludur.");
            if (!IsValidUsername(kullaniciAdi)) return (false, "Kullanıcı adı 3-40 karakter; harf, rakam, nokta ve alt çizgi içerebilir.");
            if (UsernameExists(kullaniciAdi)) return (false, "Bu kullanıcı adı zaten kullanılıyor.");
            if (!IsValidTcKimlik(tc)) return (false, "Geçersiz T.C. Kimlik Numarası.");
            if (TcExists(tc)) return (false, "Bu T.C. Kimlik Numarası ile kayıtlı bir hesap zaten var.");
            if (!IsValidEmail(eposta)) return (false, "Geçerli bir e-posta adresi girin.");
            if (EmailExists(eposta)) return (false, "Bu e-posta adresi başka bir hesapta kayıtlı.");
            if (!IsValidPhone(telefon)) return (false, "Telefon numarası 0 ile başlayan 11 haneli olmalıdır.");
            if (string.IsNullOrWhiteSpace(sicilNo)) return (false, "Sicil numarası zorunludur.");
            if (Rows("personeller").Any(r => S(r["sicil_no"]).Equals(sicilNo.Trim(), StringComparison.OrdinalIgnoreCase))) return (false, "Bu sicil numarası başka bir personele ait.");
            if (string.IsNullOrWhiteSpace(unvan)) return (false, "Görev unvanı zorunludur.");
            if (maas <= 0) return (false, "Maaş pozitif bir tutar olmalıdır.");
            if (iseGiris.Date > DateTime.Today) return (false, "İşe giriş tarihi gelecekte olamaz.");

            string geciciSifre = GenerateTemporaryPassword();
            string ka = kullaniciAdi.Trim();
            string hash = HashPassword(ka, geciciSifre);
            int? yon = yoneticiId.HasValue && yoneticiId.Value > 0 ? yoneticiId : null;

            string sql = $"WITH yeni AS (INSERT INTO kullanicilar (rol_id, kullanici_adi, sifre_hash, ad, soyad, tc_kimlik_no, eposta, telefon) " +
                         $"VALUES (2, {Q(ka)}, {Q(hash)}, {Q(ad.Trim())}, {Q(soyad.Trim())}, {Q(tc.Trim())}, {Q(eposta.Trim())}, {QN(telefon)}) RETURNING kullanici_id)\n" +
                         $"INSERT INTO personeller (kullanici_id, sube_id, yonetici_id, sicil_no, unvan, maas, ise_giris_tarihi) " +
                         $"SELECT kullanici_id, {subeId}, {IntOrNull(yon)}, {Q(sicilNo.Trim())}, {Q(unvan.Trim())}, {N(maas)}, {D(iseGiris)} FROM yeni;";
            return Persist(sql, () =>
            {
                int kulId = NextId("kullanicilar", "kullanici_id");
                Db.Tables["kullanicilar"].Rows.Add(kulId, 2, ka, hash, ad.Trim(), soyad.Trim(), tc.Trim(), eposta.Trim(),
                    string.IsNullOrWhiteSpace(telefon) ? DBNull.Value : telefon.Trim(), DateTime.Now, DBNull.Value, true);
                int perId = NextId("personeller", "personel_id");
                Db.Tables["personeller"].Rows.Add(perId, kulId, subeId, yon.HasValue ? yon.Value : DBNull.Value, sicilNo.Trim(), unvan.Trim(), maas, iseGiris.Date);
                AddAuditLog("INSERT", "personeller", perId, $"Personel eklendi ({sicilNo.Trim()})");
            }, $"Personel ({ad.Trim()} {soyad.Trim()} - {sicilNo.Trim()}) eklendi.\n\n• Kullanıcı Adı: {ka}\n• Geçici Şifre: {geciciSifre}\nBu şifreyi personele iletin; ilk girişten sonra değiştirmelidir.");
        }

        /// <summary>Personel bilgilerini günceller. Kullanıcı adı ve TC kimlik numarası hesabın kimliği olduğu için değiştirilemez.</summary>
        public (bool Success, string Message) UpdateStaff(int personelId, string ad, string soyad, string eposta, string telefon, int subeId, int? yoneticiId, string sicilNo, string unvan, decimal maas, DateTime iseGiris)
        {
            var pRow = Find("personeller", "personel_id", personelId);
            if (pRow == null) return (false, "Lütfen listeden bir personel seçin.");
            int kulId = I(pRow["kullanici_id"]);
            if (string.IsNullOrWhiteSpace(ad) || string.IsNullOrWhiteSpace(soyad)) return (false, "Ad ve soyad zorunludur.");
            if (!IsValidEmail(eposta)) return (false, "Geçerli bir e-posta adresi girin.");
            if (EmailExists(eposta, kulId)) return (false, "Bu e-posta adresi başka bir hesapta kayıtlı.");
            if (!IsValidPhone(telefon)) return (false, "Telefon numarası 0 ile başlayan 11 haneli olmalıdır.");
            if (string.IsNullOrWhiteSpace(sicilNo)) return (false, "Sicil numarası zorunludur.");
            if (Rows("personeller").Any(r => I(r["personel_id"]) != personelId && S(r["sicil_no"]).Equals(sicilNo.Trim(), StringComparison.OrdinalIgnoreCase)))
                return (false, "Bu sicil numarası başka bir personele ait.");
            if (iseGiris.Date > DateTime.Today) return (false, "İşe giriş tarihi gelecekte olamaz.");
            if (string.IsNullOrWhiteSpace(unvan)) return (false, "Görev unvanı zorunludur.");
            if (maas <= 0) return (false, "Maaş pozitif bir tutar olmalıdır.");
            int? yon = yoneticiId.HasValue && yoneticiId.Value > 0 ? yoneticiId : null;
            if (yon == personelId) return (false, "Bir personel kendi kendisinin yöneticisi olamaz.");

            // Döngüsel yöneticilik kontrolü (A -> B -> A)
            int? cur = yon;
            int adim = 0;
            while (cur.HasValue && adim++ < 100)
            {
                if (cur.Value == personelId) return (false, "Seçilen yönetici, bu personelin astı konumunda. Döngüsel yönetici ilişkisi kurulamaz.");
                var y = Find("personeller", "personel_id", cur.Value);
                cur = y == null || y["yonetici_id"] == DBNull.Value ? null : I(y["yonetici_id"]);
            }

            string sql = $"UPDATE kullanicilar SET ad = {Q(ad.Trim())}, soyad = {Q(soyad.Trim())}, eposta = {Q(eposta.Trim())}, telefon = {QN(telefon)} WHERE kullanici_id = {kulId};\n" +
                         $"UPDATE personeller SET sube_id = {subeId}, yonetici_id = {IntOrNull(yon)}, sicil_no = {Q(sicilNo.Trim())}, unvan = {Q(unvan.Trim())}, maas = {N(maas)}, ise_giris_tarihi = {D(iseGiris)} WHERE personel_id = {personelId};";
            var res = Persist(sql, () =>
            {
                var kRow = Find("kullanicilar", "kullanici_id", kulId);
                kRow["ad"] = ad.Trim(); kRow["soyad"] = soyad.Trim(); kRow["eposta"] = eposta.Trim();
                kRow["telefon"] = string.IsNullOrWhiteSpace(telefon) ? DBNull.Value : telefon.Trim();
                pRow["sicil_no"] = sicilNo.Trim();
                pRow["ise_giris_tarihi"] = iseGiris.Date;
                pRow["sube_id"] = subeId;
                pRow["yonetici_id"] = yon.HasValue ? yon.Value : DBNull.Value;
                pRow["unvan"] = unvan.Trim();
                pRow["maas"] = maas;
                AddAuditLog("UPDATE", "personeller", personelId, $"Personel güncellendi ({pRow["sicil_no"]})");
            }, $"{ad.Trim()} {soyad.Trim()} adlı personelin bilgileri güncellendi.");
            if (res.Success && CurrentUser?.PersonelId == personelId)
            {
                CurrentUser.Ad = ad.Trim(); CurrentUser.Soyad = soyad.Trim(); CurrentUser.AdSoyad = $"{ad.Trim()} {soyad.Trim()}"; CurrentUser.Eposta = eposta.Trim();
            }
            return res;
        }

        public (bool Success, string Message) DeleteStaff(int personelId)
        {
            var pRow = Find("personeller", "personel_id", personelId);
            if (pRow == null) return (false, "Lütfen listeden bir personel seçin.");
            if (CurrentUser?.PersonelId == personelId) return (false, "Kendi personel kaydınızı silemezsiniz.");
            int kulId = I(pRow["kullanici_id"]);
            var kRow = Find("kullanicilar", "kullanici_id", kulId);
            if (I(kRow?["rol_id"]) == 1) return (false, "Yönetici hesabına sahip personel silinemez.");
            string sicil = S(pRow["sicil_no"]);

            bool gecmisVar = Rows("odunc_islemleri").Any(r => I(r["teslim_eden_personel_id"]) == personelId || I(r["teslim_alan_personel_id"]) == personelId)
                          || Rows("cezalar").Any(c => I(c["tahsil_eden_personel_id"]) == personelId);
            if (gecmisVar)
            {
                if (!B(kRow["aktif_mi"])) return (false, "Bu personelin hesabı zaten pasif durumda.");
                return Persist($"UPDATE kullanicilar SET aktif_mi = FALSE WHERE kullanici_id = {kulId};", () =>
                {
                    kRow["aktif_mi"] = false;
                    AddAuditLog("UPDATE", "kullanicilar", kulId, $"Kullanıcı hesabı güncellendi ({kRow["kullanici_adi"]}) — değişen alanlar: aktif_mi");
                }, $"Personelin ({sicil}) geçmiş işlem kayıtları bulunduğu için personel kaydı arşivde tutuldu.\nHesabı pasif duruma alındı; sisteme giriş yapamaz.");
            }

            return Persist($"DELETE FROM kullanicilar WHERE kullanici_id = {kulId};", () =>
            {
                foreach (var alt in Rows("personeller").Where(r => I(r["yonetici_id"]) == personelId)) alt["yonetici_id"] = DBNull.Value;
                foreach (var e in Rows("yorum_engelleri"))
                {
                    if (I(e["engelleyen_personel_id"]) == personelId) e["engelleyen_personel_id"] = DBNull.Value;
                    if (I(e["kaldiran_personel_id"]) == personelId) e["kaldiran_personel_id"] = DBNull.Value;
                }
                pRow.Delete();
                kRow?.Delete();
                Db.AcceptChanges();
                AddAuditLog("DELETE", "personeller", personelId, $"Personel silindi ({sicil})");
            }, $"Personel ({sicil}) ve kullanıcı hesabı silindi.");
        }

        // =========================================================================
        // REZERVASYON (BEKLEME SIRASI)
        // =========================================================================
        public (bool Success, string Message) AddReservation(int uyeId, int kitapId)
        {
            var u = Find("uyeler", "uye_id", uyeId);
            if (u == null) return (false, "Üye bulunamadı.");
            if (!IsUserActiveByUye(uyeId)) return (false, "Pasif hesaplar rezervasyon yapamaz.");
            if (M(u["toplam_ceza_borcu"]) > 0) return (false, "Ödenmemiş ceza borcu bulunan üyeler rezervasyon yapamaz.");
            var k = Find("kitaplar", "kitap_id", kitapId);
            if (k == null) return (false, "Kitap bulunamadı.");
            if (I(k["toplam_adet"]) == 0) return (false, "Bu kitabın kütüphanede kullanılabilir nüshası yok.");
            int serbest = I(k["mevcut_adet"]) - AyrilanNushaSayisi(kitapId); // raftaki tüm nüshalar ayrılmışsa yeni üye de sıraya girebilir
            if (serbest > 0) return (false, $"Bu kitabın rafta {serbest} nüshası mevcut; rezervasyona gerek yok, kütüphaneden doğrudan ödünç alabilirsiniz.");
            if (Rows("odunc_islemleri").Any(o => I(o["uye_id"]) == uyeId && I(o["kitap_id"]) == kitapId && S(o["odunc_durumu"]) != "İade Edildi"))
                return (false, "Bu kitap zaten sizde ödünç olarak bulunuyor.");
            if (Rows("rezervasyonlar").Any(r => I(r["uye_id"]) == uyeId && I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede"))
                return (false, "Bu kitap için zaten bekleyen bir rezervasyon var.");
            if (Rows("rezervasyonlar").Count(r => I(r["uye_id"]) == uyeId && S(r["rezervasyon_durumu"]) == "Beklemede") >= MaxBekleyenRezervasyon)
                return (false, $"Aynı anda en fazla {MaxBekleyenRezervasyon} bekleyen rezervasyon olabilir.");

            int siradakiler = Rows("rezervasyonlar").Count(r => I(r["kitap_id"]) == kitapId && S(r["rezervasyon_durumu"]) == "Beklemede");

            string kitapAdi = S(k["kitap_adi"]);
            return Persist($"CALL sp_rezervasyon_olustur({uyeId}, {kitapId});", () =>
            {
                int nextId = NextId("rezervasyonlar", "rezervasyon_id");
                Db.Tables["rezervasyonlar"].Rows.Add(nextId, uyeId, kitapId, DateTime.Now, DBNull.Value, "Beklemede");
                AddAuditLog("INSERT", "rezervasyonlar", nextId, "Rezervasyon eklendi (Beklemede)");
            }, $"'{kitapAdi}' için rezervasyon oluşturuldu.\n• Sıradaki konum: {siradakiler + 1}\n\nSıra geldiğinde kitap {RezervasyonTeslimGun} gün boyunca ayrılır ve kütüphane görevlisi üyeyle iletişime geçer. Bu sürede teslim alınmayan kitap sıradaki üyeye verilir.");
        }

        public (bool Success, string Message) CancelReservation(int rezId, int? sadeceUyeId = null)
        {
            var r = Find("rezervasyonlar", "rezervasyon_id", rezId);
            if (r == null || (sadeceUyeId.HasValue && I(r["uye_id"]) != sadeceUyeId.Value) || S(r["rezervasyon_durumu"]) != "Beklemede")
                return (false, "İptal edilebilecek (bekleyen) bir rezervasyon bulunamadı.");
            return Persist($"CALL sp_rezervasyon_iptal({rezId}, {IntOrNull(sadeceUyeId)});", () =>
            {
                r["rezervasyon_durumu"] = "İptal Edildi";
                AddAuditLog("UPDATE", "rezervasyonlar", rezId, "Rezervasyon güncellendi (İptal Edildi) — değişen alanlar: rezervasyon_durumu");
            }, "Rezervasyon talebi iptal edildi.");
        }

        /// <summary>Üyenin rezervasyon sırasındaki konumu (1 = sıradaki).</summary>
        public int GetReservationQueuePosition(int rezId)
        {
            var r = Find("rezervasyonlar", "rezervasyon_id", rezId);
            if (r == null || S(r["rezervasyon_durumu"]) != "Beklemede") return 0;
            DateTime t = Convert.ToDateTime(r["talep_tarihi"]);
            return Rows("rezervasyonlar").Count(x => I(x["kitap_id"]) == I(r["kitap_id"]) && S(x["rezervasyon_durumu"]) == "Beklemede" && Convert.ToDateTime(x["talep_tarihi"]) <= t);
        }

        // =========================================================================
        // KİTAP YORUMLARI VE OYLAR
        // =========================================================================
        /// <summary>Üyenin yorum yazabileceği kitaplar: ödünç geçmişinde bulunan kitaplar.</summary>
        public List<int> GetReviewableBookIds(int uyeId) =>
            Rows("odunc_islemleri").Where(o => I(o["uye_id"]) == uyeId).Select(o => I(o["kitap_id"])).Distinct().ToList();

        public DataRow GetOwnReview(int uyeId, int kitapId) =>
            Rows("kitap_yorumlari").FirstOrDefault(r => I(r["uye_id"]) == uyeId && I(r["kitap_id"]) == kitapId);

        public bool? GetVote(int yorumId, int uyeId)
        {
            var o = Rows("yorum_oylari").FirstOrDefault(r => I(r["yorum_id"]) == yorumId && I(r["uye_id"]) == uyeId);
            return o == null ? (bool?)null : B(o["begendi_mi"]);
        }

        public int GetReviewOwner(int yorumId) => I(Find("kitap_yorumlari", "yorum_id", yorumId)?["uye_id"]);

        public (bool Success, string Message) SaveReview(int kitapId, int puan, string yorumMetni)
        {
            if (CurrentUser?.UyeId == null) return (false, "Yorumlar yalnızca üye hesaplarıyla yazılabilir.");
            int uyeId = CurrentUser.UyeId.Value;
            string metin = (yorumMetni ?? "").Trim();
            if (metin.Length < 10) return (false, "Yorumunuz en az 10 karakter olmalıdır.");
            if (metin.Length > 1000) return (false, "Yorumunuz en fazla 1000 karakter olabilir.");
            if (puan < 1 || puan > 5) return (false, "Puan 1 ile 5 arasında olmalıdır.");
            if (!GetReviewableBookIds(uyeId).Contains(kitapId)) return (false, "Yalnızca ödünç alıp okuduğunuz kitaplara yorum yazabilirsiniz.");
            string engel = GetReviewBanMessage(uyeId);
            if (engel != null) return (false, engel);

            var mevcut = GetOwnReview(uyeId, kitapId);
            if (mevcut != null)
            {
                int yid = I(mevcut["yorum_id"]);
                return Persist($"UPDATE kitap_yorumlari SET puan = {puan}, yorum_metni = {Q(metin)} WHERE yorum_id = {yid} AND uye_id = {uyeId};", () =>
                {
                    mevcut["puan"] = puan; mevcut["yorum_metni"] = metin; mevcut["guncelleme_tarihi"] = DateTime.Now;
                    AddAuditLog("UPDATE", "kitap_yorumlari", yid, $"Kitap yorumu güncellendi ({puan})");
                }, "Yorumunuz güncellendi.");
            }

            return Persist($"INSERT INTO kitap_yorumlari (kitap_id, uye_id, puan, yorum_metni) VALUES ({kitapId}, {uyeId}, {puan}, {Q(metin)});", () =>
            {
                int nextId = NextId("kitap_yorumlari", "yorum_id");
                Db.Tables["kitap_yorumlari"].Rows.Add(nextId, kitapId, uyeId, puan, metin, 0, 0, DateTime.Now, DBNull.Value);
                AddAuditLog("INSERT", "kitap_yorumlari", nextId, $"Kitap yorumu eklendi ({puan})");
            }, "Yorumunuz ve puanınız yayınlandı. Teşekkürler!");
        }

        /// <summary>Oy ver / değiştir / geri al. Aynı oya tekrar basmak oyu geri alır.</summary>
        public (bool Success, string Message) VoteBookReview(int yorumId, bool begendi)
        {
            if (CurrentUser?.UyeId == null) return (false, "Yorumları yalnızca üyeler oylayabilir.");
            int uyeId = CurrentUser.UyeId.Value;
            var yorum = Find("kitap_yorumlari", "yorum_id", yorumId);
            if (yorum == null) return (false, "Yorum bulunamadı.");
            if (I(yorum["uye_id"]) == uyeId) return (false, "Kendi yorumunuzu beğenemez veya beğenmeme olarak işaretleyemezsiniz.");
            string engel = GetReviewBanMessage(uyeId);
            if (engel != null) return (false, engel);

            var mevcut = Rows("yorum_oylari").FirstOrDefault(r => I(r["yorum_id"]) == yorumId && I(r["uye_id"]) == uyeId);
            if (mevcut != null && B(mevcut["begendi_mi"]) == begendi)
            {
                return Persist($"DELETE FROM yorum_oylari WHERE yorum_id = {yorumId} AND uye_id = {uyeId};", () =>
                {
                    mevcut.Delete();
                    Db.Tables["yorum_oylari"].AcceptChanges();
                    FireTriggerYorumOySayac();
                }, "Oyunuz geri alındı.");
            }

            string sql = $"INSERT INTO yorum_oylari (yorum_id, uye_id, begendi_mi) VALUES ({yorumId}, {uyeId}, {(begendi ? "TRUE" : "FALSE")}) " +
                         "ON CONFLICT (yorum_id, uye_id) DO UPDATE SET begendi_mi = EXCLUDED.begendi_mi;";
            return Persist(sql, () =>
            {
                if (mevcut != null) { mevcut["begendi_mi"] = begendi; mevcut["oy_tarihi"] = DateTime.Now; }
                else Db.Tables["yorum_oylari"].Rows.Add(yorumId, uyeId, begendi, DateTime.Now);
                FireTriggerYorumOySayac();
            }, begendi ? "Yorumu beğendiniz 👍" : "Yorumu beğenmediniz 👎");
        }

        /// <summary>Üye yalnızca kendi yorumunu silebilir; görevli/yönetici uygunsuz yorumları kaldırabilir (moderasyon).</summary>
        public (bool Success, string Message) DeleteBookReview(int yorumId)
        {
            var r = Find("kitap_yorumlari", "yorum_id", yorumId);
            if (r == null) return (false, "Silinecek yorum bulunamadı.");
            if (CurrentUser == null) return (false, "Oturum bulunamadı.");
            if (!CurrentUser.IsStaff && I(r["uye_id"]) != CurrentUser.UyeId)
                return (false, "Yalnızca kendi yazdığınız yorumları silebilirsiniz.");

            string ek = CurrentUser.IsStaff && I(r["uye_id"]) != CurrentUser.UyeId ? " (moderasyon)" : "";
            return Persist($"DELETE FROM kitap_yorumlari WHERE yorum_id = {yorumId};", () =>
            {
                foreach (var o in Rows("yorum_oylari").Where(o => I(o["yorum_id"]) == yorumId).ToList()) o.Delete();
                r.Delete();
                Db.AcceptChanges();
                AddAuditLog("DELETE", "kitap_yorumlari", yorumId, "Kitap yorumu silindi" + ek);
            }, ek.Length > 0 ? "Yorum yayından kaldırıldı." : "Yorumunuz silindi.");
        }

        // =========================================================================
        // YORUM ENGELLERİ (MODERASYON) — sp_yorum_engelle / sp_yorum_engel_kaldir
        // =========================================================================
        /// <summary>Üyenin yürürlükteki yorum engeli (kaldırılmamış ve süresi dolmamış); yoksa null.</summary>
        public DataRow GetActiveReviewBan(int uyeId)
        {
            DateTime simdi = DateTime.Now;
            return Rows("yorum_engelleri").FirstOrDefault(r => I(r["uye_id"]) == uyeId && r["kaldirilma_tarihi"] == DBNull.Value &&
                (r["bitis_tarihi"] == DBNull.Value || Convert.ToDateTime(r["bitis_tarihi"]) > simdi));
        }

        public static bool IsPermanentBan(DataRow engel) => engel != null && S(engel["engel_turu"]) == "Kalıcı";

        /// <summary>fn_yorum_engel_mesaji fonksiyonunun karşılığı: üyeye gösterilecek engel açıklaması; engel yoksa null.</summary>
        public string GetReviewBanMessage(int uyeId)
        {
            var e = GetActiveReviewBan(uyeId);
            if (e == null) return null;
            return IsPermanentBan(e)
                ? "Yorum bölümünü kullanmanız kalıcı olarak engellenmiştir. Sebep: " + S(e["sebep"])
                : $"Yorum bölümünü kullanmanız {Convert.ToDateTime(e["bitis_tarihi"]).ToString("dd.MM.yyyy HH:mm", Inv)} tarihine kadar engellenmiştir. Sebep: {S(e["sebep"])}";
        }

        /// <summary>Kısa durum metni (tablolarda gösterilir): "Kalıcı engelli", "Geçici engelli" veya boş.</summary>
        public string GetReviewBanShortText(int uyeId)
        {
            var e = GetActiveReviewBan(uyeId);
            if (e == null) return "";
            return IsPermanentBan(e) ? "⛔ Kalıcı" : "⏳ Geçici";
        }

        private string UyeAdSoyad(int uyeId)
        {
            var k = UyeKullaniciRow(uyeId);
            return k == null ? $"Üye #{uyeId}" : $"{S(k["ad"])} {S(k["soyad"])}";
        }

        /// <summary>Görevli/yönetici bir üyeyi yorum bölümünden engeller. gun == null ise KALICI, aksi halde gün sayısı kadar GEÇİCİ.
        /// Engelli üye yorumları okuyabilir; ancak yorum yazamaz, yorumunu düzenleyemez ve oy kullanamaz.</summary>
        public (bool Success, string Message) BanFromReviews(int uyeId, int? gun, string sebep)
        {
            if (CurrentUser?.IsStaff != true || CurrentUser.PersonelId == null)
                return (false, "Yorum engelini yalnızca kütüphane personeli uygulayabilir.");
            if (Find("uyeler", "uye_id", uyeId) == null) return (false, "Engellenecek üye bulunamadı.");
            if (gun.HasValue && (gun.Value < 1 || gun.Value > 365)) return (false, "Geçici engel süresi 1 ile 365 gün arasında olmalıdır.");
            string neden = (sebep ?? "").Trim();
            if (neden.Length < 5) return (false, "Lütfen engel sebebini yazın (en az 5 karakter).");
            if (neden.Length > 250) return (false, "Engel sebebi en fazla 250 karakter olabilir.");

            int pid = CurrentUser.PersonelId.Value;
            string tur = gun.HasValue ? "Geçici" : "Kalıcı";
            DateTime simdi = DateTime.Now;
            DateTime? bitis = gun.HasValue ? simdi.AddDays(gun.Value) : (DateTime?)null;
            string ad = UyeAdSoyad(uyeId);
            string sql = $"CALL sp_yorum_engelle({uyeId}, {pid}, {Q(neden)}, {(gun.HasValue ? gun.Value.ToString(Inv) : "NULL")});";
            string mesaj = gun.HasValue
                ? $"{ad}, yorum bölümünden {gun} gün süreyle ({bitis.Value.ToString("dd.MM.yyyy HH:mm", Inv)} tarihine kadar) engellendi."
                : $"{ad}, yorum bölümünden KALICI olarak engellendi. Engel siz kaldırana kadar sürer.";
            mesaj += "\n\nBu süre boyunca yorum yazamaz, yorumunu düzenleyemez ve oy kullanamaz. Mevcut yorumları yerinde kalır; gerekirse 'Yorumu Kaldır' ile ayrıca silebilirsiniz.";

            return Persist(sql, () =>
            {
                // Açık kayıt varsa kapat (süresi dolmuşsa bitiş tarihinde, hâlâ geçerliyse şimdi bu personel tarafından)
                foreach (var r in Rows("yorum_engelleri").Where(r => I(r["uye_id"]) == uyeId && r["kaldirilma_tarihi"] == DBNull.Value).ToList())
                {
                    bool gecerli = r["bitis_tarihi"] == DBNull.Value || Convert.ToDateTime(r["bitis_tarihi"]) > simdi;
                    r["kaldirilma_tarihi"] = gecerli ? simdi : r["bitis_tarihi"];
                    r["kaldiran_personel_id"] = gecerli ? pid : DBNull.Value;
                    AddAuditLog("UPDATE", "yorum_engelleri", I(r["engel_id"]),
                        $"Yorum engeli güncellendi ({S(r["engel_turu"])}) — değişen alanlar: kaldirilma_tarihi{(gecerli ? ", kaldiran_personel_id" : "")}");
                }
                int id = NextId("yorum_engelleri", "engel_id");
                Db.Tables["yorum_engelleri"].Rows.Add(id, uyeId, pid, tur, neden, simdi,
                    bitis.HasValue ? (object)bitis.Value : DBNull.Value, DBNull.Value, DBNull.Value);
                AddAuditLog("INSERT", "yorum_engelleri", id, $"Yorum engeli eklendi ({tur})");
            }, mesaj);
        }

        /// <summary>Üyenin yürürlükteki yorum engelini kaldırır. Kayıt silinmez; kaldırılma tarihi ve kaldıran personel yazılır.</summary>
        public (bool Success, string Message) LiftReviewBan(int uyeId)
        {
            if (CurrentUser?.IsStaff != true || CurrentUser.PersonelId == null)
                return (false, "Yorum engelini yalnızca kütüphane personeli kaldırabilir.");
            var e = GetActiveReviewBan(uyeId);
            if (e == null) return (false, "Bu üyenin yürürlükte olan bir yorum engeli yok.");
            int pid = CurrentUser.PersonelId.Value;
            return Persist($"CALL sp_yorum_engel_kaldir({uyeId}, {pid});", () =>
            {
                e["kaldirilma_tarihi"] = DateTime.Now;
                e["kaldiran_personel_id"] = pid;
                AddAuditLog("UPDATE", "yorum_engelleri", I(e["engel_id"]), $"Yorum engeli güncellendi ({S(e["engel_turu"])}) — değişen alanlar: kaldirilma_tarihi, kaldiran_personel_id");
            }, $"{UyeAdSoyad(uyeId)} için yorum engeli kaldırıldı. Üye yeniden yorum yazabilir ve oy kullanabilir.");
        }

        /// <summary>Kitap başına ortalama puan ve yorum sayısı (vw_kitap_puanlari görünümünün karşılığı).</summary>
        public Dictionary<int, (double Ortalama, int Adet)> GetBookRatings() =>
            Rows("kitap_yorumlari").GroupBy(r => I(r["kitap_id"]))
                .ToDictionary(g => g.Key, g => (g.Average(r => (double)I(r["puan"])), g.Count()));

        /// <summary>Ham tablo görüntüleme (yalnızca yönetici). Şifre özetleri asla gösterilmez.</summary>
        public DataTable GetTableForDisplay(string tableName)
        {
            var copy = Db.Tables[tableName].Copy();
            if (copy.Columns.Contains("sifre_hash")) copy.Columns.Remove("sifre_hash");
            return copy;
        }
    }
}
