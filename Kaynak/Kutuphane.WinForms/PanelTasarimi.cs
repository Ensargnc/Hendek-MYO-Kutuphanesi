using System.Globalization;
using Kutuphane.Core;

namespace Kutuphane.WinForms;

// Formlarda ortak kullanılan renkleri, tablo görünümünü ve tür filtresini tanımlar.
internal static class PanelTasarimi
{
    internal static readonly Color Yesil = Color.FromArgb(36, 70, 56);
    internal static readonly Color Krem = Color.FromArgb(247, 244, 236);

    internal static readonly Color Altin = Color.FromArgb(177, 135, 82);
    internal static readonly Color Metin = Color.FromArgb(32, 43, 37);
    internal static readonly Color Kenar = Color.FromArgb(202, 215, 207);
    internal static readonly Font VurguluYazi = new("Segoe UI Semibold", 11F);

    internal static ComboBox TurFiltresi() => new YuvarlakSecimKutusu
    {
        AccessibleName = "Kitap türüne göre filtrele"
    };

    internal static void TurFiltresiniDoldur(ComboBox filtre, IEnumerable<KatalogKitabi> kitaplar)
    {
        var karsilastirici = StringComparer.Create(CultureInfo.GetCultureInfo("tr-TR"), ignoreCase: true);
        string? secim = filtre.SelectedIndex > 0 ? filtre.SelectedItem as string : null;
        var turler = kitaplar.Select(k => k.Tur).OfType<string>().Where(tur => !string.IsNullOrWhiteSpace(tur))
            .Distinct(karsilastirici).Order(karsilastirici).ToList();
        filtre.Items.Clear();
        filtre.Items.Add("Tüm türler");
        filtre.Items.AddRange(turler.ToArray());
        filtre.SelectedIndex = secim is null ? 0 : turler.FindIndex(tur => karsilastirici.Equals(tur, secim)) + 1;
    }

    internal static bool TurUygun(ComboBox filtre, KatalogKitabi kitap) =>
        filtre.SelectedIndex <= 0 || CultureInfo.GetCultureInfo("tr-TR").CompareInfo.Compare(
            filtre.SelectedItem as string, kitap.Tur, CompareOptions.IgnoreCase) == 0;

    // Tabloyu toplu doldurur. Satır yüksekliği otomatik ayarlıyken her eklenen satır bütün satırları yeniden
    // ölçtürür; yüzlerce satırda sayfa dakikalarca donar. Doldururken ölçüm kapatılır, sonunda bir kez yapılır.
    internal static void TopluDoldur(DataGridView tablo, Action doldur)
    {
        var satirOlcumu = tablo.AutoSizeRowsMode;
        tablo.SuspendLayout();
        tablo.AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.None;
        try
        {
            doldur();
        }
        finally
        {
            tablo.AutoSizeRowsMode = satirOlcumu;
            tablo.ResumeLayout();
        }
    }

    internal static void DurumRengi(DataGridViewCell hucre, string durum)
    {
        (hucre.Style.BackColor, hucre.Style.ForeColor) = durum switch
        {
            "Gecikmiş" => (Color.FromArgb(250, 232, 229), Color.FromArgb(145, 45, 42)),
            "Bugün iade" => (Color.FromArgb(248, 238, 216), Color.FromArgb(114, 72, 19)),
            "İade edildi" or "Rafta" => (Color.FromArgb(223, 239, 228), Yesil),
            _ => (Color.FromArgb(232, 238, 246), Color.FromArgb(46, 67, 97))
        };
        hucre.Style.Font = VurguluYazi;
    }

    internal static DataGridView Tablo(params string[] basliklar)
    {
        var tablo = new DataGridView
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            AllowUserToResizeRows = false,
            MultiSelect = false,
            RowHeadersVisible = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            AutoSizeRowsMode = DataGridViewAutoSizeRowsMode.AllCellsExceptHeaders,
            ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize,
            BorderStyle = BorderStyle.None,
            CellBorderStyle = DataGridViewCellBorderStyle.Single,
            ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
            EnableHeadersVisualStyles = false,
            BackgroundColor = Color.White,
            GridColor = Color.FromArgb(191, 206, 198)
        };
        tablo.ColumnHeadersDefaultCellStyle = new DataGridViewCellStyle
        {
            BackColor = Yesil, ForeColor = Color.White, SelectionBackColor = Yesil, Font = VurguluYazi,
            SelectionForeColor = Color.White, WrapMode = DataGridViewTriState.True,
            Padding = new Padding(9, 10, 9, 10)
        };
        tablo.DefaultCellStyle = new DataGridViewCellStyle
        {
            ForeColor = Metin, BackColor = Color.White,
            SelectionBackColor = Color.FromArgb(216, 235, 222), SelectionForeColor = Yesil,
            WrapMode = DataGridViewTriState.True, Padding = new Padding(9, 7, 9, 7)
        };
        tablo.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(246, 249, 246);

        foreach (string baslik in basliklar)
        {
            int index = tablo.Columns.Add(baslik, baslik);
            DataGridViewColumn sutun = tablo.Columns[index];
            (sutun.FillWeight, sutun.MinimumWidth) = baslik switch
            {
                "Kitap" => (175, 135),
                "Yazar" => (145, 105),
                "Tür" => (103, 96),
                "ISBN" => (105, 118),
                "Yayınevi" => (110, 90),
                "Rafta" or "Toplam" => (55, 65),
                "Kitap No" or "Üye" => (85, 76),
                _ => (92, 92)
            };
            if (baslik is "Rafta" or "Toplam")
            {
                sutun.ValueType = typeof(int);
                sutun.DefaultCellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                sutun.HeaderCell.Style.Alignment = DataGridViewContentAlignment.MiddleCenter;
            }
        }

        int fareSatiri = -1;
        void FareSatiriniAyarla(int yeni)
        {
            if (fareSatiri == yeni)
                return;

            int eski = fareSatiri;
            fareSatiri = yeni;
            if (eski >= 0 && eski < tablo.Rows.Count)
                tablo.InvalidateRow(eski);
            if (yeni >= 0 && yeni < tablo.Rows.Count)
                tablo.InvalidateRow(yeni);
        }

        tablo.CellMouseEnter += (_, e) => FareSatiriniAyarla(e.RowIndex);
        tablo.MouseLeave += (_, _) => FareSatiriniAyarla(-1);
        tablo.RowsRemoved += (_, _) => FareSatiriniAyarla(-1);
        tablo.CellPainting += (_, e) =>
        {
            if (e.ColumnIndex < 0)
                return;
            if (e.RowIndex == -1)
            {
                e.Paint(e.ClipBounds, e.PaintParts);
                using var cizgi = new Pen(Color.FromArgb(112, 148, 130));
                int x = e.CellBounds.Right - 1;
                e.Graphics!.DrawLine(cizgi, x, e.CellBounds.Top + 6, x, e.CellBounds.Bottom - 6);
                e.Handled = true;
            }
            else if (e.RowIndex == fareSatiri && !SystemInformation.HighContrast &&
                     (e.State & DataGridViewElementStates.Selected) == 0)
            {
                const DataGridViewPaintParts icerik = DataGridViewPaintParts.ContentForeground |
                    DataGridViewPaintParts.ContentBackground | DataGridViewPaintParts.ErrorIcon |
                    DataGridViewPaintParts.Focus;
                e.Paint(e.ClipBounds, e.PaintParts & ~icerik);
                using var vurgu = new SolidBrush(Color.FromArgb(31, 79, 151, 108));
                var alan = new Rectangle(e.CellBounds.X, e.CellBounds.Y, e.CellBounds.Width - 1, e.CellBounds.Height - 1);
                e.Graphics!.FillRectangle(vurgu, Rectangle.Intersect(alan, e.ClipBounds));
                e.Paint(e.ClipBounds, e.PaintParts & icerik);
                e.Handled = true;
            }
        };

        return tablo;
    }
}

internal sealed class GolgeliKenar : Panel
{
    public GolgeliKenar(Control icerik)
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        Dock = DockStyle.Fill;
        Padding = new Padding(7, 7, 12, 12);
        icerik.Dock = DockStyle.Fill;
        Controls.Add(icerik);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (ClientSize.Width <= 12 || ClientSize.Height <= 12)
            return;

        var kenar = new Rectangle(2, 2, ClientSize.Width - 10, ClientSize.Height - 10);
        for (int ofset = 4; ofset >= 1; ofset--)
        {
            var golge = kenar;
            golge.Offset(ofset, ofset);
            using var firca = new SolidBrush(Color.FromArgb(10, 27, 54, 42));
            e.Graphics.FillRectangle(firca, golge);
        }

        e.Graphics.FillRectangle(Brushes.White, kenar);
        using var kalem = new Pen(PanelTasarimi.Kenar);
        e.Graphics.DrawRectangle(kalem, kenar);
    }
}
