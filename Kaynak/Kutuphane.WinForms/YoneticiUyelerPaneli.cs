using System.Globalization;
using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Yönetim panelindeki üye listesini ve seçili üyeye uygulanabilen işlemleri yönetir.
internal sealed class YoneticiUyelerPaneli : TableLayoutPanel
{
    private static readonly CompareInfo Turkce = CultureInfo.GetCultureInfo("tr-TR").CompareInfo;
    private readonly SqliteKutuphaneDeposu depo;
    private readonly Uye oturum;
    private readonly Action<string> oturumAdiDegisti;
    private readonly UyeHesaplari hesaplar;
    private readonly UyeRolu oturumRolu;
    private readonly TextBox arama = new()
    {
        Dock = DockStyle.Fill, AccessibleName = "Üyelerde ara",
        PlaceholderText = "Ad soyad veya kullanıcı adı ara"
    };
    private readonly Label durum = new() { Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil };
    private readonly DataGridView tablo = PanelTasarimi.Tablo("Ad soyad", "Kullanıcı adı", "Rol", "Açık ödünç", "Geciken");
    private readonly YuvarlakDugme oduncVer = UyeIslemDugmesi("Ödünç Ver");
    private readonly YuvarlakDugme yetki = UyeIslemDugmesi("Yetkiyi Güncelle");
    private readonly YuvarlakDugme duzenle = UyeIslemDugmesi("Üyeyi Düzenle");
    private readonly YuvarlakDugme sil = UyeIslemDugmesi("Üyeyi Sil");
    private readonly YuvarlakDugme detay = UyeIslemDugmesi("Üye Bilgileri");
    private IReadOnlyList<YoneticiUyeSatiri> kayitlar = [];
    private bool okumaHatasi;
    private bool dugmeGuncellemesiBekliyor;

    internal YoneticiUyelerPaneli(SqliteKutuphaneDeposu depo, UyeHesaplari hesaplar, Uye oturum, UyeRolu oturumRolu, Action<int> oduncEkraniniAc, Action<string> oturumAdiDegisti)
    {
        this.depo = depo;
        this.hesaplar = hesaplar;
        this.oturum = oturum;
        this.oturumAdiDegisti = oturumAdiDegisti;
        this.oturumRolu = oturumRolu;
        Dock = DockStyle.Fill;
        Padding = new Padding(12);
        ColumnCount = 1;
        RowCount = 4;
        RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
        RowStyles.Add(new RowStyle(SizeType.Absolute, oturumRolu == UyeRolu.Yonetici ? 52 : 0));
        RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        bool yonetici = oturumRolu == UyeRolu.Yonetici;
        var araclar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = yonetici ? 4 : 3, RowCount = 1 };
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 105));
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        var yenile = UyeIslemDugmesi("↻ Yenile");
        yenile.AccessibleName = "Üye listesini yenile";
        yenile.Click += (_, _) => Yenile();
        oduncVer.Enabled = false;
        oduncVer.BackColor = PanelTasarimi.Yesil;
        oduncVer.ForeColor = Color.White;
        oduncVer.FlatAppearance.BorderColor = PanelTasarimi.Yesil;
        oduncVer.AccessibleName = "Seçili üyeye ödünç ver";
        araclar.Controls.Add(arama, 0, 0);
        araclar.Controls.Add(yenile, 1, 0);
        araclar.Controls.Add(oduncVer, 2, 0);
        if (yonetici)
        {
            araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 158));
            yetki.Enabled = false;
            yetki.Click += (_, _) => YetkiyiDuzenle();
            araclar.Controls.Add(yetki, 3, 0);
            detay.Enabled = false;
            detay.Click += (_, _) => UyeDetayiniAc();
            var uyeIslemSatiri = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 1, ColumnCount = 5 };
            uyeIslemSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            uyeIslemSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            uyeIslemSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 136));
            uyeIslemSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 138));
            uyeIslemSatiri.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 126));
            var ekle = UyeIslemDugmesi("+ Üye Ekle");
            ekle.BackColor = PanelTasarimi.Yesil;
            ekle.ForeColor = Color.White;
            ekle.Click += (_, _) => UyeEkle();
            sil.BackColor = Color.FromArgb(145, 45, 42);
            sil.FlatAppearance.BorderColor = Color.FromArgb(106, 31, 29);
            sil.Enabled = false;
            sil.Click += (_, _) => UyeSil();
            uyeIslemSatiri.Controls.Add(ekle, 0, 0);
            duzenle.Enabled = false;
            duzenle.Click += (_, _) => UyeyiDuzenle();
            uyeIslemSatiri.Controls.Add(duzenle, 2, 0);
            uyeIslemSatiri.Controls.Add(detay, 3, 0);
            uyeIslemSatiri.Controls.Add(sil, 4, 0);
            Controls.Add(uyeIslemSatiri, 0, 1);
            tablo.CellDoubleClick += (_, e) =>
            {
                if (e.RowIndex >= 0)
                    UyeDetayiniAc();
            };
        }
        else
        {
            yetki.Dispose();
            detay.Dispose();
            duzenle.Dispose();
            sil.Dispose();
        }
        Controls.Add(araclar, 0, 0);
        Controls.Add(durum, 0, 2);
        Controls.Add(new GolgeliKenar(tablo), 0, 3);

        tablo.Columns[4].ValueType = typeof(int);
        tablo.Columns[3].ValueType = typeof(int);
        arama.TextChanged += (_, _) => ListeyiGoster();
        tablo.CurrentCellChanged += (_, _) => DugmeleriGuncellemeyiPlanla();
        oduncVer.Click += (_, _) =>
        {
            if (tablo.CurrentRow?.Tag is YoneticiUyeSatiri satir)
                oduncEkraniniAc(satir.Id);
        };
    }

    private void DugmeleriGuncellemeyiPlanla()
    {
        if (dugmeGuncellemesiBekliyor || !IsHandleCreated || IsDisposed)
            return;

        // Odaktaki düğmenin durumu değişince odak tabloya dönebilir.
        // Düğmeleri güncellemeden önce tablonun hücre değişimini tamamlamasını bekle.
        dugmeGuncellemesiBekliyor = true;
        BeginInvoke(() =>
        {
            dugmeGuncellemesiBekliyor = false;
            if (IsDisposed)
                return;

            var satir = tablo.CurrentRow?.Tag as YoneticiUyeSatiri;
            oduncVer.Enabled = satir is not null;
            if (oturumRolu == UyeRolu.Yonetici)
            {
                yetki.Enabled = satir is not null && RolDuzenlenebilir(satir);
                detay.Enabled = satir is not null;
                duzenle.Enabled = satir is not null;
                sil.Enabled = yetki.Enabled;
            }
        });
    }

    private void UyeEkle()
    {
        try
        {
            if (depo.UyeRolunuGetir(oturum.Id) != UyeRolu.Yonetici)
            {
                durum.Text = "Bu işlem için yönetici yetkisi gerekiyor.";
                return;
            }

            using var form = new UyeKayitFormu(hesaplar, yoneticidenKayit: true);
            if (form.ShowDialog(FindForm()) != DialogResult.OK)
                return;

            arama.Clear();
            Yenile();
            if (!okumaHatasi)
                durum.Text = $"{form.KullaniciAdi} hesabı eklendi.";
        }
        catch (SqliteException)
        {
            durum.Text = "Üye ekleme işlemi açılamadı. Tekrar dene.";
        }
    }

    // Onay penceresi kapatma işlemi öncesinde gösterilir. Depo yetki ve ödünç koşullarını ayrıca doğrular.
    private void UyeSil()
    {
        if (tablo.CurrentRow?.Tag is not YoneticiUyeSatiri satir || !RolDuzenlenebilir(satir))
            return;

        if (satir.AcikOdunc > 0)
        {
            durum.Text = "Üyenin açık ödünçleri var. Önce kitapları teslim al.";
            return;
        }

        if (!UyeSilmeOnayiniAl(satir))
            return;

        try
        {
            var sonuc = depo.UyeSil(oturum.Id, satir.Id);
            Yenile();
            if (!okumaHatasi)
            {
                durum.Text = sonuc switch
                {
                    UyeSilmeSonucu.Silindi => "Üye hesabı silindi.",
                    UyeSilmeSonucu.AcikOduncVar => "Önce üyenin açık ödünçlerini teslim al.",
                    UyeSilmeSonucu.Anonimlestirildi => "Hesap kapatıldı. Ödünç geçmişi anonim olarak korundu.",
                    UyeSilmeSonucu.Yetkisiz => "Bu işlem için yönetici yetkisi gerekiyor.",
                    UyeSilmeSonucu.Korumali => "Bu yönetici hesabı silinemez.",
                    _ => "Üye kaydı bulunamadı."
                };
            }
        }
        catch (SqliteException)
        {
            durum.Text = "Üye silinemedi. Tekrar dene.";
        }
    }


    private void UyeyiDuzenle()
    {
        if (tablo.CurrentRow?.Tag is not YoneticiUyeSatiri satir)
            return;

        try
        {
            UyeDetayi? mevcut = depo.UyeDetayiniGetir(oturum.Id, satir.Id);
            if (mevcut is null)
            {
                durum.Text = "Üye bilgilerine erişilemedi.";
                return;
            }

            using var form = new UyeKayitFormu(hesaplar, oturum.Id, satir.Id, mevcut);
            if (form.ShowDialog(FindForm()) != DialogResult.OK)
                return;

            if (satir.Id == oturum.Id)
                oturumAdiDegisti(form.AdSoyad);
            Yenile(satir.Id);
            if (!okumaHatasi)
                durum.Text = "Üye bilgileri güncellendi.";
        }
        catch (SqliteException)
        {
            durum.Text = "Üye bilgileri açılamadı. Tekrar dene.";
        }
    }

    private void UyeDetayiniAc()
    {
        if (tablo.CurrentRow?.Tag is not YoneticiUyeSatiri satir)
            return;

        try
        {
            UyeDetayi? bilgi = depo.UyeDetayiniGetir(oturum.Id, satir.Id);
            if (bilgi is null)
            {
                durum.Text = "Üye bilgilerine erişilemedi.";
                return;
            }

            using var pencere = new Form
            {
                Text = "Üye Bilgileri", StartPosition = FormStartPosition.CenterParent,
                ClientSize = new Size(630, 588), MinimumSize = new Size(550, 480),
                ShowInTaskbar = false, MinimizeBox = false,
                BackColor = PanelTasarimi.Krem, Font = Font
            };
            var yerlesim = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, Padding = new Padding(18, 14, 18, 14), ColumnCount = 1, RowCount = 3
            };
            yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 78));
            yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            var baslik = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
            baslik.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            baslik.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
            baslik.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
            baslik.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            baslik.Controls.Add(new Label
            {
                Text = bilgi.AdSoyad, Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil,
                Font = new Font("Georgia", 22F), AutoEllipsis = true
            }, 0, 0);
            baslik.Controls.Add(new Label
            {
                Text = $"@{bilgi.KullaniciAdi}", Dock = DockStyle.Fill,
                ForeColor = Color.FromArgb(74, 99, 85), AutoEllipsis = true
            }, 0, 1);
            var (rolZemini, rolYazisi) = RolRenkleri(bilgi.Rol);
            var rolRozeti = new YuvarlakRolRozeti
            {
                Text = RolAdi(bilgi.Rol), Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right,
                Height = 48, Margin = new Padding(5, 3, 0, 0),
                BackColor = rolZemini, ForeColor = rolYazisi, Font = RolRozetiYazisi
            };
            baslik.Controls.Add(rolRozeti, 1, 0);
            baslik.SetRowSpan(rolRozeti, 2);
            yerlesim.Controls.Add(baslik, 0, 0);

            var bilgiler = new TableLayoutPanel
            {
                Dock = DockStyle.Fill, AutoScroll = true, ColumnCount = 2,
                BackColor = PanelTasarimi.Kenar, Padding = new Padding(1)
            };
            bilgiler.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 137));
            bilgiler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            int satirNo = 0;
            void Bolum(string ad)
            {
                var etiket = new Label
                {
                    Text = ad, Dock = DockStyle.Fill, Padding = new Padding(10, 0, 0, 0),
                    Margin = new Padding(0, 0, 0, 1), BackColor = Color.FromArgb(233, 241, 235),
                    ForeColor = PanelTasarimi.Yesil, Font = PanelTasarimi.VurguluYazi,
                    TextAlign = ContentAlignment.MiddleLeft
                };
                bilgiler.RowStyles.Add(new RowStyle(SizeType.Absolute, 33));
                bilgiler.Controls.Add(etiket, 0, satirNo++);
                bilgiler.SetColumnSpan(etiket, 2);
            }

            void BilgiSatiri(string ad, string? deger, bool uzun = false)
            {
                bilgiler.RowStyles.Add(new RowStyle(SizeType.Absolute, uzun ? 66 : 37));
                bilgiler.Controls.Add(new Label
                {
                    Text = ad, Dock = DockStyle.Fill, BackColor = Color.FromArgb(249, 250, 247),
                    ForeColor = PanelTasarimi.Yesil, TextAlign = ContentAlignment.MiddleLeft,
                    Margin = new Padding(0, 0, 1, 1), Padding = new Padding(10, 0, 0, 0)
                }, 0, satirNo);
                var hucre = new Panel
                {
                    Dock = DockStyle.Fill, Margin = new Padding(0, 0, 0, 1),
                    Padding = new Padding(11, 7, 8, 4), BackColor = Color.White
                };
                hucre.Controls.Add(new TextBox
                {
                    Text = deger ?? "Kayıt yok", Dock = DockStyle.Fill, ReadOnly = true,
                    AccessibleName = ad, BorderStyle = BorderStyle.None, BackColor = Color.White,
                    ForeColor = deger is null ? Color.FromArgb(89, 104, 94) : PanelTasarimi.Metin,
                    Multiline = uzun, ScrollBars = uzun ? ScrollBars.Vertical : ScrollBars.None,
                    TabStop = false
                });
                bilgiler.Controls.Add(hucre, 1, satirNo++);
            }

            Bolum("İletişim ve profil");
            BilgiSatiri("E-posta", bilgi.Eposta);
            BilgiSatiri("Telefon", bilgi.Telefon);
            BilgiSatiri("Doğum tarihi", bilgi.DogumTarihi?.ToString("dd.MM.yyyy"));
            BilgiSatiri("Adres", bilgi.Adres, uzun: true);
            Bolum("Hesap geçmişi");
            BilgiSatiri("Kayıt tarihi", bilgi.KayitTarihi?.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
            BilgiSatiri("Son giriş", bilgi.SonGiris?.ToLocalTime().ToString("dd.MM.yyyy HH:mm"));
            yerlesim.Controls.Add(new GolgeliKenar(bilgiler), 0, 1);

            var eylemler = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
            eylemler.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            eylemler.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, RolDuzenlenebilir(satir) ? 212 : 0));
            eylemler.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 111));
            if (RolDuzenlenebilir(satir))
            {
                var sifirla = UyeIslemDugmesi("Parolayı Sıfırla");
                sifirla.BackColor = Color.FromArgb(112, 73, 28);
                sifirla.FlatAppearance.BorderColor = Color.FromArgb(79, 48, 17);
                sifirla.FlatAppearance.MouseOverBackColor = Color.FromArgb(126, 84, 34);
                sifirla.Click += (_, _) =>
                {
                    using var form = new ParolaSifirlamaFormu(hesaplar, oturum, satir);
                    if (form.ShowDialog(pencere) == DialogResult.OK)
                    {
                        durum.Text = $"{satir.KullaniciAdi} hesabının parolası değiştirildi.";
                        pencere.Close();
                    }
                };
                eylemler.Controls.Add(sifirla, 1, 0);
            }
            var kapat = AracDugmesi("Kapat");
            kapat.BackColor = Color.FromArgb(54, 76, 66);
            kapat.ForeColor = Color.White;
            kapat.FlatAppearance.BorderColor = kapat.BackColor;
            kapat.DialogResult = DialogResult.Cancel;
            eylemler.Controls.Add(kapat, 2, 0);
            yerlesim.Controls.Add(eylemler, 0, 2);
            pencere.Controls.Add(yerlesim);
            pencere.CancelButton = kapat;
            pencere.ActiveControl = kapat;
            pencere.ShowDialog(FindForm());
        }
        catch (SqliteException)
        {
            durum.Text = "Üye bilgileri okunamadı.";
        }
    }


    private void YetkiyiDuzenle()
    {
        if (tablo.CurrentRow?.Tag is not YoneticiUyeSatiri satir || !RolDuzenlenebilir(satir))
            return;

        using var pencere = new Form
        {
            Text = "Üye Yetkisini Güncelle", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(525, 278), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = PanelTasarimi.Krem, Font = Font
        };
        var alan = new TableLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(18), RowCount = 4, ColumnCount = 1
        };
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 55));
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        alan.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        alan.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        var roller = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        var aciklama = new Label
        {
            Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Metin, BackColor = Color.White,
            Padding = new Padding(12, 5, 12, 5), Margin = new Padding(3, 6, 3, 8),
            TextAlign = ContentAlignment.MiddleLeft
        };
        UyeRolu secili = satir.Rol;
        var kaydet = AracDugmesi("Yetkiyi Güncelle");
        kaydet.BackColor = PanelTasarimi.Yesil;
        kaydet.ForeColor = Color.White;
        kaydet.Enabled = false;

        void SecimiGoster()
        {
            aciklama.Text = secili switch
            {
                UyeRolu.Yetkili => "Kitap, ödünç ve iade işlemlerini yönetebilir.",
                UyeRolu.Yonetici => "Kütüphane işlemlerini ve üye yetkilerini yönetebilir.",
                _ => "Kataloğu ve kendi ödünç kayıtlarını görebilir."
            };
            kaydet.Enabled = secili != satir.Rol;
        }

        UyeRolu[] sira = [UyeRolu.Yonetici, UyeRolu.Yetkili, UyeRolu.Uye];
        for (int i = 0; i < sira.Length; i++)
        {
            UyeRolu rol = sira[i];
            var (zemin, yazi) = RolRenkleri(rol);
            roller.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F / 3));
            var secenek = new YuvarlakRolSecenegi
            {
                Text = RolAdi(rol), Appearance = Appearance.Button, FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill, Margin = new Padding(3, 3, 3, 4),
                Font = RolRozetiYazisi, ForeColor = yazi,
                BackColor = zemin, UseVisualStyleBackColor = false,
                TextAlign = ContentAlignment.MiddleCenter, Cursor = Cursors.Hand,
                Checked = rol == secili
            };
            secenek.CheckedChanged += (_, _) =>
            {
                secenek.Invalidate();
                if (secenek.Checked)
                {
                    secili = rol;
                    SecimiGoster();
                }
            };
            roller.Controls.Add(secenek, i, 0);
        }

        SecimiGoster();
        kaydet.Click += (_, _) =>
        {
            try
            {
                if (depo.UyeRolunuGuncelle(oturum.Id, satir.Id, secili))
                    pencere.DialogResult = DialogResult.OK;
                else
                    aciklama.Text = "Yetki değiştirilemedi. Üye listesini yenile.";
            }
            catch (SqliteException)
            {
                aciklama.Text = "Yetki kaydedilemedi. Tekrar dene.";
            }
        };
        alan.Controls.Add(new Label
        {
            Text = satir.AdSoyad, Dock = DockStyle.Fill, AccessibleDescription = satir.KullaniciAdi,
            Font = new Font("Georgia", 19F), ForeColor = PanelTasarimi.Yesil,
            AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);
        alan.Controls.Add(roller, 0, 1);
        alan.Controls.Add(aciklama, 0, 2);
        alan.Controls.Add(kaydet, 0, 3);
        pencere.Controls.Add(alan);
        pencere.AcceptButton = kaydet;
        if (pencere.ShowDialog(FindForm()) == DialogResult.OK)
        {
            Yenile(satir.Id);
            if (!okumaHatasi)
                durum.Text = $"{satir.KullaniciAdi} hesabının rolü güncellendi.";
        }
    }

    private bool RolDuzenlenebilir(YoneticiUyeSatiri satir) =>
        oturumRolu == UyeRolu.Yonetici && !satir.IlkYonetici && satir.Id != oturum.Id;

    private bool UyeSilmeOnayiniAl(YoneticiUyeSatiri satir)
    {
        var kirmizi = Color.FromArgb(145, 45, 42);
        using var baslikYazisi = new Font("Georgia", 19F);
        using var pencere = new Form
        {
            Text = "Üyeyi Sil", StartPosition = FormStartPosition.CenterParent,
            ClientSize = new Size(490, 250), FormBorderStyle = FormBorderStyle.FixedDialog,
            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
            BackColor = PanelTasarimi.Krem, Font = Font
        };
        var duzen = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16), ColumnCount = 2, RowCount = 4 };
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        duzen.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 43));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));
        duzen.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        duzen.RowStyles.Add(new RowStyle(SizeType.Absolute, 48));
        var baslik = new Label
        {
            Text = "Üye hesabı silinsin mi?", Dock = DockStyle.Fill,
            Font = baslikYazisi, ForeColor = kirmizi, TextAlign = ContentAlignment.MiddleLeft
        };
        var hesap = new Label
        {
            Text = $"{satir.AdSoyad}{Environment.NewLine}@{satir.KullaniciAdi}",
            Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil, Font = PanelTasarimi.VurguluYazi,
            TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true
        };
        var uyari = new Label
        {
            Text = "Hesap ve kişisel bilgiler silinecek. Varsa ödünç geçmişi anonim olarak korunacak.",
            Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Metin, TextAlign = ContentAlignment.MiddleLeft
        };
        duzen.Controls.Add(baslik, 0, 0);
        duzen.SetColumnSpan(baslik, 2);
        duzen.Controls.Add(hesap, 0, 1);
        duzen.SetColumnSpan(hesap, 2);
        duzen.Controls.Add(uyari, 0, 2);
        duzen.SetColumnSpan(uyari, 2);

        var vazgec = UyeIslemDugmesi("Vazgeç");
        vazgec.DialogResult = DialogResult.Cancel;
        var silmeyiOnayla = UyeIslemDugmesi("Üyeyi Sil");
        silmeyiOnayla.BackColor = kirmizi;
        silmeyiOnayla.FlatAppearance.BorderColor = Color.FromArgb(106, 31, 29);
        silmeyiOnayla.DialogResult = DialogResult.Yes;
        duzen.Controls.Add(vazgec, 0, 3);
        duzen.Controls.Add(silmeyiOnayla, 1, 3);
        pencere.Controls.Add(duzen);
        pencere.AcceptButton = vazgec;
        pencere.CancelButton = vazgec;
        pencere.ActiveControl = vazgec;
        return pencere.ShowDialog(FindForm()) == DialogResult.Yes;
    }

    private static (Color Zemin, Color Yazi) RolRenkleri(UyeRolu rol) => rol switch
    {
        UyeRolu.Yonetici => (Color.FromArgb(223, 238, 227), Color.FromArgb(27, 85, 56)),
        UyeRolu.Yetkili => (Color.FromArgb(249, 235, 208), Color.FromArgb(106, 63, 12)),
        _ => (Color.FromArgb(232, 238, 246), Color.FromArgb(46, 67, 97))
    };

    private static string RolAdi(UyeRolu rol) => rol switch
    {
        UyeRolu.Yetkili => "Yetkili",
        UyeRolu.Yonetici => "Yönetici",
        _ => "Üye"
    };

    private static YuvarlakDugme AracDugmesi(string metin) => new()
    {
        Text = metin, Dock = DockStyle.Fill, Font = PanelTasarimi.VurguluYazi,
        BackColor = Color.FromArgb(230, 239, 232), ForeColor = PanelTasarimi.Yesil, Cursor = Cursors.Hand,
        FlatAppearance = { BorderColor = Color.FromArgb(129, 157, 141) }
    };

    private static YuvarlakDugme UyeIslemDugmesi(string metin) => new()
    {
        Text = metin, Dock = DockStyle.Fill, Font = UyeIslemYazisi,
        BackColor = Color.FromArgb(62, 90, 76), ForeColor = Color.White,
        FlatAppearance = { BorderColor = Color.FromArgb(39, 64, 51) },
        Cursor = Cursors.Hand
    };

    private static readonly Font UyeIslemYazisi = new("Segoe UI", 10F, FontStyle.Bold);
    private static readonly Font RolRozetiYazisi = new("Segoe UI", 12F, FontStyle.Bold);

    private sealed class YuvarlakRolRozeti : Label
    {
        public YuvarlakRolRozeti() =>
            SetStyle(ControlStyles.ResizeRedraw | ControlStyles.OptimizedDoubleBuffer, true);

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
            float olcek = DeviceDpi / 96F;
            var alan = RectangleF.Inflate(ClientRectangle, -2F * olcek, -2F * olcek);
            if (alan.Width <= 0 || alan.Height <= 0)
                return;

            bool yuksekKontrast = SystemInformation.HighContrast;
            Color yazi = yuksekKontrast ? SystemColors.WindowText : ForeColor;
            float yaricap = Math.Min(16F * olcek, Math.Min(alan.Width, alan.Height) / 2F);
            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var kenar = YuvarlakDugme.YuvarlakKenar(alan, yaricap);
            using var dolgu = new SolidBrush(yuksekKontrast ? SystemColors.Window : BackColor);
            using var cizgi = new Pen(yazi, 1.6F * olcek);
            e.Graphics.FillPath(dolgu, kenar);
            e.Graphics.DrawPath(cizgi, kenar);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, yazi,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
        }
    }

    private sealed class YuvarlakRolSecenegi : RadioButton
    {
        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent?.BackColor ?? SystemColors.Control);
            float olcek = DeviceDpi / 96F;
            var alan = RectangleF.Inflate(ClientRectangle, -2F * olcek, -2F * olcek);
            if (alan.Width <= 0 || alan.Height <= 0)
                return;

            bool yuksekKontrast = SystemInformation.HighContrast;
            Color yazi = yuksekKontrast ? SystemColors.ControlText : ForeColor;
            Color dolgu = yuksekKontrast ? SystemColors.Control : BackColor;
            bool hover = ClientRectangle.Contains(PointToClient(Cursor.Position));

            e.Graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            using var kenar = YuvarlakDugme.YuvarlakKenar(alan, Math.Min(10F * olcek, Math.Min(alan.Width, alan.Height) / 2F));
            using var firca = new SolidBrush(dolgu);
            Color cizgi = Checked || hover || yuksekKontrast ? yazi : ControlPaint.Dark(BackColor, .35F);
            using var kalem = new Pen(cizgi, (Checked ? 3F : hover ? 2.4F : 1.5F) * olcek);
            e.Graphics.FillPath(firca, kenar);
            e.Graphics.DrawPath(kalem, kenar);
            TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, yazi,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, -8, -7), yazi, dolgu);
        }
    }


    internal void Yenile() => Yenile(null);

    private void Yenile(int? seciliUyeId)
    {
        try
        {
            kayitlar = depo.UyeOzetleriniGetir(DateOnly.FromDateTime(DateTime.Today));
            okumaHatasi = false;
        }
        catch (SqliteException)
        {
            kayitlar = [];
            okumaHatasi = true;
        }

        ListeyiGoster(seciliUyeId);
    }

    private void ListeyiGoster(int? seciliUyeId = null)
    {
        tablo.Rows.Clear();
        DataGridViewCell? secim = null;
        string metin = arama.Text.Trim();
        foreach (var satir in kayitlar)
        {
            if (metin.Length > 0 &&
                Turkce.IndexOf(satir.AdSoyad, metin, CompareOptions.IgnoreCase) < 0 &&
                Turkce.IndexOf(satir.KullaniciAdi, metin, CompareOptions.IgnoreCase) < 0 &&
                !satir.KullaniciAdi.Contains(metin, StringComparison.OrdinalIgnoreCase))
                continue;

            var gorunum = new DataGridViewRow { Tag = satir };
            gorunum.CreateCells(tablo, satir.AdSoyad, satir.KullaniciAdi, RolAdi(satir.Rol), satir.AcikOdunc, satir.Geciken);
            var rolStili = gorunum.Cells[2].Style;
            rolStili.Font = PanelTasarimi.VurguluYazi;
            (rolStili.BackColor, rolStili.ForeColor) = RolRenkleri(satir.Rol);
            if (satir.Geciken > 0)
                gorunum.Cells[4].Style.BackColor = Color.FromArgb(252, 231, 230);
            tablo.Rows.Add(gorunum);
            if (satir.Id == seciliUyeId)
                secim = gorunum.Cells[0];
        }

        tablo.CurrentCell = secim;
        DugmeleriGuncellemeyiPlanla();
        durum.Text = okumaHatasi ? "Üye listesi okunamadı. Sekmeyi yeniden aç."
            : kayitlar.Count == 0 ? "Henüz üye kaydı yok."
            : tablo.Rows.Count == 0 ? "Aramaya uygun üye bulunamadı."
            : $"{tablo.Rows.Count} üye";
    }
}
