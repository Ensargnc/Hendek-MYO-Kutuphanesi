using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// İlk yöneticinin mevcut parolasını doğrulayıp tek kullanımlık kurtarma kodu oluşturmasını sağlar.
internal static class KurtarmaKoduFormu
{
    internal static void Ac(IWin32Window sahip, UyeHesaplari hesaplar, Uye uye)
    {
        using var pencere = new Form
        {
            Text = "Yönetici Kurtarma Kodu", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(550, 260), FormBorderStyle = FormBorderStyle.FixedDialog,
            ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false,
            BackColor = PanelTasarimi.Krem
        };
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 1, RowCount = 4 };
        foreach (int height in new[] { 45, 62, 54, 46 })
            panel.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
        var bilgi = new Label
        {
            Text = "Kodu güvenli bir yerde sakla. Yeni kod oluşturmak önceki kodu geçersiz kılar.",
            Dock = DockStyle.Fill, Font = PanelTasarimi.VurguluYazi
        };
        panel.Controls.Add(bilgi, 0, 0);
        var parola = new TextBox { UseSystemPasswordChar = true, MaxLength = 128 };
        UyeKayitFormu.Alan(panel, "Mevcut parola", parola, 0, 1, parolaAlani: true);
        var sonuc = new TextBox { ReadOnly = true, Dock = DockStyle.Top, AccessibleName = "Kurtarma kodu" };
        panel.Controls.Add(sonuc, 0, 2);
        var olustur = new YuvarlakDugme
        {
            Text = "Kodu Oluştur", Dock = DockStyle.Fill, BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi
        };
        olustur.Click += (_, _) =>
        {
            try
            {
                string? kod = hesaplar.KurtarmaKoduOlustur(uye, parola.Text);
                if (kod is null)
                {
                    bilgi.Text = "Mevcut parolanı kontrol et.";
                    return;
                }
                parola.Clear();
                sonuc.Text = kod;
                bilgi.Text = "Tek kullanımlık kodu kopyalayıp güvenli bir yerde sakla.";
                sonuc.Focus();
                sonuc.SelectAll();
                olustur.Enabled = false;
            }
            catch (SqliteException) { bilgi.Text = "Kurtarma kodu oluşturulamadı."; }
        };
        panel.Controls.Add(olustur, 0, 3);
        pencere.Controls.Add(panel);
        pencere.AcceptButton = olustur;
        pencere.ShowDialog(sahip);
    }
}
