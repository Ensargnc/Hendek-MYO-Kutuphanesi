using System.Drawing.Drawing2D;

namespace Kutuphane.WinForms;

// Metin kutusuna ortak çerçeve ve kutu boşken görünen ipucu ekler.
public sealed class YuvarlakGirisAlani : Panel
{
    private static readonly Font IpucuYazisi = new("Segoe UI", 10.5F);
    public YuvarlakGirisAlani()
    {
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Color.White;
    }

    internal void IpucuEkle(TextBoxBase kutu, string metin)
    {
        var ipucu = new Label
        {
            Text = metin, Font = IpucuYazisi, ForeColor = SystemColors.GrayText,
            BackColor = kutu.BackColor, TextAlign = ContentAlignment.MiddleLeft,
            Padding = Padding.Empty, Cursor = Cursors.IBeam, TabStop = false
        };
        void KonumuGuncelle(object? sender, EventArgs e)
        {
            int bosluk = (int)Math.Ceiling(3F * DeviceDpi / 96F);
            int yukseklik = Math.Min(kutu.Height, TextRenderer.MeasureText("Ag", IpucuYazisi).Height + 2);
            ipucu.SetBounds(kutu.Left + bosluk, kutu.Top, Math.Max(0, kutu.Width - bosluk), yukseklik);
        }
        void GorunurluguGuncelle(object? sender, EventArgs e) =>
            ipucu.Visible = kutu is MaskedTextBox maskeli
                ? (maskeli.MaskedTextProvider?.AssignedEditPositionCount ?? 0) == 0 : kutu.TextLength == 0;

        Controls.Add(ipucu);
        ipucu.BringToFront();
        ipucu.Click += (_, _) => kutu.Focus();
        kutu.TextChanged += GorunurluguGuncelle;
        kutu.SizeChanged += KonumuGuncelle;
        kutu.LocationChanged += KonumuGuncelle;
        KonumuGuncelle(null, EventArgs.Empty);
        GorunurluguGuncelle(null, EventArgs.Empty);
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        Invalidate();
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        Invalidate();
    }

    protected override void OnPaintBackground(PaintEventArgs e)
    {
        using var arkaPlan = new SolidBrush(Parent?.BackColor ?? SystemColors.Control);
        e.Graphics.FillRectangle(arkaPlan, ClientRectangle);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (Width < 8 || Height < 8)
            return;

        bool yuksekKontrast = SystemInformation.HighContrast;
        var alan = new RectangleF(2F, 2F, Width - 4F, Height - 4F);
        float olcek = DeviceDpi / 96F;
        float yaricap = Math.Min(10F * olcek, alan.Height / 2F);
        using var yol = YuvarlakDugme.YuvarlakKenar(alan, yaricap);
        using var dolgu = new SolidBrush(yuksekKontrast ? SystemColors.Window : BackColor);
        using var kenar = new Pen(yuksekKontrast ? SystemColors.WindowText
            : ContainsFocus ? PanelTasarimi.Yesil : Color.FromArgb(88, 112, 98), (ContainsFocus ? 2.5F : 2F) * olcek);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        e.Graphics.FillPath(dolgu, yol);
        e.Graphics.DrawPath(kenar, yol);
    }
}
