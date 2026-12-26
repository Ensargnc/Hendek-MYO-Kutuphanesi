# Hendek MYO Kütüphanesi

Katalog, ödünç, rezervasyon ve raporları tek yerde toplayan Windows masaüstü kütüphane otomasyonu. C#, Windows Forms ve SQLite ile yazıldı.

![Yönetim özeti, aylık raporlar, kitap kataloğu ve üye paneli](gorsel/ekranlar.gif)

*Ekranlardaki üyeler ve kayıtlar kurgusaldır.*

## Neler yapıyor?

| Bölüm | Özellikler |
|---|---|
| Katalog | Kitap ve kopya takibi, arama, Excel veya CSV'den toplu aktarım, Code 39 barkod |
| Ödünç | Kitap limiti, iade tarihi, gecikme takibi, bir kez süre uzatma |
| Rezervasyon | Rafta olmayan kitap için sıra |
| Raporlar | Aylık özet, en çok okunanlar, altı aylık grafik, CSV ve yazıcı çıktısı |

Üç yetki seviyesi var: **üye** katalogda arar ve kitap ayırtır, **yetkili** ödünç verip iade alır, **yönetici** kuralları, yetkileri ve yedekleri yönetir.

## Teknik tarafı

- **Üç katman:** ekranlar (`Kutuphane.WinForms`), kurallar (`Kutuphane.Core`), veritabanı (`Kutuphane.Data`)
- **Parolalar:** kendisi değil, tuzlu PBKDF2-SHA256 özeti saklanır
- **Hatalı giriş:** 5 hatadan sonra hesap geçici olarak kilitlenir
- **Yedekler:** AES-GCM ile parolalı ve şifreli
- **SQL sorguları:** kullanıcının yazdıkları parametre olarak bağlanır
- **Veritabanı kuralı:** aynı kopya aynı anda iki kişiye verilemez
- **Testler:** parola, giriş kilidi, ödünç kuralları, rezervasyon, yedekleme ve aktarım için otomatik testler

## Çalıştırma

Windows, Visual Studio ve .NET 10 SDK gerekir.

1. `Kaynak/Kutuphane.WinForms.slnx` dosyasını Visual Studio'da aç.
2. Başlat düğmesine bas.
3. Örnek yönetici hesabı: `admin` / `root`

Bu hesap ve veriler yalnızca deneme içindir. Gerçek kullanımda değiştirilmelidir.

Testler, `Kaynak` klasöründe: `dotnet run --project Kutuphane.Testler`

Ayrıntılı belge: [Kaynak/README.md](Kaynak/README.md)

---

Ders için hazırlanmış bir öğrenci projesidir, okulun resmî yazılımı değildir. Kod, yapay zekâ desteğiyle geliştirildi.

**Ensar Genç** | Robotik ve Yapay Zeka, SUBÜ Hendek MYO
