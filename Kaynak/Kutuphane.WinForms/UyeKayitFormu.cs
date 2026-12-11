using System.Globalization;
using Kutuphane.Core;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Üye kaydı ve profil düzenlemesi aynı alan düzenini kullanır. Kayıt kurallarını hesap hizmeti uygular.
internal sealed class UyeKayitFormu : Form
{
    private readonly TextBox ad = new() { MaxLength = 100 };
    private readonly TextBox kullanici = new() { MaxLength = 40 };
    private readonly TextBox eposta = new() { MaxLength = 254 };
    private readonly TextBox telefon = new() { MaxLength = 26 };
    private readonly MaskedTextBox dogum = new()
    {
        Mask = @"00\.00\.0000", Culture = CultureInfo.InvariantCulture,
        TextMaskFormat = MaskFormat.IncludeLiterals, HidePromptOnLeave = false, PromptChar = ' '
    };
    private readonly TextBox adres = new() { MaxLength = 300, Multiline = true, ScrollBars = ScrollBars.Vertical };
    private readonly TextBox parola = new() { MaxLength = 128, UseSystemPasswordChar = true };
    private readonly TextBox onay = new() { MaxLength = 128, UseSystemPasswordChar = true };
    private readonly Label durum = new() { Dock = DockStyle.Fill, ForeColor = Color.FromArgb(143, 42, 39) };

    internal string KullaniciAdi => kullanici.Text.Trim();
    internal string AdSoyad => ad.Text.Trim();

    internal UyeKayitFormu(UyeHesaplari hesaplar, bool yoneticidenKayit = false)
        : this(hesaplar, yoneticidenKayit, null, null, null)
    {
    }

    internal UyeKayitFormu(UyeHesaplari hesaplar, int yoneticiId, int uyeId, UyeDetayi mevcut)
        : this(hesaplar, true, yoneticiId, uyeId, mevcut)
    {
    }

    private UyeKayitFormu(UyeHesaplari hesaplar, bool yoneticidenKayit, int? yoneticiId, int? uyeId, UyeDetayi? mevcut)
    {
        bool duzenle = mevcut is not null;
        string ekranBasligi = duzenle ? "Üyeyi Düzenle" : yoneticidenKayit ? "Üye Ekle" : "Üye Ol";
        Text = yoneticidenKayit ? ekranBasligi : "Hendek MYO Kütüphanesi · Üye Ol";
        ClientSize = new Size(660, duzenle ? 426 : 495);
        MinimumSize = new Size(600, duzenle ? 440 : 505);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        BackColor = PanelTasarimi.Krem;
        Font = new Font("Segoe UI", 11F);
        var duzen = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(22), ColumnCount = 2, RowCount = 7
        };
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 51));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 62));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 91));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, duzenle ? 0 : 62));
        duzen.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));

        var baslik = new Label
        {
            Text = ekranBasligi, Dock = DockStyle.Fill, Font = new Font("Georgia", 24F),
            ForeColor = PanelTasarimi.Yesil
        };
        duzen.Controls.Add(baslik, 0, 0);
        duzen.SetColumnSpan(baslik, 2);
        Alan(duzen, "Ad soyad", ad, 0, 1, ipucu: "Adınızı ve soyadınızı girin");
        Alan(duzen, "Kullanıcı adı", kullanici, 1, 1, ipucu: "Kullanıcı adınızı girin");
        Alan(duzen, "E-posta", eposta, 0, 2, ipucu: "E-posta adresinizi girin");
        Alan(duzen, "Telefon numarası", telefon, 1, 2, ipucu: "Telefon numaranızı girin");
        Alan(duzen, "Doğum tarihi (GG.AA.YYYY)", dogum, 0, 3, ipucu: "GG.AA.YYYY");
        Alan(duzen, "Adres (isteğe bağlı)", adres, 1, 3, ipucu: "Adresinizi girin");
        if (mevcut is not null)
        {
            ad.Text = mevcut.AdSoyad;
            kullanici.Text = mevcut.KullaniciAdi;
            kullanici.ReadOnly = true;
            eposta.Text = mevcut.Eposta ?? "";
            telefon.Text = mevcut.Telefon ?? "";
            dogum.Text = mevcut.DogumTarihi?.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture) ?? "";
            adres.Text = mevcut.Adres ?? "";
        }
        else
        {
            Alan(duzen, "Parola (en az 8 karakter)", parola, 0, 4, parolaAlani: true, ipucu: "Parolanızı girin");
            Alan(duzen, "Parolayı onayla", onay, 1, 4, parolaAlani: true, ipucu: "Parolanızı tekrar girin");
        }
        duzen.Controls.Add(durum, 0, 5);
        duzen.SetColumnSpan(durum, 2);
        var kaydet = new YuvarlakDugme
        {
            Text = duzenle ? "Değişiklikleri Kaydet" : yoneticidenKayit ? "Üyeyi Kaydet" : "Kayıt Ol", Dock = DockStyle.Fill, BackColor = PanelTasarimi.Yesil,
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
        };
        kaydet.Click += (_, _) => Kaydet(hesaplar, yoneticiId, uyeId);
        var vazgec = new YuvarlakDugme
        {
            Text = "Vazgeç", Dock = DockStyle.Fill, BackColor = Color.FromArgb(54, 76, 66),
            ForeColor = Color.White, Font = PanelTasarimi.VurguluYazi,
            DialogResult = DialogResult.Cancel, Cursor = Cursors.Hand
        };
        vazgec.FlatAppearance.BorderColor = vazgec.BackColor;
        duzen.Controls.Add(vazgec, 0, 6);
        duzen.Controls.Add(kaydet, 1, 6);
        Controls.Add(duzen);
        AcceptButton = kaydet;
        CancelButton = vazgec;
    }

    private void Kaydet(UyeHesaplari hesaplar, int? yoneticiId, int? uyeId)
    {
        bool duzenle = uyeId.HasValue;
        DateOnly? tarih = null;
        if (!duzenle || dogum.Text.Any(char.IsAsciiDigit))
        {
            if (!dogum.MaskCompleted || !DateOnly.TryParseExact(dogum.Text, "dd.MM.yyyy",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var dogumTarihi))
            {
                durum.Text = "Doğum tarihini GG.AA.YYYY biçiminde yaz.";
                dogum.Focus();
                return;
            }
            tarih = dogumTarihi;
        }

        try
        {
            string? hata;
            if (yoneticiId.HasValue && uyeId.HasValue)
            {
                var profil = new UyeProfilDegisikligi(ad.Text, eposta.Text, telefon.Text, tarih, adres.Text);
                hata = hesaplar.ProfiliGuncelle(yoneticiId.Value, uyeId.Value, profil);
            }
            else
            {
                var uye = new UyeKaydi(ad.Text, kullanici.Text, eposta.Text, telefon.Text, tarih!.Value, adres.Text);
                hata = hesaplar.Kaydet(uye, parola.Text, onay.Text);
            }

            if (hata is null)
                DialogResult = DialogResult.OK;
            else
                durum.Text = hata;
        }
        catch (SqliteException)
        {
            durum.Text = duzenle ? "Değişiklik kaydedilemedi. Tekrar dene." : "Kayıt tamamlanamadı. Tekrar dene.";
        }
    }

    internal static void Alan(TableLayoutPanel duzen, string etiket, TextBoxBase alan, int sutun, int satir,
        bool parolaAlani = false, string? ipucu = null)
    {
        alan.AccessibleName = etiket;
        var kutu = new Panel { Dock = DockStyle.Fill, Margin = new Padding(3, 0, 10, 0) };
        var cerceve = new YuvarlakGirisAlani { Dock = DockStyle.Top, Height = alan.Multiline ? 64 : 38 };
        var goz = parolaAlani && alan is TextBox parola ? new ParolaGozu(parola) { Size = new Size(32, 26), TabIndex = 1 } : null;
        alan.BorderStyle = BorderStyle.None;
        alan.BackColor = Color.White;
        alan.TabIndex = 0;
        cerceve.Controls.Add(alan);
        cerceve.Click += (_, _) => alan.Focus();
        if (goz is not null)
        {
            goz.FlatAppearance.BorderSize = 0;
            cerceve.Controls.Add(goz);
        }
        void AlanlariHizala()
        {
            int kenar = (int)Math.Ceiling(10F * cerceve.DeviceDpi / 96F);
            int sag = cerceve.ClientSize.Width - kenar;
            if (goz is not null)
            {
                goz.Location = new Point(sag - goz.Width, (cerceve.Height - goz.Height) / 2);
                sag = goz.Left - 3;
            }
            int yukseklik = alan.Multiline ? Math.Max(1, cerceve.Height - 2 * kenar) : alan.PreferredHeight;
            alan.SetBounds(kenar, (cerceve.Height - yukseklik) / 2, Math.Max(1, sag - kenar), yukseklik);
        }
        cerceve.Resize += (_, _) => AlanlariHizala();
        AlanlariHizala();
        if (ipucu is not null)
            cerceve.IpucuEkle(alan, ipucu);
        kutu.Controls.Add(cerceve);
        kutu.Controls.Add(new Label
        {
            Text = etiket, Dock = DockStyle.Top, Height = 23, ForeColor = PanelTasarimi.Yesil
        });
        duzen.Controls.Add(kutu, sutun, satir);
    }
}
