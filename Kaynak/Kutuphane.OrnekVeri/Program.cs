using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

// Örnek veritabanını 100 kitap ve 100 üyeye tamamlar ve üyelerin gerçek kullanıcılar gibi görünmesini sağlar.
// 1) Eski "demo.uyeNN" hesaplarına ad.soyad biçiminde kullanıcı adı, e-posta, telefon ve doğum tarihi verir.
// 2) Eksik kadar kitap ve üye ekler. Var olan kayıtları silmez.
// 3) Seçili kitapları üyelere ödünç verir. Bu kitaplar rafta kalmadığı için ayırtılabilir.
// 4) Raporlar dolu görünsün diye son altı aya iade edilmiş ödünç geçmişi ekler (yalnızca hiç iade kaydı yoksa).
// Tekrar çalıştırmak güvenlidir: düzeltilecek veya eklenecek bir şey yoksa hiçbir şey değişmez.
// Kullanım: dotnet run --project Kutuphane.OrnekVeri -- Kutuphane.WinForms/OrnekVeri/kutuphane.db

const int Hedef = 100;
const string UyeParolasi = "Uye12345";
// .example alan adı yalnızca örnekler için ayrılmıştır. Bu adreslere giden e-posta gerçek bir kişiye ulaşmaz.
const string EpostaAlani = "hendekmyo.example";

if (args.Length != 1 || !File.Exists(args[0]))
{
    // Dosya yoksa depolar boş bir veritabanı oluştururdu. Yanlış yola yazmamak için baştan durulur.
    Console.Error.WriteLine("Var olan bir kutuphane.db dosyasının yolunu ver.");
    return 1;
}

string dosya = Path.GetFullPath(args[0]);
// havuzla: false, iş bitince bağlantıların kapanmasını ve dosyanın serbest kalmasını sağlar.
var hesaplar = new UyeHesaplari(new SqliteUyeDeposu(dosya, havuzla: false));
var depo = new SqliteKutuphaneDeposu(dosya, havuzla: false);
var bugun = DateOnly.FromDateTime(DateTime.Today);
var rastgele = new Random(2026);

// Kitap aktarımı görevli adına yapılır ve işlem geçmişine yazılır. Bunun için ilk yönetici kullanılır.
var uyeler = depo.UyeOzetleriniGetir(bugun);
var yonetici = uyeler.FirstOrDefault(u => u.IlkYonetici);
if (yonetici is null)
{
    Console.Error.WriteLine("Veritabanında ilk yönetici yok. Kitap aktarımı yapılamaz.");
    return 1;
}

// Kullanılan kullanıcı adları, uygulamadaki gibi büyük harfli anahtar olarak tutulur.
var kullaniciAdlari = new HashSet<string>(StringComparer.Ordinal);
using (var baglanti = Baglan(dosya))
using (var sorgu = baglanti.CreateCommand())
{
    sorgu.CommandText = "SELECT KullaniciAnahtari FROM Uyeler;";
    using var sonuc = sorgu.ExecuteReader();
    while (sonuc.Read())
        kullaniciAdlari.Add(sonuc.GetString(0));
}

// 1) Demo hesapları düzelt.
var duzeltilen = DemoHesaplariDuzelt(dosya, yonetici.KullaniciAdi, kullaniciAdlari, rastgele);
foreach (var kullanici in duzeltilen)
{
    // Parola özeti doğru mu? Uygulamanın kendi giriş metoduyla denenir.
    if (hesaplar.GirisYap(kullanici, UyeParolasi) is null)
    {
        Console.Error.WriteLine($"{kullanici} yeni parolayla giriş yapamadı. Veritabanını kontrol et.");
        return 1;
    }
}

// 2) Kitaplar: katalogda olmayanlardan, 100'e tamamlayacak kadarı alınır. Her birine boş bir ORN-NN numarası verilir.
var katalog = depo.KitaplariGetir();
var varOlan = katalog.Select(k => (k.Ad.ToUpperInvariant(), k.Yazar.ToUpperInvariant())).ToHashSet();
var kodlar = depo.KopyaDurumlari().Select(k => k.DemirbasKodu).ToHashSet(StringComparer.OrdinalIgnoreCase);
int numara = 1;
var aktarilacak = new List<AktarilacakKitap>();
foreach (var (ad, yazar, tur) in Kitaplar.Liste
    .Where(k => !varOlan.Contains((k.Ad.ToUpperInvariant(), k.Yazar.ToUpperInvariant())))
    .Take(Math.Max(Hedef - katalog.Count, 0)))
{
    while (kodlar.Contains($"ORN-{numara:00}"))
        numara++;
    string kod = $"ORN-{numara:00}";
    kodlar.Add(kod);
    aktarilacak.Add(new AktarilacakKitap(ad, yazar, tur, null, kod));
}
var (eklenenKitap, eklenenKopya) = aktarilacak.Count == 0 ? (0, 0) : depo.KitaplariAktar(yonetici.Id, aktarilacak);

// 3) Üyeler: uygulamanın kendi kayıt metodu kullanılır. Böylece parola özeti ve doğrulama kuralları programla birebir aynıdır.
var mevcutAdlar = uyeler.Select(u => u.AdSoyad).ToHashSet();
int eksikUye = Math.Max(Hedef - uyeler.Count, 0);
int eklenenUye = 0;
foreach (var (adSoyad, dogum) in Uyeler.Liste.Where(u => !mevcutAdlar.Contains(u.AdSoyad)))
{
    if (eklenenUye == eksikUye)
        break;
    string kullanici = KullaniciAdiUret(adSoyad, kullaniciAdlari);
    var kayit = new UyeKaydi(adSoyad, kullanici, $"{kullanici}@{EpostaAlani}",
        Telefon(rastgele), DateOnly.Parse(dogum, CultureInfo.InvariantCulture), null);
    string? hata = hesaplar.Kaydet(kayit, UyeParolasi, UyeParolasi);
    if (hata is not null)
        Console.WriteLine($"{kullanici} eklenmedi: {hata}");
    else
        eklenenUye++;
}
if (eklenenUye < eksikUye)
    Console.WriteLine($"Uyarı: Üye listesi yetmedi, {eksikUye - eklenenUye} üye eksik kaldı.");

// 4) Ödünçteki kitaplar: listedeki kitapların raftaki kopyaları üyelere ödünç verilir. Böylece Rafta 0 olur ve
// diğer üyeler bu kitapları ayırtabilir. Ödünç, uygulamanın kendi OduncVer metoduyla verilir; limit, gecikme ve
// rezervasyon kuralları aynen uygulanır ve işlem geçmişine yazılır.
// Her kitap, açık ödüncü olmayan farklı bir üyeye gider. Veriliş tarihi son 10 gün içindedir, son iade tarihi
// ödünç süresi kuralından hesaplanır. Bu yüzden ödünçler bugün gecikmiş değildir; zaman geçtikçe gecikmiş görünürler.
var oduncAyarlari = depo.OduncAyarlariniGetir();
var bosUyeler = depo.UyeOzetleriniGetir(bugun)
    .Where(u => u.Rol == UyeRolu.Uye && !u.IlkYonetici && u.AcikOdunc == 0)
    .OrderBy(_ => rastgele.Next())
    .ToList();
int verilenOdunc = 0;
foreach (var kitap in depo.KitaplariGetir().Where(k => OduncteKitaplar.Liste.Contains(k.Ad) && k.Rafta > 0))
{
    foreach (var kopya in depo.KopyaDurumlari(kitap.Id).Where(k => k.Aktif && !k.Oduncte))
    {
        if (bosUyeler.Count == 0)
        {
            Console.WriteLine("Uyarı: Ödünç verilecek boş üye kalmadı.");
            break;
        }
        var alan = bosUyeler[^1];
        bosUyeler.RemoveAt(bosUyeler.Count - 1);
        var verilis = bugun.AddDays(-rastgele.Next(1, 11));
        var sonIade = verilis.AddDays(oduncAyarlari.OduncSuresiGun);
        if (sonIade < bugun.AddDays(3))
            sonIade = bugun.AddDays(3);
        var sonuc = depo.OduncVer(alan.Id, kopya.Id, verilis, sonIade, yonetici.Id);
        if (sonuc == OduncSonucu.Verildi)
            verilenOdunc++;
        else
            Console.WriteLine($"{kopya.DemirbasKodu} ödünç verilemedi: {sonuc.Aciklama(oduncAyarlari)}");
    }
}

// 5) Geçmiş ödünçler: raporların (aylık trend, en çok okunanlar, en aktif okuyucular) dolu görünmesi için
// son altı aya iade edilmiş ödünçler eklenir. Veritabanında hiç iade edilmiş ödünç yoksa çalışır.
int gecmisOdunc = GecmisOduncleriEkle(dosya, bugun, oduncAyarlari, rastgele);

SqliteConnection.ClearAllPools();
Console.WriteLine($"Düzeltilen: {duzeltilen.Count} demo hesap.");
Console.WriteLine($"Eklenen: {eklenenKitap} kitap, {eklenenKopya} kopya, {eklenenUye} üye, {verilenOdunc} ödünç, {gecmisOdunc} geçmiş ödünç.");
Console.WriteLine($"Rafta olmayan (ayırtılabilir) kitap: {depo.KitaplariGetir().Count(k => k.Rafta == 0 && k.Toplam > 0)}");
Console.WriteLine($"Toplam: {depo.KitaplariGetir().Count} kitap, {depo.UyeOzetleriniGetir(bugun).Count} üye.");
if (duzeltilen.Count > 0 || eklenenUye > 0)
    Console.WriteLine($"Üyelerin parolası: {UyeParolasi}");
return 0;

// Her kopya için zaman çizelgesi kurulur: kopya bir üyede kalır, iade edilir, bir süre rafta bekler, sonra yine verilir.
// Böylece aynı kopya aynı anda iki kişide görünmez. Çizelge, kopyanın bugünkü açık ödüncünden (varsa) önce biter.
// Kayıtlar geçmişe ait olduğu için kurallar bugünün durumuna göre denetlenemez; bu yüzden OduncVer yerine doğrudan yazılır.
// İşlem geçmişine yazılmaz: oradaki zaman damgası yazıldığı an olurdu ve geçmiş tarihli ödünçlerle çelişirdi.
static int GecmisOduncleriEkle(string dosya, DateOnly bugun, OduncAyarlari ayarlar, Random rastgele)
{
    using var baglanti = Baglan(dosya);
    using var islem = baglanti.BeginTransaction();
    using var sorgu = baglanti.CreateCommand();
    sorgu.Transaction = islem;
    sorgu.CommandText = "SELECT COUNT(*) FROM OduncKayitlari WHERE IadeTarihi IS NOT NULL;";
    if (Convert.ToInt64(sorgu.ExecuteScalar()) > 0)
        return 0;

    // Ödünç alabilecek üyeler: ilk yönetici ve kapatılmış hesaplar hariç.
    sorgu.CommandText = """
        SELECT Id FROM Uyeler
        WHERE Id NOT IN (SELECT UyeId FROM GorevliHesabi) AND Id NOT IN (SELECT UyeId FROM SilinenUyeKayitlari)
        ORDER BY Id;
        """;
    var uyeler = new List<long>();
    using (var sonuc = sorgu.ExecuteReader())
        while (sonuc.Read())
            uyeler.Add(sonuc.GetInt64(0));

    // Ödünç eklemek, aynı üyenin aynı kitaptaki rezervasyonunu siler (RezervasyonOduncleTamamla tetikleyicisi).
    // Var olan rezervasyonlar bozulmasın diye bu üye-kitap çiftleri atlanır.
    sorgu.CommandText = "SELECT UyeId, KitapId FROM Rezervasyonlar;";
    var rezervasyonlar = new HashSet<(long, long)>();
    using (var sonuc = sorgu.ExecuteReader())
        while (sonuc.Read())
            rezervasyonlar.Add((sonuc.GetInt64(0), sonuc.GetInt64(1)));

    sorgu.CommandText = """
        SELECT kk.Id, kk.KitapId, k.Ad,
               (SELECT o.VerilisTarihi FROM OduncKayitlari o WHERE o.KopyaId = kk.Id AND o.IadeTarihi IS NULL)
        FROM KitapKopyalari kk JOIN Kitaplar k ON k.Id = kk.KitapId
        WHERE kk.AktifMi = 1 ORDER BY kk.Id;
        """;
    var kopyalar = new List<(long Id, long KitapId, string Ad, DateOnly Bitis)>();
    using (var sonuc = sorgu.ExecuteReader())
        while (sonuc.Read())
            kopyalar.Add((sonuc.GetInt64(0), sonuc.GetInt64(1), sonuc.GetString(2),
                sonuc.IsDBNull(3) ? bugun : DateOnly.ParseExact(sonuc.GetString(3), "yyyy-MM-dd", CultureInfo.InvariantCulture)));

    sorgu.CommandText = """
        INSERT INTO OduncKayitlari (KopyaId, UyeId, VerilisTarihi, SonIadeTarihi, IadeTarihi, UzatmaSayisi)
        VALUES ($kopya, $uye, $verilis, $son, $iade, $uzatma);
        """;
    string Iso(DateOnly t) => t.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    var ilkOdunc = new Dictionary<long, DateOnly>();
    var baslangic = bugun.AddMonths(-6);
    int eklenen = 0;
    foreach (var kopya in kopyalar)
    {
        // Popüler kitaplar rafta kısa bekler, diğerleri uzun. Böylece "en çok ödünç alınan" listesi anlamlı olur.
        bool populer = PopulerKitaplar.Liste.Contains(kopya.Ad) || OduncteKitaplar.Liste.Contains(kopya.Ad);
        var gun = baslangic.AddDays(rastgele.Next(0, populer ? 10 : 40));
        while (true)
        {
            var verilis = gun;
            var iade = verilis.AddDays(rastgele.Next(3, 22));
            if (iade >= kopya.Bitis)
                break;
            long uye;
            do uye = uyeler[rastgele.Next(uyeler.Count)];
            while (rezervasyonlar.Contains((uye, kopya.KitapId)));

            var sonIade = verilis.AddDays(ayarlar.OduncSuresiGun);
            int uzatma = 0;
            // Süresi aşılan ödünçlerin bir kısmı uzatılmış gibi kaydedilir, kalanı geç iade edilmiş olur.
            if (iade > sonIade && rastgele.Next(2) == 0)
            {
                sonIade = sonIade.AddDays(ayarlar.UzatmaSuresiGun);
                uzatma = 1;
            }
            sorgu.Parameters.Clear();
            sorgu.Parameters.AddWithValue("$kopya", kopya.Id);
            sorgu.Parameters.AddWithValue("$uye", uye);
            sorgu.Parameters.AddWithValue("$verilis", Iso(verilis));
            sorgu.Parameters.AddWithValue("$son", Iso(sonIade));
            sorgu.Parameters.AddWithValue("$iade", Iso(iade));
            sorgu.Parameters.AddWithValue("$uzatma", uzatma);
            sorgu.ExecuteNonQuery();
            eklenen++;
            if (!ilkOdunc.TryGetValue(uye, out var ilk) || verilis < ilk)
                ilkOdunc[uye] = verilis;
            gun = iade.AddDays(populer ? rastgele.Next(1, 6) : rastgele.Next(12, 50));
        }
    }

    // Üye, kayıt olmadan önce kitap almış görünmesin: kayıt tarihi ilk ödünçten sonraysa ilk ödünçten 1-30 gün önceye çekilir.
    sorgu.CommandText = """
        UPDATE UyeProfilleri SET KayitTarihi = $kayit
        WHERE UyeId = $uye AND (KayitTarihi IS NULL OR KayitTarihi > $kayit);
        """;
    foreach (var (uye, ilk) in ilkOdunc)
    {
        var kayit = new DateTimeOffset(ilk.AddDays(-rastgele.Next(1, 31)).ToDateTime(new TimeOnly(rastgele.Next(9, 17), rastgele.Next(60))), TimeSpan.Zero);
        sorgu.Parameters.Clear();
        sorgu.Parameters.AddWithValue("$uye", uye);
        sorgu.Parameters.AddWithValue("$kayit", kayit.ToString("O", CultureInfo.InvariantCulture));
        sorgu.ExecuteNonQuery();
    }
    islem.Commit();
    return eklenen;
}

// "demo.uyeNN" hesaplarına gerçekçi kimlik bilgisi verir ve parolalarını UyeParolasi yapar.
// Tüm değişiklikler tek işlemde yazılır: yarıda kalırsa hiçbiri kaydedilmez.
static List<string> DemoHesaplariDuzelt(string dosya, string yoneticiAdi, HashSet<string> kullaniciAdlari, Random rastgele)
{
    using var baglanti = Baglan(dosya);
    using var islem = baglanti.BeginTransaction();
    using var sorgu = baglanti.CreateCommand();
    sorgu.Transaction = islem;
    sorgu.CommandText = """
        SELECT u.Id, u.AdSoyad, u.KullaniciAdi, p.DogumTarihi FROM Uyeler u
        LEFT JOIN UyeProfilleri p ON p.UyeId = u.Id
        WHERE u.KullaniciAdi LIKE 'demo.uye%'
          AND u.Id NOT IN (SELECT UyeId FROM SilinenUyeKayitlari)
        ORDER BY u.Id;
        """;
    var demolar = new List<(long Id, string AdSoyad, string Eski, string? Dogum)>();
    using (var sonuc = sorgu.ExecuteReader())
        while (sonuc.Read())
            demolar.Add((sonuc.GetInt64(0), sonuc.GetString(1), sonuc.GetString(2), sonuc.IsDBNull(3) ? null : sonuc.GetString(3)));

    var yeniAdlar = new List<string>();
    foreach (var (id, adSoyad, eski, dogum) in demolar)
    {
        string yeni = KullaniciAdiUret(adSoyad, kullaniciAdlari);
        string eposta = $"{yeni}@{EpostaAlani}";
        // İlk demo hesapların hepsinde aynı doğum tarihi vardı. Yalnızca o yer tutucu değer değiştirilir.
        string yeniDogum = dogum is null or "2000-05-10"
            ? new DateOnly(1998, 1, 1).AddDays(rastgele.Next(365 * 9)).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
            : dogum;
        byte[] tuz = RandomNumberGenerator.GetBytes(16);

        sorgu.Parameters.Clear();
        sorgu.Parameters.AddWithValue("$id", id);
        sorgu.Parameters.AddWithValue("$kullanici", yeni);
        sorgu.Parameters.AddWithValue("$anahtar", yeni.ToUpperInvariant());
        sorgu.Parameters.AddWithValue("$tuz", tuz);
        // UyeHesaplari ile aynı ayar: PBKDF2, SHA256, 600.000 tur, 32 bayt. Sonuç aşağıda giriş yapılarak doğrulanır.
        sorgu.Parameters.AddWithValue("$ozet", Rfc2898DeriveBytes.Pbkdf2(UyeParolasi, tuz, 600_000, HashAlgorithmName.SHA256, 32));
        sorgu.Parameters.AddWithValue("$eposta", eposta);
        sorgu.Parameters.AddWithValue("$epostaAnahtari", eposta.ToUpperInvariant());
        sorgu.Parameters.AddWithValue("$telefon", Telefon(rastgele));
        sorgu.Parameters.AddWithValue("$dogum", yeniDogum);
        sorgu.Parameters.AddWithValue("$eskiEtiket", $"(@{eski})");
        sorgu.Parameters.AddWithValue("$yeniEtiket", $"(@{yeni})");
        sorgu.CommandText = """
            UPDATE Uyeler SET KullaniciAdi = $kullanici, KullaniciAnahtari = $anahtar,
                Tuz = $tuz, ParolaOzeti = $ozet, TurSayisi = 600000
            WHERE Id = $id;
            UPDATE UyeProfilleri SET Eposta = $eposta, EpostaAnahtari = $epostaAnahtari,
                Telefon = $telefon, DogumTarihi = $dogum
            WHERE UyeId = $id;
            UPDATE IslemGecmisi SET Gorevli = replace(Gorevli, $eskiEtiket, $yeniEtiket),
                Ayrinti = replace(Ayrinti, $eskiEtiket, $yeniEtiket)
            WHERE instr(Gorevli, $eskiEtiket) > 0 OR instr(Ayrinti, $eskiEtiket) > 0;
            """;
        sorgu.ExecuteNonQuery();
        yeniAdlar.Add(yeni);
    }

    // Eski işlem kayıtlarında yönetici "@demo.admin" olarak geçiyordu. Gerçek kullanıcı adıyla eşitlenir.
    // Böylece üye silinirken yapılan ad gizleme bu kayıtlarda da çalışır.
    sorgu.Parameters.Clear();
    sorgu.Parameters.AddWithValue("$yeniEtiket", $"(@{yoneticiAdi})");
    sorgu.CommandText = """
        UPDATE IslemGecmisi SET Gorevli = replace(Gorevli, '(@demo.admin)', $yeniEtiket),
            Ayrinti = replace(Ayrinti, '(@demo.admin)', $yeniEtiket)
        WHERE instr(Gorevli, '(@demo.admin)') > 0 OR instr(Ayrinti, '(@demo.admin)') > 0;
        UPDATE UyeProfilleri SET Eposta = 'kutuphane@' || $alan, EpostaAnahtari = upper('kutuphane@' || $alan)
        WHERE Eposta = 'demo.admin@kutuphane.example';
        """;
    sorgu.Parameters.AddWithValue("$alan", EpostaAlani);
    sorgu.ExecuteNonQuery();
    islem.Commit();
    return yeniAdlar;
}

// "Aylin Koru" → "aylin.koru". Türkçe harfler İngilizce karşılığına çevrilir. Aynı ad varsa sonuna sayı eklenir.
static string KullaniciAdiUret(string adSoyad, HashSet<string> kullanilan)
{
    var harfler = adSoyad.Trim().ToLower(new CultureInfo("tr-TR")).Select(c => c switch
    {
        'ç' => 'c', 'ğ' => 'g', 'ı' => 'i', 'ö' => 'o', 'ş' => 's', 'ü' => 'u', 'â' => 'a', 'î' => 'i', 'û' => 'u',
        ' ' => '.',
        _ => c
    }).Where(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9') or '.');
    string temel = new(harfler.ToArray());
    string aday = temel;
    for (int ek = 2; !kullanilan.Add(aday.ToUpperInvariant()); ek++)
        aday = temel + ek;
    return aday;
}

// Kurgusal telefon: 0500 ile başlar, kalan haneler rastgele.
static string Telefon(Random rastgele) =>
    $"0500 {rastgele.Next(100, 1000)} {rastgele.Next(10, 100)} {rastgele.Next(10, 100)}";

static SqliteConnection Baglan(string dosya)
{
    var baglanti = new SqliteConnection(new SqliteConnectionStringBuilder
        { DataSource = dosya, ForeignKeys = true, DefaultTimeout = 5, Pooling = false }.ToString());
    baglanti.Open();
    return baglanti;
}

// Ödünç verilerek rafta 0'a düşürülecek kitaplar. Adı katalogdakiyle birebir aynı olmalı.
static class OduncteKitaplar
{
    public static readonly HashSet<string> Liste =
    [
        "1984", "Dune", "Harry Potter ve Felsefe Taşı", "Simyacı", "Küçük Prens", "Suç ve Ceza",
        "Tutunamayanlar", "Sefiller", "Yüzüklerin Efendisi: Yüzük Kardeşliği", "Hobbit", "Fahrenheit 451",
        "Kürk Mantolu Madonna", "Saatleri Ayarlama Enstitüsü", "Marslı", "Temiz Kod", "Sapiens",
    ];
}

// Geçmişte sık ödünç alınmış görünecek kitaplar (ödünçteki kitaplar da popüler sayılır).
static class PopulerKitaplar
{
    public static readonly HashSet<string> Liste =
    [
        "Jane Eyre", "Momo", "Martin Eden", "Puslu Kıtalar Atlası", "Hayvan Çiftliği", "Cesur Yeni Dünya",
        "Otostopçunun Galaksi Rehberi", "Vakıf", "Şeker Portakalı", "Kuyucaklı Yusuf",
    ];
}

// Eklenecek kitaplar. Gerçek eserler, ISBN bilinçli olarak boş bırakıldı.
static class Kitaplar
{
    public static readonly (string Ad, string Yazar, string Tur)[] Liste =
    [
        ("Tutunamayanlar", "Oğuz Atay", "Türk Edebiyatı"),
        ("Tehlikeli Oyunlar", "Oğuz Atay", "Türk Edebiyatı"),
        ("İnce Memed", "Yaşar Kemal", "Türk Edebiyatı"),
        ("Saatleri Ayarlama Enstitüsü", "Ahmet Hamdi Tanpınar", "Türk Edebiyatı"),
        ("Çalıkuşu", "Reşat Nuri Güntekin", "Türk Edebiyatı"),
        ("Aşk-ı Memnu", "Halit Ziya Uşaklıgil", "Türk Edebiyatı"),
        ("Yaban", "Yakup Kadri Karaosmanoğlu", "Türk Edebiyatı"),
        ("Kiralık Konak", "Yakup Kadri Karaosmanoğlu", "Türk Edebiyatı"),
        ("Sinekli Bakkal", "Halide Edib Adıvar", "Türk Edebiyatı"),
        ("Benim Adım Kırmızı", "Orhan Pamuk", "Türk Edebiyatı"),
        ("Masumiyet Müzesi", "Orhan Pamuk", "Türk Edebiyatı"),
        ("İçimizdeki Şeytan", "Sabahattin Ali", "Türk Edebiyatı"),
        ("Bereketli Topraklar Üzerinde", "Orhan Kemal", "Türk Edebiyatı"),
        ("Araba Sevdası", "Recaizade Mahmut Ekrem", "Türk Edebiyatı"),
        ("Dokuzuncu Hariciye Koğuşu", "Peyami Safa", "Türk Edebiyatı"),
        ("Fatih-Harbiye", "Peyami Safa", "Türk Edebiyatı"),
        ("Yılanların Öcü", "Fakir Baykurt", "Türk Edebiyatı"),
        ("Küçük Ağa", "Tarık Buğra", "Türk Edebiyatı"),
        ("Anna Karenina", "Lev Tolstoy", "Klasik"),
        ("Savaş ve Barış", "Lev Tolstoy", "Klasik"),
        ("Karamazov Kardeşler", "Fyodor Dostoyevski", "Klasik"),
        ("Budala", "Fyodor Dostoyevski", "Klasik"),
        ("Sefiller", "Victor Hugo", "Klasik"),
        ("Notre-Dame'ın Kamburu", "Victor Hugo", "Klasik"),
        ("Madam Bovary", "Gustave Flaubert", "Klasik"),
        ("Gurur ve Önyargı", "Jane Austen", "Klasik"),
        ("Uğultulu Tepeler", "Emily Brontë", "Klasik"),
        ("Dönüşüm", "Franz Kafka", "Klasik"),
        ("Dava", "Franz Kafka", "Klasik"),
        ("Yabancı", "Albert Camus", "Klasik"),
        ("Veba", "Albert Camus", "Klasik"),
        ("Don Kişot", "Miguel de Cervantes", "Klasik"),
        ("Babalar ve Oğullar", "Ivan Turgenyev", "Klasik"),
        ("Monte Kristo Kontu", "Alexandre Dumas", "Klasik"),
        ("Dorian Gray'in Portresi", "Oscar Wilde", "Klasik"),
        ("Bülbülü Öldürmek", "Harper Lee", "Roman"),
        ("Fareler ve İnsanlar", "John Steinbeck", "Roman"),
        ("Gazap Üzümleri", "John Steinbeck", "Roman"),
        ("Muhteşem Gatsby", "F. Scott Fitzgerald", "Roman"),
        ("Çavdar Tarlasında Çocuklar", "J. D. Salinger", "Roman"),
        ("Körlük", "José Saramago", "Roman"),
        ("Biz", "Yevgeni Zamyatin", "Distopya"),
        ("Damızlık Kızın Öyküsü", "Margaret Atwood", "Distopya"),
        ("Vakıf", "Isaac Asimov", "Bilim Kurgu"),
        ("Otostopçunun Galaksi Rehberi", "Douglas Adams", "Bilim Kurgu"),
        ("Marslı", "Andy Weir", "Bilim Kurgu"),
        ("Androidler Elektrikli Koyun Düşler mi?", "Philip K. Dick", "Bilim Kurgu"),
        ("Dünyalar Savaşı", "H. G. Wells", "Bilim Kurgu"),
        ("Solaris", "Stanislaw Lem", "Bilim Kurgu"),
        ("Ender'in Oyunu", "Orson Scott Card", "Bilim Kurgu"),
        ("Yüzüklerin Efendisi: Yüzük Kardeşliği", "J. R. R. Tolkien", "Fantastik"),
        ("Harry Potter ve Felsefe Taşı", "J. K. Rowling", "Fantastik"),
        ("Narnia Günlükleri: Aslan, Cadı ve Dolap", "C. S. Lewis", "Fantastik"),
        ("Yerdeniz Büyücüsü", "Ursula K. Le Guin", "Fantastik"),
        ("Doğu Ekspresinde Cinayet", "Agatha Christie", "Polisiye"),
        ("Baskervillerin Köpeği", "Arthur Conan Doyle", "Polisiye"),
        ("Gülün Adı", "Umberto Eco", "Polisiye"),
        ("Kuzuların Sessizliği", "Thomas Harris", "Polisiye"),
        ("Denizler Altında Yirmi Bin Fersah", "Jules Verne", "Macera"),
        ("Seksen Günde Devri Alem", "Jules Verne", "Macera"),
        ("Robinson Crusoe", "Daniel Defoe", "Macera"),
        ("Define Adası", "Robert Louis Stevenson", "Macera"),
        ("Tom Sawyer'ın Maceraları", "Mark Twain", "Macera"),
        ("Pal Sokağı Çocukları", "Ferenc Molnár", "Çocuk ve Gençlik"),
        ("Alice Harikalar Diyarında", "Lewis Carroll", "Çocuk ve Gençlik"),
        ("Charlie'nin Çikolata Fabrikası", "Roald Dahl", "Çocuk ve Gençlik"),
        ("Drakula", "Bram Stoker", "Gotik"),
        ("Gulliver'in Gezileri", "Jonathan Swift", "Hiciv"),
        ("Zübük", "Aziz Nesin", "Hiciv"),
        ("Zamanın Kısa Tarihi", "Stephen Hawking", "Bilim ve Teknoloji"),
        ("Kozmos", "Carl Sagan", "Bilim ve Teknoloji"),
        ("Sapiens", "Yuval Noah Harari", "Bilim ve Teknoloji"),
        ("Temiz Kod", "Robert C. Martin", "Bilim ve Teknoloji"),
        ("Yapay Zeka: Modern Bir Yaklaşım", "Stuart Russell, Peter Norvig", "Bilim ve Teknoloji"),
    ];
}

// Eklenecek kurgusal üyeler: ad soyad ve doğum tarihi. Kullanıcı adı ve e-posta addan üretilir, telefon rastgeledir.
static class Uyeler
{
    public static readonly (string AdSoyad, string Dogum)[] Liste =
    [
        ("Ahmet Demirel", "2003-09-19"),
        ("Ahmet Özdemir", "2001-07-26"),
        ("Selin Yıldız", "2000-01-13"),
        ("İlker Coşkun", "2000-11-20"),
        ("Deniz Polat", "2002-04-18"),
        ("Fatma Eren", "2004-10-31"),
        ("Elif Yalçın", "2000-09-13"),
        ("Özge Aydın", "2003-11-27"),
        ("Beren Aydın", "2006-11-17"),
        ("Ahmet Taş", "2004-04-08"),
        ("Berk Şahin", "2002-05-25"),
        ("Derya Akbulut", "1999-09-15"),
        ("Ahmet Uysal", "1999-08-13"),
        ("Oğuz Çetin", "2005-06-23"),
        ("Berk Çetin", "2001-05-11"),
        ("Serkan Demirel", "2004-01-23"),
        ("Yağmur Kılıç", "1999-11-21"),
        ("İrem Eren", "2000-01-31"),
        ("Furkan Balcı", "2004-12-25"),
        ("Tolga Oral", "2001-05-16"),
        ("Fatma Yıldız", "2004-02-02"),
        ("Kerem Korkmaz", "2006-05-19"),
        ("Hilal Özdemir", "2001-08-22"),
        ("Ahmet Tekin", "2003-04-13"),
        ("Hakan Balcı", "2001-12-16"),
        ("Özge Şahin", "2006-06-27"),
        ("Emre Şahin", "2000-02-23"),
        ("İlker Güneş", "2002-11-10"),
        ("Hilal Kılıç", "2000-07-09"),
        ("Furkan Şahin", "2002-03-06"),
        ("Ayşe Akbulut", "2002-09-25"),
        ("Volkan Yıldız", "2002-01-27"),
        ("Tolga Zengin", "2006-04-13"),
        ("Volkan Özdemir", "2000-05-14"),
        ("Tolga Erdem", "1998-11-19"),
        ("Oğuz Güneş", "1999-12-07"),
        ("Serkan Yıldız", "2002-10-19"),
        ("Fatma Zengin", "2005-04-08"),
        ("Tolga Yalçın", "2006-04-16"),
        ("Hakan Yıldız", "2003-05-07"),
        ("Volkan Polat", "2001-01-23"),
        ("Tuğba Uysal", "1999-03-17"),
        ("Beren Akbulut", "2003-02-11"),
        ("Melis Güneş", "2005-10-30"),
        ("Oğuz Karaca", "2000-11-09"),
        ("Deniz Aydın", "2001-11-17"),
        ("Volkan Oral", "2003-12-13"),
        ("Derya Şahin", "1998-06-02"),
        ("Beren Özdemir", "2003-12-02"),
        ("Beren Korkmaz", "2006-12-18"),
        ("İlker Duman", "2003-05-15"),
        ("Gizem Taş", "2001-07-28"),
        ("Özge Güneş", "2002-05-24"),
        ("Özge Polat", "2000-11-10"),
        ("Emre Polat", "1998-10-19"),
        ("Elif Eren", "2006-03-20"),
        ("Oğuz Tekin", "2003-04-13"),
        ("İlker Demirel", "2003-04-04"),
        ("Hakan Oral", "2003-10-07"),
        ("Emre Balcı", "2003-06-26"),
        ("Beren Yıldız", "2000-02-12"),
        ("Cem Kılıç", "2002-04-13"),
        ("Oğuz Duman", "2003-08-06"),
        ("Kerem Güneş", "1998-05-20"),
        ("Hakan Yalçın", "1999-07-29"),
        ("Emre Özdemir", "2003-11-06"),
        ("Yağmur Taş", "2002-11-04"),
        ("Tuğba Kılıç", "2004-10-02"),
        ("Serkan Aydın", "2003-12-13"),
        ("Hakan Korkmaz", "2000-06-07"),
        ("İlker Yıldız", "1999-11-28"),
        ("Cansu Balcı", "1999-03-31"),
        ("Kübra Çetin", "1998-01-24"),
        ("Volkan Balcı", "2000-12-11"),
        ("Tolga Güneş", "2002-03-13"),
    ];
}
