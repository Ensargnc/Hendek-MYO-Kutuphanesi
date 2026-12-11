using Cutuphane = Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.Data;

// Kütüphane deposunun rezervasyon, denetim kaydı ve yedekleme işlemlerini içerir.
// public diğer katmanlardan erişimi, sealed kalıtımın kapalı olduğunu belirtir. partial, bu sınıfın işlemlerini birden fazla kaynak dosyasına böler.
public sealed partial class SqliteKutuphaneDeposu
{
    // Geç kalınmamış bir ödünç yalnızca bir kez ve bekleyen rezervasyon yoksa uzatılır. Uzatma süresi ödünç kurallarından gelir.
    public bool OduncSuresiniUzat(int uyeId, string kitapNo, DateOnly bugun) => Yaz("""
        UPDATE OduncKayitlari SET SonIadeTarihi = date(SonIadeTarihi, '+' || $gun || ' days'), UzatmaSayisi = 1
        WHERE UyeId = $uye AND IadeTarihi IS NULL AND SonIadeTarihi >= $bugun AND UzatmaSayisi = 0
            AND KopyaId IN (
                SELECT kk.Id FROM KitapKopyalari kk WHERE kk.DemirbasKodu = $kod
                AND NOT EXISTS (SELECT 1 FROM Rezervasyonlar r WHERE r.KitapId = kk.KitapId)
            );
        """, ("$uye", uyeId), ("$kod", kitapNo), ("$bugun", Iso(bugun)), ("$gun", OduncAyarlariniGetir().UzatmaSuresiGun));

    public bool KitapAyirt(int uyeId, int kitapId) => Yaz("""
        INSERT INTO Rezervasyonlar (KitapId, UyeId)
        SELECT k.Id, $uye FROM Kitaplar k WHERE k.Id = $kitap
            AND EXISTS (SELECT 1 FROM Uyeler WHERE Id = $uye)
            AND EXISTS (SELECT 1 FROM KitapKopyalari kk WHERE kk.KitapId = k.Id AND kk.AktifMi = 1)
            AND NOT EXISTS (SELECT 1 FROM OduncKayitlari o JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
                WHERE o.UyeId = $uye AND kk.KitapId = k.Id AND o.IadeTarihi IS NULL)
            AND NOT EXISTS (SELECT 1 FROM KitapKopyalari kk WHERE kk.KitapId = k.Id AND kk.AktifMi = 1
                AND NOT EXISTS (SELECT 1 FROM OduncKayitlari o WHERE o.KopyaId = kk.Id AND o.IadeTarihi IS NULL))
        ON CONFLICT(KitapId, UyeId) DO NOTHING;
        """, ("$uye", uyeId), ("$kitap", kitapId));

    public bool RezervasyonuIptalEt(int uyeId, int id) => Yaz(
        "DELETE FROM Rezervasyonlar WHERE Id = $id AND UyeId = $uye;", ("$id", id), ("$uye", uyeId));

    public bool KitapUyedeMi(int uyeId, int kitapId) => Komut("""
        SELECT EXISTS (SELECT 1 FROM OduncKayitlari o JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
            WHERE o.UyeId = $uye AND kk.KitapId = $kitap AND o.IadeTarihi IS NULL);
        """, komut => Convert.ToInt32(komut.ExecuteScalar()) == 1, ("$uye", uyeId), ("$kitap", kitapId));

    // Sıra her kitap için ayrı hesaplanır. Raftaki kopya sayısı kaç üyenin kitabı alabileceğini belirler.
    public IReadOnlyList<Cutuphane.RezervasyonKaydi> RezervasyonlariGetir(int? uyeId = null, int? iadeId = null) => Komut("""
        WITH Sirali AS (
            SELECT r.*, ROW_NUMBER() OVER (PARTITION BY KitapId ORDER BY Id) AS Sira FROM Rezervasyonlar r
        )
        SELECT r.Id, k.Ad, u.AdSoyad || ' (@' || u.KullaniciAdi || ')', r.Sira,
            r.Sira <= (SELECT COUNT(*) FROM KitapKopyalari kk WHERE kk.KitapId = k.Id AND kk.AktifMi = 1
                AND NOT EXISTS (SELECT 1 FROM OduncKayitlari o WHERE o.KopyaId = kk.Id AND o.IadeTarihi IS NULL)),
            r.KitapId
        FROM Sirali r JOIN Kitaplar k ON k.Id = r.KitapId JOIN Uyeler u ON u.Id = r.UyeId
        WHERE ($uye IS NULL OR r.UyeId = $uye) AND ($iade IS NULL OR k.Id =
            (SELECT kk.KitapId FROM OduncKayitlari o JOIN KitapKopyalari kk ON kk.Id = o.KopyaId WHERE o.Id = $iade))
        ORDER BY k.Ad, r.Sira;
        """, komut =>
        {
            using var okuyucu = komut.ExecuteReader();
            var liste = new List<Cutuphane.RezervasyonKaydi>();
            while (okuyucu.Read())
                liste.Add(new(okuyucu.GetInt32(0), okuyucu.GetString(1), okuyucu.GetString(2), okuyucu.GetInt32(3), okuyucu.GetBoolean(4), okuyucu.GetInt32(5)));
            return liste;
        }, ("$uye", uyeId), ("$iade", iadeId));

    public IReadOnlyList<Cutuphane.YonetimIslemi> IslemGecmisiniGetir(int yoneticiId)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        return Komut("SELECT Zaman, Gorevli, Islem, Ayrinti FROM IslemGecmisi ORDER BY Id DESC LIMIT 1000;", komut =>
        {
            using var okuyucu = komut.ExecuteReader();
            var liste = new List<Cutuphane.YonetimIslemi>();
            while (okuyucu.Read())
                liste.Add(new(DateTime.SpecifyKind(okuyucu.GetDateTime(0), DateTimeKind.Utc).ToLocalTime(),
                    okuyucu.GetString(1), okuyucu.GetString(2), okuyucu.GetString(3)));
            return liste;
        });
    }

    // Başarılı işlem ve denetim kaydı aynı veritabanı işleminde tamamlanır.
    private bool IzliYaz(int? gorevliId, string islem, string ayrintiSql, string sql,
        params (string Ad, object? Deger)[] parametreler)
    {
        if (gorevliId is null)
            return Yaz(sql, parametreler);

        return Komut(sql, komut =>
        {
            using var islemKapsami = komut.Connection!.BeginTransaction();
            komut.Transaction = islemKapsami;
            if (komut.ExecuteNonQuery() != 1)
                return false;

            komut.CommandText = ayrintiSql;
            string ayrinti = (string?)komut.ExecuteScalar() ?? "";
            komut.Parameters.Clear();
            komut.CommandText = """
                INSERT INTO IslemGecmisi (Gorevli, Islem, Ayrinti)
                SELECT AdSoyad || ' (@' || KullaniciAdi || ')', $islem, $ayrinti FROM Uyeler WHERE Id = $gorevli;
                """;
            komut.Parameters.AddWithValue("$gorevli", gorevliId.Value);
            komut.Parameters.AddWithValue("$islem", islem);
            komut.Parameters.AddWithValue("$ayrinti", ayrinti);
            if (komut.ExecuteNonQuery() != 1)
                return false;
            islemKapsami.Commit();
            return true;
        }, parametreler);
    }

    public void YedekAl(int yoneticiId, string hedef)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        string yol = HariciYol(hedef);
        string gecici = yol + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var kaynak = new SqliteConnection(baglantiMetni))
            using (var yedek = DosyayiAc(gecici, SqliteOpenMode.ReadWriteCreate))
            {
                kaynak.Open();
                // SQLite'ın yedekleme arayüzü tutarlı bir kopya çıkarır. WAL'daki kaydedilmiş değişiklikler de yedeğe girer.
                kaynak.BackupDatabase(yedek);
            }
            File.Move(gecici, yol, overwrite: true);
        }
        finally
        {
            File.Delete(gecici);
        }
    }

    public bool GunlukYedekVar(DateOnly gun) => File.Exists(GunlukYedekYolu(gun));

    public bool GunlukYedegiAl(int yoneticiId, DateOnly gun, string parola)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        string hedef = GunlukYedekYolu(gun);
        if (File.Exists(hedef))
            return false;
        Directory.CreateDirectory(Path.GetDirectoryName(hedef)!);
        ParolaliYedekAl(yoneticiId, hedef, parola);
        return true;
    }

    private string GunlukYedekYolu(DateOnly gun)
    {
        string canli = Path.GetFullPath(new SqliteConnectionStringBuilder(baglantiMetni).DataSource);
        string klasor = Path.Combine(Path.GetDirectoryName(canli)!, "OtomatikYedekler");
        return Path.Combine(klasor, $"kutuphane-{Iso(gun)}.mkbak");
    }

    public void ParolaliYedekAl(int yoneticiId, string hedef, string parola)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        if (parola.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(parola))
            throw new InvalidDataException("Yedek parolası 12–128 karakter olmalı.");
        string yol = HariciYol(hedef);
        string acik = YedekCalismaDosyasi();
        string gecici = yol + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            YedekAl(yoneticiId, acik);
            ParolaliYedek.Sifrele(acik, gecici, parola);
            File.Move(gecici, yol, overwrite: true);
        }
        finally
        {
            File.Delete(acik);
            File.Delete(gecici);
        }
    }

    public void ParolaliYedegiGeriYukle(int yoneticiId, string kaynak, string parola)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        string acik = YedekCalismaDosyasi();
        try
        {
            ParolaliYedek.Coz(HariciYol(kaynak), acik, parola);
            YedegiGeriYukle(yoneticiId, acik, parola);
        }
        finally { File.Delete(acik); }
    }

    private string YedekCalismaDosyasi()
    {
        string canli = Path.GetFullPath(new SqliteConnectionStringBuilder(baglantiMetni).DataSource);
        return Path.Combine(Path.GetDirectoryName(canli)!, Guid.NewGuid().ToString("N") + ".backup-work");
    }

    // Gelen dosya doğrulanır ve geçici kopyada güncellenir. Canlı dosyadan önce güvenlik yedeği alınır.
    public void YedegiGeriYukle(int yoneticiId, string kaynakDosya, string? guvenlikYedegiParolasi = null)
    {
        YoneticiYetkisiniDogrula(yoneticiId);
        using var kaynak = DosyayiAc(HariciYol(kaynakDosya), SqliteOpenMode.ReadOnly);
        using var kontrol = kaynak.CreateCommand();
        // integrity_check dosya yapısını, sonraki foreign_key_check ise tablo ilişkilerini denetler.
        kontrol.CommandText = "PRAGMA integrity_check;";
        if ((string?)kontrol.ExecuteScalar() != "ok")
            throw new InvalidDataException("Yedek dosyası bozuk.");
        kontrol.CommandText = "PRAGMA foreign_key_check;";
        if (kontrol.ExecuteScalar() is not null)
            throw new InvalidDataException("Yedek dosyasında tutarsız kayıtlar var.");
        kontrol.CommandText = """
            SELECT COUNT(*) FROM sqlite_schema WHERE type = 'table' AND name IN
                ('Uyeler','Kitaplar','KitapKopyalari','OduncKayitlari','GorevliHesabi','UyeRolleri');
            """;
        if (Convert.ToInt32(kontrol.ExecuteScalar()) != 6)
            throw new InvalidDataException("Bu dosya uyumlu bir Hendek MYO Kütüphanesi yedeği değil.");

        string canli = new SqliteConnectionStringBuilder(baglantiMetni).DataSource;
        string staging = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(canli))!, Guid.NewGuid().ToString("N") + ".restore");
        try
        {
            using (var kopya = DosyayiAc(staging, SqliteOpenMode.ReadWriteCreate))
                kaynak.BackupDatabase(kopya);
            _ = new SqliteUyeDeposu(staging, havuzla: false);
            _ = new SqliteKutuphaneDeposu(staging, havuzla: false);
            string guvenlikYedegi = canli + ".geri-yukleme-oncesi-" + Guid.NewGuid().ToString("N");
            if (guvenlikYedegiParolasi is null)
                YedekAl(yoneticiId, guvenlikYedegi + ".db");
            else
                ParolaliYedekAl(yoneticiId, guvenlikYedegi + ".mkbak", guvenlikYedegiParolasi);
            using var dogrulanmis = DosyayiAc(staging, SqliteOpenMode.ReadOnly);
            using var hedef = new SqliteConnection(baglantiMetni);
            hedef.Open();
            dogrulanmis.BackupDatabase(hedef);
        }
        finally
        {
            File.Delete(staging);
        }
    }

    private string HariciYol(string dosya)
    {
        string yol = Path.GetFullPath(dosya);
        string canli = Path.GetFullPath(new SqliteConnectionStringBuilder(baglantiMetni).DataSource);
        if (string.Equals(yol, canli, StringComparison.OrdinalIgnoreCase) ||
            new[] { "-wal", "-shm", "-journal" }.Any(ek => string.Equals(yol, canli + ek, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("Uygulamanın çalışan veritabanı seçilemez.");
        return yol;
    }

    private void YoneticiYetkisiniDogrula(int uyeId)
    {
        if (UyeRolunuGetir(uyeId) != Cutuphane.UyeRolu.Yonetici)
        // Burada erişim hatası dosya izninden değil, uygulamadaki yönetici rolü kontrolünden gelir.
            throw new UnauthorizedAccessException("Bu işlem için yönetici yetkisi gerekiyor.");
    }

    private static SqliteConnection DosyayiAc(string yol, SqliteOpenMode mod)
    {
        var baglanti = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = yol, Mode = mod, Pooling = false }.ToString());
        try { baglanti.Open(); return baglanti; }
        catch { baglanti.Dispose(); throw; }
    }
}
