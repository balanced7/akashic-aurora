namespace Arsenal.Piano.Core;

public readonly record struct HdrGrading(float PeakNits,float PaperWhite,float HeadroomStops,bool UsesReportedPeak)
{
    // Keep a quarter of the peak range for highlights without making ordinary
    // surfaces dim on low-peak OLED modes. The user's white remains a ceiling.
    public static HdrGrading Resolve(Settings s,float? reportedPeak)
    {
        bool reported=s.AutomaticPeak&&reportedPeak is >=80&&float.IsFinite(reportedPeak.Value);
        float peak=reported?Math.Min(s.PeakNits,reportedPeak!.Value):s.PeakNits;
        float white=Math.Min(s.PaperWhite,peak);
        if(s.AdaptivePaperWhite)white=Math.Min(white,Math.Max(80,peak*.75f));
        return new(peak,white,MathF.Log2(peak/white),reported);
    }
}
