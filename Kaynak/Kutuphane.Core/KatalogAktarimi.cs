using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;

namespace Kutuphane.Core;

// CSV satırlarını ve ISBN değerlerini doğrular. Aynı kurallar Excel aktarımı için de kullanılır.
public sealed record AktarilacakKitap(string Ad, string Yazar, string? Tur, string? Isbn, string? KitapNo);

// public diğer projelere erişim verir. static olduğu için nesne oluşturulmaz. partial, CSV ve Excel metotlarını aynı sınıfın farklı dosyalarında tutar.
public static partial class KatalogAktarimi
{
    // Bu metot bir nesnenin alanlarını kullanmaz, bu yüzden static. Arayüz doğrudan sınıf adıyla çağırabildiği için public.
    public static string KitapNoOlustur() => "K-" + Guid.NewGuid().ToString("N")[..12].ToUpperInvariant();
    public static IReadOnlyList<AktarilacakKitap> CsvOku(string yol)
    {
        using var okuyucu = new TextFieldParser(yol, Encoding.UTF8);
        okuyucu.SetDelimiters(";", ",");
        okuyucu.HasFieldsEnclosedInQuotes = true;
        // Sütun ayırıcısını başlık satırından belirle ve tüm dosyada aynı ayırıcıyı kullan.
        string baslik = okuyucu.ReadLine() ?? "";
        string ayirici = baslik.Contains(';') ? ";" : ",";
        okuyucu.SetDelimiters(ayirici);
        if (!baslik.Split(ayirici).Select(h => h.Trim().Trim('"').ToUpperInvariant())
            .SequenceEqual(new[] { "AD", "YAZAR", "TUR", "ISBN", "KITAPNO" }))
            throw new InvalidDataException("Başlık sırası AD;YAZAR;TUR;ISBN;KITAPNO olmalı.");

        var kitaplar = new List<AktarilacakKitap>();
        while (!okuyucu.EndOfData)
        {
            long satir = okuyucu.LineNumber;
            string[] alanlar;
            try { alanlar = okuyucu.ReadFields() ?? []; }
            catch (MalformedLineException ex) { throw new InvalidDataException($"CSV satırı {satir} okunamadı.", ex); }
            kitaplar.Add(AktarimSatiri(alanlar, satir));
            if (kitaplar.Count > 5000)
                throw new InvalidDataException("Tek aktarımda en fazla 5000 satır yüklenebilir.");
        }
        return kitaplar;
    }

    private static AktarilacakKitap AktarimSatiri(string[] alanlar, long satir)
    {
            if (alanlar.Length != 5)
                throw new InvalidDataException($"Satır {satir}: Beş sütun gerekli.");
            if (alanlar[0].Length is 0 or > 180 || alanlar[1].Length is 0 or > 120 ||
                alanlar[2].Length > 60 || alanlar[4].Length > 40)
                throw new InvalidDataException($"Satır {satir}: Ad, yazar, tür veya kitap numarasını kontrol et.");
            string? isbn = BosuNullYap(alanlar[3]);
            if (isbn is not null)
            {
                isbn = IsbnNormalizeEt(isbn);
                if (isbn is null)
                    throw new InvalidDataException($"Satır {satir}: ISBN sağlama toplamı hatalı.");
            }
            return new(alanlar[0], alanlar[1], BosuNullYap(alanlar[2]), isbn, BosuNullYap(alanlar[4])?.ToUpperInvariant());
    }

    public static string? IsbnNormalizeEt(string metin)
    {
        string isbn = string.Concat(metin.Where(c => c != '-' && !char.IsWhiteSpace(c))).ToUpperInvariant();
        if (isbn.Length == 13 && isbn.All(char.IsAsciiDigit) && (isbn.StartsWith("978") || isbn.StartsWith("979")))
            return isbn.Select((c, i) => (c - '0') * (i % 2 == 0 ? 1 : 3)).Sum() % 10 == 0 ? isbn : null;
        if (isbn.Length == 10 && isbn[..9].All(char.IsAsciiDigit) && (isbn[9] == 'X' || char.IsAsciiDigit(isbn[9])))
            return (isbn[..9].Select((c, i) => (c - '0') * (10 - i)).Sum() + (isbn[9] == 'X' ? 10 : isbn[9] - '0')) % 11 == 0
                ? isbn : null;
        return null;
    }

    public static void RaporuCsvYaz(string yol, DateOnly ay, AylikKutuphaneRaporu rapor)
    {
        using var yazar = new StreamWriter(yol, append: false, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
        yazar.WriteLine($"Ay;{ay.ToString("yyyy-MM", CultureInfo.InvariantCulture)}");
        yazar.WriteLine($"Ödünç verilen;{rapor.Verilen}");
        yazar.WriteLine($"İade alınan;{rapor.Iade}");
        yazar.WriteLine();
        yazar.WriteLine("Kitap;Yazar;Ödünç sayısı");
        foreach (var kitap in rapor.Kitaplar)
            yazar.WriteLine($"{Hucre(kitap.Kitap)};{Hucre(kitap.Yazar)};{kitap.Adet}");
    }

    private static string? BosuNullYap(string metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    private static string Hucre(string metin)
    {
        string temiz = metin.TrimStart();
        if (temiz.Length > 0 && temiz[0] is '=' or '+' or '-' or '@')
            metin = "'" + metin;
        return "\"" + metin.Replace("\"", "\"\"") + "\"";
    }
}
