using System.Drawing.Drawing2D;

namespace Kutuphane.WinForms;

// Düğme davranışını koruyarak yuvarlak kenarı, odak göstergesini ve fare geçişini çizer.
public sealed class YuvarlakDugme : Button
{
    private readonly System.Windows.Forms.Timer gecis = new() { Interval = 15 };
    private bool uzerinde;
    private bool basili;
    private float vurgu;

    public YuvarlakDugme()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
            ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw | ControlStyles.Opaque, true);
        FlatStyle = FlatStyle.Flat;
        UseVisualStyleBackColor = false;
        gecis.Tick += (_, _) =>
        {
            float hedef = Enabled && uzerinde ? 1F : 0F;
            vurgu = hedef > vurgu ? Math.Min(hedef, vurgu + .125F) : Math.Max(hedef, vurgu - .125F);
            if (vurgu == hedef)
                gecis.Stop();
            Invalidate();
        };
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        uzerinde = true;
        HoverGuncelle();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        uzerinde = false;
        HoverGuncelle();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Left)
        {
            basili = true;
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        basili = false;
        Invalidate();
        base.OnMouseUp(e);
    }

    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        basili = false;
        base.OnMouseCaptureChanged(e);
        Invalidate();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.KeyCode == Keys.Space)
        {
            basili = true;
            Invalidate();
        }
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        basili = false;
        Invalidate();
        base.OnKeyUp(e);
    }

    protected override void OnGotFocus(EventArgs e)
    {
        base.OnGotFocus(e);
        Invalidate();
    }

    protected override void OnLostFocus(EventArgs e)
    {
        basili = false;
        base.OnLostFocus(e);
        Invalidate();
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        HoverGuncelle();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        // Yuvarlak köşeler dahil çizim alanının tamamını arka plan rengiyle doldur.
        using var zemin = new SolidBrush(Parent?.BackColor ?? SystemColors.Control);
        e.Graphics.FillRectangle(zemin, ClientRectangle);
        if (Width < 8 || Height < 8)
            return;

        float olcek = DeviceDpi / 96F;
        float bosluk = Math.Max(2F, olcek * 1.5F);
        var kenar = new RectangleF(bosluk, bosluk, Width - 2F * bosluk, Height - 2F * bosluk);
        if (kenar.Width <= 0 || kenar.Height <= 0)
            return;

        float yaricap = Math.Min(10F * olcek, Math.Min(kenar.Width, kenar.Height) / 2F);
        bool yuksekKontrast = SystemInformation.HighContrast;
        bool koyuDugme = BackColor.GetBrightness() < .45F;
        Color dolgu = YuksekKontrastRengi(BackColor, yuksekKontrast, basili ? SystemColors.Highlight : SystemColors.Control);
        Color yazi = YuksekKontrastRengi(ForeColor, yuksekKontrast, basili ? SystemColors.HighlightText : SystemColors.ControlText);
        Color cizgi = FlatAppearance.BorderColor.IsEmpty ? PanelTasarimi.Kenar : FlatAppearance.BorderColor;

        if (yuksekKontrast)
        {
            cizgi = SystemColors.WindowText;
            if (!Enabled)
                yazi = SystemColors.GrayText;
        }
        else if (!Enabled)
        {
            dolgu = Color.FromArgb(238, 240, 236);
            yazi = Color.FromArgb(108, 118, 112);
            cizgi = PanelTasarimi.Kenar;
        }
        else
        {
            Color hover = !FlatAppearance.MouseOverBackColor.IsEmpty ? FlatAppearance.MouseOverBackColor
                : koyuDugme ? Karistir(dolgu, Color.White, .17F) : Color.FromArgb(220, 236, 226);
            dolgu = Karistir(dolgu, hover, vurgu);
            if (basili)
                dolgu = Karistir(dolgu, Color.Black, .12F);
        }

        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var sekil = YuvarlakKenar(kenar, yaricap);
        using var firca = new SolidBrush(dolgu);
        using var kalem = new Pen(cizgi, olcek);
        e.Graphics.FillPath(firca, sekil);
        e.Graphics.DrawPath(kalem, sekil);

        if (Focused && ShowFocusCues)
        {
            kenar.Inflate(-3F * olcek, -3F * olcek);
            if (kenar.Width > 2 && kenar.Height > 2)
            {
                using var odak = YuvarlakKenar(kenar, Math.Min(yaricap / 2, Math.Min(kenar.Width, kenar.Height) / 2));
                using var odakKalemi = new Pen(yazi) { DashStyle = DashStyle.Dot };
                e.Graphics.DrawPath(odakKalemi, odak);
            }
        }

        var yaziAlani = Rectangle.Inflate(ClientRectangle, -(int)(8 * olcek), 0);
        yaziAlani.X += Padding.Left;
        yaziAlani.Width -= Padding.Horizontal;
        var hizalama = TextAlign switch
        {
            ContentAlignment.MiddleLeft => TextFormatFlags.Left,
            ContentAlignment.MiddleRight => TextFormatFlags.Right,
            _ => TextFormatFlags.HorizontalCenter
        };
        if (yaziAlani.Width > 0)
            TextRenderer.DrawText(e.Graphics, Text, Font, yaziAlani, yazi,
                hizalama | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            gecis.Dispose();
        base.Dispose(disposing);
    }

    private void HoverGuncelle()
    {
        if (SystemInformation.IsMenuAnimationEnabled && Enabled && !SystemInformation.HighContrast)
            gecis.Start();
        else
        {
            gecis.Stop();
            vurgu = Enabled && uzerinde ? 1F : 0F;
            Invalidate();
        }
    }

    private static Color YuksekKontrastRengi(Color normal, bool yuksekKontrast, Color sistem) =>
        yuksekKontrast ? sistem : normal;

    private static Color Karistir(Color ilk, Color son, float oran) => Color.FromArgb(
        (int)(ilk.R + (son.R - ilk.R) * oran), (int)(ilk.G + (son.G - ilk.G) * oran),
        (int)(ilk.B + (son.B - ilk.B) * oran));

    internal static GraphicsPath YuvarlakKenar(RectangleF alan, float yaricap)
    {
        var yol = new GraphicsPath();
        float cap = yaricap * 2F;
        yol.AddArc(alan.Left, alan.Top, cap, cap, 180, 90);
        yol.AddArc(alan.Right - cap, alan.Top, cap, cap, 270, 90);
        yol.AddArc(alan.Right - cap, alan.Bottom - cap, cap, cap, 0, 90);
        yol.AddArc(alan.Left, alan.Bottom - cap, cap, cap, 90, 90);
        yol.CloseFigure();
        return yol;
    }
}
