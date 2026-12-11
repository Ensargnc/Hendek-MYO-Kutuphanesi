using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Rezervasyonları, işlem geçmişini ve yetkiye bağlı yedekleme araçlarını gösterir.
internal sealed class YonetimIslemleriPaneli : TableLayoutPanel
{
    private readonly SqliteKutuphaneDeposu depo;
    private readonly int uyeId;
    private readonly DataGridView rezervasyonlar = PanelTasarimi.Tablo("Kitap", "Üye", "Sıra", "Durum");
    private readonly DataGridView gecmis = PanelTasarimi.Tablo("Tarih ve saat", "Görevli", "İşlem", "Ayrıntı");
    private readonly Label durum = new() { Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil };
    private readonly Panel icerik = new() { Dock = DockStyle.Fill };
    private readonly GolgeliKenar rezervasyonKart;
    private readonly GolgeliKenar gecmisKart;
    private bool gecmisAcik;

    internal YonetimIslemleriPaneli(SqliteKutuphaneDeposu depo, int uyeId, UyeRolu rol, Action oturumuKapat,
        Action parolaDegistir, Action? kurtarmaKodu, Action csvAktar)
    {
        this.depo = depo;
        this.uyeId = uyeId;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        ColumnCount = 1;
        RowCount = 3;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 98));
        RowStyles.Add(new RowStyle(SizeType.Absolute, 45));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var araclar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = true, AutoScroll = true };
        AracEkle("Rezervasyonlar", () => { gecmisAcik = false; Yenile(); });
        if (rol == UyeRolu.Yonetici)
        {
            AracEkle("İşlem Geçmişi", () => { gecmisAcik = true; Yenile(); });
            AracEkle("Ödünç Kuralları", OduncKurallariniDuzenle);
            AracEkle("Yedek Al", () => YedekAl());
            AracEkle("Geri Yükle", () => GeriYukle(oturumuKapat));
        }
        AracEkle("Yenile", Yenile);
        AracEkle("Toplu Kitap Aktar", csvAktar);
        AracEkle("Parolamı Değiştir", parolaDegistir);
        if (kurtarmaKodu is not null)
            AracEkle("Kurtarma Kodu", kurtarmaKodu);
        rezervasyonKart = new GolgeliKenar(rezervasyonlar);
        gecmisKart = new GolgeliKenar(gecmis);
        gecmis.Columns[3].FillWeight = 180;
        icerik.Controls.Add(gecmisKart);
        icerik.Controls.Add(rezervasyonKart);
        Controls.Add(araclar, 0, 0);
        Controls.Add(durum, 0, 1);
        Controls.Add(icerik, 0, 2);

        void AracEkle(string metin, Action eylem)
        {
            var dugme = new YuvarlakDugme
            {
                Text = metin, AutoSize = true, MinimumSize = new Size(105, 40), Font = PanelTasarimi.VurguluYazi,
                BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Cursor = Cursors.Hand
            };
            dugme.Click += (_, _) => eylem();
            araclar.Controls.Add(dugme);
        }
    }

    internal void Yenile()
    {
        rezervasyonKart.Visible = !gecmisAcik;
        gecmisKart.Visible = gecmisAcik;
        try
        {
            if (gecmisAcik)
            {
                gecmis.Rows.Clear();
                var kayitlar = depo.IslemGecmisiniGetir(uyeId);
                foreach (var kayit in kayitlar)
                    gecmis.Rows.Add(kayit.Zaman.ToString("dd.MM.yyyy HH:mm"), kayit.Gorevli, kayit.Islem, kayit.Ayrinti);
                durum.Text = kayitlar.Count == 0 ? "Henüz yönetim işlemi kaydedilmedi." : $"Son {kayitlar.Count} işlem";
            }
            else
            {
                rezervasyonlar.Rows.Clear();
                var kayitlar = depo.RezervasyonlariGetir();
                foreach (var kayit in kayitlar)
                    rezervasyonlar.Rows.Add(kayit.Kitap, kayit.Uye, kayit.Sira, kayit.Hazir ? "Teslim almaya hazır" : "Sırada");
                durum.Text = kayitlar.Count == 0 ? "Bekleyen rezervasyon yok." : $"{kayitlar.Count} rezervasyon";
            }
        }
        catch (SqliteException) { durum.Text = "Kayıtlar okunamadı."; }
        catch (UnauthorizedAccessException ex) { durum.Text = ex.Message; }
    }

    // Kitap limiti, ödünç süresi ve uzatma süresi bu pencereden değiştirilir. Değişiklik işlem geçmişine yazılır.
    private void OduncKurallariniDuzenle()
    {
        OduncAyarlari mevcut;
        try { mevcut = depo.OduncAyarlariniGetir(); }
        catch (SqliteException) { durum.Text = "Ödünç kuralları okunamadı."; return; }

        using var pencere = new Form
        {
            Text = "Ödünç Kuralları", ClientSize = new Size(460, 300),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Font, BackColor = PanelTasarimi.Krem
        };
        var alan = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(15), ColumnCount = 2 };
        alan.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        alan.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 110));

        NumericUpDown SayiAlani(string etiket, int deger, int enAz, int enCok, int satir)
        {
            alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
            alan.Controls.Add(new Label
            {
                Text = etiket, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = PanelTasarimi.Metin
            }, 0, satir);
            var sayi = new NumericUpDown
            {
                Minimum = enAz, Maximum = enCok, Value = Math.Clamp(deger, enAz, enCok),
                Anchor = AnchorStyles.Left | AnchorStyles.Right, AccessibleName = etiket, TextAlign = HorizontalAlignment.Right
            };
            alan.Controls.Add(sayi, 1, satir);
            return sayi;
        }

        var limit = SayiAlani("Bir üyenin tutabileceği en fazla kitap", mevcut.EnFazlaAcikOdunc,
            OduncAyarlari.LimitEnAz, OduncAyarlari.LimitEnCok, 0);
        var oduncSuresi = SayiAlani("Ödünç süresi (gün)", mevcut.OduncSuresiGun,
            OduncAyarlari.OduncSuresiEnAz, OduncAyarlari.OduncSuresiEnCok, 1);
        var uzatmaSuresi = SayiAlani("Süre uzatma (gün)", mevcut.UzatmaSuresiGun,
            OduncAyarlari.UzatmaSuresiEnAz, OduncAyarlari.UzatmaSuresiEnCok, 2);

        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var bilgi = new Label
        {
            Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Metin,
            Text = "Yeni kurallar bundan sonraki işlemlere uygulanır. Açık ödünçlerin tarihleri değişmez."
        };
        alan.Controls.Add(bilgi, 0, 3);
        alan.SetColumnSpan(bilgi, 2);

        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        var dugmeler = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.RightToLeft };
        var kaydet = new YuvarlakDugme
        {
            Text = "Kaydet", Size = new Size(120, 40), BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi
        };
        var varsayilan = new YuvarlakDugme
        {
            Text = "Varsayılana Dön", AutoSize = true, MinimumSize = new Size(140, 40), BackColor = Color.White,
            ForeColor = PanelTasarimi.Yesil, Font = PanelTasarimi.VurguluYazi
        };
        varsayilan.Click += (_, _) =>
        {
            limit.Value = OduncAyarlari.Varsayilan.EnFazlaAcikOdunc;
            oduncSuresi.Value = OduncAyarlari.Varsayilan.OduncSuresiGun;
            uzatmaSuresi.Value = OduncAyarlari.Varsayilan.UzatmaSuresiGun;
        };
        kaydet.Click += (_, _) =>
        {
            var yeni = new OduncAyarlari((int)limit.Value, (int)oduncSuresi.Value, (int)uzatmaSuresi.Value);
            try
            {
                depo.OduncAyarlariniKaydet(uyeId, yeni);
                pencere.DialogResult = DialogResult.OK;
            }
            catch (Exception ex) when (ex is SqliteException or UnauthorizedAccessException or InvalidDataException)
            {
                bilgi.ForeColor = Color.Maroon;
                bilgi.Text = ex is SqliteException ? "Kurallar kaydedilemedi. Tekrar dene." : ex.Message;
            }
        };
        dugmeler.Controls.Add(kaydet);
        dugmeler.Controls.Add(varsayilan);
        alan.Controls.Add(dugmeler, 0, 4);
        alan.SetColumnSpan(dugmeler, 2);
        pencere.Controls.Add(alan);
        pencere.AcceptButton = kaydet;

        if (pencere.ShowDialog(FindForm()) == DialogResult.OK)
            durum.Text = $"Ödünç kuralları kaydedildi: en fazla {limit.Value} kitap, " +
                $"{oduncSuresi.Value} gün ödünç, {uzatmaSuresi.Value} gün uzatma.";
    }

    private void YedekAl()
    {
        using var secici = new SaveFileDialog
        {
            Title = "Kütüphane Yedeğini Kaydet", Filter = "Parolalı yedek (*.mkbak)|*.mkbak|SQLite yedeği (*.db)|*.db",
            FileName = $"Hendek-MYO-Kutuphanesi-{DateTime.Now:yyyyMMdd-HHmm}", OverwritePrompt = true
        };
        if (secici.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        try
        {
            if (Path.GetExtension(secici.FileName).Equals(".mkbak", StringComparison.OrdinalIgnoreCase))
            {
                string? parola = YedekParolasiSor(true);
                if (parola is null) return;
                depo.ParolaliYedekAl(uyeId, secici.FileName, parola);
            }
            else
            {
                if (MessageBox.Show(FindForm(), "Bu biçim parola koruması içermez. Yedeği bu biçimde kaydedelim mi?",
                    "SQLite Yedeği", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
                    return;
                depo.YedekAl(uyeId, secici.FileName);
            }
            durum.Text = $"Yedek kaydedildi. {Path.GetFileName(secici.FileName)}";
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            durum.Text = ex is InvalidDataException ? ex.Message : "Yedek kaydedilemedi.";
        }
    }

    private void GeriYukle(Action oturumuKapat)
    {
        using var secici = new OpenFileDialog
        { Title = "Kütüphane Yedeğini Seç", Filter = "Kütüphane yedekleri (*.mkbak;*.db)|*.mkbak;*.db" };
        if (secici.ShowDialog(FindForm()) != DialogResult.OK)
            return;
        if (MessageBox.Show(FindForm(), $"“{Path.GetFileName(secici.FileName)}” geri yüklensin mi? Mevcut verilerin ayrıca yedeklenecek ve oturum kapanacak.",
            "Yedeği Geri Yükle", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        try
        {
            if (Path.GetExtension(secici.FileName).Equals(".mkbak", StringComparison.OrdinalIgnoreCase))
            {
                string? parola = YedekParolasiSor(false);
                if (parola is null) return;
                depo.ParolaliYedegiGeriYukle(uyeId, secici.FileName, parola);
            }
            else
                depo.YedegiGeriYukle(uyeId, secici.FileName);
            MessageBox.Show(FindForm(), "Yedek geri yüklendi. Devam etmek için yeniden giriş yap.", "Yedek Geri Yüklendi");
            oturumuKapat();
        }
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            durum.Text = ex is InvalidDataException ? ex.Message : "Yedek geri yüklenemedi.";
        }
    }

    internal string? YedekParolasiSor(bool yeni, string baslik = "Yedek Parolası")
    {
        using var pencere = new Form
        {
            Text = baslik, ClientSize = new Size(440, yeni ? 240 : 178),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            Font = Font, BackColor = PanelTasarimi.Krem
        };
        var alan = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(15), ColumnCount = 1 };
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        var parola = new TextBox { UseSystemPasswordChar = true, MaxLength = 128 };
        UyeKayitFormu.Alan(alan, yeni ? "Yedek parolası (en az 12 karakter)" : "Yedek parolası", parola, 0, 0, parolaAlani: true);
        using var onay = new TextBox { UseSystemPasswordChar = true, MaxLength = 128 };
        int satir = 1;
        if (yeni)
        {
            alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
            UyeKayitFormu.Alan(alan, "Yedek parolasını onayla", onay, 0, satir++, parolaAlani: true);
        }
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        var bilgi = new Label { Dock = DockStyle.Fill, ForeColor = Color.Maroon };
        alan.Controls.Add(bilgi, 0, satir++);
        var devam = new YuvarlakDugme
        {
            Text = "Devam Et", Dock = DockStyle.Fill, BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi
        };
        devam.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(parola.Text) || (yeni && (parola.TextLength < 12 || parola.Text != onay.Text)))
            {
                bilgi.Text = yeni ? "Parolalar eşleşmeli ve en az 12 karakter olmalı." : "Yedek parolasını gir.";
                return;
            }
            pencere.DialogResult = DialogResult.OK;
        };
        alan.Controls.Add(devam, 0, satir);
        pencere.Controls.Add(alan);
        pencere.AcceptButton = devam;
        return pencere.ShowDialog(FindForm()) == DialogResult.OK ? parola.Text : null;
    }
}
