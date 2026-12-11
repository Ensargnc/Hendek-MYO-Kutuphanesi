using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.Data;

// Yöneticinin değiştirebildiği ödünç kurallarını okur ve yazar.
// public diğer katmanlardan erişimi, sealed kalıtımın kapalı olduğunu belirtir. partial, bu sınıfın işlemlerini birden fazla kaynak dosyasına böler.
public sealed partial class SqliteKutuphaneDeposu
{
    private const string LimitAnahtari = "EnFazlaAcikOdunc";
    private const string OduncSuresiAnahtari = "OduncSuresiGun";
    private const string UzatmaSuresiAnahtari = "UzatmaSuresiGun";

    // Kaydedilmemiş veya geçersiz bir değer varsa o kural için varsayılan kullanılır.
    public OduncAyarlari OduncAyarlariniGetir() => Komut("SELECT Anahtar, Deger FROM Ayarlar;", sorgu =>
    {
        using var sonuc = sorgu.ExecuteReader();
        var degerler = new Dictionary<string, int>(StringComparer.Ordinal);
        while (sonuc.Read())
            degerler[sonuc.GetString(0)] = sonuc.GetInt32(1);

        var varsayilan = OduncAyarlari.Varsayilan;
        var ayarlar = new OduncAyarlari(
            degerler.GetValueOrDefault(LimitAnahtari, varsayilan.EnFazlaAcikOdunc),
            degerler.GetValueOrDefault(OduncSuresiAnahtari, varsayilan.OduncSuresiGun),
            degerler.GetValueOrDefault(UzatmaSuresiAnahtari, varsayilan.UzatmaSuresiGun));
        return ayarlar.Hata() is null ? ayarlar : varsayilan;
    });

    // Değerler ve denetim kaydı aynı işlemde yazılır. Geçersiz değer hiç kaydedilmez.
    public void OduncAyarlariniKaydet(int yoneticiId, OduncAyarlari ayarlar)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        if (ayarlar.Hata() is { } hata)
            throw new InvalidDataException(hata);

        var onceki = OduncAyarlariniGetir();
        if (onceki == ayarlar)
            return;

        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction(deferred: false);
        using var komut = baglanti.CreateCommand();
        komut.Transaction = islem;
        komut.CommandText = """
            INSERT INTO Ayarlar (Anahtar, Deger) VALUES ($limitAd, $limit), ($oduncAd, $odunc), ($uzatmaAd, $uzatma)
            ON CONFLICT(Anahtar) DO UPDATE SET Deger = excluded.Deger;
            INSERT INTO IslemGecmisi (Gorevli, Islem, Ayrinti)
            SELECT AdSoyad || ' (@' || KullaniciAdi || ')', 'Ödünç kuralları değiştirildi', $ayrinti
            FROM Uyeler WHERE Id = $yonetici;
            """;
        komut.Parameters.AddWithValue("$limitAd", LimitAnahtari);
        komut.Parameters.AddWithValue("$limit", ayarlar.EnFazlaAcikOdunc);
        komut.Parameters.AddWithValue("$oduncAd", OduncSuresiAnahtari);
        komut.Parameters.AddWithValue("$odunc", ayarlar.OduncSuresiGun);
        komut.Parameters.AddWithValue("$uzatmaAd", UzatmaSuresiAnahtari);
        komut.Parameters.AddWithValue("$uzatma", ayarlar.UzatmaSuresiGun);
        komut.Parameters.AddWithValue("$yonetici", yoneticiId);
        komut.Parameters.AddWithValue("$ayrinti",
            $"Kitap limiti {onceki.EnFazlaAcikOdunc} → {ayarlar.EnFazlaAcikOdunc}, " +
            $"ödünç süresi {onceki.OduncSuresiGun} → {ayarlar.OduncSuresiGun} gün, " +
            $"uzatma {onceki.UzatmaSuresiGun} → {ayarlar.UzatmaSuresiGun} gün");
        komut.ExecuteNonQuery();
        islem.Commit();
    }
}
