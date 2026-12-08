namespace BGAPI.Cosmic.Importer.Rules;

/// <summary>X01 D35: the IAU full name for an OpenNGC code. Se1 and Se2 (the two parts of Serpens) are Serpens.</summary>
public static class Constellations
{
    private static readonly Dictionary<string, string> ByCode = new(StringComparer.Ordinal)
    {
        ["And"] = "Andromeda",
        ["Ant"] = "Antlia",
        ["Aps"] = "Apus",
        ["Aqr"] = "Aquarius",
        ["Aql"] = "Aquila",
        ["Ara"] = "Ara",
        ["Ari"] = "Aries",
        ["Aur"] = "Auriga",
        ["Boo"] = "Boötes",
        ["Cae"] = "Caelum",
        ["Cam"] = "Camelopardalis",
        ["Cnc"] = "Cancer",
        ["CVn"] = "Canes Venatici",
        ["CMa"] = "Canis Major",
        ["CMi"] = "Canis Minor",
        ["Cap"] = "Capricornus",
        ["Car"] = "Carina",
        ["Cas"] = "Cassiopeia",
        ["Cen"] = "Centaurus",
        ["Cep"] = "Cepheus",
        ["Cet"] = "Cetus",
        ["Cha"] = "Chamaeleon",
        ["Cir"] = "Circinus",
        ["Col"] = "Columba",
        ["Com"] = "Coma Berenices",
        ["CrA"] = "Corona Australis",
        ["CrB"] = "Corona Borealis",
        ["Crv"] = "Corvus",
        ["Crt"] = "Crater",
        ["Cru"] = "Crux",
        ["Cyg"] = "Cygnus",
        ["Del"] = "Delphinus",
        ["Dor"] = "Dorado",
        ["Dra"] = "Draco",
        ["Equ"] = "Equuleus",
        ["Eri"] = "Eridanus",
        ["For"] = "Fornax",
        ["Gem"] = "Gemini",
        ["Gru"] = "Grus",
        ["Her"] = "Hercules",
        ["Hor"] = "Horologium",
        ["Hya"] = "Hydra",
        ["Hyi"] = "Hydrus",
        ["Ind"] = "Indus",
        ["Lac"] = "Lacerta",
        ["Leo"] = "Leo",
        ["LMi"] = "Leo Minor",
        ["Lep"] = "Lepus",
        ["Lib"] = "Libra",
        ["Lup"] = "Lupus",
        ["Lyn"] = "Lynx",
        ["Lyr"] = "Lyra",
        ["Men"] = "Mensa",
        ["Mic"] = "Microscopium",
        ["Mon"] = "Monoceros",
        ["Mus"] = "Musca",
        ["Nor"] = "Norma",
        ["Oct"] = "Octans",
        ["Oph"] = "Ophiuchus",
        ["Ori"] = "Orion",
        ["Pav"] = "Pavo",
        ["Peg"] = "Pegasus",
        ["Per"] = "Perseus",
        ["Phe"] = "Phoenix",
        ["Pic"] = "Pictor",
        ["Psc"] = "Pisces",
        ["PsA"] = "Piscis Austrinus",
        ["Pup"] = "Puppis",
        ["Pyx"] = "Pyxis",
        ["Ret"] = "Reticulum",
        ["Sge"] = "Sagitta",
        ["Sgr"] = "Sagittarius",
        ["Sco"] = "Scorpius",
        ["Scl"] = "Sculptor",
        ["Sct"] = "Scutum",
        ["Ser"] = "Serpens",
        ["Sex"] = "Sextans",
        ["Tau"] = "Taurus",
        ["Tel"] = "Telescopium",
        ["Tri"] = "Triangulum",
        ["TrA"] = "Triangulum Australe",
        ["Tuc"] = "Tucana",
        ["UMa"] = "Ursa Major",
        ["UMi"] = "Ursa Minor",
        ["Vel"] = "Vela",
        ["Vir"] = "Virgo",
        ["Vol"] = "Volans",
        ["Vul"] = "Vulpecula",
        ["Se1"] = "Serpens",
        ["Se2"] = "Serpens",
    };

    public static IReadOnlyCollection<string> AllNames { get; } = ByCode.Values.Distinct(StringComparer.Ordinal).ToList();

    public static string? FullName(string? code) =>
        code is not null && ByCode.TryGetValue(code, out var name) ? name : null;

    /// <summary>The same constellation: case and accents do not count (Bootes = Boötes); Serpens Caput and Serpens Cauda are Serpens.</summary>
    public static bool Same(string a, string b) => Key(a) == Key(b);

    private static string Key(string name)
    {
        var plain = new string(name.Normalize(System.Text.NormalizationForm.FormD)
            .Where(ch => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(ch) != System.Globalization.UnicodeCategory.NonSpacingMark)
            .ToArray()).Trim().ToLowerInvariant();
        return plain.StartsWith("serpens", StringComparison.Ordinal) ? "serpens" : plain;
    }
}
