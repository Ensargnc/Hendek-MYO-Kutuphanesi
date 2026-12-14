using System.IO.Compression;
using System.Xml;
using System.Xml.Linq;

namespace Kutuphane.Core;

// Excel dosyasının XML parçalarını okuyup yazar. Bilgisayarda Excel kurulu olması gerekmez.
public sealed record ExcelAktarimOnizlemesi(IReadOnlyList<AktarilacakKitap> Kitaplar, IReadOnlyList<string> Hatalar);

// public diğer projelere erişim verir. static olduğu için nesne oluşturulmaz. partial, CSV ve Excel metotlarını aynı sınıfın farklı dosyalarında tutar.
public static partial class KatalogAktarimi
{
    public static void RaporuExcelYaz(string yol, DateOnly ay, AylikKutuphaneRaporu rapor)
    {
        XNamespace s = "http://schemas.openxmlformats.org/spreadsheetml/2006/main";
        var satirlar = new XElement(s + "sheetData");
        void Satir(params object[] degerler)
        {
            satirlar.Add(new XElement(s + "row", degerler.Select(deger => deger is int sayi
                ? new XElement(s + "c", new XElement(s + "v", sayi))
                : new XElement(s + "c", new XAttribute("t", "inlineStr"),
                    new XElement(s + "is", new XElement(s + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), deger))))));
        }
        Satir("Ay", ay.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture));
        Satir("Ödünç verilen", rapor.Verilen);
        Satir("İade alınan", rapor.Iade);
        Satir();
        Satir("Kitap", "Yazar", "Ödünç sayısı");
        foreach (var kitap in rapor.Kitaplar)
            Satir(kitap.Kitap, kitap.Yazar, kitap.Adet);

        string gecici = yol + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var zip = ZipFile.Open(gecici, ZipArchiveMode.Create))
            {
                void Yaz(string ad, XDocument xml)
                {
                    using var akim = zip.CreateEntry(ad).Open();
                    xml.Save(akim);
                }
                Yaz("[Content_Types].xml", XDocument.Parse("""
                    <Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types">
                      <Default Extension="rels" ContentType="application/vnd.openxmlformats-package.relationships+xml"/>
                      <Override PartName="/xl/workbook.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml"/>
                      <Override PartName="/xl/worksheets/sheet1.xml" ContentType="application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"/>
                    </Types>
                    """));
                Yaz("_rels/.rels", XDocument.Parse("""
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                      <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument" Target="xl/workbook.xml"/>
                    </Relationships>
                    """));
                Yaz("xl/workbook.xml", XDocument.Parse("""
                    <workbook xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main" xmlns:r="http://schemas.openxmlformats.org/officeDocument/2006/relationships">
                      <sheets><sheet name="Aylık Rapor" sheetId="1" r:id="rId1"/></sheets>
                    </workbook>
                    """));
                Yaz("xl/_rels/workbook.xml.rels", XDocument.Parse("""
                    <Relationships xmlns="http://schemas.openxmlformats.org/package/2006/relationships">
                      <Relationship Id="rId1" Type="http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet" Target="worksheets/sheet1.xml"/>
                    </Relationships>
                    """));
                var sutunlar = new XElement(s + "cols",
                    new XElement(s + "col", new XAttribute("min", 1), new XAttribute("max", 2), new XAttribute("width", 34), new XAttribute("customWidth", 1)),
                    new XElement(s + "col", new XAttribute("min", 3), new XAttribute("max", 3), new XAttribute("width", 17), new XAttribute("customWidth", 1)));
                Yaz("xl/worksheets/sheet1.xml", new XDocument(new XElement(s + "worksheet", sutunlar, satirlar)));
            }
            File.Move(gecici, yol, overwrite: true);
        }
        finally { File.Delete(gecici); }
    }

    // İlk sayfa bağlantısından gerçek dosya yolu çözülür. Hatalar satır numarasıyla önizlemeye taşınır.
    public static ExcelAktarimOnizlemesi ExcelOku(string yol)
    {
        using var zip = ZipFile.OpenRead(yol);
        XDocument Oku(string parca)
        {
            var girdi = zip.GetEntry(parca) ?? throw new InvalidDataException("Excel dosyasında gerekli bölüm eksik.");
            using var akim = girdi.Open();
            using var xml = XmlReader.Create(akim, new XmlReaderSettings { MaxCharactersInDocument = 8_000_000, DtdProcessing = DtdProcessing.Prohibit });
            return XDocument.Load(xml);
        }
        try
        {
            var calisma = Oku("xl/workbook.xml");
            var sayfa = calisma.Descendants().FirstOrDefault(e => e.Name.LocalName == "sheet")
                ?? throw new InvalidDataException("Excel dosyasında sayfa yok.");
            var bagId = sayfa.Attributes().FirstOrDefault(a => a.Name.LocalName == "id")?.Value;
            var hedef = Oku("xl/_rels/workbook.xml.rels").Root!.Elements()
                .FirstOrDefault(e => (string?)e.Attribute("Id") == bagId && ((string?)e.Attribute("Type"))?.EndsWith("/worksheet", StringComparison.Ordinal) == true);
            if ((string?)hedef?.Attribute("Target") is not { } yolParcasi || (string?)hedef.Attribute("TargetMode") == "External")
                throw new InvalidDataException("İlk Excel sayfası açılamadı.");
            var uri = new Uri(new Uri("https://xlsx.invalid/xl/workbook.xml"), yolParcasi);
            if (uri.Host != "xlsx.invalid")
                throw new InvalidDataException("Geçersiz Excel sayfa yolu.");

            static string Metin(XElement e) => string.Concat(e.Descendants().Where(t =>
                t.Name.LocalName == "t" && t.Parent?.Name.LocalName is "si" or "is" or "r").Select(t => t.Value));
            string[] ortak = zip.GetEntry("xl/sharedStrings.xml") is null ? [] :
                Oku("xl/sharedStrings.xml").Root!.Elements().Select(Metin).ToArray();
            var kitaplar = new List<AktarilacakKitap>();
            var hatalar = new List<string>();
            bool baslikOkundu = false;
            int sutunSayisi = 5;
            int sayac = 0;
            var veri = Oku(uri.AbsolutePath.TrimStart('/'));
            foreach (var satir in veri.Descendants().Where(e => e.Name.LocalName == "row"))
            {
                if (++sayac > 5001)
                    throw new InvalidDataException("Tek aktarımda en fazla 5000 satır yüklenebilir.");
                string[] alanlar = ["", "", "", "", "", ""];
                long numara = (long?)satir.Attribute("r") ?? sayac;
                try
                {
                    foreach (var hucre in satir.Elements().Where(e => e.Name.LocalName == "c"))
                    {
                        string adres = (string?)hucre.Attribute("r") ?? "";
                        if (adres.Length < 2 || adres[0] is < 'A' or > 'F' || !char.IsAsciiDigit(adres[1]))
                            continue;
                        if (hucre.Elements().Any(e => e.Name.LocalName == "f"))
                            throw new InvalidDataException($"Satır {numara}: Formülleri değer olarak yapıştır.");
                        string deger = hucre.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";
                        alanlar[adres[0] - 'A'] = ((string?)hucre.Attribute("t") switch
                        {
                            "inlineStr" => Metin(hucre),
                            "s" when int.TryParse(deger, out int i) && i >= 0 && i < ortak.Length => ortak[i],
                            "s" or "e" or "b" => throw new InvalidDataException($"Satır {numara}: Geçersiz hücre değeri."),
                            _ => deger
                        }).Trim();
                    }
                    if (alanlar.All(string.IsNullOrEmpty)) continue;
                    if (!baslikOkundu)
                    {
                        // F sütunu boşsa eski beş sütunlu biçim, YAYINEVI ise altı sütunlu biçim kabul edilir.
                        sutunSayisi = BaslikSutunSayisi(alanlar[5].Length == 0 ? alanlar[..5] : alanlar)
                            ?? throw new InvalidDataException("İlk sayfanın başlık sırası AD, YAZAR, TUR, ISBN, KITAPNO olmalı. Sonuna isteğe bağlı YAYINEVI eklenebilir.");
                        baslikOkundu = true;
                    }
                    else
                        kitaplar.Add(AktarimSatiri(alanlar[..sutunSayisi], numara));
                }
                catch (InvalidDataException ex) when (baslikOkundu) { hatalar.Add(ex.Message); }
            }
            if (!baslikOkundu)
                throw new InvalidDataException("İlk Excel sayfasında başlık bulunamadı.");
            return new(kitaplar, hatalar);
        }
        catch (Exception ex) when (ex is XmlException or UriFormatException or FormatException)
        {
            throw new InvalidDataException("Excel dosyası okunamadı.", ex);
        }
    }
}
