using System.Drawing.Drawing2D;

namespace Kutuphane.WinForms;

// Bağlı metin kutusunun parola maskelemesini değiştirir.
internal sealed class ParolaGozu : Button
{
    private readonly TextBox parola;

    internal ParolaGozu(TextBox parola)
    {
        this.parola = parola;
        AccessibleName = "Parolayı göster";
        BackColor = Color.White;
        ForeColor = PanelTasarimi.Yesil;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = PanelTasarimi.Kenar;
        Cursor = Cursors.Hand;
        Width = 42;
        UseVisualStyleBackColor = false;
    }

    internal void Gizle()
    {
        parola.UseSystemPasswordChar = true;
        AccessibleName = "Parolayı göster";
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        parola.UseSystemPasswordChar = !parola.UseSystemPasswordChar;
        AccessibleName = parola.UseSystemPasswordChar ? "Parolayı göster" : "Parolayı gizle";
        Invalidate();
        base.OnClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        var x = ClientSize.Width / 2F;
        var y = ClientSize.Height / 2F;
        using var cizgi = new Pen(SystemInformation.HighContrast ? SystemColors.ControlText : ForeColor, 1.5F);
        using var sekil = new GraphicsPath();
        sekil.AddBezier(x - 9, y, x - 4, y - 7, x + 4, y - 7, x + 9, y);
        sekil.AddBezier(x + 9, y, x + 4, y + 7, x - 4, y + 7, x - 9, y);
        sekil.CloseFigure();
        e.Graphics.DrawPath(cizgi, sekil);
        e.Graphics.DrawEllipse(cizgi, x - 2.2F, y - 2.2F, 4.4F, 4.4F);
        if (!parola.UseSystemPasswordChar)
            e.Graphics.DrawLine(cizgi, x - 9, y + 7, x + 9, y - 7);
    }
}
