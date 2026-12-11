using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace Kutuphane.Core;

// Üye hesabının doğrulama ve parola kuralları burada uygulanır. Veri yazma işini üye deposu yapar.
// public türü diğer projelere açar. sealed kalıtımı engeller. record, üye verisini taşır ve değerleri üzerinden karşılaştırır.
public sealed record Uye(int Id, string AdSoyad, string KullaniciAdi);
public sealed record UyeKaydi(string AdSoyad, string KullaniciAdi, string Eposta, string Telefon,
    DateOnly DogumTarihi, string? Adres);
public sealed record UyeProfilDegisikligi(string AdSoyad, string? Eposta, string? Telefon, DateOnly? DogumTarihi, string? Adres);
public enum UyeProfilSonucu { Guncellendi, EpostaKullaniliyor, BulunamadiVeyaYetkisiz }
public sealed record UyeDetayi(string AdSoyad, string KullaniciAdi, UyeRolu Rol, string? Eposta,
    string? Telefon, DateOnly? DogumTarihi, string? Adres, DateTimeOffset? KayitTarihi, DateTimeOffset? SonGiris);
public sealed record UyeKimlikBilgisi(Uye Uye, byte[] Tuz, byte[] ParolaOzeti, int TurSayisi);
public enum UyeKayitSonucu { Eklendi, KullaniciAdiKullaniliyor, EpostaKullaniliyor }

// interface, hesap hizmetinin depodan beklediği işlemleri tanımlar. SQLite kodu bu sözleşmenin ayrı bir uygulamasıdır.
public interface IUyeDeposu
{
    UyeKayitSonucu Ekle(UyeKaydi uye, string kullaniciAnahtari, string epostaAnahtari,
        byte[] tuz, byte[] parolaOzeti, int turSayisi, DateTimeOffset kayitTarihi);

    UyeProfilSonucu ProfiliGuncelle(int yoneticiId, int uyeId, UyeProfilDegisikligi profil, string? epostaAnahtari);
    UyeKimlikBilgisi? Bul(string kullaniciAnahtari);
    bool ParolaGuncelle(int yoneticiId, int uyeId, byte[] tuz, byte[] parolaOzeti, int turSayisi);
    void SonGirisiKaydet(int uyeId, DateTimeOffset zaman);
    bool KendiParolasiniGuncelle(int uyeId, byte[] oncekiOzet, byte[] tuz, byte[] ozet, int tur);
    bool KurtarmaKoduKaydet(int uyeId, byte[] parolaOzeti, byte[] kodOzeti);
    bool KurtarmaKodunuKullan(byte[] kodOzeti, byte[] tuz, byte[] ozet, int tur);

    // Hatalı giriş sayacı kullanıcı adı anahtarına göre tutulur. Olmayan kullanıcı adları da sayılır.
    DateTimeOffset? GirisKilitSonu(string kullaniciAnahtari);
    int HataliGirisKaydet(string kullaniciAnahtari, DateTimeOffset zaman, DateTimeOffset sifirlamaEsigi);
    void GirisKilitle(string kullaniciAnahtari, DateTimeOffset kilitSonu);
    void GirisDenemeleriniSil(string kullaniciAnahtari);
}

// Sınıf public olduğu için WinForms projeden erişebilir. sealed alt sınıf yazılmasını engeller. Parantezdeki depo, birincil kurucuyla verilir.
// Saat verilmezse sistem saati kullanılır. Testler kilit sürelerini beklemeden denemek için kendi saatini verir.
public sealed class UyeHesaplari(IUyeDeposu depo, TimeProvider? saat = null)
{
    private const int TurSayisi = 600_000;
    // Bu sayıda ardışık hatalı denemede hesap kilitlenir. Her yeni kilit bir öncekinin iki katı sürer.
    public const int KilitDenemeSayisi = 5;
    private static readonly TimeSpan IlkKilitSuresi = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan EnUzunKilitSuresi = TimeSpan.FromMinutes(15);
    // Son hatalı denemeden bu kadar süre geçtiyse sayaç baştan başlar.
    private static readonly TimeSpan SayacSifirlamaSuresi = TimeSpan.FromHours(24);
    private static readonly byte[] SahteTuz = RandomNumberGenerator.GetBytes(16);
    private readonly TimeProvider saat = saat ?? TimeProvider.System;
    private int hataliDeneme;
    private DateTimeOffset beklemeSonu;
    // Program içindeki genel bekleme, farklı kullanıcı adlarının art arda denenmesini yavaşlatır.
    public bool GirisBeklemede => saat.GetUtcNow() < beklemeSonu;
    // Son başarısız giriş hesap kilidine takıldıysa kilidin bitiş zamanı. Ekran kalan süreyi buradan gösterir.
    public DateTimeOffset? HesapKilitSonu { get; private set; }

    // Mevcut parola doğrulanır. Eski özet, arada yapılan başka bir değişikliğin üzerine yazmayı engeller.
    public string? ParolaDegistir(Uye uye, string mevcut, string parola, string onay)
    {
        if (ParolaHatasi(parola, onay) is { } hata)
            return hata;
        var kayit = depo.Bul(Anahtar(uye.KullaniciAdi));
        if (kayit is null || kayit.Uye.Id != uye.Id || !ParolaUygun(mevcut, kayit))
            return "Mevcut parola hatalı.";
        byte[] tuz = RandomNumberGenerator.GetBytes(16);
        return depo.KendiParolasiniGuncelle(uye.Id, kayit.ParolaOzeti, tuz, Ozetle(parola, tuz, TurSayisi), TurSayisi)
            ? null : "Parola güncellenemedi. Tekrar dene.";
    }

    public string? KurtarmaKoduOlustur(Uye uye, string parola)
    {
        var kayit = depo.Bul(Anahtar(uye.KullaniciAdi));
        if (kayit is null || kayit.Uye.Id != uye.Id || !ParolaUygun(parola, kayit))
            return null;
        string kod = Convert.ToHexString(RandomNumberGenerator.GetBytes(24));
        return depo.KurtarmaKoduKaydet(uye.Id, kayit.ParolaOzeti, KodOzeti(kod)) ? kod : null;
    }

    // Kurtarma kodu veritabanında özet olarak aranır. Başarılı değişiklikten sonra kod yeniden kullanılamaz.
    public string? KurtarmaKoduylaParolaBelirle(string kod, string parola, string onay)
    {
        if (ParolaHatasi(parola, onay) is { } hata)
            return hata;
        byte[] tuz = RandomNumberGenerator.GetBytes(16);
        if (!depo.KurtarmaKodunuKullan(KodOzeti(kod), tuz, Ozetle(parola, tuz, TurSayisi), TurSayisi))
            return "Kurtarma kodu geçersiz veya kullanılmış.";
        hataliDeneme = 0;
        beklemeSonu = default;
        return null;
    }

    private static byte[] KodOzeti(string kod) => SHA256.HashData(Encoding.UTF8.GetBytes(kod.Trim().ToUpperInvariant()));

    public string? Kaydet(UyeKaydi uye, string parola, string parolaOnayi)
    {
        uye = uye with
        {
            AdSoyad = uye.AdSoyad.Trim(), KullaniciAdi = uye.KullaniciAdi.Trim(),
            Eposta = uye.Eposta.Trim(), Telefon = uye.Telefon.Trim(),
            Adres = string.IsNullOrWhiteSpace(uye.Adres) ? null : uye.Adres.Trim()
        };
        if (uye.AdSoyad.Length is < 2 or > 100)
            return "Ad soyad 2–100 karakter olmalı.";
        if (uye.KullaniciAdi.Length is < 3 or > 40 || uye.KullaniciAdi.Any(char.IsWhiteSpace))
            return "Kullanıcı adı boşluksuz ve 3–40 karakter olmalı.";
        if (uye.Eposta.Length == 0 || uye.Telefon.Length == 0)
            return "E-posta ve telefon alanlarını doldur.";
        string? profilHatasi = ProfilHatasi(uye.Eposta, uye.Telefon, uye.DogumTarihi, uye.Adres);
        if (profilHatasi is not null)
            return profilHatasi;
        string? parolaHatasi = ParolaHatasi(parola, parolaOnayi);
        if (parolaHatasi is not null)
            return parolaHatasi;

        byte[] tuz = RandomNumberGenerator.GetBytes(16);
        byte[] ozet = Ozetle(parola, tuz, TurSayisi);
        return depo.Ekle(uye, Anahtar(uye.KullaniciAdi), Anahtar(uye.Eposta),
            tuz, ozet, TurSayisi, DateTimeOffset.UtcNow) switch
        {
            UyeKayitSonucu.Eklendi => null,
            UyeKayitSonucu.KullaniciAdiKullaniliyor => "Bu kullanıcı adı zaten kayıtlı.",
            _ => "Bu e-posta adresi zaten kayıtlı."
        };
    }

    public string? ProfiliGuncelle(int yoneticiId, int uyeId, UyeProfilDegisikligi degisiklik)
    {
        degisiklik = degisiklik with
        {
            AdSoyad = degisiklik.AdSoyad.Trim(),
            Eposta = BosuNullYap(degisiklik.Eposta),
            Telefon = BosuNullYap(degisiklik.Telefon),
            Adres = BosuNullYap(degisiklik.Adres)
        };
        if (degisiklik.AdSoyad.Length is < 2 or > 100)
            return "Ad soyad 2–100 karakter olmalı.";

        string? hata = ProfilHatasi(degisiklik.Eposta, degisiklik.Telefon, degisiklik.DogumTarihi, degisiklik.Adres);
        if (hata is not null)
            return hata;

        return depo.ProfiliGuncelle(yoneticiId, uyeId, degisiklik,
            degisiklik.Eposta is null ? null : Anahtar(degisiklik.Eposta)) switch
        {
            UyeProfilSonucu.Guncellendi => null,
            UyeProfilSonucu.EpostaKullaniliyor => "Bu e-posta adresi başka bir üyede kayıtlı.",
            _ => "Üye bulunamadı veya düzenleme yetkin yok."
        };
    }

    private static string? ProfilHatasi(string? eposta, string? telefon, DateOnly? dogum, string? adres)
    {
        if (eposta is not null && (eposta.Length > 254 || !MailAddress.TryCreate(eposta, out var epostaAdresi) ||
            !string.Equals(epostaAdresi.Address, eposta, StringComparison.Ordinal)))
            return "Geçerli bir e-posta adresi gir.";
        if (telefon is not null && (telefon.Length > 26 || telefon.Count(char.IsAsciiDigit) is < 7 or > 15 ||
            telefon.Any(c => !char.IsAsciiDigit(c) && c is not (' ' or '+' or '-' or '(' or ')'))))
            return "Telefon numarasını kontrol et.";
        if (dogum.HasValue && (dogum.Value.Year < 1900 || dogum.Value > DateOnly.FromDateTime(DateTime.Today)))
            return "Doğum tarihini kontrol et.";
        return adres?.Length > 300 ? "Adres en fazla 300 karakter olmalı." : null;
    }

    private static string? BosuNullYap(string? metin) =>
        string.IsNullOrWhiteSpace(metin) ? null : metin.Trim();

    public string? ParolaSifirla(int yoneticiId, int uyeId, string parola, string parolaOnayi)
    {
        string? hata = ParolaHatasi(parola, parolaOnayi);
        if (hata is not null)
            return hata;

        byte[] tuz = RandomNumberGenerator.GetBytes(16);
        byte[] ozet = Ozetle(parola, tuz, TurSayisi);
        return depo.ParolaGuncelle(yoneticiId, uyeId, tuz, ozet, TurSayisi)
            ? null : "Bu hesabın parolasını değiştirme yetkin yok veya hesap artık bulunamıyor.";
    }

    private static string? ParolaHatasi(string parola, string parolaOnayi)
    {
        if (parola.Length is < 8 or > 128 || string.IsNullOrWhiteSpace(parola))
            return "Parola 8–128 karakter olmalı.";
        return string.Equals(parola, parolaOnayi, StringComparison.Ordinal)
            ? null : "Parolalar eşleşmiyor.";
    }


    public Uye? GirisYap(string kullaniciAdi, string parola) => GirisYap(kullaniciAdi, parola, out _);

    public Uye? GirisYap(string kullaniciAdi, string parola, out bool hesapBulundu)
    {
        string anahtar = Anahtar(kullaniciAdi);
        UyeKimlikBilgisi? kayit = depo.Bul(anahtar);
        hesapBulundu = kayit is not null;
        HesapKilitSonu = null;
        if (GirisBeklemede)
            return null;

        DateTimeOffset simdi = saat.GetUtcNow();
        // Kilitli hesapta parola denetlenmez ve deneme sayılmaz. Kilit sürerken doğru parola da reddedilir.
        if (depo.GirisKilitSonu(anahtar) is { } kilitSonu && kilitSonu > simdi)
        {
            HesapKilitSonu = kilitSonu;
            return null;
        }

        if (ParolaUygun(parola, kayit))
        {
            hataliDeneme = 0;
            depo.GirisDenemeleriniSil(anahtar);
            return kayit!.Uye;
        }

        int hesapHatasi = depo.HataliGirisKaydet(anahtar, simdi, simdi - SayacSifirlamaSuresi);
        if (hesapHatasi % KilitDenemeSayisi == 0)
        {
            HesapKilitSonu = simdi + KilitSuresi(hesapHatasi / KilitDenemeSayisi);
            depo.GirisKilitle(anahtar, HesapKilitSonu.Value);
        }

        if (++hataliDeneme >= KilitDenemeSayisi)
        {
            hataliDeneme = 0;
            beklemeSonu = simdi + IlkKilitSuresi;
        }
        return null;
    }

    // 1. kilit 30 sn, 2. kilit 1 dk, 3. kilit 2 dk... en fazla 15 dk.
    private static TimeSpan KilitSuresi(int kilitSirasi)
    {
        int katsayi = 1 << Math.Min(kilitSirasi - 1, 10);
        TimeSpan sure = IlkKilitSuresi * katsayi;
        return sure < EnUzunKilitSuresi ? sure : EnUzunKilitSuresi;
    }

    // Hesap bulunmasa da parola özeti hesaplanır. Bu, hesap varlığından kaynaklanan süre farkını azaltır.
    // private yalnızca bu sınıfa erişim verir. static kullanılabilir çünkü karşılaştırma için gereken bilgiler parametrelerden ve ortak ayardan gelir.
    private static bool ParolaUygun(string parola, UyeKimlikBilgisi? kayit)
    {
        byte[] ozet = Ozetle(parola, kayit?.Tuz ?? SahteTuz, kayit?.TurSayisi ?? TurSayisi);
        return kayit is not null && CryptographicOperations.FixedTimeEquals(ozet, kayit.ParolaOzeti);
    }

    public void SonGirisiKaydet(Uye uye) => depo.SonGirisiKaydet(uye.Id, saat.GetUtcNow());

    private static string Anahtar(string kullaniciAdi) =>
        kullaniciAdi.Trim().Normalize(NormalizationForm.FormC).ToUpperInvariant();

    private static byte[] Ozetle(string parola, byte[] tuz, int turSayisi) =>
        Rfc2898DeriveBytes.Pbkdf2(parola, tuz, turSayisi, HashAlgorithmName.SHA256, 32);
}
