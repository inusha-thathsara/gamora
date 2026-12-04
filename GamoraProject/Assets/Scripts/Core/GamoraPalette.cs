using UnityEngine;

namespace Gamora.Core
{
    /// <summary>
    /// Single source of truth for the GAMORA Last Signal tropical low-poly art bible palette.
    /// </summary>
    public static class GamoraPalette
    {
        public static readonly Color SandDry        = Hex(0xDFC697);
        public static readonly Color SandWet        = Hex(0xB69666);
        public static readonly Color OceanDeep      = Hex(0x1D5F6E);
        public static readonly Color OceanShallow   = Hex(0x4C98A0);
        public static readonly Color SkyZenith      = Hex(0x3B6F84);
        public static readonly Color SkyHorizon     = Hex(0xEBD3A7);
        public static readonly Color SunWarm        = Hex(0xFFE7BF);
        public static readonly Color AmbientSky     = Hex(0x729FAE);
        public static readonly Color AmbientEquator = Hex(0xC8BFA6);
        public static readonly Color AmbientGround  = Hex(0x3E352A);
        public static readonly Color FogMist        = Hex(0x9BBAC0);

        public static readonly Color AccentAmber    = Hex(0xF2A93B);
        public static readonly Color HealthRed      = Hex(0xD94B43);
        public static readonly Color StaminaGold    = Hex(0xE6B84C);
        public static readonly Color HungerGreen    = Hex(0x6FB359);

        public static readonly Color HudPanel       = Hex(0x171E22, 0.78f);
        public static readonly Color HudBarBg       = Hex(0x0E1316, 0.85f);
        public static readonly Color HudText        = Hex(0xF4ECE0);
        public static readonly Color HudMuted       = Hex(0xB6C2C4);
        public static readonly Color FadeBlack      = Hex(0x0A0E10, 1.0f);

        // Army Camp & Timed Storm Extraction
        public static readonly Color CampSkyDusk    = Hex(0x28414E);
        public static readonly Color CampSkyHorizon = Hex(0x5E7E7D);
        public static readonly Color CampFogTeal    = Hex(0x254952);
        public static readonly Color CampSunDusk    = Hex(0xE8B987);
        public static readonly Color LanternAmber   = Hex(0xFFB347);
        public static readonly Color FlareRed       = Hex(0xFF3E29);
        public static readonly Color StormFog       = Hex(0x162930);

        public static Color Hex(int rgb, float a = 1f) => new(
            ((rgb >> 16) & 0xFF) / 255f,
            ((rgb >> 8) & 0xFF) / 255f,
            (rgb & 0xFF) / 255f,
            a);
    }
}
