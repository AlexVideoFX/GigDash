using UnityEngine;

namespace GigDash.Core
{
    /// <summary>
    /// Single-source color palette for GigDash (Scott Pilgrim twilight rooftop arcade).
    /// </summary>
    public static class Palette
    {
        public static readonly Color NightIndigo = Hex("#1E1348");
        public static readonly Color SkyTwilight = Hex("#3B193C");
        public static readonly Color SkyHorizon = Hex("#5B2353");
        public static readonly Color SkylineSilhouette = Hex("#281542");
        public static readonly Color RooftopBrick = Hex("#7D5278");
        public static readonly Color PropSteel = Hex("#6E6A86");
        public static readonly Color RunnerPrimary = Hex("#46E09B");
        public static readonly Color RunnerSecondary = Hex("#6B2D5C");
        public static readonly Color ShadowTint = Hex("#351D4A");
        public static readonly Color InkOutline = Hex("#1A0E1E");
        public static readonly Color AccentGold = Hex("#F7DF48");
        public static readonly Color MagentaHot = Hex("#FF2A9D");
        public static readonly Color CyanBeat = Hex("#39F3C8");
        public static readonly Color AccentRed = Hex("#E0483E");
        public static readonly Color CreamText = Hex("#FFF2C2");
        public static readonly Color KeyLightWarm = Hex("#FFE8C8");

        static Color Hex(string html)
        {
            ColorUtility.TryParseHtmlString(html, out var color);
            return color;
        }
    }
}
