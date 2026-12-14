using System.Globalization;
using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Üyenin katalog, kendi ödünçleri ve rezervasyon ekranlarını bir araya getirir.
// internal bu formu WinForms projesi içinde tutar. sealed formdan yeni sınıf türetilmesini engeller. Form taban sınıfı pencere davranışını sağlar.
internal sealed class UyeFormu : Form
{
    private static readonly Color Yesil = PanelTasarimi.Yesil;
    private static readonly Color Krem = PanelTasarimi.Krem;
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private readonly TextBox arama = new()
    {
        PlaceholderText = "Kitap adı, yazar, yayınevi veya ISBN ara",
        AccessibleName = "Katalogda ara", Dock = DockStyle.Fill
    };
    private readonly ComboBox turFiltresi = PanelTasarimi.TurFiltresi();
    private readonly CheckBox sadeceRaftakiler = new()
    {
        Text = "Sadece raftakiler", Dock = DockStyle.Fill, ForeColor = Yesil, TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly Label katalogDurumu = new() { Dock = DockStyle.Fill };
    private readonly Label oduncDurumu = new() { Dock = DockStyle.Fill };
    private readonly DataGridView katalog = PanelTasarimi.Tablo("Kitap", "Yazar", "Tür", "Yayınevi", "ISBN", "Rafta", "Toplam");
    private readonly DataGridView oduncler = PanelTasarimi.Tablo("Kitap", "Kitap No", "Veriliş", "Son iade", "Teslim", "Durum");

    public UyeFormu(Uye uye, SqliteKutuphaneDeposu depo, UyeHesaplari? hesaplar = null)
    {
        Text = "Hendek MYO Kütüphanesi · Üye Paneli";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1040, 620);
        MinimumSize = new Size(750, 460);
        BackColor = Krem;
        Font = new Font("Segoe UI", 11F);

        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(24), RowCount = 3, ColumnCount = 1 };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 100));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        yerlesim.Controls.Add(Baslik(uye), 0, 0);

        var aramaSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 4 };
        aramaSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 84));
        aramaSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        aramaSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        aramaSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        aramaSatiri.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        arama.BorderStyle = BorderStyle.None;
        arama.PlaceholderText = "";
        aramaSatiri.Controls.Add(new Label
        {
            Text = "Kitap ara", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft,
            ForeColor = Yesil, Font = PanelTasarimi.VurguluYazi
        }, 0, 0);
        var aramaCercevesi = new YuvarlakGirisAlani
        {
            Anchor = AnchorStyles.Left | AnchorStyles.Right, Height = 39, Padding = new Padding(12, 8, 12, 5),
            Margin = new Padding(3, 0, 8, 0)
        };
        arama.Dock = DockStyle.Top;
        aramaCercevesi.Controls.Add(arama);
        aramaCercevesi.IpucuEkle(arama, "Kitap adı, yazar veya ISBN ara");
        aramaCercevesi.Click += (_, _) => arama.Focus();
        aramaSatiri.Controls.Add(aramaCercevesi, 1, 0);
        turFiltresi.Anchor = AnchorStyles.Left | AnchorStyles.Right;
        turFiltresi.Margin = new Padding(3, 0, 8, 0);
        aramaSatiri.Controls.Add(turFiltresi, 2, 0);
        aramaSatiri.Controls.Add(sadeceRaftakiler, 3, 0);
        var kitapSayfasi = SekmeIcerigi(katalog, katalogDurumu, aramaSatiri);
        var uzat = SayfaDugmesi("Süreyi Uzat");
        uzat.Dock = DockStyle.Left;
        DugmeyiBoya(uzat, true);
        var oduncSayfasi = SekmeIcerigi(oduncler, oduncDurumu, uzat);
        var sayfalar = new Panel { Dock = DockStyle.Fill };
        sayfalar.Controls.Add(kitapSayfasi);
        sayfalar.Controls.Add(oduncSayfasi);
        var menu = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(12, 0, 0, 0) };
        var kitapDugmesi = SayfaDugmesi("Kitap Kataloğu");
        var oduncDugmesi = SayfaDugmesi("Ödünçlerim");
        var rezervasyonDugmesi = SayfaDugmesi("Rezervasyonlarım");
        var ayirt = SayfaDugmesi("Kitabı Ayırt");
        ayirt.Dock = DockStyle.Fill;
        ayirt.Enabled = false;
        var secimSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 2) };
        secimSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        secimSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 142));
        secimSatiri.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        katalogDurumu.ForeColor = Yesil;
        katalogDurumu.TextAlign = ContentAlignment.MiddleLeft;
        katalogDurumu.AutoEllipsis = true;
        secimSatiri.Controls.Add(katalogDurumu, 0, 0);
        secimSatiri.Controls.Add(ayirt, 1, 0);
        kitapSayfasi.Controls.Add(secimSatiri, 0, 1);
        kitapSayfasi.RowStyles[1].Height = 50;
        var iptal = SayfaDugmesi("Rezervasyonu İptal Et");
        iptal.AutoSize = true;
        var rezervasyonlar = PanelTasarimi.Tablo("Kitap", "Sıra", "Durum");
        var rezervasyonDurumu = new Label { Dock = DockStyle.Fill };
        var rezervasyonSayfasi = SekmeIcerigi(rezervasyonlar, rezervasyonDurumu, iptal);
        sayfalar.Controls.Add(rezervasyonSayfasi);
        foreach (var dugme in new[] { ayirt, iptal })
            DugmeyiBoya(dugme, true);
        var ayrilanKitaplar = new HashSet<int>();
        KatalogKitabi? SeciliKitap() => katalog.SelectedRows.Count == 0 ? null : katalog.SelectedRows[0].Tag as KatalogKitabi;
        // Seçili kitabın raf durumuna göre ayırtma düğmesi etkinleşir. Depo kayıt anında durumu tekrar denetler.
        void KitapSeciminiGoster()
        {
            var kitap = SeciliKitap();
            bool ayrilmis = kitap is not null && ayrilanKitaplar.Contains(kitap.Id);
            ayirt.Enabled = kitap is { Rafta: 0, Toplam: > 0 } && !ayrilmis;
            katalogDurumu.Text = kitap switch
            {
                null => katalog.Rows.Count == 0 ? "Gösterilecek kitap yok." : "Ayırtma durumunu görmek için bir kitap seç.",
                _ when ayrilmis => $"{kitap.Ad} · Rezervasyonun var. Sıranı Rezervasyonlarım ekranında görebilirsin.",
                { Rafta: > 0 } => $"{kitap.Ad} · Rafta {kitap.Rafta} kopya var. Görevliden ödünç alabilirsin.",
                { Toplam: 0 } => $"{kitap.Ad} · Ayırt edilebilecek kopya yok.",
                _ => $"{kitap.Ad} · Tüm kopyalar ödünçte. Bu kitabı ayırtabilirsin."
            };
        }

        void RezervasyonlariYenile()
        {
            try
            {
                var kayitlar = depo.RezervasyonlariGetir(uye.Id);
                ayrilanKitaplar.Clear();
                rezervasyonlar.Rows.Clear();
                foreach (var kayit in kayitlar)
                {
                    ayrilanKitaplar.Add(kayit.KitapId);
                    int sira = rezervasyonlar.Rows.Add(kayit.Kitap, kayit.Sira, kayit.Hazir ? "Teslim almaya hazır" : "Sırada");
                    rezervasyonlar.Rows[sira].Tag = kayit.Id;
                }
                rezervasyonDurumu.Text = kayitlar.Count == 0 ? "Aktif rezervasyonun yok." : $"{kayitlar.Count} rezervasyon";
            }
            catch (SqliteException)
            {
                rezervasyonDurumu.Text = "Rezervasyonlar okunamadı.";
            }
        }

        void SayfayiGoster(int sayfa)
        {
            kitapSayfasi.Visible = sayfa == 0;
            oduncSayfasi.Visible = sayfa == 1;
            rezervasyonSayfasi.Visible = sayfa == 2;
            DugmeyiBoya(kitapDugmesi, sayfa == 0);
            DugmeyiBoya(oduncDugmesi, sayfa == 1);
            DugmeyiBoya(rezervasyonDugmesi, sayfa == 2);
            if (sayfa == 2)
                RezervasyonlariYenile();
            if (sayfa == 0 && SeciliKitap() is not null)
                KitapSeciminiGoster();
        }

        kitapDugmesi.Click += (_, _) => SayfayiGoster(0);
        oduncDugmesi.Click += (_, _) => SayfayiGoster(1);
        rezervasyonDugmesi.Click += (_, _) => SayfayiGoster(2);
        ayirt.Click += (_, _) =>
        {
            if (SeciliKitap() is not { } kitap)
            {
                katalogDurumu.Text = "Ayırt etmek için bir kitap seç.";
                return;
            }
            try
            {
                if (depo.KitapAyirt(uye.Id, kitap.Id))
                {
                    ayrilanKitaplar.Add(kitap.Id);
                    KitapSeciminiGoster();
                }
                else
                {
                    RezervasyonlariYenile();
                    if (ayrilanKitaplar.Contains(kitap.Id))
                        KitapSeciminiGoster();
                    else if (depo.KitapUyedeMi(uye.Id, kitap.Id))
                    {
                        ayirt.Enabled = false;
                        katalogDurumu.Text = $"{kitap.Ad} · Bu kitap zaten üzerinde.";
                    }
                    else
                    {
                        var guncel = depo.KitaplariGetir().FirstOrDefault(kayit => kayit.Id == kitap.Id);
                        if (katalog.SelectedRows.Count > 0)
                            katalog.SelectedRows[0].Tag = guncel;
                        KitapSeciminiGoster();
                        katalogDurumu.Text = guncel is { Rafta: > 0 }
                            ? $"{kitap.Ad} · Kitap yeniden rafta, ödünç alabilirsin."
                            : $"{kitap.Ad} · Şu anda ayırt edilemiyor.";
                    }
                }
            }
            catch (SqliteException) { katalogDurumu.Text = "Kitap ayrılamadı."; }
        };
        iptal.Click += (_, _) =>
        {
            if (rezervasyonlar.CurrentRow?.Tag is not int id)
                return;
            try
            {
                depo.RezervasyonuIptalEt(uye.Id, id);
                RezervasyonlariYenile();
            }
            catch (SqliteException) { rezervasyonDurumu.Text = "Rezervasyon iptal edilemedi."; }
        };
        menu.Controls.Add(kitapDugmesi);
        menu.Controls.Add(oduncDugmesi);
        menu.Controls.Add(rezervasyonDugmesi);
        if (hesaplar is not null)
        {
            var parola = SayfaDugmesi("Parolamı Değiştir");
            DugmeyiBoya(parola, false);
            parola.Click += (_, _) => ParolaSifirlamaFormu.KendiParolasiniDegistir(this, hesaplar, uye);
            menu.Controls.Add(parola);
        }
        yerlesim.Controls.Add(menu, 0, 1);
        yerlesim.Controls.Add(sayfalar, 0, 2);
        SayfayiGoster(0);
        Controls.Add(yerlesim);
        RezervasyonlariYenile();
        katalog.SelectionChanged += (_, _) => KitapSeciminiGoster();

        IReadOnlyList<KatalogKitabi> kitaplar = depo.KitaplariGetir();
        PanelTasarimi.TurFiltresiniDoldur(turFiltresi, kitaplar);
        turFiltresi.SelectedIndexChanged += (_, _) => KataloguGoster(kitaplar);
        arama.TextChanged += (_, _) => KataloguGoster(kitaplar);
        sadeceRaftakiler.CheckedChanged += (_, _) => KataloguGoster(kitaplar);
        KataloguGoster(kitaplar);

        DateOnly bugun = DateOnly.FromDateTime(DateTime.Today);
        void OduncleriYenile()
        {
        oduncler.Rows.Clear();
        var oduncKayitlari = depo.OduncleriGetir(uye.Id);
        foreach (UyeOduncKaydi kayit in oduncKayitlari)
        {
            string durum = kayit.Durum(bugun);
            int satir = oduncler.Rows.Add(kayit.Kitap, kayit.DemirbasKodu, kayit.Verilis.ToString("dd.MM.yyyy"),
                kayit.SonIade.ToString("dd.MM.yyyy"), kayit.Iade?.ToString("dd.MM.yyyy") ?? "—", durum);
            PanelTasarimi.DurumRengi(oduncler.Rows[satir].Cells["Durum"], durum);
        }

        oduncDurumu.Text = oduncler.Rows.Count == 0 ? "Henüz ödünç kaydın yok." : $"{oduncler.Rows.Count} ödünç kaydı";
        oduncDurumu.ForeColor = Yesil;
        oduncDugmesi.Text = "Ödünçlerim";
        int yaklasan = oduncKayitlari.Count(kayit => kayit.Iade is null && kayit.SonIade >= bugun && kayit.SonIade.DayNumber - bugun.DayNumber <= 2);
        int geciken = oduncKayitlari.Count(kayit => kayit.Iade is null && kayit.SonIade < bugun);
        if (yaklasan > 0 || geciken > 0)
        {
            var hatirlatma = new List<string>();
            if (geciken > 0) hatirlatma.Add($"{geciken} kitabın iadesi gecikti");
            if (yaklasan > 0) hatirlatma.Add($"{yaklasan} kitabın iadesi bugün veya önümüzdeki 2 gün içinde");
            oduncDurumu.Text = string.Join(" · ", hatirlatma);
            oduncDurumu.ForeColor = geciken > 0 ? Color.FromArgb(145, 45, 42) : Color.FromArgb(106, 63, 12);
            oduncDugmesi.Text = $"Ödünçlerim ({geciken + yaklasan})";
        }
        }
        uzat.Click += (_, _) =>
        {
            if (oduncler.SelectedRows.Count == 0)
            {
                oduncDurumu.Text = "Süresini uzatmak istediğin ödüncü seç.";
                return;
            }
            if (oduncler.SelectedRows[0].Cells["Kitap No"].Value is not string kod)
                return;
            try
            {
                if (depo.OduncSuresiniUzat(uye.Id, kod, DateOnly.FromDateTime(DateTime.Today)))
                {
                    OduncleriYenile();
                    oduncDurumu.Text = $"Son iade tarihi {depo.OduncAyarlariniGetir().UzatmaSuresiGun} gün uzatıldı.";
                }
                else
                    oduncDurumu.Text = "Uzatılamadı. İade, gecikme, önceki uzatma veya bekleyen rezervasyon durumunu kontrol et.";
            }
            catch (SqliteException) { oduncDurumu.Text = "Süre uzatılamadı. Tekrar dene."; }
        };
        OduncleriYenile();
    }

    private static YuvarlakDugme SayfaDugmesi(string metin) => new()
    {
        Text = metin, Size = new Size(150, 41), Margin = new Padding(0, 2, 8, 2),
        Font = PanelTasarimi.VurguluYazi, Cursor = Cursors.Hand
    };

    private static void DugmeyiBoya(YuvarlakDugme dugme, bool secili)
    {
        dugme.BackColor = secili ? Yesil : Color.White;
        dugme.ForeColor = secili ? Color.White : Yesil;
        dugme.FlatAppearance.BorderColor = secili ? PanelTasarimi.Altin : PanelTasarimi.Kenar;
        dugme.Invalidate();
    }

    private Control Baslik(Uye uye)
    {
        var baslik = new Panel { Dock = DockStyle.Fill };
        baslik.Controls.Add(new Label
        {
            Text = "Üye Paneli", Location = new Point(0, 0), AutoSize = true,
            Font = new Font("Georgia", 25F), ForeColor = Yesil
        });
        baslik.Controls.Add(new Label
        {
            Text = $"Hoş geldin, {uye.AdSoyad}", Location = new Point(3, 53),
            Size = new Size(540, 30), AutoEllipsis = true
        });
        var cikis = new YuvarlakDugme
        {
            Text = "Çıkış Yap", Dock = DockStyle.Right, Width = 115,
            FlatStyle = FlatStyle.Flat, BackColor = Yesil, ForeColor = Color.White
        };
        cikis.Click += (_, _) => Close();
        var butonAlani = new Panel { Dock = DockStyle.Right, Width = 120, Padding = new Padding(0, 18, 0, 34) };
        butonAlani.Controls.Add(cikis);
        baslik.Controls.Add(butonAlani);
        return baslik;
    }

    private void KataloguGoster(IReadOnlyList<KatalogKitabi> kitaplar) =>
        PanelTasarimi.TopluDoldur(katalog, () => KataloguDoldur(kitaplar));

    private void KataloguDoldur(IReadOnlyList<KatalogKitabi> kitaplar)
    {
        string metin = arama.Text.Trim();
        katalog.Rows.Clear();
        foreach (KatalogKitabi kitap in kitaplar)
        {
            if ((sadeceRaftakiler.Checked && kitap.Rafta == 0) || !PanelTasarimi.TurUygun(turFiltresi, kitap))
                continue;

            if (metin.Length == 0 || Turkce.IndexOf(kitap.Ad, metin, CompareOptions.IgnoreCase) >= 0 ||
                Turkce.IndexOf(kitap.Yazar, metin, CompareOptions.IgnoreCase) >= 0 ||
                (kitap.Yayinevi is not null && Turkce.IndexOf(kitap.Yayinevi, metin, CompareOptions.IgnoreCase) >= 0) ||
                kitap.Isbn?.Contains(metin, StringComparison.OrdinalIgnoreCase) == true)
            {
                int satir = katalog.Rows.Add(kitap.Ad, kitap.Yazar, kitap.Tur ?? "—", kitap.Yayinevi ?? "—", kitap.Isbn ?? "—", kitap.Rafta, kitap.Toplam);
                katalog.Rows[satir].Tag = kitap;
                PanelTasarimi.DurumRengi(katalog.Rows[satir].Cells["Rafta"], kitap.Rafta > 0 ? "Rafta" : "Rafta yok");
            }
        }

        katalog.ClearSelection();
        katalogDurumu.Text = kitaplar.Count == 0 ? "Henüz kataloğa kitap eklenmedi."
            : katalog.Rows.Count == 0 ? "Arama ve filtreye uygun kitap bulunamadı." : $"{katalog.Rows.Count} kitap";
    }

    private static TableLayoutPanel SekmeIcerigi(DataGridView liste, Label durum, Control? kutu = null)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(15), RowCount = 3, ColumnCount = 1
        };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, kutu is null ? 0 : 52));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        if (kutu is not null)
            panel.Controls.Add(kutu, 0, 0);
        panel.Controls.Add(durum, 0, 1);
        panel.Controls.Add(new GolgeliKenar(liste), 0, 2);
        return panel;
    }
}
