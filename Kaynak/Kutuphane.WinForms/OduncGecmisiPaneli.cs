using System.Globalization;
using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Ödünç ve iade kayıtlarını arama ve durum filtresiyle gösterir.
internal sealed class OduncGecmisiPaneli : TableLayoutPanel
{
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private readonly SqliteKutuphaneDeposu depo;
    private readonly TextBox arama = new()
    {
        Dock = DockStyle.Fill, AccessibleName = "Ödünç geçmişinde ara",
        PlaceholderText = "Kitap, üye veya kitap numarası ara"
    };
    private readonly ComboBox filtre = new YuvarlakSecimKutusu
    {
        Dock = DockStyle.Fill, AccessibleName = "Ödünç durumu filtresi"
    };
    private readonly Label ozet = new() { Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil };
    private readonly DataGridView tablo = PanelTasarimi.Tablo("Kitap", "Üye", "Kitap No", "Veriliş", "Son iade", "Teslim", "Durum");
    private IReadOnlyList<OduncGecmisKaydi> kayitlar = [];
    private bool okumaHatasi;

    internal OduncGecmisiPaneli(SqliteKutuphaneDeposu depo)
    {
        this.depo = depo;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        ColumnCount = 1;
        RowCount = 3;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var araclar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 160));
        filtre.Items.AddRange(["Tümü", "Ödünçte", "Bugün iade", "Gecikmiş", "İade edildi"]);
        filtre.SelectedIndex = 0;
        arama.TextChanged += (_, _) => ListeyiGuncelle();
        filtre.SelectedIndexChanged += (_, _) => ListeyiGuncelle();
        araclar.Controls.Add(arama, 0, 0);
        araclar.Controls.Add(filtre, 1, 0);
        Controls.Add(araclar, 0, 0);
        Controls.Add(ozet, 0, 1);
        Controls.Add(new GolgeliKenar(tablo), 0, 2);
    }

    internal void Yenile()
    {
        try
        {
            kayitlar = depo.OduncGecmisiniGetir();
            okumaHatasi = false;
        }
        catch (SqliteException)
        {
            kayitlar = [];
            okumaHatasi = true;
        }

        ListeyiGuncelle();
    }

    private void ListeyiGuncelle() => PanelTasarimi.TopluDoldur(tablo, Doldur);

    private void Doldur()
    {
        tablo.Rows.Clear();
        if (okumaHatasi)
        {
            ozet.Text = "Ödünç geçmişi okunamadı. Ödünçler sayfasını yeniden açıp tekrar dene.";
            return;
        }

        string aranan = arama.Text.Trim();
        string? durumFiltresi = filtre.SelectedIndex > 0 ? filtre.SelectedItem as string : null;
        DateOnly bugun = DateOnly.FromDateTime(DateTime.Today);
        // Satırlar önce hazırlanır, sonra tabloya tek seferde eklenir.
        var satirlar = new List<DataGridViewRow>();
        int durumSutunu = tablo.Columns["Durum"]!.Index;
        foreach (var kayit in kayitlar)
        {
            var odunc = kayit.Odunc;
            string durum = odunc.Durum(bugun);
            if (durumFiltresi is not null && durum != durumFiltresi)
                continue;
            if (aranan.Length > 0 &&
                !Icerir(odunc.Kitap, aranan) && !Icerir(kayit.AdSoyad, aranan) &&
                !Icerir(kayit.KullaniciAdi, aranan) &&
                !odunc.DemirbasKodu.Contains(aranan, StringComparison.OrdinalIgnoreCase))
                continue;

            var satir = new DataGridViewRow();
            satir.CreateCells(tablo, odunc.Kitap, $"{kayit.AdSoyad} ({kayit.KullaniciAdi})", odunc.DemirbasKodu,
                odunc.Verilis.ToString("dd.MM.yyyy"), odunc.SonIade.ToString("dd.MM.yyyy"),
                odunc.Iade?.ToString("dd.MM.yyyy") ?? "—", durum);
            PanelTasarimi.DurumRengi(satir.Cells[durumSutunu], durum);
            satirlar.Add(satir);
        }
        tablo.Rows.AddRange(satirlar.ToArray());

        tablo.ClearSelection();
        ozet.Text = kayitlar.Count == 0 ? "Henüz ödünç kaydı yok."
            : tablo.Rows.Count == 0 ? "Aramaya uygun kayıt bulunamadı." : $"{tablo.Rows.Count} kayıt";
    }

    private static bool Icerir(string metin, string aranan) =>
        Turkce.IndexOf(metin, aranan, CompareOptions.IgnoreCase) >= 0;
}
