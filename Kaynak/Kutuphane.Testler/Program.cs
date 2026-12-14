using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

// Regresyon testleri geçici bir SQLite dosyası kullanır. Kullanıcının veritabanına bağlanmaz.
string klasor = Path.Combine(Path.GetTempPath(), "HendekMyoKutuphaneTest", Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(klasor);
try
{
    int[] barkod = KitapBarkodu.Code39("K-026") ?? throw new InvalidOperationException("Geçerli barkod üretilmedi.");
    Dogrula(barkod.Length == 69 && barkod.Sum() == 111 &&
        barkod.Take(9).SequenceEqual(new[] { 1, 3, 1, 1, 3, 1, 3, 1, 1 }),
        "Code 39 başlangıç deseni ve barkod genişliği");
    Dogrula(KitapBarkodu.Code39("K*026") is null && KitapBarkodu.Code39("Ç-026") is null,
        "Desteklenmeyen kodlar reddedilir");
    string dosya = Path.Combine(klasor, "test.db");
    string yedek = Path.Combine(klasor, "yedek.db");
    var hesaplar = new UyeHesaplari(new SqliteUyeDeposu(dosya, havuzla: false));
    var depo = new SqliteKutuphaneDeposu(dosya, havuzla: false);
    const string ilkParola = "OrnekTest2026";
    const string yeniParola = "BaskaTest2026";
    var bugun = new DateOnly(2026, 12, 6);

    Uye UyeEkle(string ad)
    {
        var kayit = new UyeKaydi("Test " + ad, ad, ad + "@example.test", "05000000000", new DateOnly(2000, 1, 1), null);
        Dogrula(hesaplar.Kaydet(kayit, ilkParola, ilkParola) is null, "Test üyesi kaydedildi");
        return hesaplar.GirisYap(ad, ilkParola) ?? throw new InvalidOperationException("Test hesabı açılmadı.");
    }

    var admin = UyeEkle("kurucu");
    var uye = UyeEkle("okuyucu");
    var ikinci = UyeEkle("siradaki");
    Dogrula(depo.IlkGorevliyiAta(admin.Id), "İlk yönetici");
    Dogrula(hesaplar.KurtarmaKoduOlustur(uye, ilkParola) is null, "Üye yönetici kodu oluşturamaz");
    Dogrula(hesaplar.ParolaDegistir(uye, ilkParola, yeniParola, yeniParola) is null, "Kendi parolasını değiştirir");
    Dogrula(hesaplar.GirisYap(uye.KullaniciAdi, ilkParola) is null, "Eski parola geçersiz");
    Dogrula(hesaplar.GirisYap(uye.KullaniciAdi, yeniParola)?.Id == uye.Id, "Yeni parola geçerli");
    string kod = hesaplar.KurtarmaKoduOlustur(admin, ilkParola) ?? throw new InvalidOperationException("Kurtarma kodu yok.");
    Dogrula(hesaplar.KurtarmaKoduylaParolaBelirle(kod, yeniParola, yeniParola) is null, "Yönetici parolası kurtarılır");
    Dogrula(hesaplar.KurtarmaKoduylaParolaBelirle(kod, ilkParola, ilkParola) is not null, "Kod tek kullanımlık");
    for (int i = 0; i < 5; i++)
        Dogrula(hesaplar.GirisYap("bulunmayan", ilkParola) is null, "Hatalı giriş reddedilir");
    Dogrula(hesaplar.GirisBeklemede && hesaplar.GirisYap(admin.KullaniciAdi, yeniParola) is null, "Giriş sınırı uygulanır");

    for (int i = 1; i <= 4; i++)
    {
        Dogrula(depo.KitapEkle($"Kitap {i}", "Test Yazar", null), "Kitap eklendi");
        int kitap = depo.KitaplariGetir().Single(k => k.Ad == $"Kitap {i}").Id;
        Dogrula(depo.KopyaEkle(kitap, $"K-{i}"), "Kopya eklendi");
    }
    var kopyalar = depo.RaftakiKopyalar();
    for (int i = 0; i < 3; i++)
        Dogrula(depo.OduncVer(uye.Id, kopyalar[i].Id, bugun, bugun.AddDays(14), admin.Id) == OduncSonucu.Verildi, "Ödünç kaydı");
    Dogrula(depo.OduncVer(uye.Id, kopyalar[3].Id, bugun, bugun.AddDays(14), admin.Id) == OduncSonucu.LimitDolu,
        "Dördüncü kitap limit nedeniyle reddedilir");
    Dogrula(depo.OduncVer(ikinci.Id, kopyalar[0].Id, bugun, bugun.AddDays(14), admin.Id) == OduncSonucu.KopyaOduncte,
        "Başka üyedeki kopya nedeniyle reddedilir");
    Dogrula(depo.OduncVer(ikinci.Id, 999_999, bugun, bugun.AddDays(14), admin.Id) == OduncSonucu.KopyaBulunamadi,
        "Olmayan kopya bildirilir");
    var ilkKitap = depo.KitaplariGetir().Single(k => k.Ad == "Kitap 1");
    Dogrula(depo.KitapAyirt(ikinci.Id, ilkKitap.Id), "Rezervasyon oluşturuldu");
    Dogrula(!depo.OduncSuresiniUzat(uye.Id, "K-1", bugun), "Bekleyen sıra uzatmayı engeller");
    Dogrula(depo.OduncSuresiniUzat(uye.Id, "K-2", bugun), "Süre uzatılır");
    Dogrula(!depo.OduncSuresiniUzat(uye.Id, "K-2", bugun), "İkinci uzatma reddedilir");
    Dogrula(depo.UyeSil(admin.Id, uye.Id) == UyeSilmeSonucu.AcikOduncVar, "Açık ödünç varken silinmez");
    foreach (var odunc in depo.AcikOduncler())
        Dogrula(depo.IadeAl(odunc.Id, bugun, admin.Id), "İade alındı");
    depo.YedekAl(admin.Id, yedek);
    using (var eski = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = yedek, Pooling = false }.ToString()))
    {
        eski.Open();
        using var komut = eski.CreateCommand();
        komut.CommandText = """
            ALTER TABLE OduncKayitlari DROP COLUMN UzatmaSayisi;
            ALTER TABLE KitapKopyalari DROP COLUMN PasifDurum;
            ALTER TABLE KitapKopyalari DROP COLUMN PasifNeden;
            PRAGMA user_version=0;
            """;
        komut.ExecuteNonQuery();
    }
    depo.YedegiGeriYukle(admin.Id, yedek);
    Dogrula(depo.UyeSil(admin.Id, uye.Id) == UyeSilmeSonucu.Anonimlestirildi, "Geçmişi olan hesap anonimleştirilir");
    Dogrula(depo.UyeOzetleriniGetir(bugun).All(u => u.Id != uye.Id), "Anonim hesap üye seçiminden çıkarılır");
    Dogrula(depo.OduncGecmisiniGetir().Count == 3, "Ödünç geçmişi korunur");
    Dogrula(depo.IslemGecmisiniGetir(admin.Id).All(i => !i.Ayrinti.Contains(uye.KullaniciAdi)), "İşlem geçmişinde eski ad görünmez");
    string aktarim = Path.Combine(klasor, "kitaplar.csv");
    File.WriteAllText(aktarim, "AD;YAZAR;TUR;ISBN;KITAPNO\n\"Bir; Kitap\";Örnek Yazar;Roman;9780141036144;CSV-1\n");
    var kitaplar = KatalogAktarimi.CsvOku(aktarim);
    string excel = Path.Combine(klasor, "kitaplar.xlsx");
    using (var zip = System.IO.Compression.ZipFile.Open(excel, System.IO.Compression.ZipArchiveMode.Create))
    {
        void Parca(string ad, string xml)
        {
            using var yazar = new StreamWriter(zip.CreateEntry(ad).Open());
            yazar.Write(xml);
        }
        Parca("xl/workbook.xml", """<workbook xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships"><sheets><sheet r:id="rId1"/></sheets></workbook>""");
        Parca("xl/_rels/workbook.xml.rels", """<Relationships><Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet2.xml"/></Relationships>""");
        Parca("xl/sharedStrings.xml", """<sst><si><r><t>Örnek </t></r><r><t>Kitap</t></r></si></sst>""");
        Parca("xl/worksheets/sheet2.xml", """
            <worksheet><sheetData>
            <row r="1">
              <c r="A1" t="inlineStr"><is><t>AD</t></is></c><c r="B1" t="inlineStr"><is><t>YAZAR</t></is></c>
              <c r="C1" t="inlineStr"><is><t>TUR</t></is></c><c r="D1" t="inlineStr"><is><t>ISBN</t></is></c>
              <c r="E1" t="inlineStr"><is><t>KITAPNO</t></is></c>
            </row>
            <row r="2"><c r="A2" t="s"><v>0</v></c><c r="B2" t="inlineStr"><is><t>Yazar</t></is></c><c r="D2"><v>9780141036144</v></c></row>
            <row r="3"><c r="A3" t="inlineStr"><is><t>Yazarı eksik</t></is></c></row>
            </sheetData></worksheet>
            """);
    }
    var onizleme = KatalogAktarimi.ExcelOku(excel);
    Dogrula(onizleme.Kitaplar.Single().Ad == "Örnek Kitap" && onizleme.Kitaplar.Single().Isbn == "9780141036144" &&
        onizleme.Hatalar.Single().Contains("Satır 3"), "Excel sayfası, boş hücreler ve hatalı satır önizlemesi");
    string prova = Path.Combine(klasor, "okul-provasi.xlsx");
    File.Copy(excel, prova);
    using (var zip = System.IO.Compression.ZipFile.Open(prova, System.IO.Compression.ZipArchiveMode.Update))
    {
        var sayfa = zip.GetEntry("xl/worksheets/sheet2.xml")!;
        System.Xml.Linq.XDocument xml;
        using (var akim = sayfa.Open())
            xml = System.Xml.Linq.XDocument.Load(akim);
        xml.Descendants("row").Single(r => (string?)r.Attribute("r") == "3").Remove();
        xml.Descendants("c").Single(c => (string?)c.Attribute("r") == "D2").Remove();
        xml.Descendants("row").Single(r => (string?)r.Attribute("r") == "2").Add(
            new System.Xml.Linq.XElement("c", new System.Xml.Linq.XAttribute("r", "E2"),
                new System.Xml.Linq.XAttribute("t", "inlineStr"),
                new System.Xml.Linq.XElement("is", new System.Xml.Linq.XElement("t", "PROVA-1"))));
        sayfa.Delete();
        using var hedef = zip.CreateEntry("xl/worksheets/sheet2.xml").Open();
        xml.Save(hedef);
    }
    var provaVerisi = KatalogAktarimi.ExcelOku(prova);
    Dogrula(provaVerisi.Hatalar.Count == 0 && depo.KitaplariAktar(admin.Id, provaVerisi.Kitaplar) == (1, 1),
        "Okul provası: Excel kitabı ve kopyası eklenir");
    var provaKitabi = depo.KitaplariGetir().Single(k => k.Ad == "Örnek Kitap");
    var provaKopyasi = depo.KopyaDurumlari(provaKitabi.Id).Single();
    Dogrula(KitapBarkodu.Code39(provaKopyasi.DemirbasKodu) is not null, "Okul provası: Kitap No barkoda çevrilir");
    Dogrula(depo.OduncVer(admin.Id, provaKopyasi.Id, bugun, bugun.AddDays(7), admin.Id) == OduncSonucu.Verildi &&
        depo.KitapAyirt(ikinci.Id, provaKitabi.Id), "Okul provası: Ödünç verilir ve üye sıraya girer");
    var provaOduncu = depo.AcikOduncler().Single(o => o.DemirbasKodu == "PROVA-1");
    Dogrula(depo.IadeAl(provaOduncu.Id, bugun, admin.Id) &&
        depo.RezervasyonlariGetir(ikinci.Id).Any(r => r.KitapId == provaKitabi.Id && r.Hazir),
        "Okul provası: İade rezervasyonu hazır yapar");
    Dogrula(depo.OduncVer(ikinci.Id, provaKopyasi.Id, bugun, bugun.AddDays(7), admin.Id) == OduncSonucu.Verildi &&
        depo.RezervasyonlariGetir(ikinci.Id).All(r => r.KitapId != provaKitabi.Id),
        "Okul provası: Teslimde rezervasyon tamamlanır");
    Dogrula(kitaplar.Single().Ad == "Bir; Kitap", "Tırnaklı CSV okunur");
    Dogrula(depo.KitaplariAktar(admin.Id, kitaplar) == (1, 1), "CSV kitap ve kopyayı ekler");
    Dogrula(depo.KitaplariAktar(admin.Id, kitaplar) == (0, 0), "CSV yeniden yüklenince kopyalanmaz");
    try
    {
        depo.KitaplariAktar(admin.Id, [new("Yarım Kalmamalı", "Örnek", null, null, "CSV-2"),
            new("Çakışan", "Örnek", null, null, "CSV-1")]);
        throw new InvalidOperationException("Çakışan CSV kabul edildi.");
    }
    catch (InvalidDataException)
    {
        Dogrula(depo.KitaplariGetir().All(k => k.Ad != "Yarım Kalmamalı"), "CSV çakışmasında tüm işlem geri alınır");
    }
    Dogrula(KatalogAktarimi.IsbnNormalizeEt("978-0-14-103614-4") == "9780141036144" &&
        KatalogAktarimi.IsbnNormalizeEt("9780141036145") is null, "ISBN sağlama toplamı");

    // Yayınevi: elle ekleme, düzenleme, CSV ve Excel aktarımı.
    Dogrula(depo.KitapEkle("Yayınevli Kitap", "Örnek Yazar", null, null, " Can Yayınları "), "Yayınevi ile kitap eklenir");
    var yayinevli = depo.KitaplariGetir().Single(k => k.Ad == "Yayınevli Kitap");
    Dogrula(yayinevli.Yayinevi == "Can Yayınları" &&
        depo.DuzenlenecekKitaplar().Single(k => k.Id == yayinevli.Id).Yayinevi == "Can Yayınları",
        "Yayınevi katalogda ve düzenleme listesinde görünür");
    Dogrula(depo.KitapGuncelle(yayinevli.Id, "Yayınevli Kitap", "Örnek Yazar", null, null, "YKY") &&
        depo.KitaplariGetir().Single(k => k.Id == yayinevli.Id).Yayinevi == "YKY", "Yayınevi güncellenir");
    Dogrula(depo.KitapGuncelle(yayinevli.Id, "Yayınevli Kitap", "Örnek Yazar", null, null, "  ") &&
        depo.KitaplariGetir().Single(k => k.Id == yayinevli.Id).Yayinevi is null, "Boş yayınevi temizlenir");
    string yayineviCsv = Path.Combine(klasor, "yayinevi.csv");
    File.WriteAllText(yayineviCsv, "AD;YAZAR;TUR;ISBN;KITAPNO;YAYINEVI\nCSV Yayınevli;Örnek Yazar;;;CSV-Y1;İletişim\nCSV Yayınevsiz;Örnek Yazar;;;;\n");
    var yayineviSatirlari = KatalogAktarimi.CsvOku(yayineviCsv);
    Dogrula(yayineviSatirlari[0].Yayinevi == "İletişim" && yayineviSatirlari[1].Yayinevi is null,
        "CSV isteğe bağlı YAYINEVI sütununu okur");
    Dogrula(depo.KitaplariAktar(admin.Id, yayineviSatirlari) == (2, 1) &&
        depo.KitaplariGetir().Single(k => k.Ad == "CSV Yayınevli").Yayinevi == "İletişim", "Aktarım yayınevini kaydeder");
    File.WriteAllText(yayineviCsv, "AD;YAZAR;TUR;ISBN;KITAPNO;YAYINEVI\nEksik;Yazar;;;\n");
    try
    {
        KatalogAktarimi.CsvOku(yayineviCsv);
        throw new InvalidOperationException("Eksik sütunlu CSV kabul edildi.");
    }
    catch (InvalidDataException) { Dogrula(true, "Başlıkla uyuşmayan sütun sayısı reddedilir"); }
    string yayineviExcel = Path.Combine(klasor, "yayinevi.xlsx");
    File.Copy(excel, yayineviExcel);
    using (var zip = System.IO.Compression.ZipFile.Open(yayineviExcel, System.IO.Compression.ZipArchiveMode.Update))
    {
        var sayfa = zip.GetEntry("xl/worksheets/sheet2.xml")!;
        System.Xml.Linq.XDocument xml;
        using (var akim = sayfa.Open())
            xml = System.Xml.Linq.XDocument.Load(akim);
        System.Xml.Linq.XElement Hucre(string adres, string metin) => new("c", new System.Xml.Linq.XAttribute("r", adres),
            new System.Xml.Linq.XAttribute("t", "inlineStr"), new System.Xml.Linq.XElement("is", new System.Xml.Linq.XElement("t", metin)));
        xml.Descendants("row").Single(r => (string?)r.Attribute("r") == "1").Add(Hucre("F1", "YAYINEVI"));
        xml.Descendants("row").Single(r => (string?)r.Attribute("r") == "2").Add(Hucre("F2", "Can Yayınları"));
        sayfa.Delete();
        using var hedef = zip.CreateEntry("xl/worksheets/sheet2.xml").Open();
        xml.Save(hedef);
    }
    Dogrula(KatalogAktarimi.ExcelOku(yayineviExcel).Kitaplar.Single().Yayinevi == "Can Yayınları" &&
        onizleme.Kitaplar.Single().Yayinevi is null, "Excel isteğe bağlı YAYINEVI sütununu okur");
    string raporYolu = Path.Combine(klasor, "rapor.csv");
    KatalogAktarimi.RaporuCsvYaz(raporYolu, bugun, new(1, 0, [new("=1+1", "Örnek", 1)]));
    Dogrula(File.ReadAllText(raporYolu).Contains("'=1+1"), "Excel formülü metin olarak dışa aktarılır");
    string excelRapor = Path.Combine(klasor, "rapor.xlsx");
    KatalogAktarimi.RaporuExcelYaz(excelRapor, bugun, new(2, 1, [new("=1+1", "Yaşar Kemal", 2)]));
    using (var zip = System.IO.Compression.ZipFile.OpenRead(excelRapor))
    {
        using var akim = zip.GetEntry("xl/worksheets/sheet1.xml")!.Open();
        var xml = System.Xml.Linq.XDocument.Load(akim);
        var ns = xml.Root!.Name.Namespace;
        var hucreler = xml.Descendants(ns + "row").Last().Elements(ns + "c").ToArray();
        Dogrula(zip.GetEntry("[Content_Types].xml") is not null &&
            (string?)hucreler[0].Attribute("t") == "inlineStr" && hucreler[0].Value == "=1+1" &&
            hucreler[1].Value == "Yaşar Kemal" && (int?)hucreler[2].Element(ns + "v") == 2,
            "XLSX raporu, Türkçe metin ve sayısal hücreler");
    }
    const string yedekParolasi = "Ornek-Yedek-Parolasi";
    Dogrula(depo.GunlukYedegiAl(admin.Id, bugun, yedekParolasi) &&
        depo.GunlukYedekVar(bugun) && !depo.GunlukYedegiAl(admin.Id, bugun, yedekParolasi), "Günde bir parolalı yedek");
    string gunluk = Directory.GetFiles(Path.Combine(klasor, "OtomatikYedekler"), "*.mkbak").Single();
    Dogrula(File.ReadAllBytes(gunluk).AsSpan().StartsWith("MILLET-DB-1"u8), "Günlük yedek şifreli biçimde saklanır");
    string parolali = Path.Combine(klasor, "parolali.mkbak");
    depo.ParolaliYedekAl(admin.Id, parolali, "Ornek-Yedek-Parolasi");
    Dogrula(!File.ReadAllBytes(parolali).AsSpan().StartsWith("SQLite format 3"u8), "Parolalı yedek açık SQLite dosyası değil");
    Dogrula(depo.KitapEkle("Yedekten sonra", "Örnek", null), "Yedekten sonra değişiklik");
    try
    {
        depo.ParolaliYedegiGeriYukle(admin.Id, parolali, "Hatali-Parola");
        throw new InvalidOperationException("Yanlış yedek parolası kabul edildi.");
    }
    catch (InvalidDataException)
    {
        Dogrula(depo.KitaplariGetir().Any(k => k.Ad == "Yedekten sonra"), "Yanlış parola veritabanını değiştirmez");
    }
    depo.ParolaliYedegiGeriYukle(admin.Id, parolali, "Ornek-Yedek-Parolasi");
    Dogrula(depo.KitaplariGetir().All(k => k.Ad != "Yedekten sonra"), "Parolalı yedek geri yüklenir");
    var testKopya = depo.KopyaDurumlari().Single(k => k.DemirbasKodu == "CSV-1");
    Dogrula(!depo.KopyaDurumunuDegistir(testKopya.Id, false, "Hasarlı"), "Hasarlı kopyanın açıklaması gerekli");
    Dogrula(depo.KopyaDurumunuDegistir(testKopya.Id, false, "Hasarlı", "Kapak yırtık", admin.Id), "Hasarlı kopya kaydedilir");
    Dogrula(hesaplar.ParolaSifirla(admin.Id, ikinci.Id, yeniParola, yeniParola) is null, "Yönetici üye parolasını sıfırlar");
    var denetim = depo.IslemGecmisiniGetir(admin.Id);
    Dogrula(denetim.Any(i => i.Islem == "Üye hesabı kapatıldı") &&
        denetim.Any(i => i.Islem == "Kopya durumu değiştirildi" && i.Ayrinti.Contains("Hasarlı")) &&
        denetim.Any(i => i.Islem == "Parola sıfırlandı" && !i.Ayrinti.Contains(yeniParola)), "Yeni denetim kayıtları");
    Dogrula(!depo.RaftakiKopyalar().Any(k => k.Id == testKopya.Id), "Hasarlı kopya ödünç listesine girmez");
    Dogrula(depo.KopyaDurumlari().Single(k => k.Id == testKopya.Id).Neden == "Kapak yırtık", "Hasar nedeni korunur");
    Dogrula(depo.KopyaDurumunuDegistir(testKopya.Id, true), "Kopya tekrar aktifleştirilir");
    Dogrula(depo.RaporDagiliminiGetir("Tür dağılımı", bugun).Any(g => g.Ad == "Roman" && g.Adet == 1),
        "Tür dağılımı");
    var trend = depo.RaporDagiliminiGetir("Aylık ödünç trendi", bugun);
    Dogrula(trend.Count == 6 && trend[^1].Adet == 5, "Altı aylık trend boş ayları da içerir");
    Dogrula(depo.RaporDagiliminiGetir("En aktif okuyucular", bugun).All(r => !r.Ad.Contains(uye.KullaniciAdi)),
        "Anonim hesap okuyucu grafiğinde görünmez");

    // Gecikme kuralı ayrı bir veritabanında denenir. Böylece yukarıdaki sayımlar değişmez.
    string gecikmeDosyasi = Path.Combine(klasor, "gecikme.db");
    var gecikmeHesaplari = new UyeHesaplari(new SqliteUyeDeposu(gecikmeDosyasi, havuzla: false));
    var gecikmeDeposu = new SqliteKutuphaneDeposu(gecikmeDosyasi, havuzla: false);
    Uye GecikmeUyesi(string ad)
    {
        var kayit = new UyeKaydi("Test " + ad, ad, ad + "@example.test", "05000000000", new DateOnly(2000, 1, 1), null);
        Dogrula(gecikmeHesaplari.Kaydet(kayit, ilkParola, ilkParola) is null, "Gecikme testi üyesi kaydedildi");
        return gecikmeHesaplari.GirisYap(ad, ilkParola) ?? throw new InvalidOperationException("Test hesabı açılmadı.");
    }
    var gorevli = GecikmeUyesi("gorevli");
    var gecikenUye = GecikmeUyesi("geciken");
    Dogrula(gecikmeDeposu.IlkGorevliyiAta(gorevli.Id), "Gecikme testi yöneticisi");
    for (int i = 1; i <= 2; i++)
    {
        Dogrula(gecikmeDeposu.KitapEkle($"Gecikme {i}", "Test Yazar", null), "Gecikme testi kitabı");
        int kitapId = gecikmeDeposu.KitaplariGetir().Single(k => k.Ad == $"Gecikme {i}").Id;
        Dogrula(gecikmeDeposu.KopyaEkle(kitapId, $"G-{i}"), "Gecikme testi kopyası");
    }
    var gecikmeKopyalari = gecikmeDeposu.RaftakiKopyalar();
    Dogrula(gecikmeDeposu.OduncVer(gecikenUye.Id, gecikmeKopyalari[0].Id, bugun, bugun.AddDays(7), gorevli.Id) == OduncSonucu.Verildi,
        "İlk ödünç verilir");
    Dogrula(gecikmeDeposu.OduncVer(gecikenUye.Id, gecikmeKopyalari[1].Id, bugun.AddDays(7), bugun.AddDays(14), gorevli.Id) == OduncSonucu.Verildi,
        "Son iade günü henüz gecikme sayılmaz");
    var ikinciOdunc = gecikmeDeposu.AcikOduncler().Single(o => o.DemirbasKodu == "G-2");
    Dogrula(gecikmeDeposu.IadeAl(ikinciOdunc.Id, bugun.AddDays(8), gorevli.Id), "İkinci kitap iade alındı");
    Dogrula(gecikmeDeposu.OduncVer(gecikenUye.Id, gecikmeKopyalari[1].Id, bugun.AddDays(8), bugun.AddDays(15), gorevli.Id) == OduncSonucu.GecikmisIadeVar,
        "Gecikmiş kitabı olan üyeye ödünç verilmez");
    var ilkOdunc = gecikmeDeposu.AcikOduncler().Single(o => o.DemirbasKodu == "G-1");
    Dogrula(gecikmeDeposu.IadeAl(ilkOdunc.Id, bugun.AddDays(8), gorevli.Id), "Gecikmiş kitap iade alındı");
    Dogrula(gecikmeDeposu.OduncVer(gecikenUye.Id, gecikmeKopyalari[1].Id, bugun.AddDays(8), bugun.AddDays(15), gorevli.Id) == OduncSonucu.Verildi,
        "İadeden sonra üye yeniden ödünç alabilir");
    Dogrula(gecikmeDeposu.KopyaDurumunuDegistir(gecikmeKopyalari[0].Id, false, "Pasif", null, gorevli.Id) &&
        gecikmeDeposu.OduncVer(gecikenUye.Id, gecikmeKopyalari[0].Id, bugun.AddDays(8), bugun.AddDays(15), gorevli.Id) == OduncSonucu.KopyaPasif,
        "Pasif kopya nedeni bildirilir");

    // Hesap kilidi ayrı veritabanında ve sahte saatle denenir. Yeni UyeHesaplari nesnesi programın yeniden açılmasını temsil eder.
    string kilitDosyasi = Path.Combine(klasor, "kilit.db");
    var kilitUyeDeposu = new SqliteUyeDeposu(kilitDosyasi, havuzla: false);
    var kilitKutuphanesi = new SqliteKutuphaneDeposu(kilitDosyasi, havuzla: false);
    var saat = new TestSaati(new DateTimeOffset(2026, 12, 6, 10, 0, 0, TimeSpan.Zero));
    UyeHesaplari YeniOturum() => new(kilitUyeDeposu, saat);
    var kurulum = YeniOturum();
    Uye KilitUyesi(string ad)
    {
        var kayit = new UyeKaydi("Test " + ad, ad, ad + "@example.test", "05000000000", new DateOnly(2000, 1, 1), null);
        Dogrula(kurulum.Kaydet(kayit, ilkParola, ilkParola) is null, "Kilit testi üyesi kaydedildi");
        return kurulum.GirisYap(ad, ilkParola) ?? throw new InvalidOperationException("Test hesabı açılmadı.");
    }
    var kilitYoneticisi = KilitUyesi("yonetici");
    var kilitlenen = KilitUyesi("kilitli");
    KilitUyesi("diger");
    Dogrula(kilitKutuphanesi.IlkGorevliyiAta(kilitYoneticisi.Id), "Kilit testi yöneticisi");

    var oturum = YeniOturum();
    for (int i = 1; i < UyeHesaplari.KilitDenemeSayisi; i++)
        Dogrula(oturum.GirisYap("kilitli", "YanlisParola1") is null && oturum.HesapKilitSonu is null, "Kilit öncesi hatalı deneme");
    Dogrula(oturum.GirisYap("kilitli", "YanlisParola1") is null &&
        oturum.HesapKilitSonu == saat.Simdi.AddSeconds(30), "Beşinci hatalı denemede hesap 30 saniye kilitlenir");
    oturum = YeniOturum();
    Dogrula(oturum.GirisYap("kilitli", ilkParola) is null && oturum.HesapKilitSonu is not null,
        "Kilit program yeniden açılınca sürer, doğru parola da reddedilir");
    Dogrula(oturum.GirisYap("diger", ilkParola) is not null, "Başka hesap kilitten etkilenmez");
    saat.Simdi = saat.Simdi.AddSeconds(31);
    Dogrula(oturum.GirisYap("kilitli", ilkParola)?.Id == kilitlenen.Id, "Kilit süresi bitince giriş yapılır");

    oturum = YeniOturum();
    for (int i = 0; i < UyeHesaplari.KilitDenemeSayisi; i++)
        oturum.GirisYap("kilitli", "YanlisParola1");
    Dogrula(oturum.HesapKilitSonu == saat.Simdi.AddSeconds(30), "Başarılı giriş sayacı sıfırlar");
    saat.Simdi = saat.Simdi.AddSeconds(31);
    for (int i = 0; i < UyeHesaplari.KilitDenemeSayisi; i++)
        oturum.GirisYap("kilitli", "YanlisParola1");
    Dogrula(oturum.HesapKilitSonu == saat.Simdi.AddMinutes(1), "İkinci kilit iki kat sürer");

    Dogrula(kurulum.ParolaSifirla(kilitYoneticisi.Id, kilitlenen.Id, yeniParola, yeniParola) is null &&
        YeniOturum().GirisYap("kilitli", yeniParola)?.Id == kilitlenen.Id, "Parola sıfırlanınca kilit kalkar");

    oturum = YeniOturum();
    for (int i = 0; i < UyeHesaplari.KilitDenemeSayisi; i++)
        oturum.GirisYap("olmayan-hesap", "YanlisParola1");
    Dogrula(oturum.HesapKilitSonu is not null, "Olmayan kullanıcı adı da aynı şekilde kilitlenir");

    oturum = YeniOturum();
    for (int i = 1; i < UyeHesaplari.KilitDenemeSayisi; i++)
        oturum.GirisYap("diger", "YanlisParola1");
    saat.Simdi = saat.Simdi.AddDays(2);
    oturum = YeniOturum();
    Dogrula(oturum.GirisYap("diger", "YanlisParola1") is null && oturum.HesapKilitSonu is null,
        "Bir günden eski hatalı denemeler sayılmaz");

    // Ödünç kuralları ayrı veritabanında denenir.
    string ayarDosyasi = Path.Combine(klasor, "ayar.db");
    var ayarHesaplari = new UyeHesaplari(new SqliteUyeDeposu(ayarDosyasi, havuzla: false));
    var ayarDeposu = new SqliteKutuphaneDeposu(ayarDosyasi, havuzla: false);
    Uye AyarUyesi(string ad)
    {
        var kayit = new UyeKaydi("Test " + ad, ad, ad + "@example.test", "05000000000", new DateOnly(2000, 1, 1), null);
        Dogrula(ayarHesaplari.Kaydet(kayit, ilkParola, ilkParola) is null, "Ayar testi üyesi kaydedildi");
        return ayarHesaplari.GirisYap(ad, ilkParola) ?? throw new InvalidOperationException("Test hesabı açılmadı.");
    }
    var ayarYoneticisi = AyarUyesi("ayaryonetici");
    var ayarUyesi = AyarUyesi("ayaruye");
    Dogrula(ayarDeposu.IlkGorevliyiAta(ayarYoneticisi.Id), "Ayar testi yöneticisi");
    Dogrula(ayarDeposu.OduncAyarlariniGetir() == OduncAyarlari.Varsayilan, "Kaydedilmemiş kurallar varsayılan değerleri kullanır");
    try
    {
        ayarDeposu.OduncAyarlariniKaydet(ayarUyesi.Id, new OduncAyarlari(5, 14, 7));
        throw new InvalidOperationException("Üye ödünç kurallarını değiştirebildi.");
    }
    catch (UnauthorizedAccessException) { Dogrula(true, "Üye ödünç kurallarını değiştiremez"); }
    try
    {
        ayarDeposu.OduncAyarlariniKaydet(ayarYoneticisi.Id, new OduncAyarlari(0, 14, 7));
        throw new InvalidOperationException("Geçersiz kural kaydedildi.");
    }
    catch (InvalidDataException) { Dogrula(ayarDeposu.OduncAyarlariniGetir() == OduncAyarlari.Varsayilan, "Geçersiz kural kaydedilmez"); }

    var yeniKurallar = new OduncAyarlari(2, 10, 3);
    ayarDeposu.OduncAyarlariniKaydet(ayarYoneticisi.Id, yeniKurallar);
    Dogrula(new SqliteKutuphaneDeposu(ayarDosyasi, havuzla: false).OduncAyarlariniGetir() == yeniKurallar,
        "Kurallar kaydedilir ve yeniden açılışta okunur");
    Dogrula(ayarDeposu.IslemGecmisiniGetir(ayarYoneticisi.Id).Any(i =>
        i.Islem == "Ödünç kuralları değiştirildi" && i.Ayrinti.Contains("Kitap limiti 3 → 2")), "Kural değişikliği işlem geçmişine yazılır");

    for (int i = 1; i <= 3; i++)
    {
        Dogrula(ayarDeposu.KitapEkle($"Ayar {i}", "Test Yazar", null), "Ayar testi kitabı");
        int kitapId = ayarDeposu.KitaplariGetir().Single(k => k.Ad == $"Ayar {i}").Id;
        Dogrula(ayarDeposu.KopyaEkle(kitapId, $"A-{i}"), "Ayar testi kopyası");
    }
    var ayarKopyalari = ayarDeposu.RaftakiKopyalar();
    for (int i = 0; i < 2; i++)
        Dogrula(ayarDeposu.OduncVer(ayarUyesi.Id, ayarKopyalari[i].Id, bugun, bugun.AddDays(10), ayarYoneticisi.Id) == OduncSonucu.Verildi,
            "Yeni limit içinde ödünç verilir");
    Dogrula(ayarDeposu.OduncVer(ayarUyesi.Id, ayarKopyalari[2].Id, bugun, bugun.AddDays(10), ayarYoneticisi.Id) == OduncSonucu.LimitDolu,
        "Yeni kitap limiti uygulanır");
    Dogrula(ayarDeposu.OduncSuresiniUzat(ayarUyesi.Id, "A-1", bugun) &&
        ayarDeposu.OduncleriGetir(ayarUyesi.Id).Single(o => o.DemirbasKodu == "A-1").SonIade == bugun.AddDays(13),
        "Yeni uzatma süresi uygulanır");
    Dogrula(OduncSonucu.LimitDolu.Aciklama(yeniKurallar).Contains("en fazla 2 kitap"), "Limit mesajı güncel sayıyı gösterir");
}
finally
{
    Directory.Delete(klasor, recursive: true);
}

static void Dogrula(bool sonuc, string mesaj)
{
    if (!sonuc)
        throw new InvalidOperationException(mesaj);
    Console.WriteLine("OK  " + mesaj);
}

// Testlerde zamanı elle ilerletmek için kullanılan saat.
sealed class TestSaati(DateTimeOffset baslangic) : TimeProvider
{
    public DateTimeOffset Simdi { get; set; } = baslangic;
    public override DateTimeOffset GetUtcNow() => Simdi;
}
