using System.Drawing.Drawing2D;

namespace Kutuphane.WinForms;

// Standart seçim kutusunun klavye davranışını koruyup kapalı alanı ve liste satırlarını çizer.
internal sealed class YuvarlakSecimKutusu : ComboBox
{
    private static readonly Color Zemin = Color.FromArgb(233, 241, 235);
    private static readonly Color Kenar = Color.FromArgb(91, 122, 104);

    internal YuvarlakSecimKutusu()
    {
        DropDownStyle = ComboBoxStyle.DropDownList;
        DrawMode = DrawMode.OwnerDrawFixed;
        Font = PanelTasarimi.VurguluYazi;
        ItemHeight = 28;
        DropDownWidth = 220;
        MaxDropDownItems = 9;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

        SelectedIndexChanged += (_, _) => Invalidate();
        DropDown += (_, _) =>
        {
            DropDownWidth = Math.Max(Width, (int)(220F * DeviceDpi / 96F));
            Invalidate();
        };
        DropDownClosed += (_, _) => Invalidate();
        GotFocus += (_, _) => Invalidate();
        LostFocus += (_, _) => Invalidate();
        MouseEnter += (_, _) => Invalidate();
        MouseLeave += (_, _) => Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
        float olcek = DeviceDpi / 96F;
        var alan = RectangleF.Inflate(ClientRectangle, -2F * olcek, -2F * olcek);
        if (alan.Width <= 0 || alan.Height <= 0)
            return;

        bool yuksekKontrast = SystemInformation.HighContrast;
        bool vurgu = Focused || DroppedDown || ClientRectangle.Contains(PointToClient(Cursor.Position));
        Color yazi = yuksekKontrast ? SystemColors.WindowText : PanelTasarimi.Yesil;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var yol = YuvarlakDugme.YuvarlakKenar(alan, Math.Min(10F * olcek, Math.Min(alan.Width, alan.Height) / 2F));
        using var dolgu = new SolidBrush(yuksekKontrast ? SystemColors.Window : Zemin);
        using var kalem = new Pen(vurgu || yuksekKontrast ? yazi : Kenar, (vurgu ? 2F : 1.3F) * olcek);
        e.Graphics.FillPath(dolgu, yol);
        e.Graphics.DrawPath(kalem, yol);

        var metinAlani = Rectangle.FromLTRB((int)(11 * olcek), 0, Math.Max((int)(11 * olcek), Width - (int)(28 * olcek)), Height);
        TextRenderer.DrawText(e.Graphics, Text, Font, metinAlani, yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

        float x = Width - 16F * olcek;
        float y = Height / 2F;
        float yon = DroppedDown ? -1F : 1F;
        using var ok = new Pen(yazi, 1.8F * olcek) { LineJoin = LineJoin.Round };
        e.Graphics.DrawLines(ok, new PointF[]
        {
            new(x - 4F * olcek, y - 2F * olcek * yon),
            new(x, y + 2F * olcek * yon),
            new(x + 4F * olcek, y - 2F * olcek * yon)
        });
    }

    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= Items.Count)
            return;

        bool secili = (e.State & DrawItemState.Selected) != 0;
        bool yuksekKontrast = SystemInformation.HighContrast;
        Color zemin = secili ? (yuksekKontrast ? SystemColors.Highlight : PanelTasarimi.Yesil) : SystemColors.Window;
        Color yazi = secili ? (yuksekKontrast ? SystemColors.HighlightText : Color.White) : SystemColors.WindowText;
        using var dolgu = new SolidBrush(zemin);
        e.Graphics.FillRectangle(dolgu, e.Bounds);
        var metinAlani = Rectangle.Inflate(e.Bounds, -(int)(10F * DeviceDpi / 96F), 0);
        TextRenderer.DrawText(e.Graphics, GetItemText(Items[e.Index]), Font, metinAlani, yazi,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        e.DrawFocusRectangle();
    }
}
