using System.Globalization;
using System.Linq;
using System.Text;

namespace KutuphaneYonetimSistemi.Database
{
    /// <summary>
    /// Arama kutuları için Türkçe uyumlu metin karşılaştırma. Büyük/küçük harf (İ-i, I-ı dahil) ve aksan farkını
    /// yok sayar: "ince memed", "İNCE MEMED" ve "çalikuşu" yazımlarının hepsi doğru kaydı bulur.
    /// </summary>
    public static class AramaMetni
    {
        /// <summary>Metni karşılaştırma biçimine indirger: küçük harf, aksansız, ı/İ/I → i.</summary>
        public static string Sadelestir(string metin)
        {
            if (string.IsNullOrWhiteSpace(metin)) return "";
            var sb = new StringBuilder(metin.Length);
            foreach (char c in metin.Trim().Normalize(NormalizationForm.FormD))
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark) continue;
                sb.Append(c == 'ı' || c == 'I' ? 'i' : char.ToLowerInvariant(c));
            }
            return sb.ToString();
        }

        /// <summary>Sorgudaki her kelime alanlardan en az birinde geçiyorsa true döner (boş sorgu her kaydı kabul eder).</summary>
        public static bool Eslesir(string sorgu, params string[] alanlar)
        {
            string q = Sadelestir(sorgu);
            if (q.Length == 0) return true;
            string havuz = string.Join("\n", alanlar.Select(Sadelestir));
            return q.Split(' ', System.StringSplitOptions.RemoveEmptyEntries).All(havuz.Contains);
        }

        /// <summary>ISBN aramasında tireler ve boşluklar yok sayılır: 9786053554121 ile 978-605-355-412-1 aynıdır.</summary>
        public static bool IsbnEslesir(string sorgu, string isbn)
        {
            string q = new((sorgu ?? "").Where(c => c != '-' && c != ' ').ToArray());
            if (q.Length < 3 || !q.All(c => char.IsAsciiDigit(c) || c is 'x' or 'X')) return false;
            return new string((isbn ?? "").Where(char.IsLetterOrDigit).ToArray()).Contains(q, System.StringComparison.OrdinalIgnoreCase);
        }
    }
}
