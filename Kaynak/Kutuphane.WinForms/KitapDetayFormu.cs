using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Bir kitabın fiziksel kopyalarını, durumlarını ve etiket işlemlerini gösterir.
internal sealed class KitapDetayFormu : Form
{
    private readonly DataGridView liste = PanelTasarimi.Tablo("Kitap No", "Durum", "Açıklama");
    private readonly Label bildirim = new() { Dock = DockStyle.Fill, ForeColor = PanelTasarimi.Yesil };
    private readonly TextBox kod = new() { Dock = DockStyle.Fill, MaxLength = 40, PlaceholderText = "Boş bırakılırsa kod üretilir", AccessibleName = "Yeni Kitap No" };
    private readonly YuvarlakDugme durum = Dugme("Durumu Değiştir");
    private readonly SqliteKutuphaneDeposu depo;
    private readonly int kitapId;
    private readonly int gorevliId;
    internal bool Degisti { get; private set; }

    internal KitapDetayFormu(KatalogKitabi kitap, SqliteKutuphaneDeposu depo, int gorevliId)
    {
        this.depo = depo;
        this.gorevliId = gorevliId;
        kitapId = kitap.Id;
        Text = "Kitap Detayı";
        ClientSize = new Size(720, 480);
        MinimumSize = new Size(550, 390);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        BackColor = PanelTasarimi.Krem;
        Font = new Font("Segoe UI", 11F);
        var yerlesim = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 89));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 46));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        yerlesim.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
        var baslik = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2 };
        baslik.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        baslik.RowStyles.Add(new RowStyle(SizeType.Absolute, 28));
        baslik.Controls.Add(new Label
        {
            Text = kitap.Ad, Dock = DockStyle.Fill, AccessibleName = kitap.Ad,
            Font = new Font("Georgia", 19F), ForeColor = PanelTasarimi.Yesil, AutoEllipsis = true
        }, 0, 0);
        baslik.Controls.Add(new Label
        {
            Text = string.Join(" · ", new[] { kitap.Yazar, kitap.Tur, kitap.Yayinevi }.Where(x => !string.IsNullOrWhiteSpace(x))),
            Dock = DockStyle.Fill, AutoEllipsis = true
        }, 0, 1);
        yerlesim.Controls.Add(baslik, 0, 0);

        var araclar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 137));
        araclar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 179));
        kod.Margin = new Padding(3, 8, 3, 2);
        araclar.Controls.Add(kod, 0, 0);
        var ekle = Dugme("+ Kopya Ekle");
        ekle.Click += (_, _) => Ekle();
        araclar.Controls.Add(ekle, 1, 0);
        durum.Enabled = false;
        durum.Click += (_, _) => DurumDegistir();
        araclar.Controls.Add(durum, 2, 0);
        yerlesim.Controls.Add(araclar, 0, 1);
        yerlesim.Controls.Add(new GolgeliKenar(liste), 0, 2);
        var alt = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1 };
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        alt.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 156));
        var etiket = Dugme("Etiket Yazdır");
        etiket.Enabled = false;
        bildirim.TextAlign = ContentAlignment.MiddleLeft;
        alt.Controls.Add(bildirim, 0, 0);
        alt.Controls.Add(etiket, 1, 0);
        yerlesim.Controls.Add(alt, 0, 3);
        etiket.Click += (_, _) =>
        {
            if (liste.CurrentRow?.Tag is not KopyaDurumKaydi secili)
                return;
            try { KitapEtiketi.Onizle(this, secili); }
            catch (InvalidOperationException ex) { bildirim.Text = ex.Message; }
            catch (System.ComponentModel.Win32Exception) { bildirim.Text = "Etiket açılamadı. Yazıcı ayarlarını kontrol et."; }
        };
        Controls.Add(yerlesim);
        liste.CurrentCellChanged += (_, _) =>
        {
            if (IsHandleCreated)
                BeginInvoke(() =>
                {
                    if (IsDisposed) return;
                    var secili = liste.CurrentRow?.Tag as KopyaDurumKaydi;
                    etiket.Enabled = secili is not null;
                    durum.Enabled = secili is { Oduncte: false };
                    bool pasifeAl = secili is { Aktif: true, Oduncte: false };
                    durum.Text = pasifeAl ? "Pasife Al"
                        : secili is { Aktif: false } ? "Aktif Et" : "Durumu Değiştir";
                    durum.BackColor = pasifeAl ? Color.FromArgb(112, 73, 28) : PanelTasarimi.Yesil;
                    durum.FlatAppearance.BorderColor = durum.BackColor;
                });
        };
        Yenile();
    }

    private void Yenile()
    {
        var kayitlar = depo.KopyaDurumlari(kitapId);
        liste.Rows.Clear();
        foreach (var kayit in kayitlar)
        {
            string metin = kayit.Oduncte ? "Ödünçte" : kayit.Aktif ? "Rafta" : kayit.PasifDurum ?? "Pasif";
            var satir = new DataGridViewRow { Tag = kayit };
            satir.CreateCells(liste, kayit.DemirbasKodu, metin, kayit.Neden ?? "—");
            PanelTasarimi.DurumRengi(satir.Cells[1], metin);
            liste.Rows.Add(satir);
        }
        liste.CurrentCell = null;
        bildirim.Text = kayitlar.Count == 0 ? "Bu kitaba henüz kopya eklenmedi." : $"{kayitlar.Count} fiziksel kitap";
    }

    private void Ekle()
    {
        string yeniKod = kod.Text.Trim().ToUpperInvariant();
        if (yeniKod.Length == 0)
            yeniKod = KatalogAktarimi.KitapNoOlustur();
        string basari = $"Kopya eklendi. Kitap No: {yeniKod}";
        Islem(() => depo.KopyaEkle(kitapId, yeniKod), basari, "Bu Kitap No zaten kayıtlı.");
        if (bildirim.Text == basari)
            kod.Clear();
    }

    private void DurumDegistir()
    {
        if (liste.CurrentRow?.Tag is not KopyaDurumKaydi { Oduncte: false } secili)
            return;

        string? pasifDurum = null;
        string? neden = null;
        if (secili.Aktif)
        {
            if (KopyaDurumuSor(secili.DemirbasKodu) is not { } secim)
                return;
            (pasifDurum, neden) = secim;
        }
        Islem(() => depo.KopyaDurumunuDegistir(secili.Id, !secili.Aktif, pasifDurum, neden, gorevliId),
            secili.Aktif ? "Kopya pasife alındı." : "Kopya tekrar rafta.",
            "Kopya durumu değiştirilemedi. Ödünçteki kopyalar önce iade alınmalı.");
    }

    private (string Durum, string Neden)? KopyaDurumuSor(string kitapNo)
    {
        using var pencere = new Form
        {
            Text = $"{kitapNo} · Kopya Durumu", ClientSize = new Size(410, 204),
            FormBorderStyle = FormBorderStyle.FixedDialog, StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false, MaximizeBox = false, MinimizeBox = false, BackColor = PanelTasarimi.Krem, Font = Font
        };
        var secim = new YuvarlakSecimKutusu { AccessibleName = "Kopyanın durumu", Dock = DockStyle.Top };
        secim.Items.AddRange(["Pasif", "Hasarlı", "Kayıp"]);
        secim.SelectedIndex = 0;
        var neden = new TextBox { MaxLength = 240, AccessibleName = "Durum açıklaması" };
        var alan = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(16), ColumnCount = 1, RowCount = 4 };
        foreach (int yukseklik in new[] { 42, 62, 25, 43 })
            alan.RowStyles.Add(new RowStyle(SizeType.Absolute, yukseklik));
        alan.Controls.Add(secim, 0, 0);
        UyeKayitFormu.Alan(alan, "Açıklama", neden, 0, 1, ipucu: "Durumun nedenini yaz");
        var bilgi = new Label { Dock = DockStyle.Fill, ForeColor = Color.Maroon };
        alan.Controls.Add(bilgi, 0, 2);
        var kaydet = Dugme("Durumu Kaydet");
        kaydet.Click += (_, _) =>
        {
            if (secim.SelectedIndex > 0 && string.IsNullOrWhiteSpace(neden.Text))
                bilgi.Text = "Hasar veya kayıp nedenini yaz.";
            else
                pencere.DialogResult = DialogResult.OK;
        };
        alan.Controls.Add(kaydet, 0, 3);
        pencere.Controls.Add(alan);
        pencere.AcceptButton = kaydet;
        return pencere.ShowDialog(this) == DialogResult.OK ? (secim.Text, neden.Text.Trim()) : null;
    }

    private void Islem(Func<bool> kaydet, string basarili, string reddedildi)
    {
        try
        {
            if (!kaydet())
            {
                bildirim.Text = reddedildi;
                return;
            }

            Degisti = true;
            Yenile();
            bildirim.Text = basarili;
        }
        catch (SqliteException)
        {
            bildirim.Text = Degisti ? "Liste yenilenemedi. Kitap detayını yeniden aç." : "İşlem tamamlanamadı. Tekrar dene.";
        }
    }

    private static YuvarlakDugme Dugme(string metin) => new()
    {
        Text = metin, Dock = DockStyle.Fill, Font = PanelTasarimi.VurguluYazi,
        BackColor = PanelTasarimi.Yesil, ForeColor = Color.White, Cursor = Cursors.Hand,
        FlatAppearance = { BorderColor = PanelTasarimi.Yesil }
    };
}
