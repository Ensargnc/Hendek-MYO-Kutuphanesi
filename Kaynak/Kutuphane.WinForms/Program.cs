namespace Kutuphane.WinForms
{
    // Uygulamanın başlangıç noktası. Giriş formunu açmadan önce ikinci bir örneğin çalışmasını engeller.
    internal static class Program
    {
        /// <summary>
        ///  Uygulamanın ilk çalışan metodu.
        /// </summary>
        [STAThread]
        static void Main(string[] args)
        {
            // WinForms başlangıç ayarları ölçekleme ve varsayılan yazı tipini hazırlar.
            // WinForms başlangıç ayarları belgesi https://aka.ms/applicationconfiguration
            ApplicationConfiguration.Initialize();
            using var tekPencere = new Mutex(false, @"Local\MilletKutuphane.WinForms");
            bool kilitAlindi;
            try
            {
                kilitAlindi = tekPencere.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                // Visual Studio hata ayıklamayı durdurduğunda önceki uygulama kilidi terk edilmiş olabilir.
                kilitAlindi = true;
            }

            if (!kilitAlindi)
            {
                MessageBox.Show("Hendek MYO Kütüphanesi zaten açık. Açık pencereyi kullan.",
                    "Hendek MYO Kütüphanesi", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                bool kurulum = args.Contains("--gorevli-kur", StringComparer.Ordinal);
                if (kurulum && string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("MILLET_ILK_YONETICI")))
                {
                    MessageBox.Show("Kurulum için MILLET_ILK_YONETICI değişkenine atanacak kullanıcı adını yaz.",
                        "İlk Yönetici Kurulumu", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return;
                }
                Application.Run(new KarsilamaFormu(kurulum));
            }
            finally
            {
                tekPencere.ReleaseMutex();
            }
        }
    }
}
