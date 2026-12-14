using System.Globalization;
using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Yönetim menüsünü ve işlem pencerelerini bağlar. Veritabanı işlemlerini depoya bırakır.
internal sealed class GorevliFormu : Form
{
    private static readonly Color Yesil = PanelTasarimi.Yesil;
    private readonly SqliteKutuphaneDeposu depo;
    private readonly int gorevliId;
    private Form? aktifIslemPenceresi;
    private OduncGecmisiPaneli? gecmisPaneli;
    private readonly ComboBox kitaplar = Secici("Kitap");
    private readonly ComboBox uyeler = Secici("Üye");
    private readonly ComboBox kopyalar = Secici("Raftaki kopya");
    private readonly ComboBox oduncler = Secici("Açık ödünç");
    private readonly ComboBox duzenlenecekKitap = Secici("Düzenlenecek kitap");
    private readonly TextBox duzenlenecekAd = new() { MaxLength = 180 };
    private readonly TextBox duzenlenecekYazar = new() { MaxLength = 120 };
    private readonly TextBox duzenlenecekIsbn = new() { MaxLength = 24 };
    private readonly TextBox ad = new() { MaxLength = 180 };
    private readonly TextBox yazar = new() { MaxLength = 120 };
    private readonly TextBox tur = new() { MaxLength = 60 };
    private readonly TextBox duzenlenecekTur = new() { MaxLength = 60 };
    private readonly TextBox yayinevi = new() { MaxLength = 120 };
    private readonly TextBox duzenlenecekYayinevi = new() { MaxLength = 120 };
    private readonly TextBox isbn = new() { MaxLength = 24 };
    private readonly TextBox kod = new() { MaxLength = 40, PlaceholderText = "Boş bırakılırsa kod üretilir" };
    private readonly DateTimePicker sonIade = new() { Format = DateTimePickerFormat.Short };
    private readonly Label durum = new() { Dock = DockStyle.Fill, ForeColor = Yesil };
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private IReadOnlyList<KatalogKitabi> katalogKayitlari = [];
    private IReadOnlyList<AcikOduncKaydi> acikOduncKayitlari = [];
    private readonly ComboBox katalogTurFiltresi = PanelTasarimi.TurFiltresi();
    private readonly TextBox katalogArama = new()
    {
        Dock = DockStyle.Top, BorderStyle = BorderStyle.None,
        PlaceholderText = "Kitap adı, yazar, yayınevi veya ISBN ara", AccessibleName = "Katalogda ara"
    };
    private readonly Label katalogBilgisi = new()
    {
        Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, ForeColor = PanelTasarimi.Metin
    };
    private readonly DataGridView katalog = PanelTasarimi.Tablo("Kitap", "Yazar", "Tür", "Yayınevi", "ISBN", "Rafta", "Toplam");
    private readonly YonetimOzetiPaneli ozet;

    public GorevliFormu(Uye uye, SqliteKutuphaneDeposu depo, UyeRolu rol, UyeHesaplari hesaplar)
    {
        this.depo = depo;
        gorevliId = uye.Id;
        ozet = new YonetimOzetiPaneli(id => IadePenceresiniAc(id));
        Text = rol == UyeRolu.Yonetici ? "Hendek MYO Kütüphanesi · Yönetici Paneli" : "Hendek MYO Kütüphanesi · Yetkili Paneli";
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(1130, 690);
        MinimumSize = new Size(870, 540);
        Font = new Font("Segoe UI", 11F);
        BackColor = PanelTasarimi.Krem;

        var duzen = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, GrowStyle = TableLayoutPanelGrowStyle.FixedSize };
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 214));
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var menu = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, BackColor = Yesil, Padding = new Padding(15, 24, 15, 17),
            ColumnCount = 1, RowCount = 10, Margin = Padding.Empty, GrowStyle = TableLayoutPanelGrowStyle.FixedSize
        };
        menu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        menu.RowStyles.Add(new RowStyle(SizeType.Absolute, 77));
        menu.RowStyles.Add(new RowStyle(SizeType.Absolute, 76));
        for (int i = 0; i < 6; i++)
            menu.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        menu.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        menu.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        menu.Controls.Add(new Label
        {
            Text = "Hendek MYO\nKütüphanesi", Dock = DockStyle.Fill, ForeColor = Color.White,
            Font = new Font("Georgia", 18F), Margin = new Padding(5, 0, 0, 0)
        }, 0, 0);
        Control oturumKarti = OturumKarti(uye, rol);
        menu.Controls.Add(oturumKarti, 0, 1);
        var cikis = Dugme("Çıkış Yap", (_, _) => Close());
        cikis.Dock = DockStyle.Fill;
        cikis.AutoSize = false;
        cikis.MinimumSize = Size.Empty;
        cikis.Margin = new Padding(0, 3, 0, 2);
        cikis.FlatAppearance.BorderColor = Color.FromArgb(120, 156, 136);
        menu.Controls.Add(cikis, 0, 9);
        duzen.Controls.Add(menu, 0, 0);

        var icerik = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(19, 12, 19, 8),
            ColumnCount = 1, RowCount = 2
        };
        icerik.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        icerik.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
        var sayfalar = new Panel { Dock = DockStyle.Fill };
        icerik.Controls.Add(sayfalar, 0, 0);
        icerik.Controls.Add(durum, 0, 1);
        duzen.Controls.Add(icerik, 1, 0);
        Controls.Add(duzen);

        duzenlenecekKitap.SelectedIndexChanged += KitapAlanlariniDoldur;
        sonIade.MinDate = DateTime.Today;
        sonIade.Value = DateTime.Today.AddDays(14);

        var uyeListesi = new YoneticiUyelerPaneli(depo, hesaplar, uye, rol, id =>
        {
            try
            {
                Doldur(uyeler, depo.UyeSecenekleri());
                OduncPenceresiniAc(id);
            }
            catch (SqliteException)
            {
                durum.Text = "Üye bilgisi okunamadı. Tekrar dene.";
            }
        }, ad =>
        {
            menu.Controls.Remove(oturumKarti);
            oturumKarti.Dispose();
            oturumKarti = OturumKarti(uye with { AdSoyad = ad }, rol);
            menu.Controls.Add(oturumKarti, 0, 1);
        });
        var gecmis = new OduncGecmisiPaneli(depo);
        gecmisPaneli = gecmis;
        var oduncSayfasi = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        oduncSayfasi.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        oduncSayfasi.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var oduncIslemleri = new FlowLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(11, 3, 0, 0) };
        oduncIslemleri.Controls.Add(Dugme("Ödünç Ver", (_, _) => OduncPenceresiniAc()));
        oduncIslemleri.Controls.Add(Dugme("İade Al", (_, _) => IadePenceresiniAc()));
        oduncSayfasi.Controls.Add(oduncIslemleri, 0, 0);
        oduncSayfasi.Controls.Add(gecmis, 0, 1);

        var raporlar = new RaporlarPaneli(depo);
        var islemler = new YonetimIslemleriPaneli(depo, uye.Id, rol, Close, () =>
            ParolaSifirlamaFormu.KendiParolasiniDegistir(this, hesaplar, uye),
            depo.IlkYoneticiMi(uye.Id) ? () => KurtarmaKoduFormu.Ac(this, hesaplar, uye) : null, CsvAktar);
        var navigasyon = new (string Ad, Control Icerik, Action? Yenile)[]
        {
            ("Ana Sayfa", BaslikliSayfa("Yönetim Özeti", ozet), null),
            ("Kitaplar", KatalogIcerigi(), null),
            ("Üyeler", BaslikliSayfa("Üyeler", uyeListesi), uyeListesi.Yenile),
            ("Ödünçler", BaslikliSayfa("Ödünçler", oduncSayfasi), gecmis.Yenile),
            ("Raporlar", BaslikliSayfa("Aylık Raporlar", raporlar), raporlar.Yenile),
            ("İşlemler", BaslikliSayfa("Kütüphane İşlemleri", islemler), islemler.Yenile)
        };

        var dugmeler = new List<Button>();
        void SayfayiAc(int index)
        {
            durum.Text = "";
            for (int i = 0; i < navigasyon.Length; i++)
            {
                bool secili = i == index;
                navigasyon[i].Icerik.Visible = secili;
                dugmeler[i].BackColor = secili ? PanelTasarimi.Krem : Yesil;
                dugmeler[i].ForeColor = secili ? Yesil : Color.White;
                dugmeler[i].FlatAppearance.BorderColor = secili ? PanelTasarimi.Altin : Color.FromArgb(80, 112, 94);
                dugmeler[i].Invalidate();
            }

            navigasyon[index].Yenile?.Invoke();
        }

        for (int i = 0; i < navigasyon.Length; i++)
        {
            int index = i;
            var dugme = Dugme(navigasyon[i].Ad, (_, _) => SayfayiAc(index));
            dugme.Dock = DockStyle.Fill;
            dugme.AutoSize = false;
            dugme.MinimumSize = Size.Empty;
            dugme.TextAlign = ContentAlignment.MiddleLeft;
            dugme.Padding = new Padding(9, 0, 0, 0);
            dugme.Margin = new Padding(0, 2, 0, 4);
            dugmeler.Add(dugme);
            menu.Controls.Add(dugme, 0, i + 2);
            navigasyon[i].Icerik.Visible = false;
            sayfalar.Controls.Add(navigasyon[i].Icerik);
        }

        SayfayiAc(0);
        Yenile();
        if (rol == UyeRolu.Yonetici)
            Shown += (_, _) =>
            {
                try
                {
                    var gun = DateOnly.FromDateTime(DateTime.Today);
                    if (depo.GunlukYedekVar(gun))
                        return;
                    string? parola = islemler.YedekParolasiSor(true, "Günlük Yedek Parolası");
                    if (parola is null)
                    {
                        durum.Text = "Günlük yedek atlandı. İşlemler ekranından yedek alabilirsin.";
                        return;
                    }
                    if (depo.GunlukYedegiAl(gorevliId, gun, parola))
                        durum.Text = "Bugünün otomatik yedeği alındı.";
                }
                catch (Exception ex) when (ex is IOException or SqliteException or UnauthorizedAccessException or InvalidDataException)
                { durum.Text = "Günlük yedek alınamadı. İşlemler ekranından yeniden deneyebilirsin."; }
            };
    }

    private static Control OturumKarti(Uye uye, UyeRolu rol)
    {
        Color rolRengi = rol == UyeRolu.Yonetici ? Color.FromArgb(201, 229, 209) : Color.FromArgb(248, 218, 163);
        bool yonetici = rol == UyeRolu.Yonetici;
        string rolAdi = yonetici ? "Yönetici" : "Yetkili";
        var kart = new TableLayoutPanel
        {
            Name = "oturumKarti", Dock = DockStyle.Fill, BackColor = Yesil, Padding = new Padding(3, 2, 4, 13),
            Margin = new Padding(0, 0, 0, 2), ColumnCount = 2, RowCount = 2
        };
        kart.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        kart.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        kart.RowStyles.Add(new RowStyle(SizeType.Percent, 54));
        kart.RowStyles.Add(new RowStyle(SizeType.Percent, 46));

        kart.Paint += (_, e) =>
        {
            using var kalem = new Pen(Color.FromArgb(107, 142, 123));
            e.Graphics.DrawLine(kalem, 1, kart.ClientSize.Height - 4, kart.ClientSize.Width - 2, kart.ClientSize.Height - 4);
        };

        var turkce = CultureInfo.GetCultureInfo("tr-TR");
        string basHarfler = string.Concat(uye.AdSoyad.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Take(2).Select(parca => StringInfo.GetNextTextElement(parca).ToUpper(turkce)));
        var avatar = new Panel { Size = new Size(36, 36), Anchor = AnchorStyles.None, Margin = Padding.Empty };
        avatar.Paint += (_, e) =>
        {
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var zemin = new SolidBrush(rolRengi);
            e.Graphics.FillEllipse(zemin, 0, 0, avatar.Width - 1, avatar.Height - 1);
            TextRenderer.DrawText(e.Graphics, basHarfler, PanelTasarimi.VurguluYazi, avatar.ClientRectangle,
                Yesil, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        };
        kart.Controls.Add(avatar, 0, 0);
        kart.SetRowSpan(avatar, 2);

        var ad = new Label
        {
            Text = uye.AdSoyad, AccessibleName = uye.AdSoyad, Dock = DockStyle.Fill,
            Font = new Font("Segoe UI Semibold", 12F), AutoEllipsis = true, ForeColor = Color.White,
            TextAlign = ContentAlignment.BottomLeft, Margin = new Padding(4, 0, 0, 1)
        };
        kart.Controls.Add(ad, 1, 0);
        kart.Controls.Add(new Label
        {
            Text = rolAdi, AutoSize = true, Anchor = AnchorStyles.Left,
            Font = new Font("Segoe UI Semibold", 10F),
            Margin = new Padding(4, 1, 0, 0),
            ForeColor = rolRengi
        }, 1, 1);
        return kart;
    }


    private Control KatalogIcerigi()

    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(16, 10, 16, 12),
            RowCount = 5, ColumnCount = 2
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 57));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 53));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 51));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        var baslik = new Label
        {
            Text = "Kitap Kataloğu", Dock = DockStyle.Fill,
            Font = new Font("Georgia", 24F), ForeColor = PanelTasarimi.Metin,
            TextAlign = ContentAlignment.MiddleLeft
        };
        panel.Controls.Add(baslik, 0, 0);
        panel.SetColumnSpan(baslik, 2);

        var aramaAlani = new Panel
        {
            Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, BackColor = Color.White,
            Padding = new Padding(11, 9, 11, 0), Margin = new Padding(0, 4, 12, 7)
        };
        aramaAlani.Controls.Add(katalogArama);
        panel.Controls.Add(aramaAlani, 0, 1);
        var kitapEkle = Dugme("+ Kitap Ekle", (_, _) => IslemPenceresi("Kitap Ekle", KitapEkle, ad, null,
            ("Kitap adı", ad), ("Yazar", yazar), ("Tür (isteğe bağlı)", tur), ("Yayınevi (isteğe bağlı)", yayinevi),
            ("ISBN (isteğe bağlı)", isbn)));
        kitapEkle.Dock = DockStyle.Fill;
        kitapEkle.Margin = new Padding(0, 4, 0, 7);
        kitapEkle.FlatAppearance.BorderColor = PanelTasarimi.Altin;
        panel.Controls.Add(kitapEkle, 1, 1);

        var islemler = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false };

        var duzenle = Dugme("Kitabı Düzenle", (_, _) =>
        {
            if (katalog.CurrentRow?.Tag is int id)
            {
                IslemPenceresi("Kitap Düzenle", KitapGuncelle, duzenlenecekAd,
                    () =>
                    {
                        // Seçim kutusu pencereye eklenince listenin ilk kitabını olay tetiklemeden seçer.
                        // Seçilen kitap zaten oysa SelectedValue değişmez ve alanlar dolmaz. Ayrıca önceki
                        // pencerede yazılıp vazgeçilen metin kalabilir. Bu yüzden alanlar her açılışta doldurulur.
                        duzenlenecekKitap.SelectedValue = id;
                        KitapAlanlariniDoldur(null, EventArgs.Empty);
                    }, ("Kitap", duzenlenecekKitap),
                    ("Kitap adı", duzenlenecekAd), ("Yazar", duzenlenecekYazar), ("Tür (isteğe bağlı)", duzenlenecekTur),
                    ("Yayınevi (isteğe bağlı)", duzenlenecekYayinevi), ("ISBN (isteğe bağlı)", duzenlenecekIsbn));
            }
        });
        var kopyaEkle = Dugme("+ Kopya Ekle", (_, _) =>
        {
            if (katalog.CurrentRow?.Tag is int id)
            {
                IslemPenceresi("Kopya Ekle", KopyaEkle, kod, () => kitaplar.SelectedValue = id,
                    ("Kitap", kitaplar), ("Kitap No", kod));
            }
        });
        islemler.Controls.Add(duzenle);
        islemler.Controls.Add(kopyaEkle);
        var detay = Dugme("Kitap Detayı", (_, _) => KitapDetayiniAc());
        islemler.Controls.Add(detay);
        foreach (Button dugme in islemler.Controls)
        {
            dugme.BackColor = Color.FromArgb(54, 76, 66);
            dugme.ForeColor = Color.White;
            dugme.FlatAppearance.BorderColor = dugme.BackColor;
            dugme.Margin = new Padding(0, 3, 9, 5);
        }
        katalogTurFiltresi.Width = 126;
        katalogTurFiltresi.Margin = new Padding(6, 10, 0, 0);
        islemler.Controls.Add(katalogTurFiltresi);
        katalogTurFiltresi.SelectedIndexChanged += (_, _) => KataloguGoster();
        katalogArama.TextChanged += (_, _) => KataloguGoster();

        void DugmeleriGuncelle()
        {
            duzenle.Enabled = katalog.CurrentRow?.Tag is int;
            kopyaEkle.Enabled = duzenle.Enabled;
            detay.Enabled = duzenle.Enabled;
        }

        katalog.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        katalog.CurrentCellChanged += (_, _) => DugmeleriGuncelle();
        katalog.RowsAdded += (_, _) => DugmeleriGuncelle();
        katalog.RowsRemoved += (_, _) => DugmeleriGuncelle();
        katalog.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0)
                detay.PerformClick();
        };
        DugmeleriGuncelle();

        panel.Controls.Add(islemler, 0, 2);
        panel.Controls.Add(katalogBilgisi, 0, 3);
        var tabloKarti = new GolgeliKenar(katalog);
        panel.Controls.Add(tabloKarti, 0, 4);
        panel.SetColumnSpan(islemler, 2);
        panel.SetColumnSpan(katalogBilgisi, 2);
        panel.SetColumnSpan(tabloKarti, 2);
        return panel;
    }


    private void KitapDetayiniAc()
    {
        if (katalog.CurrentRow?.Tag is not int id)
            return;
        var kitap = katalogKayitlari.FirstOrDefault(k => k.Id == id);
        if (kitap is null)
            return;

        try
        {
            using var detay = new KitapDetayFormu(kitap, depo, gorevliId);
            detay.ShowDialog(this);
            if (detay.Degisti)
                Yenile();
        }
        catch (SqliteException)
        {
            durum.Text = "Kitap detayları okunamadı. Tekrar dene.";
        }
    }

    private void IadePenceresiniAc(int? oduncId = null)
    {
        using var bilgi = IslemOzeti();
        void Guncelle(object? sender, EventArgs e)
        {
            var secim = (oduncler.SelectedItem as GorevliSecenegi)?.Id;
            var kayit = acikOduncKayitlari.FirstOrDefault(x => x.Id == secim);
            bilgi.Text = kayit is null
                ? oduncler.Items.Count == 0 ? "Aramaya uygun açık ödünç kaydı yok." : "Teslim alınacak kitabı seç."
                : $"{kayit.Kitap} · {kayit.DemirbasKodu}\nÜye: {kayit.AdSoyad}  |  Son iade: {kayit.SonIade:dd.MM.yyyy}";
        }

        var secenekler = OduncSecenekleri();
        using var arama = AramaKutusu("Kitap No, kitap veya üye ara");
        AramayiBagla(arama, oduncler, secenekler);
        oduncler.SelectedIndexChanged += Guncelle;
        try
        {
            IslemPenceresi("İade Al", IadeAl, oduncId.HasValue ? oduncler : arama, () =>
            {
                if (oduncId.HasValue)
                    oduncler.SelectedValue = oduncId.Value;
                Guncelle(null, EventArgs.Empty);
            }, ("Kayıt ara", arama), ("Açık ödünç", oduncler), ("Teslim alınacak kitap", bilgi));
        }
        finally
        {
            oduncler.SelectedIndexChanged -= Guncelle;
            Doldur(oduncler, OduncSecenekleri());
        }

        GorunenGecmisiYenile();
    }

    private void OduncPenceresiniAc(int? uyeId = null)
    {
        // Ödünç süresi yönetici ayarından gelir. Ayar okunamazsa önceki tarih korunur.
        try { sonIade.Value = DateTime.Today.AddDays(depo.OduncAyarlariniGetir().OduncSuresiGun); }
        catch (SqliteException) { }
        using var bilgi = IslemOzeti();
        void Guncelle(object? sender, EventArgs e)
        {
            var uye = uyeler.SelectedItem as GorevliSecenegi;
            var kitap = kopyalar.SelectedItem as GorevliSecenegi;
            bilgi.Text = kopyalar.Items.Count == 0 ? "Aramaya uygun raftaki kitap yok."
                : uyeler.Items.Count == 0 ? "Aramaya uygun üye yok."
                : uye is null || kitap is null ? "Ödünç verilecek kitabı ve üyeyi seç."
                : $"{kitap.Metin}\n{uye.Metin}  |  Son iade: {sonIade.Value:dd.MM.yyyy}";
        }

        var uyeSecenekleri = (uyeler.DataSource as IReadOnlyList<GorevliSecenegi>) ?? [];
        var kitapSecenekleri = (kopyalar.DataSource as IReadOnlyList<GorevliSecenegi>) ?? [];
        using var uyeArama = AramaKutusu("Ad soyad veya kullanıcı adı ara");
        using var kitapArama = AramaKutusu("Kitap adı veya Kitap No ara");
        AramayiBagla(uyeArama, uyeler, uyeSecenekleri);
        AramayiBagla(kitapArama, kopyalar, kitapSecenekleri);
        uyeler.SelectedIndexChanged += Guncelle;
        kopyalar.SelectedIndexChanged += Guncelle;
        sonIade.ValueChanged += Guncelle;
        try
        {
            IslemPenceresi("Ödünç Ver", OduncVer, uyeId.HasValue ? kitapArama : uyeArama, () =>
            {
                if (uyeId.HasValue)
                    uyeler.SelectedValue = uyeId.Value;
                Guncelle(null, EventArgs.Empty);
            }, ("Üye ara", uyeArama), ("Üye", uyeler), ("Kitap ara", kitapArama),
                ("Raftaki kitap", kopyalar), ("Son iade tarihi", sonIade), ("İşlem özeti", bilgi));
        }
        finally
        {
            uyeler.SelectedIndexChanged -= Guncelle;
            kopyalar.SelectedIndexChanged -= Guncelle;
            sonIade.ValueChanged -= Guncelle;
            if (uyeArama.TextLength > 0 || kitapArama.TextLength > 0)
            {
                try
                {
                    Doldur(uyeler, depo.UyeSecenekleri());
                    Doldur(kopyalar, depo.RaftakiKopyalar());
                }
                catch (SqliteException)
                {
                    durum.Text = "Ödünç seçenekleri yenilenemedi.";
                }
            }
        }

        GorunenGecmisiYenile();
    }

    private static TextBox AramaKutusu(string ipucu) => new() { PlaceholderText = ipucu, MaxLength = 180 };

    // Arama listeyi daraltır. Barkod okuyucudan gelen Enter eşleşmeyi seçer.
    private static void AramayiBagla(TextBox kutu, ComboBox secici, IReadOnlyList<GorevliSecenegi> kayitlar)
    {
        kutu.TextChanged += (_, _) =>
        {
            string metin = kutu.Text.Trim();
            Doldur(secici, kayitlar.Where(kayit => metin.Length == 0 ||
                Turkce.IndexOf(kayit.Metin, metin, CompareOptions.IgnoreCase) >= 0 ||
                kayit.Metin.Contains(metin, StringComparison.OrdinalIgnoreCase)).ToList());
        };
        kutu.PreviewKeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
                e.IsInputKey = true;
        };
        kutu.KeyDown += (_, e) =>
        {
            if (e.KeyCode != Keys.Enter)
                return;
            e.SuppressKeyPress = true;
            string metin = kutu.Text.Trim();
            if (metin.Length == 0 || secici.Items.Count == 0)
                return;
            var tamEslesme = secici.Items.OfType<GorevliSecenegi>().FirstOrDefault(kayit =>
                kayit.Metin.StartsWith(metin + " · ", StringComparison.OrdinalIgnoreCase));
            if (tamEslesme is not null)
                secici.SelectedItem = tamEslesme;
            else if (secici.Items.Count == 1)
                secici.SelectedIndex = 0;
            secici.Focus();
            if (secici.SelectedIndex < 0 && secici.Items.Count > 0)
                secici.DroppedDown = true;
        };
    }

    private IReadOnlyList<GorevliSecenegi> OduncSecenekleri() =>
        acikOduncKayitlari.Select(kayit => new GorevliSecenegi(kayit.Id,
            $"{kayit.DemirbasKodu} · {kayit.Kitap} · {kayit.AdSoyad} ({kayit.KullaniciAdi})")).ToList();

    private static Label IslemOzeti() => new()
    {
        Height = 54, BackColor = Color.FromArgb(233, 241, 235), ForeColor = Yesil,
        Padding = new Padding(8, 3, 8, 3), TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
    };


    private void GorunenGecmisiYenile()
    {
        if (gecmisPaneli is { Visible: true })
            gecmisPaneli.Yenile();
    }

    // Aynı form düzeni ödünç, iade ve kitap işlemlerinde tekrar kullanılır.
    private void IslemPenceresi(string baslik, EventHandler kaydet, Control odak, Action? hazirla,
        params (string Etiket, Control Alan)[] alanlar)
    {
        durum.Text = "";
        using var pencere = new Form
        {
            Text = baslik, StartPosition = FormStartPosition.CenterParent, ShowInTaskbar = false,
            FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
            ClientSize = new Size(490, Math.Min(Screen.FromControl(this).WorkingArea.Height - 70,
                167 + 63 * alanlar.Length + (alanlar.Any(alan => alan.Alan is Label) ? 32 : 0))), BackColor = PanelTasarimi.Krem, Font = Font
        };
        var duzen = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 8),
            RowCount = 3, ColumnCount = 1
        };
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        duzen.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 36));
        duzen.Controls.Add(new Label
        {
            Text = baslik, Dock = DockStyle.Fill, ForeColor = Yesil, Font = new Font("Georgia", 20F)
        }, 0, 0);
        var form = FormDuzeni(baslik == "Kitap Düzenle" ? "Kaydet" : baslik, kaydet, alanlar);
        duzen.Controls.Add(new GolgeliKenar(form), 0, 1);
        var islemDurumu = new Label { Dock = DockStyle.Fill, ForeColor = Yesil };
        duzen.Controls.Add(islemDurumu, 0, 2);
        pencere.Controls.Add(duzen);
        var dugmeler = form.Controls.OfType<TableLayoutPanel>().Single().Controls.OfType<Button>().ToArray();
        pencere.AcceptButton = dugmeler[0];
        pencere.CancelButton = dugmeler[1];
        pencere.Shown += (_, _) =>
        {
            hazirla?.Invoke();
            odak.Focus();
        };
        void DurumuYansit(object? sender, EventArgs e) => islemDurumu.Text = durum.Text;
        durum.TextChanged += DurumuYansit;
        aktifIslemPenceresi = pencere;
        try
        {
            pencere.ShowDialog(this);
        }
        finally
        {
            aktifIslemPenceresi = null;
            durum.TextChanged -= DurumuYansit;
            foreach (var (_, alan) in alanlar)
                alan.Parent?.Controls.Remove(alan);
        }
    }

    private static Control BaslikliSayfa(string baslik, Control icerik)
    {
        var panel = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 2, ColumnCount = 1 };
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 58));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.Controls.Add(new Label
        {
            Text = baslik, Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Metin,
            Font = new Font("Georgia", 24F), TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(12, 0, 0, 0)
        }, 0, 0);
        panel.Controls.Add(icerik, 0, 1);
        return panel;
    }


    private void CsvAktar()
    {
        using var secici = new OpenFileDialog { Title = "Toplu Kitap Aktarımı", Filter = "Excel ve CSV (*.xlsx;*.csv)|*.xlsx;*.csv" };
        if (secici.ShowDialog(this) != DialogResult.OK)
            return;
        try
        {
            // GetExtension dosya adının son uzantısını noktayla birlikte döndürür. Örnek: kitaplar.xlsx → .xlsx.
            // OrdinalIgnoreCase dil kurallarından bağımsız olarak harf büyüklüğünü yok sayar. .XLSX ve .xlsx eşleşir.
            var onizleme = Path.GetExtension(secici.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase)
                ? KatalogAktarimi.ExcelOku(secici.FileName) : new ExcelAktarimOnizlemesi(KatalogAktarimi.CsvOku(secici.FileName), []);
            var kitaplar = onizleme.Kitaplar;
            using var pencere = new Form
            {
                Text = "Kitap Aktarımı Önizlemesi", ClientSize = new Size(790, 540),
                StartPosition = FormStartPosition.CenterParent, BackColor = PanelTasarimi.Krem, Padding = new Padding(16)
            };
            var tablo = PanelTasarimi.Tablo("Kitap", "Yazar", "Tür", "Yayınevi", "ISBN", "Kitap No");
            foreach (var kitap in kitaplar)
                tablo.Rows.Add(kitap.Ad, kitap.Yazar, kitap.Tur ?? "", kitap.Yayinevi ?? "", kitap.Isbn ?? "", kitap.KitapNo ?? "");
            var aktar = Dugme("Aktar", (_, _) => pencere.DialogResult = DialogResult.OK);
            aktar.Dock = DockStyle.Bottom;
            aktar.Enabled = kitaplar.Count > 0 && onizleme.Hatalar.Count == 0;
            var bilgi = new Label
            {
                Dock = DockStyle.Top, Height = 42,
                Text = $"{kitaplar.Count} geçerli satır, {onizleme.Hatalar.Count} hata. " +
                    (onizleme.Hatalar.Count > 0 ? "Aktarmadan önce hatalı satırları düzelt." : "Devam etmek için Aktar'a bas.")
            };
            pencere.Controls.Add(new GolgeliKenar(tablo));
            if (onizleme.Hatalar.Count > 0)
                pencere.Controls.Add(new TextBox { Dock = DockStyle.Bottom, Height = 105, Multiline = true,
                    ReadOnly = true, ScrollBars = ScrollBars.Vertical, Lines = onizleme.Hatalar.ToArray() });
            pencere.Controls.Add(aktar);
            pencere.Controls.Add(bilgi);
            if (pencere.ShowDialog(this) != DialogResult.OK)
                return;
            if (kitaplar.Count == 0)
            {
                durum.Text = "CSV dosyasında kitap satırı yok.";
                return;
            }
            var sonuc = depo.KitaplariAktar(gorevliId, kitaplar);
            durum.Text = $"Aktarım tamamlandı. {sonuc.Kitap} kitap ve {sonuc.Kopya} kopya eklendi.";
            try { Yenile(); }
            catch (SqliteException) { durum.Text += " Katalog yenilenemedi."; }
        }
        // Biçim ya da içerik hatasında, kullanıcıya düzeltmesi gereken satırı veya alanı bildiririz.
        catch (InvalidDataException ex) { durum.Text = ex.Message; }
        catch (Exception ex) when (ex is IOException or SqliteException or UnauthorizedAccessException)
        { durum.Text = "Dosya aktarılamadı. Dosyayı ve erişim yetkini kontrol et."; }
    }

    private void KitapEkle(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(ad.Text) || string.IsNullOrWhiteSpace(yazar.Text))
        {
            durum.Text = "Kitap adı ve yazarı doldur.";
            return;
        }

        string? gecerliIsbn = KatalogAktarimi.IsbnNormalizeEt(isbn.Text);
        if (!string.IsNullOrWhiteSpace(isbn.Text) && gecerliIsbn is null)
        {
            durum.Text = "ISBN sağlama toplamı hatalı. ISBN alanı boş bırakılabilir.";
            return;
        }
        Islem(() => depo.KitapEkle(ad.Text.Trim(), yazar.Text.Trim(), gecerliIsbn, tur.Text, yayinevi.Text),
            "Kitap kataloğa eklendi.", "Bu ISBN zaten kayıtlı.",
            () => { ad.Clear(); yazar.Clear(); isbn.Clear(); tur.Clear(); yayinevi.Clear(); });
    }

    private void KitapAlanlariniDoldur(object? sender, EventArgs e)
    {
        var kitap = duzenlenecekKitap.SelectedItem as KitapDuzenlemeKaydi;
        duzenlenecekAd.Text = kitap?.Ad ?? "";
        duzenlenecekYazar.Text = kitap?.Yazar ?? "";
        duzenlenecekIsbn.Text = kitap?.Isbn ?? "";
        duzenlenecekTur.Text = kitap?.Tur ?? "";
        duzenlenecekYayinevi.Text = kitap?.Yayinevi ?? "";
    }

    private void KitapGuncelle(object? sender, EventArgs e)
    {
        if (duzenlenecekKitap.SelectedItem is not KitapDuzenlemeKaydi kitap ||
            string.IsNullOrWhiteSpace(duzenlenecekAd.Text) || string.IsNullOrWhiteSpace(duzenlenecekYazar.Text))
        {
            durum.Text = "Kitap seç ve adını, yazarını doldur.";
            return;
        }

        string isbnMetni = duzenlenecekIsbn.Text.Trim();
        string? gecerliIsbn = isbnMetni == kitap.Isbn ? kitap.Isbn : KatalogAktarimi.IsbnNormalizeEt(isbnMetni);
        if (isbnMetni.Length > 0 && gecerliIsbn is null)
        {
            durum.Text = "ISBN sağlama toplamı hatalı. ISBN alanı boş bırakılabilir.";
            return;
        }
        Islem(() => depo.KitapGuncelle(kitap.Id, duzenlenecekAd.Text.Trim(),
                duzenlenecekYazar.Text.Trim(), gecerliIsbn, duzenlenecekTur.Text, duzenlenecekYayinevi.Text),
            "Kitap bilgileri güncellendi.", "Kitap güncellenemedi. ISBN başka bir kitapta kayıtlı olabilir.");
    }

    private void KopyaEkle(object? sender, EventArgs e)
    {
        if (kitaplar.SelectedItem is not GorevliSecenegi kitap)
        {
            durum.Text = "Kopyası eklenecek kitabı seç.";
            return;
        }

        string kitapNo = string.IsNullOrWhiteSpace(kod.Text) ? KatalogAktarimi.KitapNoOlustur() : kod.Text.Trim().ToUpperInvariant();
        Islem(() => depo.KopyaEkle(kitap.Id, kitapNo),
            $"Kopya eklendi. Kitap No: {kitapNo}", "Bu kitap numarası zaten kullanılıyor.", kod.Clear);
    }

    private void OduncVer(object? sender, EventArgs e)
    {
        if (uyeler.SelectedItem is not GorevliSecenegi uye || kopyalar.SelectedItem is not GorevliSecenegi kopya)
        {
            durum.Text = "Üye ve raftaki kopyayı seç.";
            return;
        }

        DateOnly bugun = DateOnly.FromDateTime(DateTime.Today);
        DateOnly tarih = DateOnly.FromDateTime(sonIade.Value);
        if (tarih < bugun)
        {
            durum.Text = "Son iade tarihi bugünden önce olamaz.";
            return;
        }

        var sonuc = OduncSonucu.Reddedildi;
        OduncAyarlari? ayarlar = null;
        Islem(() =>
        {
            sonuc = depo.OduncVer(uye.Id, kopya.Id, bugun, tarih, gorevliId);
            if (sonuc == OduncSonucu.LimitDolu)
                ayarlar = depo.OduncAyarlariniGetir();
            return sonuc == OduncSonucu.Verildi;
        }, OduncSonucu.Verildi.Aciklama(), () => "Ödünç verilemedi. " + sonuc.Aciklama(ayarlar));
    }

    private void IadeAl(object? sender, EventArgs e)
    {
        if (oduncler.SelectedItem is not GorevliSecenegi odunc)
        {
            durum.Text = "İade edilecek ödünç kaydını seç.";
            return;
        }

        bool iadeAlindi = false;
        Islem(() => iadeAlindi = depo.IadeAl(odunc.Id, DateOnly.FromDateTime(DateTime.Today), gorevliId),
            "İade alındı.", "Bu ödünç şu anda iade edilemiyor.");
        if (iadeAlindi)
        {
            try
            {
                var siradaki = depo.RezervasyonlariGetir(iadeId: odunc.Id).FirstOrDefault();
                if (siradaki is not null)
                    durum.Text = $"İade alındı. Sıradaki üye: {siradaki.Uye}";
            }
            catch (SqliteException) { durum.Text = "İade alındı. Rezervasyon sırası okunamadı."; }
        }
    }

    // Başarılı kayıt sonrası listeler yenilenir ve açık işlem penceresi kapatılır.
    private void Islem(Func<bool> kaydet, string basarili, string reddedildi, Action? temizle = null) =>
        Islem(kaydet, basarili, () => reddedildi, temizle);

    // Ret mesajı işlemden sonra üretilir. Böylece depo reddin nedenini bildirebilir.
    private void Islem(Func<bool> kaydet, string basarili, Func<string> reddedildi, Action? temizle = null)
    {
        bool kaydedildi;
        try
        {
            kaydedildi = kaydet();
        }
        catch (SqliteException)
        {
            durum.Text = "İşlem tamamlanamadı.";
            return;
        }

        if (kaydedildi)
            temizle?.Invoke();

        durum.Text = kaydedildi ? basarili : reddedildi();
        try
        {
            Yenile();
        }
        catch (SqliteException)
        {
            durum.Text += " Liste yenilenemedi.";
        }

        if (kaydedildi)
            aktifIslemPenceresi?.Close();
    }

    private void Yenile()
    {
        katalogKayitlari = depo.KitaplariGetir();
        PanelTasarimi.TurFiltresiniDoldur(katalogTurFiltresi, katalogKayitlari);
        KataloguGoster();

        Doldur(kitaplar, depo.KitapSecenekleri());
        Doldur(duzenlenecekKitap, depo.DuzenlenecekKitaplar(),
            kayit => kayit.Id, nameof(KitapDuzenlemeKaydi.Metin), nameof(KitapDuzenlemeKaydi.Id));
        Doldur(uyeler, depo.UyeSecenekleri());
        Doldur(kopyalar, depo.RaftakiKopyalar());
        var acik = depo.AcikOduncler();
        acikOduncKayitlari = acik;
        Doldur(oduncler, OduncSecenekleri());
        ozet.Goster(katalogKayitlari.Sum(kitap => kitap.Rafta), acik,
            depo.SonOduncHareketleri(), DateOnly.FromDateTime(DateTime.Today));
    }

    private void KataloguGoster()
    {
        string arama = katalogArama.Text.Trim();
        katalog.Rows.Clear();
        foreach (var kitap in katalogKayitlari)
        {
            if (!PanelTasarimi.TurUygun(katalogTurFiltresi, kitap))
                continue;

            if (arama.Length > 0 &&
                Turkce.IndexOf(kitap.Ad, arama, CompareOptions.IgnoreCase) < 0 &&
                Turkce.IndexOf(kitap.Yazar, arama, CompareOptions.IgnoreCase) < 0 &&
                (kitap.Yayinevi is null || Turkce.IndexOf(kitap.Yayinevi, arama, CompareOptions.IgnoreCase) < 0) &&
                kitap.Isbn?.Contains(arama, StringComparison.OrdinalIgnoreCase) != true)
                continue;

            var satir = new DataGridViewRow { Tag = kitap.Id };
            satir.CreateCells(katalog, kitap.Ad, kitap.Yazar, kitap.Tur ?? "—", kitap.Yayinevi ?? "—", kitap.Isbn ?? "—", kitap.Rafta, kitap.Toplam);
            katalog.Rows.Add(satir);
        }

        katalog.CurrentCell = null;
        katalogBilgisi.Text = katalogKayitlari.Count == 0
            ? "Katalog boş. İlk kitabı eklemek için + Kitap Ekle’ye bas."
            : katalog.Rows.Count == 0 ? "Aramana uygun kitap bulunamadı."
            : $"{katalog.Rows.Count} kitap";
    }

    private static void Doldur(ComboBox kutu, IReadOnlyList<GorevliSecenegi> secenekler) =>
        Doldur(kutu, secenekler, secenek => secenek.Id, nameof(GorevliSecenegi.Metin), nameof(GorevliSecenegi.Id));

    private static void Doldur<T>(ComboBox kutu, IReadOnlyList<T> secenekler,
        Func<T, int> kimlik, string metinAlani, string kimlikAlani)
    {
        int? secili = kutu.SelectedItem is T kayit ? kimlik(kayit) : null;
        kutu.DisplayMember = metinAlani;
        kutu.ValueMember = kimlikAlani;
        kutu.DataSource = secenekler.ToList();
        kutu.SelectedIndex = -1;
        if (secili.HasValue)
            kutu.SelectedValue = secili.Value;
    }

    private static ComboBox Secici(string ad) => new YuvarlakSecimKutusu
    {
        AccessibleName = ad,
        DisplayMember = nameof(GorevliSecenegi.Metin), ValueMember = nameof(GorevliSecenegi.Id)
    };

    private static Panel FormDuzeni(string eylem, EventHandler tikla, params (string Etiket, Control Alan)[] alanlar)
    {
        var panel = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(14, 8, 14, 6),
            ColumnCount = 1, RowCount = 2
        };
        panel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        panel.RowStyles.Add(new RowStyle(SizeType.Absolute, 54));
        var kaydirmaAlani = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
        var alanTablosu = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1, Margin = Padding.Empty
        };
        alanTablosu.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (var (etiket, alan) in alanlar)
        {
            alanTablosu.Controls.Add(new Label { Text = etiket, AutoSize = true, ForeColor = Yesil, Margin = new Padding(3, 0, 3, 0) });
            alan.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            alan.AccessibleName = etiket;
            alan.Margin = new Padding(3, 3, 3, 6);
            alanTablosu.Controls.Add(alan);
        }
        kaydirmaAlani.Controls.Add(alanTablosu);
        panel.Controls.Add(kaydirmaAlani, 0, 0);

        var islemler = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 4, 0, 0) };
        islemler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        islemler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        islemler.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var onayla = Dugme(eylem, tikla);
        onayla.AutoSize = false;
        onayla.Dock = DockStyle.Fill;
        onayla.MinimumSize = Size.Empty;
        onayla.Margin = new Padding(3, 3, 5, 3);
        onayla.FlatAppearance.BorderColor = Yesil;
        onayla.FlatAppearance.MouseOverBackColor = Color.FromArgb(49, 85, 69);
        islemler.Controls.Add(onayla, 0, 0);
        var vazgec = Dugme("Vazgeç", (_, _) => { });
        vazgec.DialogResult = DialogResult.Cancel;
        vazgec.AutoSize = false;
        vazgec.Dock = DockStyle.Fill;
        vazgec.MinimumSize = Size.Empty;
        vazgec.Margin = new Padding(5, 3, 3, 3);
        vazgec.BackColor = Color.FromArgb(54, 76, 66);
        vazgec.ForeColor = Color.White;
        vazgec.FlatAppearance.BorderColor = vazgec.BackColor;
        vazgec.FlatAppearance.MouseOverBackColor = Color.FromArgb(66, 91, 79);
        islemler.Controls.Add(vazgec, 1, 0);
        panel.Controls.Add(islemler, 0, 1);
        return panel;
    }

    private static Button Dugme(string metin, EventHandler tikla)
    {
        var dugme = new YuvarlakDugme
        {
            Text = metin, AutoSize = true, MinimumSize = new Size(140, 39), BackColor = Yesil, ForeColor = Color.White,
            FlatStyle = FlatStyle.Flat, Cursor = Cursors.Hand, Font = PanelTasarimi.VurguluYazi
        };
        dugme.Click += tikla;
        return dugme;
    }
}
