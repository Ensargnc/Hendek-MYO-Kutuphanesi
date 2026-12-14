using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

// Örnek veritabanını 100 kitap ve 100 üyeye tamamlar. Var olan kayıtlara dokunmaz, yalnızca eksik kadarını ekler.
// Tekrar çalıştırmak güvenlidir: hedefe ulaşılmışsa hiçbir şey eklenmez.
// Kullanım: dotnet run --project Kutuphane.OrnekVeri -- Kutuphane.WinForms/OrnekVeri/kutuphane.db

const int Hedef = 100;
const string UyeParolasi = "Uye12345";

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

// Kitap aktarımı görevli adına yapılır ve işlem geçmişine yazılır. Bunun için ilk yönetici kullanılır.
var uyeler = depo.UyeOzetleriniGetir(bugun);
var yonetici = uyeler.FirstOrDefault(u => u.IlkYonetici);
if (yonetici is null)
{
    Console.Error.WriteLine("Veritabanında ilk yönetici yok. Kitap aktarımı yapılamaz.");
    return 1;
}

// Kitaplar: katalogda olmayanlardan, 100'e tamamlayacak kadarı alınır. Her birine boş bir ORN-NN numarası verilir.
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

// Üyeler: uygulamanın kendi kayıt metodu kullanılır. Böylece parola özeti ve doğrulama kuralları programla birebir aynıdır.
var kullaniciAdlari = uyeler.Select(u => u.KullaniciAdi.ToUpperInvariant()).ToHashSet();
int eksikUye = Math.Max(Hedef - uyeler.Count, 0);
int eklenenUye = 0;
int sira = 25;
foreach (var (adSoyad, dogum) in Uyeler.Liste)
{
    if (eklenenUye == eksikUye)
        break;
    while (kullaniciAdlari.Contains($"DEMO.UYE{sira:00}"))
        sira++;
    string kullanici = $"demo.uye{sira:00}";
    kullaniciAdlari.Add(kullanici.ToUpperInvariant());
    var kayit = new UyeKaydi(adSoyad, kullanici, $"{kullanici}@kutuphane.example",
        $"0500000{sira:0000}", DateOnly.Parse(dogum), null);
    string? hata = hesaplar.Kaydet(kayit, UyeParolasi, UyeParolasi);
    if (hata is not null)
        Console.WriteLine($"{kullanici} eklenmedi: {hata}");
    else
        eklenenUye++;
    sira++;
}
if (eklenenUye < eksikUye)
    Console.WriteLine($"Uyarı: Üye listesi yetmedi, {eksikUye - eklenenUye} üye eksik kaldı.");

SqliteConnection.ClearAllPools();
Console.WriteLine($"Eklenen: {eklenenKitap} kitap, {eklenenKopya} kopya, {eklenenUye} üye.");
Console.WriteLine($"Toplam: {depo.KitaplariGetir().Count} kitap, {depo.UyeOzetleriniGetir(bugun).Count} üye.");
if (eklenenUye > 0)
    Console.WriteLine($"Yeni üyelerin parolası: {UyeParolasi}");
return 0;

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

// Eklenecek kurgusal üyeler: ad soyad ve doğum tarihi. Kullanıcı adı, e-posta ve telefon sırayla üretilir.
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
