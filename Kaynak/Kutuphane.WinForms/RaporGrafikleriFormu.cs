using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Rapor sorgularından gelen sayıları karşılaştırılabilir çubuklar halinde çizer.
internal sealed class RaporGrafikleriFormu : Form
{
    internal RaporGrafikleriFormu(SqliteKutuphaneDeposu depo, DateOnly ay)
    {
        Text = $"Kütüphane Grafikleri · {ay:MM.yyyy}";
        ClientSize = new Size(690, 510);
        MinimumSize = new Size(480, 410);
        StartPosition = FormStartPosition.CenterParent;
        BackColor = PanelTasarimi.Krem;
        var duzen = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 3 };
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 26));
        duzen.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var secim = new YuvarlakSecimKutusu { Width = 250, AccessibleName = "Grafik seçimi" };
        secim.Items.AddRange(["Tür dağılımı", "En aktif okuyucular", "Aylık ödünç trendi"]);
        var bilgi = new Label { Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Metin };
        var cizim = new GrafikPaneli();
        duzen.Controls.Add(secim, 0, 0);
        duzen.Controls.Add(bilgi, 0, 1);
        duzen.Controls.Add(cizim, 0, 2);
        Controls.Add(duzen);
        secim.SelectedIndexChanged += (_, _) =>
        {
            try
            {
                cizim.Kayitlar = depo.RaporDagiliminiGetir(secim.Text, ay);
                bilgi.Text = cizim.Kayitlar.Count == 0 ? "Bu grafik için kayıt yok." : secim.SelectedIndex == 0
                    ? "Katalogdaki kitap sayısı" : "Ödünç sayısı";
            }
            catch (SqliteException)
            {
                cizim.Kayitlar = [];
                bilgi.Text = "Grafik verisi okunamadı.";
            }
            cizim.Invalidate();
        };
        secim.SelectedIndex = 0;
    }

    private sealed class GrafikPaneli : Panel
    {
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        internal IReadOnlyList<RaporOlcumu> Kayitlar { get; set; } = [];

        internal GrafikPaneli()
        {
            Dock = DockStyle.Fill;
            BackColor = Color.White;
            DoubleBuffered = true;
            ResizeRedraw = true;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (Kayitlar.Count == 0)
                return;
            int yukseklik = Math.Min(32, Math.Max(1, (Height - 18) / Kayitlar.Count));
            int adGenisligi = Math.Min(240, Width / 2);
            int grafikGenisligi = Math.Max(0, Width - adGenisligi - 53);
            int enBuyuk = Math.Max(1, Kayitlar.Max(k => k.Adet));
            using var firca = new SolidBrush(PanelTasarimi.Yesil);
            for (int i = 0; i < Kayitlar.Count; i++)
            {
                var kayit = Kayitlar[i];
                int y = 9 + i * yukseklik;
                var bicim = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(e.Graphics, kayit.Ad, Font, new Rectangle(10, y, adGenisligi - 14, yukseklik),
                    PanelTasarimi.Metin, bicim);
                e.Graphics.FillRectangle(firca, adGenisligi, y + 4, grafikGenisligi * kayit.Adet / enBuyuk, Math.Max(1, yukseklik - 8));
                TextRenderer.DrawText(e.Graphics, kayit.Adet.ToString(), Font, new Rectangle(Width - 45, y, 38, yukseklik),
                    PanelTasarimi.Metin, bicim | TextFormatFlags.Right);
            }
        }
    }
}
