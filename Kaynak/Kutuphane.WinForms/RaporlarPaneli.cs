using System.Globalization;
using Kutuphane.Data;
using Kutuphane.Core;
using System.Drawing.Printing;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Seçili ayın ödünç özetini gösterir ve çıktı işlemlerini başlatır.
internal sealed class RaporlarPaneli : TableLayoutPanel
{
    private static readonly CultureInfo Turkce = CultureInfo.GetCultureInfo("tr-TR");
    private readonly SqliteKutuphaneDeposu depo;
    private readonly DateTimePicker ay = new()
    {
        Format = DateTimePickerFormat.Custom, CustomFormat = "MM.yyyy",
        ShowUpDown = true, Dock = DockStyle.Fill,
        MinDate = new DateTime(1900, 1, 1), MaxDate = DateTime.Today,
        AccessibleName = "Rapor ayı ve yılı"
    };
    private readonly Label verilen = YonetimOzetiPaneli.Sayac();
    private readonly Label iadeler = YonetimOzetiPaneli.Sayac();
    private readonly Label durum = new()
    {
        Dock = DockStyle.Fill, Font = PanelTasarimi.VurguluYazi, ForeColor = PanelTasarimi.Metin
    };
    private readonly DataGridView tablo = PanelTasarimi.Tablo("Kitap", "Yazar", "Ödünç sayısı");

    internal RaporlarPaneli(SqliteKutuphaneDeposu depo)
    {
        this.depo = depo;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        RowCount = 4;
        ColumnCount = 1;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        RowStyles.Add(new RowStyle(SizeType.Absolute, 105));
        RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var secim = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 6, RowCount = 1 };
        foreach (int genislik in new[] { 77, 87, 102, 102, 104, 94 })
            secim.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, genislik));
        secim.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        secim.Controls.Add(new Label
        {
            Text = "Rapor ayı", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = PanelTasarimi.Yesil, Font = PanelTasarimi.VurguluYazi
        }, 0, 0);
        ay.Margin = new Padding(3, 9, 3, 3);
        secim.Controls.Add(ay, 1, 0);
        var ayniAy = new YuvarlakDugme
        {
            Text = "Bu Aya Dön", Dock = DockStyle.Fill,
            BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
        };
        ayniAy.Click += (_, _) =>
        {
            if (ay.Value.Date == DateTime.Today)
                Yenile();
            else
                ay.Value = DateTime.Today;
        };
        secim.Controls.Add(ayniAy, 2, 0);
        var aktar = new YuvarlakDugme
        {
            Text = "Dışa Aktar", Dock = DockStyle.Fill,
            BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
        };
        aktar.Click += (_, _) => RaporKaydet();
        secim.Controls.Add(aktar, 3, 0);
        var yazdir = new YuvarlakDugme
        {
            Text = "Yazdır / PDF", Dock = DockStyle.Fill,
            BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
        };
        yazdir.Click += (_, _) => Yazdir();
        secim.Controls.Add(yazdir, 4, 0);
        var grafik = new YuvarlakDugme
        {
            Text = "Grafikler", Dock = DockStyle.Fill, BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
        };
        grafik.Click += (_, _) =>
        {
            using var pencere = new RaporGrafikleriFormu(depo, DateOnly.FromDateTime(ay.Value));
            pencere.ShowDialog(FindForm());
        };
        secim.Controls.Add(grafik, 5, 0);
        Controls.Add(secim, 0, 0);

        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 2 };
        kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        kartlar.Controls.Add(YonetimOzetiPaneli.Kart("Ödünç verilen", verilen, PanelTasarimi.Yesil), 0, 0);
        kartlar.Controls.Add(YonetimOzetiPaneli.Kart("İade alınan", iadeler, PanelTasarimi.Yesil), 1, 0);
        Controls.Add(kartlar, 0, 1);
        Controls.Add(durum, 0, 2);
        Controls.Add(new GolgeliKenar(tablo), 0, 3);
        tablo.Columns[2].ValueType = typeof(int);
        tablo.Columns[2].FillWeight = 62;
        ay.ValueChanged += (_, _) => Yenile();
    }

    private void Yazdir()
    {
        try
        {
            var rapor = depo.AylikRaporuGetir(DateOnly.FromDateTime(ay.Value));
            using var belge = new PrintDocument { DocumentName = $"Hendek MYO Kütüphanesi {ay.Value:yyyy-MM}" };
            using var secici = new PrintDialog { Document = belge, UseEXDialog = true, AllowSelection = false, AllowSomePages = false };
            if (secici.ShowDialog(FindForm()) != DialogResult.OK)
                return;

            using var baslikYazisi = new Font("Segoe UI", 17F, FontStyle.Bold);
            using var govdeYazisi = new Font("Segoe UI", 11F);
            using var metinBicimi = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
            int satir = 0;
            belge.PrintPage += (_, e) =>
            {
                if (e.Graphics is not { } grafik)
                    return;
                var alan = e.MarginBounds;
                float y = alan.Top;
                grafik.DrawString("Hendek MYO Kütüphanesi · " + ay.Value.ToString("MMMM yyyy", Turkce),
                    baslikYazisi, Brushes.Black, alan.Left, y);
                y += 38F;
                grafik.DrawString($"Ödünç verilen: {rapor.Verilen}    İade alınan: {rapor.Iade}",
                    govdeYazisi, Brushes.Black, alan.Left, y);
                y += 30F;
                while (satir < rapor.Kitaplar.Count && y + 30F <= alan.Bottom)
                {
                    var kitap = rapor.Kitaplar[satir++];
                    grafik.DrawString($"{kitap.Kitap} · {kitap.Yazar}", govdeYazisi, Brushes.Black,
                        new RectangleF(alan.Left, y, Math.Max(1, alan.Width - 65), 26), metinBicimi);
                    grafik.DrawString(kitap.Adet.ToString(Turkce), govdeYazisi, Brushes.Black, alan.Right - 50, y);
                    grafik.DrawLine(Pens.LightGray, alan.Left, y + 23, alan.Right, y + 23);
                    y += 27F;
                }
                if (satir < rapor.Kitaplar.Count && y == alan.Top + 68F)
                    throw new InvalidOperationException("Sayfa boyutu rapor için çok küçük.");
                e.HasMorePages = satir < rapor.Kitaplar.Count;
            };
            belge.Print();
        }
        catch (InvalidOperationException ex) { durum.Text = ex.Message; }
        catch (Exception ex) when (ex is SqliteException or InvalidPrinterException or System.ComponentModel.Win32Exception)
        { durum.Text = "Rapor yazdırılamadı. Yazıcı ayarlarını kontrol et."; }
    }

    private void RaporKaydet()
    {
        DateOnly seciliAy = DateOnly.FromDateTime(ay.Value);
        using var dosya = new SaveFileDialog
        {
            Title = "Aylık Raporu Kaydet", Filter = "Excel çalışma kitabı (*.xlsx)|*.xlsx|CSV dosyası (*.csv)|*.csv",
            FileName = $"Kutuphane-Raporu-{seciliAy:yyyy-MM}"
        };
        if (dosya.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        try
        {
            var rapor = depo.AylikRaporuGetir(seciliAy);
            switch (Path.GetExtension(dosya.FileName).ToLowerInvariant())
            {
                case ".xlsx": KatalogAktarimi.RaporuExcelYaz(dosya.FileName, seciliAy, rapor); break;
                case ".csv": KatalogAktarimi.RaporuCsvYaz(dosya.FileName, seciliAy, rapor); break;
                default: durum.Text = "Dosya uzantısı .xlsx veya .csv olmalı."; return;
            }
            durum.Text = "Rapor kaydedildi.";
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or ArgumentException)
        { durum.Text = "Rapor kaydedilemedi."; }
    }

    internal void Yenile()
    {
        tablo.Rows.Clear();
        try
        {
            var rapor = depo.AylikRaporuGetir(DateOnly.FromDateTime(ay.Value));
            verilen.Text = rapor.Verilen.ToString("N0", Turkce);
            iadeler.Text = rapor.Iade.ToString("N0", Turkce);
            foreach (var kitap in rapor.Kitaplar)
                tablo.Rows.Add(kitap.Kitap, kitap.Yazar, kitap.Adet);

            durum.Text = tablo.Rows.Count == 0
                ? "Bu ay ödünç verilen kitap yok."
                : $"{ay.Value.ToString("MMMM yyyy", Turkce)} · En çok ödünç alınan kitaplar";
            tablo.ClearSelection();
        }
        catch (SqliteException)
        {
            verilen.Text = "—";
            iadeler.Text = "—";
            durum.Text = "Rapor okunamadı. Ayı yeniden seç.";
        }
    }
}
