namespace Kutuphane.Core;

// Katalog, ödünç ve rapor sonuçlarının katmanlar arasında taşındığı veri modelleri.
// public sealed record, diğer katmanların kullanabildiği ve türetilemeyen bir veri modelidir. Aynı alan değerlerine sahip iki katalog kaydı değer açısından eşittir.
public sealed record KatalogKitabi(int Id, string? Isbn, string Ad, string Yazar, int Rafta, int Toplam, string? Tur = null,
    string? Yayinevi = null);

public sealed record UyeOduncKaydi(string Kitap, string DemirbasKodu, DateOnly Verilis,
    DateOnly SonIade, DateOnly? Iade)
{
    public string Durum(DateOnly bugun) => Iade.HasValue ? "İade edildi"
        : SonIade < bugun ? "Gecikmiş"
        : SonIade == bugun ? "Bugün iade"
        : "Ödünçte";
}

public sealed record GorevliSecenegi(int Id, string Metin);

public sealed record AcikOduncKaydi(int Id, string Kitap, string DemirbasKodu, string KullaniciAdi, DateOnly SonIade, string AdSoyad = "");

public sealed record KitapDuzenlemeKaydi(int Id, string Ad, string Yazar, string? Isbn, string? Tur = null, string? Yayinevi = null)
{
    public string Metin => $"{Ad} · {Yazar}" + (Isbn is null ? "" : $" · {Isbn}");
}

public sealed record KopyaDurumKaydi(int Id, string Kitap, string DemirbasKodu, bool Aktif, bool Oduncte,
    string? PasifDurum = null, string? Neden = null)
{
    public string Metin => $"{DemirbasKodu} · {Kitap} · " + (Oduncte ? "Ödünçte" : Aktif ? "Aktif" : PasifDurum ?? "Pasif");
}


public sealed record OduncGecmisKaydi(string AdSoyad, string KullaniciAdi, UyeOduncKaydi Odunc);

public sealed record YoneticiUyeSatiri(int Id, string AdSoyad, string KullaniciAdi,
    int AcikOdunc, int Geciken, UyeRolu Rol, bool IlkYonetici);

public sealed record OduncHareketi(string Kitap, string KullaniciAdi, DateOnly Tarih, bool IadeMi);

public sealed record KitapOduncSayisi(string Kitap, string Yazar, int Adet);
public sealed record AylikKutuphaneRaporu(int Verilen, int Iade, IReadOnlyList<KitapOduncSayisi> Kitaplar);

public sealed record RaporOlcumu(string Ad, int Adet);
