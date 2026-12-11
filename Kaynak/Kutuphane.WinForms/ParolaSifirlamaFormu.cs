using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Yeni parolayı alır. Ekranı açan işlem, hangi parola kuralının uygulanacağını belirler.
internal sealed class ParolaSifirlamaFormu : Form
{
    internal ParolaSifirlamaFormu(UyeHesaplari hesaplar, Uye yonetici, YoneticiUyeSatiri uye)
        : this("Parolayı Sıfırla", $"{uye.AdSoyad} · {uye.KullaniciAdi}", "Kaydedince eski parola geçersiz olur.",
            (parola, onay) => hesaplar.ParolaSifirla(yonetici.Id, uye.Id, parola, onay))
    {
    }

    internal ParolaSifirlamaFormu(string baslik, string hesap, string aciklama, Func<string, string, string?> sifirla,
        string? ekAlan = null, Func<string, string, string, string?>? ekAlanlaKaydet = null)
    {
        int kaydir = ekAlan is null ? 0 : 1;
        Text = baslik;
        ClientSize = new Size(455, 325 + 62 * kaydir);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MinimizeBox = false;
        MaximizeBox = false;
        BackColor = PanelTasarimi.Krem;
        Font = new Font("Segoe UI", 11F);

        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 6 + kaydir, ColumnCount = 1 };
        foreach (int yukseklik in kaydir == 0 ? new[] { 34, 37, 62, 62, 35, 45 } : new[] { 34, 37, 62, 62, 62, 35, 45 })
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, yukseklik));
        panel.Controls.Add(new Label
        {
            Text = hesap, Dock = DockStyle.Fill,
            Font = PanelTasarimi.VurguluYazi, AutoEllipsis = true
        }, 0, 0);
        panel.Controls.Add(new Label { Text = aciklama, Dock = DockStyle.Fill }, 0, 1);
        var parola = new TextBox { MaxLength = 128, UseSystemPasswordChar = true };
        var onay = new TextBox { MaxLength = 128, UseSystemPasswordChar = true };
        var ek = new TextBox { MaxLength = 128, UseSystemPasswordChar = true };
        if (ekAlan is not null)
            UyeKayitFormu.Alan(panel, ekAlan, ek, 0, 2, parolaAlani: true);
        UyeKayitFormu.Alan(panel, "Yeni parola (en az 8 karakter)", parola, 0, 2 + kaydir, parolaAlani: true);
        UyeKayitFormu.Alan(panel, "Yeni parolayı onayla", onay, 0, 3 + kaydir, parolaAlani: true);
        var durum = new Label { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(143, 42, 39) };
        panel.Controls.Add(durum, 0, 4 + kaydir);
        var kaydet = new YuvarlakDugme
        {
            Text = "Yeni Parolayı Kaydet", Dock = DockStyle.Fill, BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi
        };
        kaydet.Click += (_, _) =>
        {
            try
            {
                string? hata = ekAlanlaKaydet is null ? sifirla(parola.Text, onay.Text)
                    : ekAlanlaKaydet(ek.Text, parola.Text, onay.Text);
                if (hata is null)
                    DialogResult = DialogResult.OK;
                else
                    durum.Text = hata;
            }
            catch (SqliteException)
            {
                durum.Text = "Parola değiştirilemedi. Tekrar dene.";
            }
        };
        panel.Controls.Add(kaydet, 0, 5 + kaydir);
        Controls.Add(panel);
        AcceptButton = kaydet;
    }

    internal static void KendiParolasiniDegistir(IWin32Window sahip, UyeHesaplari hesaplar, Uye uye)
    {
        using var pencere = new ParolaSifirlamaFormu("Parolamı Değiştir", uye.KullaniciAdi,
            "Yeni parolanı belirlemek için mevcut parolanı yaz.", (_, _) => null,
            "Mevcut parola", (mevcut, yeni, onay) => hesaplar.ParolaDegistir(uye, mevcut, yeni, onay));
        pencere.ShowDialog(sahip);
    }
}
