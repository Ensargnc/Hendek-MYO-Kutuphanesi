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

public static class OduncKurallari
{
    // Bir üyenin aynı anda tutabileceği en fazla açık ödünç sayısı.
    public const int EnFazlaAcikOdunc = 3;

    public static string Aciklama(this OduncSonucu sonuc) => sonuc switch
    {
        OduncSonucu.Verildi => "Ödünç kaydı oluşturuldu.",
        OduncSonucu.UyeBulunamadi => "Üye bulunamadı veya hesabı kapatılmış.",
        OduncSonucu.KopyaBulunamadi => "Kitap kopyası bulunamadı.",
        OduncSonucu.KopyaPasif => "Bu kopya pasif durumda (hasarlı, kayıp veya rafta değil).",
        OduncSonucu.KopyaOduncte => "Bu kopya şu anda başka bir üyede.",
        OduncSonucu.GecikmisIadeVar => "Üyenin iade tarihi geçmiş kitabı var. Önce gecikmiş kitabı iade almalısın.",
        OduncSonucu.LimitDolu => $"Üye en fazla {EnFazlaAcikOdunc} kitap tutabilir. Limit dolu.",
        OduncSonucu.RezervasyonSirasi => "Bu kitap için sırada bekleyen başka üyeler var.",
        _ => "Ödünç verilemedi."
    };
}
