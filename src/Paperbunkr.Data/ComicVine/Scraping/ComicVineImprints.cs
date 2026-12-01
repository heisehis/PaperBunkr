namespace Paperbunkr.Data.ComicVine.Scraping;

public static class ComicVineImprints
{
    private const string ActionLab = "Action Lab";
    private const string Amryl = "Amryl Entertainment";
    private const string Ape = "Ape Entertainment";
    private const string Avatar = "Avatar Press";
    private const string Boom = "Boom!";
    private const string DarkHorse = "Dark Horse Comics";
    private const string Dc = "DC Comics";
    private const string Dynamite = "Dynamite Entertainment";
    private const string Hakusensha = "Hakusensha";
    private const string Heroic = "Heroic Publishing";
    private const string Idw = "IDW Publishing";
    private const string Image = "Image";
    private const string Kodansha = "Kodansha";
    private const string Lion = "Lion Forge Comics";
    private const string Malibu = "Malibu";
    private const string Marvel = "Marvel";
    private const string Nbm = "Nbm";
    private const string Penguin = "Penguin Group";
    private const string Radio = "Radio Comix";
    private const string Slg = "Slg Publishing";
    private const string Titan = "Titan Comics";
    private const string Tokuma = "Tokuma Shoten";
    private const string Tokyopop = "Tokyopop";
    private const string Wizard = "Wizard";

    private static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>
    {
        ["2000AD"] = Dc,
        ["Adventure"] = Malibu,
        ["Aircel Publishing"] = Malibu,
        ["America's Best Comics"] = Dc,
        ["Amerotica "] = Nbm,
        ["Antimatter"] = Amryl,
        ["Apparat"] = Avatar,
        ["Archaia"] = Boom,
        ["Berger Books"] = DarkHorse,
        ["BOOM! Box"] = Boom,
        ["Boundless Comics"] = Avatar,
        ["Black Bull"] = Wizard,
        ["Black Crown"] = Idw,
        ["Blu Manga"] = Tokyopop,
        ["CMX"] = Dc,
        ["Chaos! Comics"] = Dynamite,
        ["Cliffhanger"] = Dc,
        ["Comic Bom Bom"] = Kodansha,
        ["ComicsLit"] = Nbm,
        ["Curtis Magazines"] = Marvel,
        ["Danger Zone"] = ActionLab,
        ["Dark Horse Books"] = DarkHorse,
        ["Dark Horse Manga"] = DarkHorse,
        ["Desperado Publishing"] = Image,
        ["Epic"] = Marvel,
        ["Eternity"] = Malibu,
        ["Eurotica "] = Nbm,
        ["Focus"] = Dc,
        ["Helix"] = Dc,
        ["Hero Comics"] = Heroic,
        ["Homage comics"] = Dc,
        ["Hudson Street Press"] = Penguin,
        ["Icon Comics"] = Marvel,
        ["Impact"] = Dc,
        ["Jets Comics"] = Hakusensha,
        ["KaBOOM!"] = Boom,
        ["KiZoic"] = Ape,
        ["Kodansha Comics Digital-First!"] = Kodansha,
        ["Kodansha Comics USA"] = Kodansha,
        ["MAD"] = Dc,
        ["Marvel Digital Comics Unlimited"] = Marvel,
        ["Marvel Knights"] = Marvel,
        ["Marvel Music"] = Marvel,
        ["Marvel Soleil"] = Marvel,
        ["Marvel UK"] = Marvel,
        ["Maverick"] = DarkHorse,
        ["Max"] = Marvel,
        ["Milestone"] = Dc,
        ["Minx"] = Dc,
        ["Papercutz"] = Nbm,
        ["Paradox Press"] = Dc,
        ["Piranha Press"] = Dc,
        ["Quillion"] = Lion,
        ["Razorline"] = Marvel,
        ["Roar Comics"] = Lion,
        ["ShadowLine"] = Image,
        ["Silverline"] = Image,
        ["Sin Factory Comix"] = Radio,
        ["Skybound"] = Image,
        ["Slave Labor"] = Slg,
        ["Star Comics"] = Marvel,
        ["Tangent Comics"] = Dc,
        ["Titan Books"] = Titan,
        ["Todd McFarlane Productions"] = Image,
        ["Tokuma Comics"] = Tokuma,
        ["Top Cow"] = Image,
        ["Top Shelf"] = Idw,
        ["Ultraverse"] = Malibu,
        ["Vertical"] = Kodansha,
        ["Vertigo"] = Dc,
        ["Wildstorm"] = Dc,
        ["Zuda Comics"] = Dc,
    };

    public static string FindParentPublisher(string imprint, IReadOnlyDictionary<string, string>? userOverrides = null)
    {
        string trimmed = imprint.Trim();

        if (userOverrides is not null && userOverrides.TryGetValue(trimmed, out string? overridden))
        {
            return overridden;
        }

        return Map.TryGetValue(trimmed, out string? parent) ? parent : imprint;
    }
}
