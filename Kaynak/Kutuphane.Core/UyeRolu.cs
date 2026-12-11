namespace Kutuphane.Core;

// Rol değerleri SQLite ile paylaşılır. Sayılar değişirse eski kayıtların anlamı da değişir.
public enum UyeRolu
{
    Uye = 0,
    Yetkili = 1,
    Yonetici = 2
}

public enum UyeSilmeSonucu
{
    Silindi = 0,
    Yetkisiz = 1,
    Korumali = 2,
    Bulunamadi = 3,
    AcikOduncVar = 4,
    Anonimlestirildi = 5
}
