namespace DviqMarketing.Core.Data;

/// <summary>
/// Builds 17-character VINs with a real manufacturer prefix (WMI), the correct model-year code and a valid
/// check digit (position 9). The remaining characters are random, so these are realistic but fictional vehicles.
/// </summary>
public static class VinGenerator
{
    private const string Allowed = "ABCDEFGHJKLMNPRSTUVWXYZ0123456789"; // VINs never use I, O or Q
    private static readonly int[] Weights = [8, 7, 6, 5, 4, 3, 2, 10, 0, 9, 8, 7, 6, 5, 4, 3, 2];

    public static string Create(string wmi, int modelYear, int seed)
    {
        if (wmi.Length != 3) throw new ArgumentException("WMI must be 3 characters.", nameof(wmi));
        var random = new Random(seed);
        char[] vin = new char[17];

        wmi.ToUpperInvariant().CopyTo(0, vin, 0, 3);
        for (int i = 3; i < 8; i++) vin[i] = Allowed[random.Next(Allowed.Length)];
        vin[8] = '0';
        vin[9] = YearCode(modelYear);
        vin[10] = Allowed[random.Next(0, 23)]; // assembly plant (letter)
        for (int i = 11; i < 17; i++) vin[i] = (char)('0' + random.Next(10));

        vin[8] = CheckDigit(vin);
        return new string(vin);
    }

    public static bool IsValid(string vin) =>
        vin.Length == 17 && vin.All(c => Allowed.Contains(c)) && CheckDigit(vin.ToCharArray()) == vin[8];

    private static char CheckDigit(char[] vin)
    {
        int sum = 0;
        for (int i = 0; i < 17; i++) sum += Transliterate(vin[i]) * Weights[i];
        int remainder = sum % 11;
        return remainder == 10 ? 'X' : (char)('0' + remainder);
    }

    private static int Transliterate(char c) => c switch
    {
        >= '0' and <= '9' => c - '0',
        'A' or 'J' => 1,
        'B' or 'K' or 'S' => 2,
        'C' or 'L' or 'T' => 3,
        'D' or 'M' or 'U' => 4,
        'E' or 'N' or 'V' => 5,
        'F' or 'W' => 6,
        'G' or 'P' or 'X' => 7,
        'H' or 'Y' => 8,
        'R' or 'Z' => 9,
        _ => throw new ArgumentException($"Invalid VIN character '{c}'."),
    };

    private static char YearCode(int year) => year switch
    {
        2020 => 'L', 2021 => 'M', 2022 => 'N', 2023 => 'P', 2024 => 'R',
        2025 => 'S', 2026 => 'T', 2027 => 'V', 2028 => 'W', 2029 => 'X',
        _ => throw new ArgumentOutOfRangeException(nameof(year), "Sample VINs support model years 2020 to 2029."),
    };
}
