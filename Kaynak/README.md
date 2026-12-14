# Hendek MYO Kütüphanesi

Hendek MYO Kütüphanesi, Windows Forms ve SQLite ile hazırlanmış bir kütüphane otomasyonudur. Üye kataloğu, ödünç ve iade, rezervasyon, aylık raporlar ve yönetim işlemleri içerir.

## Çalıştırma

- Kaynak kodu geliştirmek için `Kutuphane.WinForms.slnx` çözümünü Visual Studio'da aç. Windows masaüstü geliştirme iş yükü ve .NET 10 SDK gerekir.
- Windows x64 için bağımsız çıktıyı almak için `dotnet publish Kutuphane.WinForms -c Release -r win-x64 --self-contained true` komutunu kullan.
- Uygulama açılışta veritabanını şu sırayla seçer ve bulduğu ilk yerdeki `kutuphane.db` dosyasını açar:
  1. `MILLET_KUTUPHANE_VERI_KLASORU` ortam değişkeni ayarlıysa o klasör.
  2. Programın yanında `OrnekVeri\kutuphane.db` varsa o dosya. Derleme bu dosyayı her zaman programın yanına koyduğu için normalde açılan veritabanı budur.
  3. Hiçbiri yoksa `%LOCALAPPDATA%\MilletKutuphane\kutuphane.db`.
- Program, açtığı dosyaya doğrudan yazar. Visual Studio'dan çalıştırınca bu dosya `bin\Debug\net10.0-windows\OrnekVeri\kutuphane.db`, hazır sürümde `Uygulama\OrnekVeri\kutuphane.db` olur. Kaynaktaki `Kutuphane.WinForms\OrnekVeri\kutuphane.db` daha yeniyse derleme onu `bin` klasörüne kopyalar ve programda girilen veriler silinir. Kalıcı veri için `MILLET_KUTUPHANE_VERI_KLASORU` ile ayrı bir klasör seç. Demoda kurgusal üye verileri kullan.

## Hesap ve ödünç kuralları

- İlk yönetici ataması için kurulumu yapan kişi atanacak hesabı önceden kaydeder. Aynı PowerShell oturumunda `$env:MILLET_ILK_YONETICI = 'kullaniciadi'` yazar ve uygulamayı `--gorevli-kur` ile başlatır. Uygulama belirlenen hesabın parolasını doğrular ve ilk yönetici yuvası boşsa atama yapar. Bu kısıt yerel çalıştırma ayarıdır. Ortak Windows hesabına erişebilen kişiler için işletim sistemi düzeyinde yetki sınırı sağlamaz.
- İlk yönetici, **İşlemler → Kurtarma Kodu** ekranından mevcut parolasıyla bir kod oluşturup güvenli bir yerde saklayabilir. Kod bir kez kullanılabilir. Parola veya kurtarma kodu yenilendiğinde önceki kod geçersiz olur.
- Bir kullanıcı adıyla art arda beş hatalı giriş yapılırsa o ad 30 saniye kilitlenir. Her yeni kilit bir öncekinin iki katı sürer (en fazla 15 dakika). Kilit veritabanında tutulur, program yeniden açılsa da sürer. Başarılı giriş veya parola değişikliği sayacı sıfırlar. Bir günden eski hatalı denemeler sayılmaz. Var olmayan kullanıcı adları da aynı şekilde kilitlenir.
- Ödünç kuralları yönetici tarafından **İşlemler → Ödünç Kuralları** ekranından değiştirilebilir: bir üyenin tutabileceği en fazla kitap (1–20), ödünç süresi (1–120 gün) ve süre uzatma (1–60 gün). Varsayılanlar 3 kitap, 14 gün ve 7 gündür. Değişiklik işlem geçmişine yazılır ve yalnızca sonraki işlemlere uygulanır.
- Üye varsayılan olarak en fazla üç açık ödünç tutabilir. İade tarihi geçmiş kitabı olan üyeye, o kitap iade edilene kadar yeni ödünç verilmez. Ödünç reddedilirse görevli ekranı nedenini gösterir (limit, gecikme, kopyanın durumu veya rezervasyon sırası).
- Gecikmemiş bir ödüncü, kitabın rezervasyon sırası boşsa bir kez yedi gün uzatabilir.
- Açık ödüncü olan hesap kapatılmadan önce kitaplar iade alınır. İade geçmişi bulunan hesap kapatıldığında kişisel profil kaldırılır ve ödünç geçmişi anonim kalır. Daha önce alınan yedekler o tarihteki bilgileri içerebilir.

## Veritabanı

- **İşlemler → Toplu Kitap Aktar** doğrudan Excel (`.xlsx`) ve UTF-8 CSV dosyalarını açar. Excel'in ilk sayfasında veya CSV'de sütun sırası `AD;YAZAR;TUR;ISBN;KITAPNO` olmalıdır. Sona isteğe bağlı `YAYINEVI` sütunu eklenebilir; eski beş sütunlu dosyalar aynen okunur. Ad ve yazar zorunludur. Kitap numarası verilirse fiziksel kopya da eklenir. Kayıt öncesinde önizleme gösterilir. Excel'deki formülleri değer olarak yapıştır ve başında sıfır olan kodları metin biçiminde gir.
- **Raporlar** ekranı tür dağılımı, aktif okuyucular ve altı aylık ödünç grafiği gösterir. Aylık özet CSV olarak kaydedilebilir veya Windows yazıcıları üzerinden yazdırılabilir. PDF için yazıcı listesinden **Microsoft Print to PDF** seçilebilir.
- Kitap eklerken ve düzenlerken yayınevi isteğe bağlı olarak girilebilir. Yayınevi katalogda ayrı sütunda görünür ve aramada kullanılır. Örnek verideki kitapların yayınevi boştur, çünkü hangi baskı olduğu bilinmiyor.
- **Kitap Detayı → Pasife Al** ekranı hasarlı ve kayıp kopyalar için açıklama alır. Kopya eklerken kitap numarası boş bırakılırsa otomatik üretilir.
- Yönetici girişinde günün yedeği henüz yoksa yedek parolası istenir. Parola onaylanırsa veritabanının yanındaki `OtomatikYedekler` klasörüne parolalı `.mkbak` dosyası yazılır. Pencere kapatılırsa o girişte günlük yedek atlanır. Elle alınan yedekler için **İşlemler → Yedek Al** kullanılabilir.

`PRAGMA user_version` ile izlenen ilk geçiş, var olan ödünç kayıtlarına uzatma sayacı ekler. SQLite bağlantıları yabancı anahtar denetimi ve beş saniyelik bekleme süresiyle açılır. Üye deposu WAL modunu etkinleştirir. Geri yüklemede dosya doğrulanır ve geçişler önce geçici kopyada çalıştırılır.

```mermaid
erDiagram
    UYELER ||--o| UYE_PROFILLERI : profil
    UYELER ||--o| UYE_ROLLERI : rol
    UYELER ||--o| GOREVLI_HESABI : ilk_yonetici
    UYELER ||--o| YONETICI_KURTARMA : kod
    KITAPLAR ||--o{ KITAP_KOPYALARI : kopya
    UYELER ||--o{ ODUNC_KAYITLARI : alir
    KITAP_KOPYALARI ||--o{ ODUNC_KAYITLARI : verilir
    UYELER ||--o{ REZERVASYONLAR : ayirtir
    KITAPLAR ||--o{ REZERVASYONLAR : sirasi
```

- Açık ödünçler için koşullu benzersiz kopya indeksi, aynı kopyanın iki kişiye verilmesini engeller.
- Üye ve veriliş tarihi indeksi, üyenin ödünç kayıtlarını bulur.
- Kitap ve rezervasyon kimliği indeksi, kitabın bekleme sırasını destekler.

## Örnek veri

`Kutuphane.WinForms/OrnekVeri/kutuphane.db` 100 kitap ve 100 kurgusal üye içerir. Bu veriyi tamamlayan araç:

`dotnet run --project Kutuphane.OrnekVeri -- Kutuphane.WinForms/OrnekVeri/kutuphane.db`

Araç var olan kayıtları silmez, yalnızca 100'e tamamlayacak kadar kitap ve üye ekler. Kitaplar toplu aktarım yoluyla eklenir ve işlem geçmişine yazılır. Üyeler uygulamanın kayıt metoduyla eklenir.

- Kullanıcı adları ad soyaddan üretilir (`Aylin Koru` → `aylin.koru`). Aynı ad varsa sonuna sayı eklenir.
- E-postalar `@hendekmyo.example` alan adını kullanır. `.example` yalnızca örnekler için ayrılmıştır, bu adreslere giden e-posta gerçek bir kişiye ulaşmaz. Telefonlar `0500` ile başlayan kurgusal numaralardır.
- Eski sürümlerden kalan `demo.uyeNN` hesapları aynı biçime çevrilir. İşlem geçmişindeki adlar da güncellenir.
- Tüm örnek üyelerin parolası `Uye12345` olur.
- Seçili 16 kitap (1984, Dune, Hobbit gibi) farklı üyelere ödünç verilir. Kitabın tek kopyası ödünçte olduğu için rafta 0 görünür ve diğer üyeler **Kitabı Ayırt** ile sıraya girebilir. Ödünçler son 10 gün içinde verilmiş görünür ve ödünç süresi kuralına göre iade tarihi alır. Gerçek tarih ilerledikçe gecikmiş görünmeye başlarlar.

Düzeltilecek veya eklenecek bir şey yoksa tekrar çalıştırmak hiçbir şeyi değiştirmez.

## Test

`dotnet run --project Kutuphane.Testler`

Test veritabanı geçici bir klasörde oluşturulur. Testler parola değişikliğini, kurtarma kodunun tek kullanımlık olmasını, giriş sınırını, ödünç ve süre uzatma kurallarını, eski yedeğin geçişini ve anonimleştirmeyi kontrol eder.
