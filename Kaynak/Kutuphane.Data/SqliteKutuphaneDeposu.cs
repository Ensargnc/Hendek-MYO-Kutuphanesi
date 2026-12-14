using System.Globalization;
using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.Data;

// SQLite şemasını hazırlar ve katalog, üye yetkisi ve ödünç sorgularını çalıştırır.
// public diğer katmanlardan erişimi, sealed kalıtımın kapalı olduğunu belirtir. partial, bu sınıfın işlemlerini birden fazla kaynak dosyasına böler.
public sealed partial class SqliteKutuphaneDeposu
{
    private readonly string baglantiMetni;

    // Şema sürümü, eski veritabanlarına eksik sütunların bir kez eklenmesini sağlar.
    public SqliteKutuphaneDeposu(string dosya, bool havuzla = true)
    {
        // DataSource SQLite dosyasını seçer. ForeignKeys ilişkileri denetler. DefaultTimeout kilit beklemesini saniye cinsinden sınırlar.
        baglantiMetni = new SqliteConnectionStringBuilder { DataSource = dosya, ForeignKeys = true, DefaultTimeout = 5, Pooling = havuzla }.ToString();
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction();
        using var sorgu = baglanti.CreateCommand();
        sorgu.Transaction = islem;
        sorgu.CommandText = "PRAGMA user_version;";
        // ExecuteScalar ilk satırın ilk sütununu döndürür. Burada tek bir şema numarası bekliyoruz.
        int surum = Convert.ToInt32(sorgu.ExecuteScalar());
        if (surum > 2)
            throw new InvalidDataException("Bu veritabanı daha yeni bir uygulama sürümü gerektiriyor.");
        sorgu.CommandText = """
            CREATE TABLE IF NOT EXISTS GorevliHesabi (
                Id INTEGER PRIMARY KEY CHECK (Id = 1),
                UyeId INTEGER NOT NULL UNIQUE REFERENCES Uyeler(Id)
            );
            CREATE TABLE IF NOT EXISTS UyeRolleri (
                UyeId INTEGER PRIMARY KEY REFERENCES Uyeler(Id),
                Rol INTEGER NOT NULL CHECK (Rol IN (0, 1, 2))
            );
            CREATE TABLE IF NOT EXISTS Kitaplar (
                Id INTEGER PRIMARY KEY,
                Isbn TEXT UNIQUE,
                Ad TEXT NOT NULL,
                Yazar TEXT NOT NULL,
                Yayinevi TEXT,
                Kategori TEXT
            );
            CREATE TABLE IF NOT EXISTS KitapKopyalari (
                Id INTEGER PRIMARY KEY,
                KitapId INTEGER NOT NULL REFERENCES Kitaplar(Id),
                DemirbasKodu TEXT NOT NULL UNIQUE,
                AktifMi INTEGER NOT NULL DEFAULT 1 CHECK (AktifMi IN (0, 1))
            );
            CREATE TABLE IF NOT EXISTS OduncKayitlari (
                Id INTEGER PRIMARY KEY,
                KopyaId INTEGER NOT NULL REFERENCES KitapKopyalari(Id),
                UyeId INTEGER NOT NULL REFERENCES Uyeler(Id),
                VerilisTarihi TEXT NOT NULL,
                SonIadeTarihi TEXT NOT NULL CHECK (SonIadeTarihi >= VerilisTarihi),
                IadeTarihi TEXT CHECK (IadeTarihi >= VerilisTarihi)
            );
            CREATE UNIQUE INDEX IF NOT EXISTS UX_Odunc_AcikKopya
                ON OduncKayitlari(KopyaId) WHERE IadeTarihi IS NULL;
            CREATE INDEX IF NOT EXISTS IX_Odunc_UyeTarih ON OduncKayitlari(UyeId, VerilisTarihi);
            CREATE INDEX IF NOT EXISTS IX_Kopya_Kitap ON KitapKopyalari(KitapId);
            CREATE TABLE IF NOT EXISTS Rezervasyonlar (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                KitapId INTEGER NOT NULL REFERENCES Kitaplar(Id),
                UyeId INTEGER NOT NULL REFERENCES Uyeler(Id) ON DELETE CASCADE,
                Olusturma TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                UNIQUE(KitapId, UyeId)
            );
            CREATE TRIGGER IF NOT EXISTS KurtarmaKodunuTemizle AFTER UPDATE OF ParolaOzeti ON Uyeler
            BEGIN
                DELETE FROM YoneticiKurtarma WHERE UyeId = NEW.Id;
            END;
            CREATE INDEX IF NOT EXISTS IX_Rezervasyon_Kitap ON Rezervasyonlar(KitapId, Id);
            CREATE TABLE IF NOT EXISTS IslemGecmisi (
                Id INTEGER PRIMARY KEY,
                Zaman TEXT NOT NULL DEFAULT CURRENT_TIMESTAMP,
                Gorevli TEXT NOT NULL,
                Islem TEXT NOT NULL,
                Ayrinti TEXT NOT NULL
            );
            CREATE TABLE IF NOT EXISTS Ayarlar (
                Anahtar TEXT PRIMARY KEY,
                Deger INTEGER NOT NULL
            );
            CREATE TRIGGER IF NOT EXISTS RezervasyonOduncleTamamla AFTER INSERT ON OduncKayitlari
            BEGIN
                DELETE FROM Rezervasyonlar WHERE UyeId = NEW.UyeId
                    AND KitapId = (SELECT KitapId FROM KitapKopyalari WHERE Id = NEW.KopyaId);
            END;
            """;
        sorgu.ExecuteNonQuery();
        if (surum == 0)
        {
            sorgu.CommandText = """
                ALTER TABLE OduncKayitlari ADD COLUMN UzatmaSayisi INTEGER NOT NULL DEFAULT 0 CHECK (UzatmaSayisi IN (0, 1));
                PRAGMA user_version = 1;
                """;
            sorgu.ExecuteNonQuery();
        }
        if (surum < 2)
        {
            sorgu.CommandText = """
                ALTER TABLE KitapKopyalari ADD COLUMN PasifDurum TEXT CHECK (PasifDurum IN ('Pasif','Hasarlı','Kayıp'));
                ALTER TABLE KitapKopyalari ADD COLUMN PasifNeden TEXT;
                PRAGMA user_version = 2;
                """;
            sorgu.ExecuteNonQuery();
        }
        islem.Commit();
    }

    public IReadOnlyList<KatalogKitabi> KitaplariGetir()
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = """
            SELECT k.Id, k.Isbn, k.Ad, k.Yazar,
                   COUNT(kk.Id) - COUNT(o.Id) AS Rafta, COUNT(kk.Id) AS Toplam, k.Kategori, k.Yayinevi
            FROM Kitaplar k
            LEFT JOIN KitapKopyalari kk ON kk.KitapId = k.Id AND kk.AktifMi = 1
            LEFT JOIN OduncKayitlari o ON o.KopyaId = kk.Id AND o.IadeTarihi IS NULL
            GROUP BY k.Id, k.Isbn, k.Ad, k.Yazar, k.Kategori, k.Yayinevi
            ORDER BY k.Ad COLLATE NOCASE, k.Id;
            """;

        // ExecuteReader birden çok satırı okumak için kullanılır. Read her çağrıda bir sonraki satıra ilerler.
        using var sonuc = sorgu.ExecuteReader();
        var kitaplar = new List<KatalogKitabi>();
        while (sonuc.Read())
        {
            kitaplar.Add(new KatalogKitabi(
                sonuc.GetInt32(0), sonuc.IsDBNull(1) ? null : sonuc.GetString(1),
                sonuc.GetString(2), sonuc.GetString(3), sonuc.GetInt32(4), sonuc.GetInt32(5), sonuc.IsDBNull(6) ? null : sonuc.GetString(6),
                sonuc.IsDBNull(7) ? null : sonuc.GetString(7)));
        }

        return kitaplar;
    }

    public IReadOnlyList<UyeOduncKaydi> OduncleriGetir(int uyeId)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = """
            SELECT k.Ad, kk.DemirbasKodu, o.VerilisTarihi, o.SonIadeTarihi, o.IadeTarihi
            FROM OduncKayitlari o
            JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
            JOIN Kitaplar k ON k.Id = kk.KitapId
            WHERE o.UyeId = $uye
            ORDER BY o.IadeTarihi IS NOT NULL, o.VerilisTarihi DESC, o.Id DESC;
            """;
        sorgu.Parameters.AddWithValue("$uye", uyeId);

        using var sonuc = sorgu.ExecuteReader();
        var oduncler = new List<UyeOduncKaydi>();
        while (sonuc.Read())
        {
            oduncler.Add(new UyeOduncKaydi(sonuc.GetString(0), sonuc.GetString(1),
                Tarih(sonuc.GetString(2)), Tarih(sonuc.GetString(3)),
                sonuc.IsDBNull(4) ? null : Tarih(sonuc.GetString(4))));
        }

        return oduncler;
    }

    public UyeRolu UyeRolunuGetir(int uyeId) => (UyeRolu)Convert.ToInt32(Komut(
        """
        SELECT CASE WHEN EXISTS(SELECT 1 FROM GorevliHesabi WHERE UyeId = $uye) THEN 2
            ELSE COALESCE((SELECT Rol FROM UyeRolleri WHERE UyeId = $uye), 0) END;
        """, sorgu => sorgu.ExecuteScalar(), ("$uye", uyeId)));

    public bool UyeRolunuGuncelle(int yoneticiId, int uyeId, UyeRolu rol)
    {
        if (!Enum.IsDefined(rol) || yoneticiId == uyeId)
            return false;

        return IzliYaz(yoneticiId, "Rol değiştirildi", """
            SELECT AdSoyad || ' (@' || KullaniciAdi || ') → ' || $rolAdi FROM Uyeler WHERE Id = $uye;
            """,
            """
            INSERT INTO UyeRolleri (UyeId, Rol)
            SELECT Id, $rol FROM Uyeler
            WHERE Id = $uye AND NOT EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId=$uye)
              AND NOT EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $uye)
              AND (
                  EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $yonetici)
                  OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId = $yonetici AND Rol = 2)
              )
            ON CONFLICT(UyeId) DO UPDATE SET Rol = excluded.Rol WHERE Rol <> excluded.Rol;
            """, ("$uye", uyeId), ("$yonetici", yoneticiId), ("$rol", (int)rol),
            ("$rolAdi", rol == UyeRolu.Uye ? "Üye" : rol == UyeRolu.Yetkili ? "Yetkili" : "Yönetici"));
    }


    public bool IlkGorevliyiAta(int uyeId) => Yaz(
        """
        INSERT INTO GorevliHesabi (Id, UyeId) VALUES (1, $uye)
        ON CONFLICT(Id) DO NOTHING;
        """, ("$uye", uyeId));

    public bool IlkYoneticiMi(int uyeId) => Komut(
        "SELECT EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId=$uye);",
        sorgu => Convert.ToInt32(sorgu.ExecuteScalar()) == 1, ("$uye", uyeId));

    // Tür ve yayınevi isteğe bağlıdır. Boş veya yalnızca boşluk olan değer NULL olarak kaydedilir.
    public bool KitapEkle(string ad, string yazar, string? isbn, string? tur = null, string? yayinevi = null) => Yaz(
        """
        INSERT INTO Kitaplar (Ad, Yazar, Isbn, Kategori, Yayinevi) VALUES ($ad, $yazar, $isbn, $tur, $yayinevi)
        ON CONFLICT(Isbn) DO NOTHING;
        """, ("$ad", ad), ("$yazar", yazar), ("$isbn", isbn), ("$tur", BosuNullYap(tur)), ("$yayinevi", BosuNullYap(yayinevi)));

    public IReadOnlyList<KitapDuzenlemeKaydi> DuzenlenecekKitaplar() => Komut(
        "SELECT Id, Ad, Yazar, Isbn, Kategori, Yayinevi FROM Kitaplar ORDER BY Ad, Id;", sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var kitaplar = new List<KitapDuzenlemeKaydi>();
            while (sonuc.Read())
                kitaplar.Add(new KitapDuzenlemeKaydi(sonuc.GetInt32(0), sonuc.GetString(1),
                    sonuc.GetString(2), sonuc.IsDBNull(3) ? null : sonuc.GetString(3), sonuc.IsDBNull(4) ? null : sonuc.GetString(4),
                    sonuc.IsDBNull(5) ? null : sonuc.GetString(5)));
            return kitaplar;
        });

    // Tüm alanlar birlikte yazılır: yayınevi boş gönderilirse kayıttaki yayınevi silinir.
    public bool KitapGuncelle(int id, string ad, string yazar, string? isbn, string? tur, string? yayinevi) => Yaz(
        """
        UPDATE Kitaplar SET Ad = $ad, Yazar = $yazar, Isbn = $isbn, Kategori = $tur, Yayinevi = $yayinevi
        WHERE Id = $id AND NOT EXISTS (
            SELECT 1 FROM Kitaplar WHERE Isbn = $isbn AND Id <> $id
        );
        """, ("$id", id), ("$ad", ad), ("$yazar", yazar), ("$isbn", isbn), ("$tur", BosuNullYap(tur)), ("$yayinevi", BosuNullYap(yayinevi)));

    public IReadOnlyList<KopyaDurumKaydi> KopyaDurumlari(int? kitapId = null) => Komut(
        """
        SELECT kk.Id, k.Ad, kk.DemirbasKodu, kk.AktifMi,
               EXISTS(SELECT 1 FROM OduncKayitlari o WHERE o.KopyaId = kk.Id AND o.IadeTarihi IS NULL),
               kk.PasifDurum, kk.PasifNeden
        FROM KitapKopyalari kk JOIN Kitaplar k ON k.Id = kk.KitapId
        WHERE $kitap IS NULL OR kk.KitapId = $kitap
        ORDER BY kk.DemirbasKodu;
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var kopyalar = new List<KopyaDurumKaydi>();
            while (sonuc.Read())
                kopyalar.Add(new KopyaDurumKaydi(sonuc.GetInt32(0), sonuc.GetString(1),
                    sonuc.GetString(2), sonuc.GetBoolean(3), sonuc.GetBoolean(4),
                    sonuc.IsDBNull(5) ? null : sonuc.GetString(5), sonuc.IsDBNull(6) ? null : sonuc.GetString(6)));
            return kopyalar;
        }, ("$kitap", kitapId));

    public bool KopyaDurumunuDegistir(int id, bool aktif, string? pasifDurum = null, string? neden = null, int? gorevliId = null)
    {
        if (!aktif && (pasifDurum is not (null or "Pasif" or "Hasarlı" or "Kayıp") ||
            (pasifDurum is "Hasarlı" or "Kayıp" && string.IsNullOrWhiteSpace(neden)) || neden?.Length > 240))
            return false;
        return IzliYaz(gorevliId, "Kopya durumu değiştirildi", """
            SELECT DemirbasKodu || ' → ' || COALESCE(PasifDurum, 'Aktif') FROM KitapKopyalari WHERE Id=$id;
            """,
        """
        UPDATE KitapKopyalari SET AktifMi = $aktif, PasifDurum=$durum, PasifNeden=$neden
        WHERE Id = $id AND (AktifMi <> $aktif OR PasifDurum IS NOT $durum OR PasifNeden IS NOT $neden)
          AND ($aktif = 1 OR NOT EXISTS (
              SELECT 1 FROM OduncKayitlari WHERE KopyaId = $id AND IadeTarihi IS NULL
          ));
        """, ("$id", id), ("$aktif", aktif ? 1 : 0), ("$durum", aktif ? null : pasifDurum ?? "Pasif"),
        ("$neden", aktif || string.IsNullOrWhiteSpace(neden) ? null : neden.Trim()));
    }


    public bool KopyaEkle(int kitapId, string demirbas) => Yaz(
        """
        INSERT INTO KitapKopyalari (KitapId, DemirbasKodu) VALUES ($kitap, $kod)
        ON CONFLICT(DemirbasKodu) DO NOTHING;
        """, ("$kitap", kitapId), ("$kod", demirbas));

    // Limit, gecikmiş iade, raf durumu ve rezervasyon sırası aynı SQL yazımında kontrol edilir.
    // Yazım reddedilirse neden ayrı bir sorguyla bulunur. Kural kontrolü yine tek yazımda kalır.
    public OduncSonucu OduncVer(int uyeId, int kopyaId, DateOnly bugun, DateOnly sonIade, int? gorevliId = null)
    {
        var parametreler = new (string Ad, object? Deger)[]
        {
            ("$uye", uyeId), ("$kopya", kopyaId), ("$bugun", Iso(bugun)), ("$son", Iso(sonIade)),
            ("$limit", OduncAyarlariniGetir().EnFazlaAcikOdunc)
        };
        bool verildi = IzliYaz(gorevliId, "Ödünç verildi", """
            SELECT kk.DemirbasKodu || ' · ' || k.Ad || ' → ' || u.AdSoyad || ' (@' || u.KullaniciAdi || ')'
            FROM KitapKopyalari kk JOIN Kitaplar k ON k.Id = kk.KitapId JOIN Uyeler u ON u.Id = $uye WHERE kk.Id = $kopya;
            """,
            """
            INSERT INTO OduncKayitlari (UyeId, KopyaId, VerilisTarihi, SonIadeTarihi)
            SELECT $uye, kk.Id, $bugun, $son FROM KitapKopyalari kk
            WHERE kk.Id = $kopya AND kk.AktifMi = 1
                AND NOT EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId=$uye)
                AND NOT EXISTS (SELECT 1 FROM OduncKayitlari WHERE UyeId=$uye AND IadeTarihi IS NULL AND SonIadeTarihi < $bugun)
                AND (SELECT COUNT(*) FROM OduncKayitlari WHERE UyeId=$uye AND IadeTarihi IS NULL) < $limit AND
                (SELECT COUNT(*) FROM Rezervasyonlar r WHERE r.KitapId = kk.KitapId
                    AND r.Id < COALESCE((SELECT benim.Id FROM Rezervasyonlar benim
                        WHERE benim.KitapId = kk.KitapId AND benim.UyeId = $uye), 9223372036854775807))
                < (SELECT COUNT(*) FROM KitapKopyalari raf WHERE raf.KitapId = kk.KitapId AND raf.AktifMi = 1
                    AND NOT EXISTS (SELECT 1 FROM OduncKayitlari o WHERE o.KopyaId = raf.Id AND o.IadeTarihi IS NULL))
            ON CONFLICT(KopyaId) WHERE IadeTarihi IS NULL DO NOTHING;
            """, parametreler);
        if (verildi)
            return OduncSonucu.Verildi;

        // Koşullar yazımdaki sırayla denetlenir. İlk tutmayan koşul görevliye gösterilir.
        return (OduncSonucu)Convert.ToInt32(Komut("""
            SELECT CASE
                WHEN NOT EXISTS (SELECT 1 FROM Uyeler WHERE Id = $uye)
                    OR EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId = $uye) THEN 1
                WHEN NOT EXISTS (SELECT 1 FROM KitapKopyalari WHERE Id = $kopya) THEN 2
                WHEN EXISTS (SELECT 1 FROM KitapKopyalari WHERE Id = $kopya AND AktifMi = 0) THEN 3
                WHEN EXISTS (SELECT 1 FROM OduncKayitlari WHERE KopyaId = $kopya AND IadeTarihi IS NULL) THEN 4
                WHEN EXISTS (SELECT 1 FROM OduncKayitlari WHERE UyeId = $uye AND IadeTarihi IS NULL AND SonIadeTarihi < $bugun) THEN 5
                WHEN (SELECT COUNT(*) FROM OduncKayitlari WHERE UyeId = $uye AND IadeTarihi IS NULL) >= $limit THEN 6
                WHEN EXISTS (SELECT 1 FROM Rezervasyonlar r JOIN KitapKopyalari kk ON kk.KitapId = r.KitapId
                    WHERE kk.Id = $kopya AND r.UyeId <> $uye) THEN 7
                ELSE 8
            END;
            """, sorgu => sorgu.ExecuteScalar(), parametreler));
    }

    public bool IadeAl(int oduncId, DateOnly bugun, int? gorevliId = null) => IzliYaz(gorevliId, "İade alındı", """
        SELECT kk.DemirbasKodu || ' · ' || k.Ad || ' ← ' || u.AdSoyad || ' (@' || u.KullaniciAdi || ')'
        FROM OduncKayitlari o JOIN KitapKopyalari kk ON kk.Id = o.KopyaId JOIN Kitaplar k ON k.Id = kk.KitapId
        JOIN Uyeler u ON u.Id = o.UyeId WHERE o.Id = $id;
        """,
        """
        UPDATE OduncKayitlari SET IadeTarihi = $bugun
        WHERE Id = $id AND IadeTarihi IS NULL AND VerilisTarihi <= $bugun;
        """, ("$id", oduncId), ("$bugun", Iso(bugun)));

    public IReadOnlyList<GorevliSecenegi> KitapSecenekleri() => Secenekler(
        "SELECT Id, Ad || ' · ' || Yazar || COALESCE(' · ' || Isbn, '') FROM Kitaplar ORDER BY Ad, Id;");

    // Açık ödünç silmeyi engeller. İade geçmişi varsa profil kaldırılır ve ödünç ilişkisi anonim hesapla korunur.
    public UyeSilmeSonucu UyeSil(int yoneticiId, int uyeId)
    {
        if (yoneticiId == uyeId)
            return UyeSilmeSonucu.Korumali;

        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var islem = baglanti.BeginTransaction(deferred: false);
        using var sorgu = baglanti.CreateCommand();
        sorgu.Transaction = islem;
        sorgu.Parameters.AddWithValue("$yonetici", yoneticiId);
        sorgu.Parameters.AddWithValue("$uye", uyeId);
        sorgu.CommandText = """
            SELECT CASE
                WHEN NOT (
                    EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $yonetici)
                    OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId = $yonetici AND Rol = 2)
                ) THEN 1
                WHEN EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $uye) THEN 2
                WHEN NOT EXISTS (SELECT 1 FROM Uyeler WHERE Id = $uye)
                    OR EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId = $uye) THEN 3
                WHEN EXISTS (SELECT 1 FROM OduncKayitlari WHERE UyeId = $uye AND IadeTarihi IS NULL) THEN 4
                WHEN EXISTS (SELECT 1 FROM OduncKayitlari WHERE UyeId = $uye) THEN 5
                ELSE 0
            END;
            """;
        var sonuc = (UyeSilmeSonucu)Convert.ToInt32(sorgu.ExecuteScalar());
        if (sonuc is not (UyeSilmeSonucu.Silindi or UyeSilmeSonucu.Anonimlestirildi))
            return sonuc;

        sorgu.CommandText = """
            INSERT INTO SilinenUyeKayitlari (UyeId, YoneticiId, SilinmeZamani)
            VALUES ($uye, $yonetici, $zaman);
            WITH Kimlik AS (SELECT AdSoyad || ' (@' || KullaniciAdi || ')' AS Etiket FROM Uyeler WHERE Id=$uye)
            UPDATE IslemGecmisi SET
                Gorevli = CASE WHEN Gorevli = (SELECT Etiket FROM Kimlik) THEN 'Silinmiş hesap' ELSE Gorevli END,
                Ayrinti = replace(Ayrinti, (SELECT Etiket FROM Kimlik), 'Silinmiş hesap')
            WHERE Gorevli = (SELECT Etiket FROM Kimlik) OR instr(Ayrinti, (SELECT Etiket FROM Kimlik)) > 0;
            DELETE FROM Rezervasyonlar WHERE UyeId = $uye;
            DELETE FROM UyeProfilleri WHERE UyeId = $uye;
            DELETE FROM UyeRolleri WHERE UyeId = $uye;
            INSERT INTO IslemGecmisi (Gorevli, Islem, Ayrinti)
            SELECT AdSoyad || ' (@' || KullaniciAdi || ')', 'Üye hesabı kapatıldı', 'Üye No: ' || $uye
            FROM Uyeler WHERE Id = $yonetici;
            """;
        sorgu.CommandText += sonuc == UyeSilmeSonucu.Anonimlestirildi ? """
            UPDATE Uyeler SET AdSoyad='Silinmiş üye', KullaniciAdi='—',
                KullaniciAnahtari='silinmis:' || hex(randomblob(24)), Tuz=randomblob(16), ParolaOzeti=randomblob(32)
            WHERE Id=$uye;
            """ : "DELETE FROM Uyeler WHERE Id = $uye;";
        sorgu.Parameters.AddWithValue("$zaman", DateTimeOffset.UtcNow.ToString("O", CultureInfo.InvariantCulture));
        sorgu.ExecuteNonQuery();
        islem.Commit();
        return sonuc;
    }


    public UyeDetayi? UyeDetayiniGetir(int yoneticiId, int uyeId) => Komut(
        """
        SELECT u.AdSoyad, u.KullaniciAdi,
               CASE WHEN g.UyeId IS NOT NULL THEN 2 ELSE COALESCE(r.Rol, 0) END,
               p.Eposta, p.Telefon, p.DogumTarihi, p.Adres, p.KayitTarihi, p.SonGiris
        FROM Uyeler u
        LEFT JOIN GorevliHesabi g ON g.UyeId = u.Id
        LEFT JOIN UyeRolleri r ON r.UyeId = u.Id
        LEFT JOIN UyeProfilleri p ON p.UyeId = u.Id
        WHERE u.Id = $uye AND NOT EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId=u.Id) AND (
            EXISTS (SELECT 1 FROM GorevliHesabi WHERE UyeId = $yonetici)
            OR EXISTS (SELECT 1 FROM UyeRolleri WHERE UyeId = $yonetici AND Rol = 2)
        );
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            if (!sonuc.Read())
                return null;

            string? Metin(int sutun) => sonuc.IsDBNull(sutun) ? null : sonuc.GetString(sutun);
            DateTimeOffset? Zaman(int sutun) => sonuc.IsDBNull(sutun) ? null :
                DateTimeOffset.ParseExact(sonuc.GetString(sutun), "O", CultureInfo.InvariantCulture);

            return new UyeDetayi(sonuc.GetString(0), sonuc.GetString(1), (UyeRolu)sonuc.GetInt32(2),
                Metin(3), Metin(4), sonuc.IsDBNull(5) ? null : Tarih(sonuc.GetString(5)),
                Metin(6), Zaman(7), Zaman(8));
        }, ("$uye", uyeId), ("$yonetici", yoneticiId));


    public IReadOnlyList<YoneticiUyeSatiri> UyeOzetleriniGetir(DateOnly bugun) => Komut(
        """
        SELECT u.Id, u.AdSoyad, u.KullaniciAdi, COUNT(o.Id),
               COUNT(CASE WHEN o.SonIadeTarihi < $bugun THEN 1 END),
               CASE WHEN g.UyeId IS NOT NULL THEN 2 ELSE COALESCE(r.Rol, 0) END AS RolSirasi,
               g.UyeId IS NOT NULL
        FROM Uyeler u
        LEFT JOIN GorevliHesabi g ON g.UyeId = u.Id
        LEFT JOIN UyeRolleri r ON r.UyeId = u.Id
        LEFT JOIN OduncKayitlari o ON o.UyeId = u.Id AND o.IadeTarihi IS NULL
        WHERE NOT EXISTS (SELECT 1 FROM SilinenUyeKayitlari WHERE UyeId=u.Id)
        GROUP BY u.Id, u.AdSoyad, u.KullaniciAdi, g.UyeId, r.Rol
        ORDER BY RolSirasi DESC, g.UyeId IS NOT NULL DESC, u.AdSoyad, u.Id;
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var uyeler = new List<YoneticiUyeSatiri>();
            while (sonuc.Read())
                uyeler.Add(new YoneticiUyeSatiri(sonuc.GetInt32(0), sonuc.GetString(1),
                    sonuc.GetString(2), sonuc.GetInt32(3), sonuc.GetInt32(4),
                    (UyeRolu)sonuc.GetInt32(5), sonuc.GetBoolean(6)));
            return uyeler;
        }, ("$bugun", Iso(bugun)));


    public IReadOnlyList<GorevliSecenegi> UyeSecenekleri() => Secenekler(
        "SELECT Id, AdSoyad || ' · ' || KullaniciAdi FROM Uyeler WHERE Id NOT IN (SELECT UyeId FROM SilinenUyeKayitlari) ORDER BY AdSoyad, Id;");

    public IReadOnlyList<GorevliSecenegi> RaftakiKopyalar() => Secenekler(
        """
        SELECT kk.Id, kk.DemirbasKodu || ' · ' || k.Ad
        FROM KitapKopyalari kk JOIN Kitaplar k ON k.Id = kk.KitapId
        WHERE kk.AktifMi = 1 AND NOT EXISTS (
            SELECT 1 FROM OduncKayitlari o WHERE o.KopyaId = kk.Id AND o.IadeTarihi IS NULL)
        ORDER BY kk.DemirbasKodu;
        """);

    public IReadOnlyList<OduncGecmisKaydi> OduncGecmisiniGetir() => Komut(
        """
        SELECT k.Ad, kk.DemirbasKodu, o.VerilisTarihi, o.SonIadeTarihi, o.IadeTarihi,
               u.AdSoyad, u.KullaniciAdi
        FROM OduncKayitlari o
        JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
        JOIN Kitaplar k ON k.Id = kk.KitapId
        JOIN Uyeler u ON u.Id = o.UyeId
        ORDER BY o.VerilisTarihi DESC, o.Id DESC;
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var gecmis = new List<OduncGecmisKaydi>();
            while (sonuc.Read())
            {
                var odunc = new UyeOduncKaydi(sonuc.GetString(0), sonuc.GetString(1),
                    Tarih(sonuc.GetString(2)), Tarih(sonuc.GetString(3)),
                    sonuc.IsDBNull(4) ? null : Tarih(sonuc.GetString(4)));
                gecmis.Add(new OduncGecmisKaydi(sonuc.GetString(5), sonuc.GetString(6), odunc));
            }

            return gecmis;
        });


    public AylikKutuphaneRaporu AylikRaporuGetir(DateOnly ay)
    {
        var baslangic = new DateOnly(ay.Year, ay.Month, 1);
        return Komut(
            """
            SELECT
                (SELECT COUNT(*) FROM OduncKayitlari WHERE VerilisTarihi >= $bas AND VerilisTarihi < $son),
                (SELECT COUNT(*) FROM OduncKayitlari WHERE IadeTarihi >= $bas AND IadeTarihi < $son);
            SELECT k.Ad, k.Yazar, COUNT(*) AS Adet
            FROM OduncKayitlari o
            JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
            JOIN Kitaplar k ON k.Id = kk.KitapId
            WHERE o.VerilisTarihi >= $bas AND o.VerilisTarihi < $son
            GROUP BY k.Id, k.Ad, k.Yazar
            ORDER BY Adet DESC, k.Ad COLLATE NOCASE, k.Id
            LIMIT 10;
            """, sorgu =>
            {
                using var sonuc = sorgu.ExecuteReader();
                sonuc.Read();
                int verilen = sonuc.GetInt32(0);
                int iade = sonuc.GetInt32(1);
                var siralama = new List<KitapOduncSayisi>();
                if (sonuc.NextResult())
                {
                    while (sonuc.Read())
                        siralama.Add(new KitapOduncSayisi(sonuc.GetString(0), sonuc.GetString(1), sonuc.GetInt32(2)));
                }
                return new AylikKutuphaneRaporu(verilen, iade, siralama);
            }, ("$bas", Iso(baslangic)), ("$son", Iso(baslangic.AddMonths(1))));
    }


    public IReadOnlyList<OduncHareketi> SonOduncHareketleri() => Komut(
        """
        WITH Hareketler AS (
            SELECT Id, KopyaId, UyeId, VerilisTarihi AS Tarih, 0 AS IadeMi FROM OduncKayitlari
            UNION ALL
            SELECT Id, KopyaId, UyeId, IadeTarihi, 1 FROM OduncKayitlari WHERE IadeTarihi IS NOT NULL
        ),
        SonHareketler AS (
            SELECT * FROM Hareketler ORDER BY Tarih DESC, Id DESC, IadeMi DESC LIMIT 10
        )
        SELECT k.Ad, u.KullaniciAdi, h.Tarih, h.IadeMi
        FROM SonHareketler h
        JOIN KitapKopyalari kk ON kk.Id = h.KopyaId
        JOIN Kitaplar k ON k.Id = kk.KitapId
        JOIN Uyeler u ON u.Id = h.UyeId
        ORDER BY h.Tarih DESC, h.Id DESC, h.IadeMi DESC;
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var hareketler = new List<OduncHareketi>();
            while (sonuc.Read())
                hareketler.Add(new OduncHareketi(sonuc.GetString(0), sonuc.GetString(1),
                    Tarih(sonuc.GetString(2)), sonuc.GetBoolean(3)));
            return hareketler;
        });


    public IReadOnlyList<AcikOduncKaydi> AcikOduncler() => Komut(
        """
        SELECT o.Id, k.Ad, kk.DemirbasKodu, u.KullaniciAdi, o.SonIadeTarihi, u.AdSoyad
        FROM OduncKayitlari o
        JOIN KitapKopyalari kk ON kk.Id = o.KopyaId
        JOIN Kitaplar k ON k.Id = kk.KitapId
        JOIN Uyeler u ON u.Id = o.UyeId
        WHERE o.IadeTarihi IS NULL ORDER BY o.SonIadeTarihi, o.Id;
        """, sorgu =>
        {
            using var sonuc = sorgu.ExecuteReader();
            var kayitlar = new List<AcikOduncKaydi>();
            while (sonuc.Read())
                kayitlar.Add(new AcikOduncKaydi(sonuc.GetInt32(0), sonuc.GetString(1),
                    sonuc.GetString(2), sonuc.GetString(3), Tarih(sonuc.GetString(4)), sonuc.GetString(5)));
            return kayitlar;
        });

    private IReadOnlyList<GorevliSecenegi> Secenekler(string sql) => Komut(sql, sorgu =>
    {
        using var sonuc = sorgu.ExecuteReader();
        var liste = new List<GorevliSecenegi>();
        while (sonuc.Read())
            liste.Add(new GorevliSecenegi(sonuc.GetInt32(0), sonuc.GetString(1)));
        return liste;
    });

    // ExecuteNonQuery bir sonuç tablosu döndürmeden komutu çalıştırır. Burada tam bir satır etkilenmişse işlem başarılıdır.
    private bool Yaz(string sql, params (string Ad, object? Deger)[] parametreler) =>
        Komut(sql, sorgu => sorgu.ExecuteNonQuery(), parametreler) == 1;

    // Her çağrı bağlantıyı açıp kapatır. Sorgu değerleri SQL metninden ayrı parametre olarak bağlanır.
    private T Komut<T>(string sql, Func<SqliteCommand, T> calistir, params (string Ad, object? Deger)[] parametreler)
    {
        using var baglanti = new SqliteConnection(baglantiMetni);
        baglanti.Open();
        using var sorgu = baglanti.CreateCommand();
        sorgu.CommandText = sql;
        foreach (var parametre in parametreler)
            // Boş C# değerleri SQLite NULL olarak bağlanır. Kullanıcı girdisi sorgu metnine eklenmez.
            sorgu.Parameters.AddWithValue(parametre.Ad, parametre.Deger ?? DBNull.Value);
        return calistir(sorgu);
    }

    private static string? BosuNullYap(string? metin) => string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    private static string Iso(DateOnly tarih) => tarih.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);


    private static DateOnly Tarih(string deger) =>
        DateOnly.ParseExact(deger, "yyyy-MM-dd", CultureInfo.InvariantCulture);
}
