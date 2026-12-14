namespace Arsenal.Piano.Core;
public sealed record InstrumentInfo(string Id,string Name,string Detail,string Family,int Accent);
public static class InstrumentCatalog
{
    public static readonly InstrumentInfo[] All=[
        new("page","Page keys","The original stage","Keys",0x9fc8d9),new("keylab88mk3","KeyLab 88 mk3","Pads, controls and a live display","Keys",0xe6ddd1),
        new("concert-grand","Concert grand","Lacquer, brass and 236 strings","Acoustic",0xd9ae72),new("upright","Upright","Walnut, candlelight and felt","Acoustic",0xc89063),
        new("suitcase-ep","Suitcase EP","73 keys and singing tines","Electric",0x98c4bd),new("vintage-synth","Vintage synth","61 keys and warm analog lamps","Electric",0xe0a070),
        new("glass-piano","Crystal grand","A transparent view of every note","Crystal",0xa4dae8),new("aether","Aether","Platinum and spectral ribbons","Crystal",0xb6e8ee),
        new("solstice","Solstice","Opal, champagne and living light","Crystal",0xf3c798),new("nocturne","Nocturne","A sky held in smoked glass","Crystal",0xc7b7ff),
        new("light-kimi-aurora","Aurora Harp","Travelling waves of colored light","Light",0x88e7c5),new("light-deepseek-orrery","Orrery of Light","A celestial fan of resonant bands","Light",0xe6ba79),
        new("light-vandor-ornithopter","Ornithopter","Eighty-eight luminous wings","Light",0xcfad80),new("light-vandor-abyssal","Abyssal","Bells and tentacles in deep water","Light",0x73ceda),
        new("neon-archive","Neon Archive","Holograms riding luminous rails","Worlds",0x54d9f0),new("astral-reliquary","Astral Reliquary","Crystals within celestial rings","Worlds",0xb194ed)
    ];
    public static InstrumentInfo Find(string id)=>All.FirstOrDefault(x=>x.Id==id)??All[6];
}
