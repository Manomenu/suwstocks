namespace Suwstocks.Twins.Finnhub;

internal static class SampleNews
{
    public static readonly IReadOnlyList<TwinNews> All =
    [
        new(
            "HLVD",
            0,
            "Halvard Instruments wins a calibration contract with a regional utility",
            "Halvard Instruments said a regional utility chose its calibration software for five years.",
            "Twin Wire"
        ),
        new(
            "HLVD",
            1,
            "Halvard Instruments to present at an industrial technology conference",
            "Halvard Instruments' chief executive will speak at an industry conference next month.",
            "Twin Daily"
        ),
        new(
            "BRNK",
            0,
            "Brannock Optics faces a patent suit over its lens coating",
            "A rival filed a patent infringement suit against Brannock Optics in a federal court.",
            "Twin Wire"
        ),
        new(
            "BRNK",
            1,
            "Brannock Optics opens a second plant",
            "Brannock Optics started production at a second plant to meet demand from camera makers.",
            "Twin Daily"
        ),
        new(
            "CNDR",
            1,
            "Condor Glass cuts prices of camera lenses",
            "Condor Glass lowered the prices of its camera lenses by a tenth, the company said.",
            "Twin Wire"
        ),
    ];
}
