using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.Data;

// Toplu kitap aktarımı ve rapor grafikleri için gereken SQLite sorgularını içerir.
// public diğer katmanlardan erişimi, sealed kalıtımın kapalı olduğunu belirtir. partial, bu sınıfın işlemlerini birden fazla kaynak dosyasına böler.
public sealed partial class SqliteKutuphaneDeposu
{
    public IReadOnlyList<RaporOlcumu> RaporDagiliminiGetir(string olcum, DateOnly ay)
    {
        var baslangic = new DateOnly(ay.Year, ay.Month, 1);
        string sql = olcum switch
        {
            "Tür dağılımı" => """
                SELECT COALESCE(NULLIF(TRIM(Kategori), ''), 'Tür belirtilmemiş'), COUNT(*)
                FROM Kitaplar GROUP BY 1 ORDER BY 2 DESC, 1 LIMIT 12;
                """,
            "En aktif okuyucular" => """
                SELECT u.AdSoyad || ' · @' || u.KullaniciAdi, COUNT(*)
                FROM OduncKayitlari o JOIN Uyeler u ON u.Id=o.UyeId
                WHERE o.VerilisTarihi >= $ay AND o.VerilisTarihi < $son
                    AND NOT EXISTS (SELECT 1 FROM SilinenUyeKayitlari s WHERE s.UyeId=u.Id)
                GROUP BY u.Id ORDER BY 2 DESC, 1 LIMIT 10;
                """,
            "Aylık ödünç trendi" => """
                WITH RECURSIVE Aylar(Ay) AS (SELECT date($ay,'-5 months')
                    UNION ALL SELECT date(Ay,'+1 month') FROM Aylar WHERE Ay < $ay)
                SELECT strftime('%m.%Y', a.Ay), COUNT(o.Id) FROM Aylar a
                LEFT JOIN OduncKayitlari o ON o.VerilisTarihi >= a.Ay AND o.VerilisTarihi < date(a.Ay,'+1 month')
                GROUP BY a.Ay ORDER BY a.Ay;
                """,
            _ => throw new ArgumentOutOfRangeException(nameof(olcum))
        };
        return Komut(sql, komut =>
        {
            using var sonuc = komut.ExecuteReader();
            var liste = new List<RaporOlcumu>();
            while (sonuc.Read())
                liste.Add(new(sonuc.GetString(0), sonuc.GetInt32(1)));
            return liste;
        }, ("$ay", Iso(baslangic)), ("$son", Iso(baslangic.AddMonths(1))));
    }

    // Aktarım tek işlemde yapılır. Çakışan kitap numarası varsa önceki satırlar da geri alınır.
    public (int Kitap, int Kopya) KitaplariAktar(int gorevliId, IReadOnlyList<AktarilacakKitap> kitaplar)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction();
        using var komut = baglanti.CreateCommand();
        komut.Transaction = islem;
        object? Calistir(string sql, params (string Ad, object? Deger)[] parametreler)
        {
            komut.CommandText = sql;
            komut.Parameters.Clear();
            foreach (var (ad, deger) in parametreler)
                komut.Parameters.AddWithValue(ad, deger ?? DBNull.Value);
            return komut.ExecuteScalar();
        }

        if (Calistir("""
            SELECT AdSoyad || ' (@' || KullaniciAdi || ')' FROM Uyeler WHERE Id=$kim AND
                (EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId=$kim)
                OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId=$kim AND Rol IN (1, 2)));
            """, ("$kim", gorevliId)) is not string gorevli)
            throw new UnauthorizedAccessException("Aktarım için görevli yetkisi gerekiyor.");

        int eklenen = 0;
        int kopya = 0;
        foreach (var kitap in kitaplar)
        {
            object? id = Calistir("""
                SELECT Id FROM Kitaplar WHERE ($isbn IS NOT NULL AND Isbn=$isbn)
                    OR (Ad=$ad COLLATE NOCASE AND Yazar=$yazar COLLATE NOCASE AND (Isbn IS NULL OR $isbn IS NULL))
                ORDER BY (Isbn IS $isbn) DESC, Id LIMIT 1;
                """, ("$isbn", kitap.Isbn), ("$ad", kitap.Ad), ("$yazar", kitap.Yazar));
            if (id is null)
            {
                id = Calistir("INSERT INTO Kitaplar (Ad,Yazar,Kategori,Isbn,Yayinevi) VALUES ($ad,$yazar,$tur,$isbn,$yayinevi) RETURNING Id;",
                    ("$ad", kitap.Ad), ("$yazar", kitap.Yazar), ("$tur", kitap.Tur), ("$isbn", kitap.Isbn), ("$yayinevi", kitap.Yayinevi));
                eklenen++;
            }
            if (kitap.KitapNo is null)
                continue;
            if (Calistir("SELECT KitapId FROM KitapKopyalari WHERE DemirbasKodu=$kod COLLATE NOCASE;",
                ("$kod", kitap.KitapNo)) is { } onceki)
            {
                if (!Equals(onceki, id))
                    throw new InvalidDataException($"Kitap No {kitap.KitapNo} başka bir kitapta kullanılıyor. Aktarım kaydedilmedi.");
                continue;
            }
            Calistir("INSERT INTO KitapKopyalari (KitapId,DemirbasKodu) VALUES ($kitap,$kod);",
                ("$kitap", id), ("$kod", kitap.KitapNo));
            kopya++;
        }
        if (eklenen > 0 || kopya > 0)
            Calistir("INSERT INTO IslemGecmisi (Gorevli,Islem,Ayrinti) VALUES ($gorevli,'Toplu kitap aktarımı',$ayrinti);",
                ("$gorevli", gorevli), ("$ayrinti", $"{eklenen} kitap, {kopya} kopya"));
        islem.Commit();
        return (eklenen, kopya);
    }
}
