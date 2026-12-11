using System.Globalization;
using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.Data;

// Üye kimliklerini ve profilleri saklar. Parolanın kendisi yerine tuz ve parola özeti yazılır.
public sealed class SqliteUyeDeposu : IUyeDeposu
{
    private readonly string baglantiMetni;

    // Yabancı anahtar denetimi ilişkileri korur. WAL, yazma işlemleri sırasında okumaların sürmesini sağlar.
    public SqliteUyeDeposu(string dosya, bool havuzla = true)
    {
        baglantiMetni = new SqliteConnectionStringBuilder { DataSource = dosya, ForeignKeys = true, DefaultTimeout = 5, Pooling = havuzla }.ToString();
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = "PRAGMA journal_mode=WAL;";
        sorgu.ExecuteScalar();
        sorgu.CommandText = """
            CREATE TABLE IF NOT EXISTS Uyeler (
                Id             INTEGER PRIMARY KEY,
                AdSoyad        TEXT NOT NULL,
                KullaniciAdi   TEXT NOT NULL,
                KullaniciAnahtari TEXT NOT NULL UNIQUE,
                Tuz            BLOB NOT NULL,
                ParolaOzeti    BLOB NOT NULL,
                TurSayisi      INTEGER NOT NULL CHECK (TurSayisi > 0)
            );
            CREATE TABLE IF NOT EXISTS SilinenUyeKayitlari (
                UyeId INTEGER PRIMARY KEY,
                YoneticiId INTEGER NOT NULL,
                SilinmeZamani TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS YoneticiKurtarma (
                UyeId INTEGER PRIMARY KEY REFERENCES Uyeler(Id) ON DELETE CASCADE,
                KodOzeti BLOB NOT NULL UNIQUE
            );
            CREATE TABLE IF NOT EXISTS UyeProfilleri (
                UyeId INTEGER PRIMARY KEY REFERENCES Uyeler(Id),
                Eposta TEXT,
                EpostaAnahtari TEXT UNIQUE,
                Telefon TEXT,
                DogumTarihi TEXT,
                Adres TEXT,
                KayitTarihi TEXT,
                SonGiris TEXT
            );
            CREATE TABLE IF NOT EXISTS GirisDenemeleri (
                KullaniciAnahtari TEXT PRIMARY KEY,
                HataSayisi INTEGER NOT NULL CHECK (HataSayisi > 0),
                SonDeneme TEXT NOT NULL,
                KilitSonu TEXT
            );
            CREATE TRIGGER IF NOT EXISTS GirisKilidiniParolaylaKaldir AFTER UPDATE OF ParolaOzeti ON Uyeler
            BEGIN
                DELETE FROM GirisDenemeleri WHERE KullaniciAnahtari = NEW.KullaniciAnahtari;
            END;
            """;
        sorgu.ExecuteNonQuery();
    }

    // Kimlik ve profil aynı işlemde yazılır. Kullanıcı adı veya e-posta çakışırsa yarım hesap kalmaz.
    public UyeKayitSonucu Ekle(UyeKaydi uye, string kullaniciAnahtari, string epostaAnahtari,
        byte[] tuz, byte[] parolaOzeti, int turSayisi, DateTimeOffset kayitTarihi)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        // Yazma işlemini baştan açarız. Commit çağrılmadan çıkılırsa kimlik ve profil eklemeleri birlikte geri alınır.
        using var islem = baglanti.BeginTransaction(deferred: false);
        using var sorgu = baglanti.CreateCommand();
        sorgu.Transaction = islem;
        sorgu.CommandText = """
            INSERT INTO Uyeler (Id, AdSoyad, KullaniciAdi, KullaniciAnahtari, Tuz, ParolaOzeti, TurSayisi)
            VALUES (
                MAX(COALESCE((SELECT MAX(Id) FROM Uyeler), 0),
                    COALESCE((SELECT MAX(UyeId) FROM SilinenUyeKayitlari), 0)) + 1,
                $ad, $kullanici, $anahtar, $tuz, $ozet, $tur
            )
            ON CONFLICT (KullaniciAnahtari) DO NOTHING
            RETURNING Id;
            """;
        sorgu.Parameters.AddWithValue("$ad", uye.AdSoyad);
        sorgu.Parameters.AddWithValue("$kullanici", uye.KullaniciAdi);
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        sorgu.Parameters.AddWithValue("$tuz", tuz);
        sorgu.Parameters.AddWithValue("$ozet", parolaOzeti);
        sorgu.Parameters.AddWithValue("$tur", turSayisi);
        var yeniId = sorgu.ExecuteScalar();
        if (yeniId is null)
            return UyeKayitSonucu.KullaniciAdiKullaniliyor;

        sorgu.Parameters.Clear();
        sorgu.CommandText = """
            INSERT INTO UyeProfilleri (UyeId, Eposta, EpostaAnahtari, Telefon, DogumTarihi, Adres, KayitTarihi)
            VALUES ($id, $eposta, $epostaAnahtari, $telefon, $dogum, $adres, $kayit)
            ON CONFLICT(EpostaAnahtari) DO NOTHING;
            """;
        sorgu.Parameters.AddWithValue("$id", yeniId);
        sorgu.Parameters.AddWithValue("$eposta", uye.Eposta);
        sorgu.Parameters.AddWithValue("$epostaAnahtari", epostaAnahtari);
        sorgu.Parameters.AddWithValue("$telefon", uye.Telefon);
        sorgu.Parameters.AddWithValue("$dogum", uye.DogumTarihi.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        sorgu.Parameters.AddWithValue("$adres", (object?)uye.Adres ?? DBNull.Value);
        sorgu.Parameters.AddWithValue("$kayit", kayitTarihi.ToString("O", CultureInfo.InvariantCulture));
        if (sorgu.ExecuteNonQuery() == 0)
            return UyeKayitSonucu.EpostaKullaniliyor;

        islem.Commit();
        return UyeKayitSonucu.Eklendi;
    }

    public UyeProfilSonucu ProfiliGuncelle(int yoneticiId, int uyeId, UyeProfilDegisikligi profil, string? epostaAnahtari)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction(deferred: false);
        using var sorgu = baglanti.CreateCommand();
        sorgu.Transaction = islem;
        sorgu.Parameters.AddWithValue("$yonetici", yoneticiId);
        sorgu.Parameters.AddWithValue("$uye", uyeId);
        sorgu.Parameters.AddWithValue("$ad", profil.AdSoyad);
        sorgu.CommandText = """
            UPDATE Uyeler SET AdSoyad = $ad WHERE Id = $uye AND (
                EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $yonetici)
                OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId = $yonetici AND Rol = 2)
            );
            """;
        if (sorgu.ExecuteNonQuery() != 1)
            return UyeProfilSonucu.BulunamadiVeyaYetkisiz;

        sorgu.Parameters.Clear();
        sorgu.Parameters.AddWithValue("$uye", uyeId);
        sorgu.Parameters.AddWithValue("$epostaAnahtari", (object?)epostaAnahtari ?? DBNull.Value);
        sorgu.CommandText = "SELECT 1 FROM UyeProfilleri WHERE EpostaAnahtari = $epostaAnahtari AND UyeId <> $uye;";
        if (sorgu.ExecuteScalar() is not null)
            return UyeProfilSonucu.EpostaKullaniliyor;

        sorgu.CommandText = """
            INSERT INTO UyeProfilleri (UyeId, Eposta, EpostaAnahtari, Telefon, DogumTarihi, Adres)
            VALUES ($uye, $eposta, $epostaAnahtari, $telefon, $dogum, $adres)
            ON CONFLICT(UyeId) DO UPDATE SET Eposta = excluded.Eposta, EpostaAnahtari = excluded.EpostaAnahtari,
                Telefon = excluded.Telefon, DogumTarihi = excluded.DogumTarihi, Adres = excluded.Adres;
            """;
        sorgu.Parameters.AddWithValue("$eposta", (object?)profil.Eposta ?? DBNull.Value);
        sorgu.Parameters.AddWithValue("$telefon", (object?)profil.Telefon ?? DBNull.Value);
        sorgu.Parameters.AddWithValue("$dogum", (object?)profil.DogumTarihi?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? DBNull.Value);
        sorgu.Parameters.AddWithValue("$adres", (object?)profil.Adres ?? DBNull.Value);
        sorgu.ExecuteNonQuery();
        islem.Commit();
        return UyeProfilSonucu.Guncellendi;
    }

    public bool ParolaGuncelle(int yoneticiId, int uyeId, byte[] tuz, byte[] parolaOzeti, int turSayisi)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction();
        using var sorgu = baglanti.CreateCommand();
        sorgu.Transaction = islem;
        sorgu.CommandText = """
            UPDATE Uyeler SET Tuz = $tuz, ParolaOzeti = $ozet, TurSayisi = $tur
            WHERE Id = $uye AND Id <> $yonetici
              AND NOT EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $uye)
              AND (
                  EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $yonetici)
                  OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId = $yonetici AND Rol = 2)
              );
            """;
        sorgu.Parameters.AddWithValue("$yonetici", yoneticiId);
        sorgu.Parameters.AddWithValue("$uye", uyeId);
        sorgu.Parameters.AddWithValue("$tuz", tuz);
        sorgu.Parameters.AddWithValue("$ozet", parolaOzeti);
        sorgu.Parameters.AddWithValue("$tur", turSayisi);
        if (sorgu.ExecuteNonQuery() != 1)
            return false;
        sorgu.CommandText = """
            INSERT INTO IslemGecmisi (Gorevli, Islem, Ayrinti)
            SELECT g.AdSoyad || ' (@' || g.KullaniciAdi || ')', 'Parola sıfırlandı',
                   u.AdSoyad || ' (@' || u.KullaniciAdi || ')'
            FROM Uyeler g CROSS JOIN Uyeler u WHERE g.Id=$yonetici AND u.Id=$uye;
            """;
        sorgu.ExecuteNonQuery();
        islem.Commit();
        return true;
    }


    public void SonGirisiKaydet(int uyeId, DateTimeOffset zaman)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = """
            INSERT INTO UyeProfilleri (UyeId, SonGiris) VALUES ($id, $zaman)
            ON CONFLICT(UyeId) DO UPDATE SET SonGiris = excluded.SonGiris
            WHERE SonGiris IS NULL OR SonGiris < excluded.SonGiris;
            """;
        sorgu.Parameters.AddWithValue("$id", uyeId);
        sorgu.Parameters.AddWithValue("$zaman", zaman.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
        sorgu.ExecuteNonQuery();
    }


    public bool KendiParolasiniGuncelle(int uyeId, byte[] oncekiOzet, byte[] tuz, byte[] ozet, int tur) => KimlikYaz(
        "UPDATE Uyeler SET Tuz=$tuz, ParolaOzeti=$ozet, TurSayisi=$tur WHERE Id=$id AND ParolaOzeti=$eski;",
        ("$id", uyeId), ("$eski", oncekiOzet), ("$tuz", tuz), ("$ozet", ozet), ("$tur", tur));

    public bool KurtarmaKoduKaydet(int uyeId, byte[] parolaOzeti, byte[] kodOzeti) => KimlikYaz("""
        INSERT INTO YoneticiKurtarma (UyeId, KodOzeti)
        SELECT u.Id, $kod FROM Uyeler u JOIN GorevliHesabi g ON g.UyeId=u.Id
        WHERE u.Id=$id AND u.ParolaOzeti=$parola
        ON CONFLICT(UyeId) DO UPDATE SET KodOzeti=excluded.KodOzeti;
        """, ("$id", uyeId), ("$parola", parolaOzeti), ("$kod", kodOzeti));

    public bool KurtarmaKodunuKullan(byte[] kodOzeti, byte[] tuz, byte[] ozet, int tur) => KimlikYaz("""
        UPDATE Uyeler SET Tuz=$tuz, ParolaOzeti=$ozet, TurSayisi=$tur WHERE Id = (
            SELECT y.UyeId FROM YoneticiKurtarma y JOIN GorevliHesabi g ON g.UyeId=y.UyeId WHERE y.KodOzeti=$kod);
        """, ("$kod", kodOzeti), ("$tuz", tuz), ("$ozet", ozet), ("$tur", tur));

    public DateTimeOffset? GirisKilitSonu(string kullaniciAnahtari)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = "SELECT KilitSonu FROM GirisDenemeleri WHERE KullaniciAnahtari = $anahtar;";
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        return sorgu.ExecuteScalar() is string metin
            ? DateTimeOffset.ParseExact(metin, "O", CultureInfo.InvariantCulture)
            : null;
    }

    // Sayaç tek yazımda artırılır. Eşikten eski deneme varsa sayaç 1'den yeniden başlar.
    // Zamanlar UTC ve aynı biçimde yazıldığı için metin karşılaştırması tarih sırasını verir.
    public int HataliGirisKaydet(string kullaniciAnahtari, DateTimeOffset zaman, DateTimeOffset sifirlamaEsigi)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = """
            INSERT INTO GirisDenemeleri (KullaniciAnahtari, HataSayisi, SonDeneme) VALUES ($anahtar, 1, $zaman)
            ON CONFLICT(KullaniciAnahtari) DO UPDATE SET
                HataSayisi = CASE WHEN SonDeneme < $esik THEN 1 ELSE HataSayisi + 1 END,
                SonDeneme = excluded.SonDeneme
            RETURNING HataSayisi;
            """;
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        sorgu.Parameters.AddWithValue("$zaman", Utc(zaman));
        sorgu.Parameters.AddWithValue("$esik", Utc(sifirlamaEsigi));
        return Convert.ToInt32(sorgu.ExecuteScalar());
    }

    public void GirisKilitle(string kullaniciAnahtari, DateTimeOffset kilitSonu)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = "UPDATE GirisDenemeleri SET KilitSonu = $son WHERE KullaniciAnahtari = $anahtar;";
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        sorgu.Parameters.AddWithValue("$son", Utc(kilitSonu));
        sorgu.ExecuteNonQuery();
    }

    public void GirisDenemeleriniSil(string kullaniciAnahtari)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = "DELETE FROM GirisDenemeleri WHERE KullaniciAnahtari = $anahtar;";
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        sorgu.ExecuteNonQuery();
    }

    private static string Utc(DateTimeOffset zaman) =>
        zaman.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

    private bool KimlikYaz(string sql, params (string Ad, object Deger)[] parametreler)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var komut = baglanti.CreateCommand();
        komut.CommandText = sql;
        foreach (var (ad, deger) in parametreler)
            komut.Parameters.AddWithValue(ad, deger);
        return komut.ExecuteNonQuery() == 1;
    }

    public UyeKimlikBilgisi? Bul(string kullaniciAnahtari)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = """
            SELECT Id, AdSoyad, KullaniciAdi, Tuz, ParolaOzeti, TurSayisi
            FROM Uyeler WHERE KullaniciAnahtari = $anahtar AND Id NOT IN (SELECT UyeId FROM SilinenUyeKayitlari);
            """;
        sorgu.Parameters.AddWithValue("$anahtar", kullaniciAnahtari);
        using var sonuc = sorgu.ExecuteReader();

        return sonuc.Read()
            ? new UyeKimlikBilgisi(
                new Uye(sonuc.GetInt32(0), sonuc.GetString(1), sonuc.GetString(2)),
                sonuc.GetFieldValue<byte[]>(3), sonuc.GetFieldValue<byte[]>(4), sonuc.GetInt32(5))
            : null;
    }
}
