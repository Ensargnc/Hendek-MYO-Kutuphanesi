using Kutuphane.Core;
using Kutuphane.Data;
using Microsoft.Data.Sqlite;

namespace Kutuphane.WinForms;

// Üye ve yönetici girişini yönetir. Kimlik doğrulamasından sonra rolüne uygun paneli açar.
public partial class KarsilamaFormu : Form
{
    private const string GecersizGirisMesaji = "Kullanıcı adı veya parola hatalı.";
    private const string EksikKullaniciAdiMesaji = "Kullanıcı adınızı girin.";
    private const string EksikParolaMesaji = "Parolanızı girin.";
    private bool adminLogin;
    private readonly ParolaGozu parolaGozu;
    private readonly bool gorevliKur;
    private UyeHesaplari? hesaplar;
    private SqliteKutuphaneDeposu? kutuphane;

    public KarsilamaFormu() : this(false) { }

    internal KarsilamaFormu(bool gorevliKur)
    {
        InitializeComponent();
        this.gorevliKur = gorevliKur;
        CenterCard(this, EventArgs.Empty);
        userInput.MaxLength = 40;
        passwordInput.MaxLength = 128;
        parolaGozu = new ParolaGozu(passwordInput)
        {
            Size = new Size(36, 30), Location = new Point(287, 6), Anchor = AnchorStyles.Top | AnchorStyles.Right, TabIndex = 1
        };
        parolaGozu.FlatAppearance.BorderSize = 0;
        passwordField.Controls.Add(parolaGozu);
        userField.IpucuEkle(userInput, "Kullanıcı adınızı girin");
        passwordField.IpucuEkle(passwordInput, "Parolanızı girin");
        userField.Click += (_, _) => userInput.Focus();
        passwordField.Click += (_, _) => passwordInput.Focus();
        userInput.TextChanged += GirisBilgisiDegisti;
        passwordInput.TextChanged += GirisBilgisiDegisti;
        var kurtarma = new LinkLabel
        {
            Text = "Yönetici parola kurtarma", AutoSize = true, Location = new Point(151, 443),
            LinkColor = PanelTasarimi.Yesil, BackColor = card.BackColor
        };
        kurtarma.LinkClicked += (_, _) =>
        {
            if (hesaplar is not { } hizmet) return;
            using var pencere = new ParolaSifirlamaFormu("Yönetici Parola Kurtarma", "İlk yönetici hesabı",
                "Daha önce oluşturduğun tek kullanımlık kodu gir.", (_, _) => null,
                "Kurtarma kodu", hizmet.KurtarmaKoduylaParolaBelirle);
            if (pencere.ShowDialog(this) == DialogResult.OK)
            {
                SetMode(true);
                status.Text = "Parola güncellendi. Yeni parolanla giriş yap.";
            }
        };
        card.Controls.Add(kurtarma);
    }

    private void GirisBilgisiDegisti(object? sender, EventArgs e)
    {
        if (status.Text == GecersizGirisMesaji
            || (sender == userInput && status.Text == EksikKullaniciAdiMesaji && !string.IsNullOrWhiteSpace(userInput.Text))
            || (sender == passwordInput && status.Text == EksikParolaMesaji && !string.IsNullOrWhiteSpace(passwordInput.Text)))
            status.Text = "";
    }

    private void CenterCard(object? sender, EventArgs e)
    {
        card.Location = new Point(
            Math.Max(0, (formPanel.ClientSize.Width - card.Width) / 2),
            Math.Max(0, (formPanel.ClientSize.Height - card.Height) / 2));
    }

    private void SwitchMode_Click(object? sender, EventArgs e)
    {
        if (adminLogin)
        {
            SetMode(false);
            return;
        }

        if (hesaplar is null)
            return;

        using var kayit = new UyeKayitFormu(hesaplar);
        if (kayit.ShowDialog(this) == DialogResult.OK)
        {
            userInput.Text = kayit.KullaniciAdi;
            passwordInput.Clear();
            parolaGozu.Gizle();
            passwordInput.Focus();
            status.Text = "Hesap oluşturuldu. Şimdi giriş yapabilirsin.";
        }
    }

    private void AdminMode_LinkClicked(object? sender, LinkLabelLinkClickedEventArgs e) => SetMode(true);

    private void SetMode(bool yoneticiModu)
    {
        adminLogin = yoneticiModu;
        heading.Text = adminLogin ? "Yönetici girişi" : "Üye girişi";
        intro.Text = adminLogin ? "Yönetim hesabınızla giriş yapın." : "Hesabınıza giriş yapın.";
        switchMode.Text = adminLogin ? "Üye Girişine Dön" : "Üye Ol";
        adminMode.Visible = !adminLogin && !gorevliKur;
        userInput.Clear();
        passwordInput.Clear();
        parolaGozu.Gizle();
        status.Text = "";
        userInput.Focus();
    }

    // Açılışta paket örnek verisi veya Windows kullanıcı klasöründeki veritabanı seçilir.
    // protected bu üyeyi sınıf ve türetilen sınıflarla sınırlar. override Form sınıfının pencere gösterildiğinde çağırdığı metodu özelleştirir.
    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        try
        {
            string varsayilanKlasor = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MilletKutuphane");
            string paketKlasoru = Path.Combine(AppContext.BaseDirectory, "OrnekVeri");
            string klasor = Environment.GetEnvironmentVariable("MILLET_KUTUPHANE_VERI_KLASORU") is { Length: > 0 } ornekKlasor
                ? Path.GetFullPath(ornekKlasor)
                : File.Exists(Path.Combine(paketKlasoru, "kutuphane.db")) ? paketKlasoru : varsayilanKlasor;
            Directory.CreateDirectory(klasor);
            string dosya = Path.Combine(klasor, "kutuphane.db");
            GirisTanisiYaz($"Başlangıç | Veritabanı: {dosya}");
            hesaplar = new UyeHesaplari(new SqliteUyeDeposu(dosya));
            kutuphane = new SqliteKutuphaneDeposu(dosya);
            if (gorevliKur)
            {
                SetMode(true);
                switchMode.Visible = false;
                userInput.Text = Environment.GetEnvironmentVariable("MILLET_ILK_YONETICI")?.Trim() ?? "";
                userInput.ReadOnly = true;
                status.Text = "Belirlenen ilk yönetici hesabının parolasını gir.";
                passwordInput.Focus();
            }
        }
        // when filtresi yalnızca burada belirtilen hataları yakalar. SqliteException, SQLite bağlantı veya sorgu hatasını bildirir.
        // IOException dosyayı okuma ya da yazma sırasında oluşabilir. UnauthorizedAccessException erişim izninin olmadığını belirtir.
        // InvalidDataException, açılabilen verinin beklenen biçime veya şema sürümüne uymadığını belirtir.
        catch (Exception ex) when (ex is SqliteException or IOException or UnauthorizedAccessException or InvalidDataException)
        {
            status.Text = "Veritabanı açılamadı.";
            submit.Enabled = false;
            switchMode.Enabled = false;
            adminMode.Enabled = false;
        }
    }

    [System.Diagnostics.Conditional("DEBUG")]
    private static void GirisTanisiYaz(string bilgi)
    {
        try
        {
            File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "giris-tani.log"),
                $"{DateTimeOffset.Now:O} | PID {Environment.ProcessId} | Debugger {System.Diagnostics.Debugger.IsAttached} | {bilgi}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Tanılama dosyası yazılamasa da giriş işlemi devam eder.
        }
    }

    // Kilidin bitmesine kalan süreyi okunur biçimde verir. Saniyeler yukarı yuvarlanır.
    private static string KalanSure(DateTimeOffset kilitSonu)
    {
        int saniye = Math.Max(1, (int)Math.Ceiling((kilitSonu - DateTimeOffset.UtcNow).TotalSeconds));
        return saniye < 60 ? $"{saniye} saniye" : $"{(int)Math.Ceiling(saniye / 60.0)} dakika";
    }

    // Kimlik doğrulaması hesabın sahibini belirler. Rol kontrolü hangi ekranın açılacağını belirler.
    private void Submit_Click(object? sender, EventArgs e)
    {
        if (hesaplar is null || kutuphane is null)
            return;

        // Doğrulama ve giriş aynı metin kutusu değerlerini kullanır.
        string kullaniciAdi = userInput.Text;
        string parola = passwordInput.Text;
        if (string.IsNullOrWhiteSpace(kullaniciAdi))
        {
            status.Text = EksikKullaniciAdiMesaji;
            userInput.Focus();
            return;
        }

        if (string.IsNullOrWhiteSpace(parola))
        {
            status.Text = EksikParolaMesaji;
            passwordInput.Focus();
            return;
        }

        try
        {
            Uye? uye = hesaplar.GirisYap(kullaniciAdi, parola);
            GirisTanisiYaz(uye is not null ? "Kimlik doğrulaması başarılı"
                : "Kimlik doğrulaması başarısız");
            passwordInput.Clear();
            parolaGozu.Gizle();
            if (uye is null)
            {
                status.Text = hesaplar.HesapKilitSonu is { } kilitSonu
                    ? $"Bu hesap için çok fazla hatalı deneme yapıldı. {KalanSure(kilitSonu)} sonra tekrar dene."
                    : hesaplar.GirisBeklemede ? "Çok fazla deneme. 30 saniye bekle." : GecersizGirisMesaji;
                passwordInput.Focus();
                return;
            }

            status.Text = "";
            UyeRolu rol = kutuphane.UyeRolunuGetir(uye.Id);
            if (gorevliKur && rol == UyeRolu.Uye)
            {
                DialogResult onay = MessageBox.Show(this,
                    $"İlk görevli olarak {uye.KullaniciAdi} hesabı atansın mı?",
                    "Görevli kurulumu", MessageBoxButtons.YesNo, MessageBoxIcon.Question,
                    MessageBoxDefaultButton.Button2);
                if (onay == DialogResult.Yes)
                {
                    kutuphane.IlkGorevliyiAta(uye.Id);
                    rol = kutuphane.UyeRolunuGetir(uye.Id);
                    if (rol == UyeRolu.Uye)
                    {
                        status.Text = "Bu veritabanında görevli zaten atanmış.";
                        return;
                    }
                }
            }

            if (adminLogin && rol == UyeRolu.Uye)
            {
                status.Text = "Bu hesabın yönetim paneline erişim yetkisi yok.";
                return;
            }

            if (rol != UyeRolu.Uye && !adminLogin)
            {
                string kullanici = userInput.Text;
                SetMode(true);
                userInput.Text = kullanici;
                passwordInput.Focus();
                status.Text = "Yetkili hesabınla bu ekrandan giriş yap.";
                return;
            }

            using Form panel = adminLogin ? new GorevliFormu(uye, kutuphane, rol, hesaplar) : new UyeFormu(uye, kutuphane, hesaplar);
            hesaplar.SonGirisiKaydet(uye);
            panel.ShowDialog(this);
            userInput.Clear();
            userInput.Focus();
        }
        catch (SqliteException)
        {
            status.Text = "Veritabanı işlemi tamamlanamadı. Tekrar dene.";
        }
    }
}
