namespace Arsenal.Piano.Core;
public sealed record KeyboardLook(string Id,string Name,string Detail);
public static class KeyboardLooks
{
    public static readonly KeyboardLook[] All=[
        new("original","Original ivory","Classic ivory and ebony"),
        new("copper-prism","Copper prism","Morphing RGB contours � light-scattering mist"),
        new("tidal-caustics","Tidal caustics","Refracted turquoise pools � sculpted water"),
        new("opal-vault","Opal vault","Layered jewel chambers � optical depth"),
        new("amethyst-plasma","Amethyst plasma","Violet ceramic · neon filaments"),
        new("jade-river","Jade river","Sea-green ceramic · aurora ribbons"),
        new("copper-contours","Copper contours","Weathered blue metal · amber contours"),
        new("patina-currents","Patina currents","Jewel topography · travelling light"),
        new("engraved-resonance","Engraved resonance","Etched bronze · interference rings"),
        new("opal","Black opal","Pearl and black opal · shifting fire"),
        new("dragon","Abyssal dragon","Midnight scales · luminous seams"),
        new("kintsugi","Kintsugi afterglow","Porcelain and jade · gold repairs"),
        new("velvet","Magnetic velvet","Petrol blue · brushed satin currents"),
        new("mercury","Mercury tides","Silver and titanium · reflected ripples"),
        new("atlas","Gravitational atlas","Fine stars · bending orbital traces"),
        new("glacial","Glacial fire","Frost and sapphire · warm fractures"),
        new("calligraphy","Living calligraphy","Ivory and ink · metallic brushstrokes"),
        new("solar-embers","Solar embers","Forged enamel · molten seams")
    ];
    public static readonly string[] Scales=["Auto","ionian","dorian","phrygian","lydian","mixolydian","aeolian","locrian","major-pentatonic","minor-pentatonic","blues","harmonic-minor","melodic-minor"];
    public static readonly string[] ScaleStyles=["glass","flow","inlay","holo","aurora","circuit","prism","piping","velvet","current","gold","opal","ember"];
}
