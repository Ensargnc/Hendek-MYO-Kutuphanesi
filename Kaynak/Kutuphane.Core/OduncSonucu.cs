namespace Kutuphane.Core;

// Ödünç isteğinin sonucu. Görevli ekranı reddin nedenini bu değerden gösterir.
public enum OduncSonucu
{
    Verildi = 0,
    UyeBulunamadi = 1,
    KopyaBulunamadi = 2,
    KopyaPasif = 3,
    KopyaOduncte = 4,
    GecikmisIadeVar = 5,
    LimitDolu = 6,
    RezervasyonSirasi = 7,
    Reddedildi = 8
}

// Yöneticinin değiştirebildiği ödünç kuralları. Değerler veritabanındaki Ayarlar tablosunda saklanır.
public sealed record OduncAyarlari(int EnFazlaAcikOdunc, int OduncSuresiGun, int UzatmaSuresiGun)
{
    // Ayar hiç kaydedilmemişse kullanılan değerler. Eski veritabanları bu değerlerle çalışmaya devam eder.
    public static readonly OduncAyarlari Varsayilan = new(3, 14, 7);

    public const int LimitEnAz = 1, LimitEnCok = 20;
    public const int OduncSuresiEnAz = 1, OduncSuresiEnCok = 120;
    public const int UzatmaSuresiEnAz = 1, UzatmaSuresiEnCok = 60;

    public string? Hata()
    {
        if (EnFazlaAcikOdunc is < LimitEnAz or > LimitEnCok)
            return $"Kitap limiti {LimitEnAz}–{LimitEnCok} arasında olmalı.";
        if (OduncSuresiGun is < OduncSuresiEnAz or > OduncSuresiEnCok)
            return $"Ödünç süresi {OduncSuresiEnAz}–{OduncSuresiEnCok} gün arasında olmalı.";
        if (UzatmaSuresiGun is < UzatmaSuresiEnAz or > UzatmaSuresiEnCok)
            return $"Uzatma süresi {UzatmaSuresiEnAz}–{UzatmaSuresiEnCok} gün arasında olmalı.";
        return null;
    }
}

public static class OduncKurallari
{
    // Ayarlar verilirse limit mesajı güncel sayıyı söyler.
    public static string Aciklama(this OduncSonucu sonuc, OduncAyarlari? ayarlar = null) => sonuc switch
    {
        OduncSonucu.Verildi => "Ödünç kaydı oluşturuldu.",
        OduncSonucu.UyeBulunamadi => "Üye bulunamadı veya hesabı kapatılmış.",
        OduncSonucu.KopyaBulunamadi => "Kitap kopyası bulunamadı.",
        OduncSonucu.KopyaPasif => "Bu kopya pasif durumda (hasarlı, kayıp veya rafta değil).",
        OduncSonucu.KopyaOduncte => "Bu kopya şu anda başka bir üyede.",
        OduncSonucu.GecikmisIadeVar => "Üyenin iade tarihi geçmiş kitabı var. Önce gecikmiş kitabı iade almalısın.",
        OduncSonucu.LimitDolu => ayarlar is null
            ? "Üyenin ödünç limiti dolu."
            : $"Üye en fazla {ayarlar.EnFazlaAcikOdunc} kitap tutabilir. Limit dolu.",
        OduncSonucu.RezervasyonSirasi => "Bu kitap için sırada bekleyen başka üyeler var.",
        _ => "Ödünç verilemedi."
    };
}
