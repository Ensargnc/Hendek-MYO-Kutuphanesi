namespace Kutuphane.Core;

// Rezervasyon sırası ve teslim durumu, veri katmanından ekranlara bu kayıtla taşınır.
public sealed record RezervasyonKaydi(int Id, string Kitap, string Uye, int Sira, bool Hazir, int KitapId);

public sealed record YonetimIslemi(DateTime Zaman, string Gorevli, string Islem, string Ayrinti);
