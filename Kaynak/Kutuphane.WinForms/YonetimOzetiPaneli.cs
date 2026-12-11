using Kutuphane.Core;

namespace Kutuphane.WinForms;

// Ana sayfadaki sayaçları, geciken iadeleri ve son ödünç hareketlerini gösterir.
internal sealed class YonetimOzetiPaneli : TableLayoutPanel
{
    private static readonly Color Kirmizi = Color.FromArgb(145, 45, 42);
    private static readonly Color Kehribar = Color.FromArgb(114, 72, 19);
    private readonly Label rafta = Sayac();
    private readonly Label oduncte = Sayac();
    private readonly Label bugunIade = Sayac();
    private readonly Label geciken = Sayac();
    private readonly Label gecikenBasligi = BolumBasligi();
    private readonly Label hareketBasligi = BolumBasligi();
    private readonly DataGridView gecikmeListesi = PanelTasarimi.Tablo("Kitap", "Kitap No", "Üye", "Son iade");
    private readonly DataGridView hareketListesi = PanelTasarimi.Tablo("Kitap", "Üye", "İşlem", "Tarih");

    internal YonetimOzetiPaneli(Action<int> iadePenceresiniAc)
    {
        Dock = DockStyle.Fill;
        Padding = new Padding(10, 4, 10, 6);
        RowCount = 3;
        ColumnCount = 1;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 106));
        RowStyles.Add(new RowStyle(SizeType.Percent, 53));
        RowStyles.Add(new RowStyle(SizeType.Percent, 47));

        var kartlar = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 4 };
        for (int i = 0; i < 4; i++)
            kartlar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));

        kartlar.Controls.Add(Kart("Rafta", rafta, PanelTasarimi.Yesil), 0, 0);
        kartlar.Controls.Add(Kart("Ödünçte", oduncte, PanelTasarimi.Yesil), 1, 0);
        kartlar.Controls.Add(Kart("Bugün İade", bugunIade, Kehribar), 2, 0);
        kartlar.Controls.Add(Kart("Geciken", geciken, Kirmizi), 3, 0);
        Controls.Add(kartlar, 0, 0);

        var iade = new YuvarlakDugme
        {
            Text = "İade Al", Font = PanelTasarimi.VurguluYazi, Dock = DockStyle.Fill,
            BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Enabled = false,
            Cursor = Cursors.Hand
        };
        gecikmeListesi.CurrentCellChanged += (_, _) => iade.Enabled = gecikmeListesi.CurrentRow?.Tag is int;
        iade.Click += (_, _) =>
        {
            if (gecikmeListesi.CurrentRow?.Tag is int id)
                iadePenceresiniAc(id);
        };
        Controls.Add(Bolum(gecikenBasligi, gecikmeListesi, iade), 0, 1);
        Controls.Add(Bolum(hareketBasligi, hareketListesi), 0, 2);
    }

    internal void Goster(int raftakiKopya, IReadOnlyList<AcikOduncKaydi> acikKayitlar,
        IReadOnlyList<OduncHareketi> sonHareketler, DateOnly bugun)
    {
        rafta.Text = raftakiKopya.ToString("N0");
        oduncte.Text = acikKayitlar.Count.ToString("N0");
        bugunIade.Text = acikKayitlar.Count(kayit => kayit.SonIade == bugun).ToString("N0");

        var gecikmeler = acikKayitlar.Where(kayit => kayit.SonIade < bugun).ToList();
        geciken.Text = gecikmeler.Count.ToString("N0");
        gecikenBasligi.Text = gecikmeler.Count == 0 ? "Geciken iade yok" : "Geciken İadeler";
        gecikmeListesi.Rows.Clear();
        foreach (var kayit in gecikmeler)
        {
            var satir = new DataGridViewRow { Tag = kayit.Id };
            satir.CreateCells(gecikmeListesi, kayit.Kitap, kayit.DemirbasKodu, kayit.KullaniciAdi,
                kayit.SonIade.ToString("dd.MM.yyyy"));
            satir.Cells[3].Style.BackColor = Color.FromArgb(250, 232, 229);
            satir.Cells[3].Style.ForeColor = Kirmizi;
            gecikmeListesi.Rows.Add(satir);
        }

        gecikmeListesi.CurrentCell = null;
        hareketBasligi.Text = sonHareketler.Count == 0 ? "Henüz işlem yok" : "Son İşlemler";
        hareketListesi.Rows.Clear();
        foreach (var hareket in sonHareketler)
        {
            int index = hareketListesi.Rows.Add(hareket.Kitap, hareket.KullaniciAdi,
                hareket.IadeMi ? "İade alındı" : "Ödünç verildi", hareket.Tarih.ToString("dd.MM.yyyy"));
            var islem = hareketListesi.Rows[index].Cells[2].Style;
            islem.BackColor = hareket.IadeMi ? Color.FromArgb(223, 239, 228) : Color.FromArgb(248, 238, 216);
            islem.ForeColor = hareket.IadeMi ? PanelTasarimi.Yesil : Kehribar;
        }

        hareketListesi.CurrentCell = null;
    }

    internal static Label Sayac() => new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Font = new Font("Georgia", 27F)
    };

    private static Label BolumBasligi() => new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
        Font = PanelTasarimi.VurguluYazi, ForeColor = PanelTasarimi.Metin
    };

    internal static Control Kart(string baslik, Label sayac, Color renk)
    {
        var kart = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(9, 4, 4, 4),
            RowCount = 2, ColumnCount = 1, BackColor = Color.White
        };
        kart.RowStyles.Add(new RowStyle(SizeType.Absolute, 25));
        kart.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        kart.Controls.Add(new Label
        {
            Text = baslik, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            Font = PanelTasarimi.VurguluYazi, ForeColor = renk
        }, 0, 0);
        sayac.ForeColor = renk;
        kart.Controls.Add(sayac, 0, 1);
        return new GolgeliKenar(kart);
    }

    private static Control Bolum(Label baslik, DataGridView liste, Button? eylem = null)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(5, 0, 6, 3), RowCount = 2, ColumnCount = 2
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, eylem is null ? 0 : 115));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 39));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(baslik, 0, 0);
        if (eylem is not null)
            panel.Controls.Add(eylem, 1, 0);
        var kart = new GolgeliKenar(liste);
        panel.Controls.Add(kart, 0, 1);
        panel.SetColumnSpan(kart, 2);
        return panel;
    }
}
