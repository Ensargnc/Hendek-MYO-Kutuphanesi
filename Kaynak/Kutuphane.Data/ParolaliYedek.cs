using System.Security.Cryptography;

namespace Kutuphane.Data;

// SQLite yedek dosyasını paroladan türetilen anahtarla şifreler ve dosya bütünlüğünü doğrular.
internal static class ParolaliYedek
{
    private static ReadOnlySpan<byte> Imza => "MILLET-DB-1\n"u8;
    private const int TuzBoyutu = 16;
    private const int NonceBoyutu = 12;
    private const int EtiketBoyutu = 16;
    private const int Sinir = 128 * 1024 * 1024;
    private static int BaslikBoyutu => Imza.Length + TuzBoyutu + NonceBoyutu + EtiketBoyutu;

    internal static void Sifrele(string kaynak, string hedef, string parola)
    {
        byte[] veri = Oku(kaynak, Sinir);
        byte[] sifreli = new byte[BaslikBoyutu + veri.Length];
        Imza.CopyTo(sifreli);
        var tuz = sifreli.AsSpan(Imza.Length, TuzBoyutu);
        var nonce = sifreli.AsSpan(Imza.Length + TuzBoyutu, NonceBoyutu);
        var etiket = sifreli.AsSpan(BaslikBoyutu - EtiketBoyutu, EtiketBoyutu);
        RandomNumberGenerator.Fill(tuz);
        RandomNumberGenerator.Fill(nonce);
        byte[] anahtar = Anahtar(parola, tuz);
        try
        {
            using var sifre = new AesGcm(anahtar, EtiketBoyutu);
            sifre.Encrypt(nonce, veri, sifreli.AsSpan(BaslikBoyutu), etiket, Imza);
            File.WriteAllBytes(hedef, sifreli);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(anahtar);
            CryptographicOperations.ZeroMemory(veri);
        }
    }

    // Doğrulama etiketi geçerliyse açık dosya yazılır. Yanlış parola veya değişmiş dosya reddedilir.
    internal static void Coz(string kaynak, string hedef, string parola)
    {
        byte[] sifreli = Oku(kaynak, Sinir + BaslikBoyutu);
        if (sifreli.Length <= BaslikBoyutu || !sifreli.AsSpan().StartsWith(Imza))
            throw new InvalidDataException("Bu dosya geçerli bir şifreli kütüphane yedeği değil.");
        byte[] veri = new byte[sifreli.Length - BaslikBoyutu];
        var tuz = sifreli.AsSpan(Imza.Length, TuzBoyutu);
        var nonce = sifreli.AsSpan(Imza.Length + TuzBoyutu, NonceBoyutu);
        var etiket = sifreli.AsSpan(BaslikBoyutu - EtiketBoyutu, EtiketBoyutu);
        byte[] anahtar = Anahtar(parola, tuz);
        try
        {
            using var sifre = new AesGcm(anahtar, EtiketBoyutu);
            sifre.Decrypt(nonce, sifreli.AsSpan(BaslikBoyutu), etiket, veri, Imza);
            File.WriteAllBytes(hedef, veri);
        }
        catch (AuthenticationTagMismatchException ex)
        { throw new InvalidDataException("Yedek parolası hatalı veya dosya değiştirilmiş.", ex); }
        finally
        {
            CryptographicOperations.ZeroMemory(anahtar);
            CryptographicOperations.ZeroMemory(veri);
        }
    }

    private static byte[] Oku(string yol, int sinir)
    {
        using var dosya = File.OpenRead(yol);
        if (dosya.Length > sinir)
            throw new InvalidDataException("Yedek, şifreli dosya boyutu sınırını aşıyor.");
        var veri = new byte[(int)dosya.Length];
        dosya.ReadExactly(veri);
        return veri;
    }

    private static byte[] Anahtar(string parola, ReadOnlySpan<byte> tuz) =>
        Rfc2898DeriveBytes.Pbkdf2(parola, tuz, 600_000, HashAlgorithmName.SHA256, 32);
}
