namespace Kutuphane.Core;

// Kitap numarasını Code 39 için dar ve geniş çizgi aralıklarına dönüştürür.
public static class KitapBarkodu
{
    private const string Alfabe = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ-. $/+%";
    private static readonly int[] Desenler =
    [
        0x034, 0x121, 0x061, 0x160, 0x031, 0x130, 0x070, 0x025, 0x124, 0x064,
        0x109, 0x049, 0x148, 0x019, 0x118, 0x058, 0x00D, 0x10C, 0x04C, 0x01C,
        0x103, 0x043, 0x142, 0x013, 0x112, 0x052, 0x007, 0x106, 0x046, 0x016,
        0x181, 0x0C1, 0x1C0, 0x091, 0x190, 0x0D0, 0x085, 0x184, 0x0C4,
        0x0A8, 0x0A2, 0x08A, 0x02A
    ];
    private const int BaslangicBitis = 0x094;

    public static int[]? Code39(string kitapNo)
    {
        if (kitapNo.Length is 0 or > 40 || kitapNo.Any(c => !Alfabe.Contains(c)))
            return null;

        var uzunluklar = new List<int>();
        foreach (char karakter in "*" + kitapNo + "*")
        {
            if (uzunluklar.Count != 0)
                uzunluklar.Add(1);
            int desen = karakter == '*' ? BaslangicBitis : Desenler[Alfabe.IndexOf(karakter)];
            for (int bit = 8; bit >= 0; bit--)
                uzunluklar.Add((desen & (1 << bit)) == 0 ? 1 : 3);
        }
        return uzunluklar.ToArray();
    }
}
