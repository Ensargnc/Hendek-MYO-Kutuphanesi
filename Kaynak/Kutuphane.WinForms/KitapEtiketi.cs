using System.Drawing.Printing;
using Kutuphane.Core;

namespace Kutuphane.WinForms;

// Seçili kopyanın kitap adını, numarasını ve barkodunu yazdırma önizlemesine çizer.
internal static class KitapEtiketi
{
    internal static void Onizle(IWin32Window sahip, KopyaDurumKaydi kopya)
    {
        var desen = KitapBarkodu.Code39(kopya.DemirbasKodu) ??
            throw new InvalidOperationException("Bu Kitap No barkoda çevrilemiyor. Etiket için büyük Latin harfleri, rakam ve Code 39 işaretleri kullanılabilir.");
        using var belge = new PrintDocument { DocumentName = $"Kitap Etiketi - {kopya.DemirbasKodu}" };
        using var baslik = new Font("Segoe UI", 11F, FontStyle.Bold);
        using var kod = new Font("Segoe UI", 10F);
        using var bicim = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        belge.PrintPage += (_, e) =>
        {
            if (e.Graphics is not { } grafik)
                return;
            const float sessizAlan = 12;
            float genislik = desen.Sum() + 2 * sessizAlan;
            var alan = e.MarginBounds;
            if (alan.Width < genislik || alan.Height < 96)
                throw new InvalidOperationException("Seçili kâğıt etikete sığmıyor. Daha büyük bir kâğıt boyutu seç.");

            grafik.DrawString(kopya.Kitap, baslik, Brushes.Black,
                new RectangleF(alan.Left, alan.Top, genislik, 24), bicim);
            float x = alan.Left + sessizAlan;
            for (int i = 0; i < desen.Length; i++)
            {
                if (i % 2 == 0)
                    grafik.FillRectangle(Brushes.Black, x, alan.Top + 26, desen[i], 48);
                x += desen[i];
            }
            grafik.DrawString(kopya.DemirbasKodu, kod, Brushes.Black, alan.Left + sessizAlan, alan.Top + 78);
        };
        using var pencere = new PrintPreviewDialog
        {
            Document = belge, Text = "Kitap Etiketi Önizleme", ClientSize = new Size(800, 620),
            StartPosition = FormStartPosition.CenterParent
        };
        pencere.ShowDialog(sahip);
    }
}
