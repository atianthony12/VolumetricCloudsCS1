using System;
using ColossalFramework;
using UnityEngine;

namespace VolumetricClouds
{
    /// <summary>
    /// Persisted options, kept in VolumetricClouds.xml next to the log (see
    /// <see cref="SettingsXml"/>), where a player can read and edit them.
    /// </summary>
    /// <remarks>
    /// Every default is a named constant in <see cref="Defaults"/> and nowhere else: the
    /// constructors below read them, the fallbacks inside the renderers read them, and
    /// <see cref="UI.SettingsCatalog"/> carries the same constant on every row, which is what
    /// lets "Reset all settings to defaults" exist at all. A setting does NOT remember its
    /// default -- the constructor's value is only what it holds until the file is read -- so
    /// the catalog is the only thing that can put a default back.
    ///
    /// Editing a default does not change a machine that already has
    /// %LOCALAPPDATA%\Colossal Order\Cities_Skylines\VolumetricClouds.xml: the default is only
    /// used when the setting's line is absent. Use the Reset button (or delete that file with
    /// the game closed) to see a first run.
    ///
    /// The first argument of each constructor is the setting's NAME in the file. When what a
    /// setting means changes, give it a new name: a saved value of a slider that meant
    /// something else is garbage, and the file drops a name nothing reads on its next save.
    /// The third argument, where there is one, is the key it had in the retired
    /// VolumetricClouds.cgs, read once by the import.
    /// </remarks>
    public static class Settings
    {
        /// <summary>
        /// The hotkey's home in the game's settings system: registered with dontSave, so it is
        /// never written (SettingsFile.Save returns at once when it is set; read from its IL)
        /// and there is no file to load. The key stays a SavedInputKey because Unified UI
        /// takes one; VolumetricClouds.xml is where it is kept.
        /// NO DOT in this name: the game's PathUtils.AddExtension CHANGES an extension that is
        /// already there, and the name is read back from the path without one. The first
        /// version was "VolumetricClouds.InMemory", which became VolumetricClouds.cgs -- the
        /// real settings file, loaded under the name "VolumetricClouds" and marked dontSave.
        /// </summary>
        private const string InMemory = "VolumetricCloudsHotkey";

        /// <summary>
        /// Where the panel's button goes, stored by VALUE (append only; <see cref="IconPlaces"/>):
        /// 0 Unified UI's bar (when that is there, else the HUD button), 1 the HUD button, 2 none
        /// (the key alone opens the panel). 1.5.2: it replaced the switch "ShowInUnifiedUI"
        /// (SettingsXml.Retired), whose "false" an older file reads as the HUD button.
        /// </summary>
        public static IntSetting IconPlace { get; private set; }

        /// <summary>The values of <see cref="IconPlace"/>, as stored. Never renumber.</summary>
        public static class IconPlaces
        {
            public const int UnifiedUI = 0;
            public const int Toolbar = 1;
            public const int Never = 2;
        }

        public static SavedInputKey ToggleKey { get; private set; }

        /// <summary>
        /// Hides and shows the whole of Volumetric Weather for now (1.5.0, Shift+F4: the author, "if the
        /// user is editing and the clouds are in the way"). It sets <see cref="HiddenByKey"/>, never
        /// <see cref="CloudsVisible"/>: nothing is saved, no profile changes.
        /// </summary>
        public static SavedInputKey WeatherKey { get; private set; }

        /// <summary>
        /// Hidden by <see cref="WeatherKey"/>: as "Volumetric Weather" unticked, in memory only. Back on
        /// with the key again, by ticking that row, and in every new city (ModController).
        /// </summary>
        public static bool HiddenByKey;

        /// <summary>
        /// Volumetric Weather drawn: the "Volumetric Weather" row ticked and not hidden by the key.
        /// Everything that stops when that row is unticked asks this, not <see cref="CloudsVisible"/>.
        /// </summary>
        public static bool WeatherShown
        {
            get { return (CloudsVisible == null || CloudsVisible.value) && !HiddenByKey; }
        }

        /// <summary>
        /// Where the mod's own button sits when it is not in Unified UI: its top-left corner, in
        /// UI units from the top left of the screen. The player drags it there (1.1.0).
        /// </summary>
        public static FloatSetting HudButtonX { get; private set; }
        public static FloatSetting HudButtonY { get; private set; }

        // (ShowAdvancedInPanel, "Show advanced options in the in-game panel", went in 1.6.0: the panel
        // always has every tab. Its name is retired in SettingsXml.Retired.)

        /// <summary>
        /// THE PANEL'S LOOK (1.5.0, ModsLibCS1.UI.Skin), stored by VALUE (append only): 0
        /// See-through, 1 Game blue, 2 Vanilla (the panel as it was), 3 Frosted, the default. The
        /// default reaches existing files on purpose (no OlderFileInt): the new look is part of the
        /// update, Vanilla one pick away. Never profiled: it is the machine's, not the sky's.
        /// </summary>
        public static IntSetting PanelSkin { get; private set; }

        /// <summary>
        /// Writes every periodic line to the log. Off for subscribers: each Log call is an
        /// open-write-close plus a Unity stack trace, which is fine for a ten-minute test
        /// session and wrong for a four-hour one.
        /// </summary>
        public static BoolSetting DetailedLogging { get; private set; }

        /// <summary>
        /// 0: the game's own language. Otherwise one of <see cref="Localization.LanguageCodes"/>,
        /// counted from 1 -- an append-only table, so a saved choice survives new languages.
        /// </summary>
        public static IntSetting Language { get; private set; }

        /// <summary>
        /// PROFILES (1.3.0): the name of the profile picked at the top of the in-game panel, empty
        /// for none. Its file (VolumetricCloudsProfiles\&lt;name&gt;.xml) is written only by the
        /// panel's "+" and "Save" (see <see cref="Profiles"/>). Never part of a profile: it names
        /// one.
        /// </summary>
        public static StringSetting CurrentProfile { get; private set; }

        /// <summary>
        /// (2026-11-18) The mod's version that last ran with this settings file and had its news shown
        /// (UI.NoticeRule, UI.NewDefaultsNotice). Never part of a profile, never reset.
        /// </summary>
        public static StringSetting ModVersion { get; private set; }

        /// <summary>
        /// (1.5.0) The in-game panel's group headings left OPEN while the advanced options are on (every
        /// other one is folded): their Row.Group names, comma separated. Open ones are kept, not folded
        /// ones, so a group added later starts folded like the rest. The panel's headings are its only
        /// UI; never part of a profile (it is how the panel looks, not the sky).
        /// </summary>
        public static StringSetting PanelOpenGroups { get; private set; }

        /// <summary>
        /// (1.5.0) The in-game panel's rows whose clock is OPEN -- their Day, Sunset and Night lines
        /// shown: their setting names, comma separated. All closed by default; the panel keeps a
        /// player's choice here so it is not opened again every time (the author's call). How the
        /// panel looks, never part of a profile.
        /// </summary>
        public static StringSetting PanelOpenClocks { get; private set; }

        /// <summary>
        /// (1.5.0) The same for the rows whose cloud button is OPEN -- their Clear sky and Overcast
        /// values shown. All closed by default, kept here, never part of a profile.
        /// </summary>
        public static StringSetting PanelOpenWeather { get; private set; }

        /// <summary>
        /// The cloud cover the OVERRIDE asks for, 0..1. Only in effect while
        /// <see cref="CoverageOverride"/> is on; rendering reads CloudWeather.Coverage, never this.
        /// </summary>
        public static FloatSetting Coverage { get; private set; }

        /// <summary>
        /// Off (the default): the cover follows the game's weather. On: <see cref="Coverage"/>
        /// fixes it, for skies the game cannot express -- cloudy with no rain, on demand.
        /// </summary>
        public static BoolSetting CoverageOverride { get; private set; }

        /// <summary>Following the weather: the cover on a clear day, 0..1.</summary>
        public static FloatSetting WeatherFairCoverage { get; private set; }

        /// <summary>Following the weather: the cover in rain or a full cloudy spell, 0..1.</summary>
        public static FloatSetting WeatherOvercastCoverage { get; private set; }

        /// <summary>
        /// Replace the game's camera-locked rain with ours: curtains under the clouds and
        /// world-anchored streaks near the camera, both only where it is raining. On a winter
        /// map the game's rain is snow, and so is ours (1.3.0): flakes, whiter curtains.
        /// </summary>
        public static BoolSetting RainEnabled { get; private set; }

        /// <summary>Multiplier on how dense the rain curtains under the clouds are. 0 = none.</summary>
        public static FloatSetting RainCurtains { get; private set; }

        /// <summary>
        /// Multiplier on the light the rain curtains stand in (the sky's and the sun's, not a strike's),
        /// with a clock: at night the city's light they take can leave them glowing over a dark city.
        /// 100% = the light as before; 0 = a black veil.
        /// </summary>
        public static FloatSetting RainCurtainLight { get; private set; }
        public static FloatSetting RainCurtainLightSunset { get; private set; }
        public static FloatSetting RainCurtainLightNight { get; private set; }

        /// <summary>Multiplier on how many streaks show near the camera. 0 = none.</summary>
        public static FloatSetting RainStreaks { get; private set; }

        /// <summary>Camera height above the ground, in metres, at which the streaks are gone.</summary>
        public static FloatSetting RainStreakHeight { get; private set; }

        /// <summary>Multiplier on each streak's length (1.1 m near, 3.2 m far at 100%).</summary>
        public static FloatSetting RainStreakLength { get; private set; }

        /// <summary>Multiplier on each streak's width (1.2 cm near, 3.5 cm far at 100%).</summary>
        public static FloatSetting RainStreakWidth { get; private set; }

        /// <summary>Multiplier on the streaks' opacity.</summary>
        public static FloatSetting RainStreakOpacity { get; private set; }

        /// <summary>A hue for the streaks, on top of the sky-derived colour. White = none.</summary>
        public static ColorSetting RainStreakColor { get; private set; }

        /// <summary>Multiplier on how fast the rain falls (10 m/s): the streaks AND the curtains' pattern.</summary>
        public static FloatSetting RainFallSpeed { get; private set; }

        /// <summary>
        /// (2026-11-15) "Wind on the rain", 0..2: the city's wind (Sky.WeatherWind) leans the streaks --
        /// near-horizontal in a gale -- carries them, and its gusts roll through as fronts with heavier
        /// bands of rain. 0 = the streaks as before (the curtains' slant). The curtains are unchanged.
        /// </summary>
        public static FloatSetting RainWind { get; private set; }

        /// <summary>(2026-11-15) "Finer rain": small, medium and large drops, a few right at the lens.</summary>
        public static BoolSetting RainDetail { get; private set; }

        /// <summary>
        /// (2026-11-15) "Storm mist", 0..2: in heavy rain and a strong wind, mist rolls low along the streets on
        /// the wind (Sky.WindDebris, its third part). 0 = nothing runs.
        /// </summary>
        public static FloatSetting StormMist { get; private set; }

        /// <summary>
        /// (1.6.1, the author: "Wet roads should be a toggleable option, and it should be off with the old defaults")
        /// "Wet ground" on/off: off, the wet pass draws nothing -- roads, puddles, grass and soil, trees -- whatever
        /// the three rows under it say (Sky.WetGround). A new row: on for everyone, as before it.
        /// </summary>
        public static BoolSetting WetGroundOn { get; private set; }

        /// <summary>
        /// (2026-11-15) "Wet ground", 0..2: wet roads and ground darken, shine and mirror the city, with
        /// puddles on level hard ground and rings from the drops in them (Sky.WetGround). 0 = nothing runs.
        /// </summary>
        public static FloatSetting WetGround { get; private set; }

        /// <summary>
        /// (2026-11-18, the author: "give their own slider for both trees and terrain, decoupling them from Wet Roads
        /// and Puddles") "Wet terrain", 0..2: the share of the ground's wetness bare terrain (grass, soil, fields,
        /// sand) takes, on its own: 0.1 = the 10% it had under Wet roads at 100%. Sky.WetGround.
        /// </summary>
        public static FloatSetting WetTerrain { get; private set; }

        /// <summary>(2026-11-18) "Wet trees", 0..2: the share of the ground's wetness trees take, on their own. Sky.WetGround.</summary>
        public static FloatSetting WetTrees { get; private set; }

        /// <summary>(2026-11-15) "Spray from wheels", 0..3: cars throw spray and mist off wet roads (Sky.WheelSpray). 0 = nothing runs.</summary>
        public static FloatSetting WheelSpray { get; private set; }

        /// <summary>
        /// The rain sound and wet roads follow the clouds too -- and on a winter map road snow,
        /// which the game keeps as road wetness (1.3.0). The one setting that changes what the
        /// simulation sees (see SampleRainIntensityPatch).
        /// </summary>
        public static BoolSetting RainLocalised { get; private set; }

        /// <summary>
        /// How strong the rainbows are (1.3.0, Sky.Rainbow): 1 = as in nature, up to 2. 0 = none,
        /// and nothing of them runs.
        /// </summary>
        public static FloatSetting Rainbows { get; private set; }

        /// <summary>
        /// The share of rains that bring rainbows at all, 0..1 (1.3.0, the Now tab). 1 = nature:
        /// every rain, wherever the sun shines on it.
        /// </summary>
        public static FloatSetting RainbowChance { get; private set; }

        /// <summary>
        /// How often our small waterspouts form (1.5.0, Sky.Waterspouts, the Now tab): 1 = most like
        /// real life on a showery coast, up to 4. 0 = none, and nothing of them runs. Visual only,
        /// for every player, with or without Natural Disasters (whose tornadoes stay the game's).
        /// </summary>
        public static FloatSetting WaterspoutChance { get; private set; }

        /// <summary>Lightning lights the clouds and the rain from inside, and thunder gets our storm flashes.</summary>
        public static BoolSetting LightningEnabled { get; private set; }

        /// <summary>Draw our own bolt, from our cloud base, instead of the game's fixed model.</summary>
        public static BoolSetting LightningReplaceBolt { get; private set; }

        /// <summary>Multiplier on the flash in the clouds and on the bolt.</summary>
        public static FloatSetting LightningBrightness { get; private set; }

        /// <summary>
        /// Off (the default): how often our visual-only lightning flashes follows the rain.
        /// On: <see cref="LightningActivity"/> sets it, e.g. for a dry thunderstorm. Either
        /// way it only ever happens inside cloud, and never starts a fire.
        /// </summary>
        public static BoolSetting LightningOverride { get; private set; }

        /// <summary>
        /// 0..4: from a flash every half minute at 100% to one every 0.75 s at 400%. The key
        /// is unchanged from when it stopped at 100%: below that nothing about its meaning
        /// moved, it has only been given more room.
        /// </summary>
        public static FloatSetting LightningActivity { get; private set; }

        /// <summary>
        /// 0..4: multiplier on the activity a natural downpour produces. The Level 1 "reshape"
        /// answer to "a real storm gives too few strikes", so the override does not have to be
        /// left on for ever.
        /// </summary>
        public static FloatSetting LightningStormScale { get; private set; }

        /// <summary>
        /// (2026-11-15) "Lightning variety", 0..2: bolt shapes (forked, heavy, staccato, dying in the
        /// air, crawlers along the base, cloud to cloud), a leader crawling down first, a wider palette
        /// and colour by distance, bursts of strikes, cracks and rumbles by distance. 0 = 1.5.3's
        /// strikes through the old code paths.
        /// </summary>
        public static FloatSetting LightningVariety { get; private set; }

        /// <summary>
        /// (2026-11-15) "Storms": 0 around the camera (as before), 1 travelling storms (Sky.StormCells:
        /// born upwind, pass over where the camera looks, leave downwind). Stored by value, append-only.
        /// </summary>
        public static IntSetting StormMovement { get; private set; }

        /// <summary>
        /// "Trees move in the wind" (Sky.TreeShaders, Sky.TreeWind): the game's tree shaders rebuilt
        /// with VW's wind -- a lean downwind, gusts rolling across the map, each tree's sway, the leaves'
        /// flutter. OFF by default: a new look, the author judges it in-game first.
        /// </summary>
        public static BoolSetting TreeWind { get; private set; }

        /// <summary>The wind's strength on the trees, 1 = a breezy fair day as designed (0..3).</summary>
        public static FloatSetting TreeWindStrength { get; private set; }

        /// <summary>
        /// "Same wind for every tree" (2026-11-13, the author): every tree on the map takes the whole wind,
        /// wherever it stands. Off (default) = each tree's own share from the game (WeatherManager.GetWindSpeed:
        /// 1 + 2% per metre above the wind grid's height there, 0..2), so trees in hollows and among tall
        /// buildings stand still. On replaces that share with 1 (open ground) in the shaders, Tree Control's
        /// sway factors with it; the gusts and the trees' sizes still vary the motion.
        /// </summary>
        public static BoolSetting TreeWindEverywhere { get; private set; }

        /// <summary>How much the gusts swing the trees' lean (0..2).</summary>
        public static FloatSetting TreeGusts { get; private set; }

        /// <summary>The leaves' and twigs' quick flutter (0..2).</summary>
        public static FloatSetting TreeFlutter { get; private set; }

        /// <summary>How much rain and storms (a waterspout about) strengthen the wind (0..2).</summary>
        public static FloatSetting TreeStorms { get; private set; }

        /// <summary>Leaves torn off and blown about near trees in a strong wind (Sky.WindDebris; 0 = none, 0..3).</summary>
        public static FloatSetting TreeLeaves { get; private set; }

        /// <summary>Dust (blowing snow on a winter map) lifted off dry open ground in a strong wind (Sky.WindDebris; 0..3).</summary>
        public static FloatSetting TreeDust { get; private set; }

        /// <summary>
        /// Fallen leaves in storms (2026-12-04, Sky.FallenLeaves): how thick they lie under the trees at the
        /// storm's height (0 = none, nothing runs; 1 = a crown's ground covered; 0..2).
        /// </summary>
        public static FloatSetting FallenLeaves { get; private set; }

        /// <summary>The wind (breezes, as the Now tab's override) where they begin to come down; thickest a breeze above.</summary>
        public static FloatSetting FallenLeavesWind { get; private set; }

        /// <summary>Minutes of unpaused play they take to thin out once the wind has dropped.</summary>
        public static FloatSetting FallenLeavesStay { get; private set; }

        /// <summary>Which scanned leaves (LeafStorm.KindRedOak / KindMaple / KindBoth; append-only).</summary>
        public static IntSetting FallenLeavesKind { get; private set; }

        /// <summary>Their colours (LeafStorm.Colours*: the scans' own, or a palette; append-only).</summary>
        public static IntSetting FallenLeavesColors { get; private set; }

        /// <summary>A leaf's length, cm (each 75..125% of it).</summary>
        public static FloatSetting FallenLeavesSize { get; private set; }

        /// <summary>How much hue, saturation and brightness differ leaf to leaf (0..1).</summary>
        public static FloatSetting FallenLeavesVariety { get; private set; }

        /// <summary>
        /// Volumetric fog in the cloud pass, in place of the game's even grey-out. The game's
        /// distance haze, edge fog and pollution tint stay. OFF by default: it is the most
        /// expensive thing this mod draws.
        /// </summary>
        public static BoolSetting FogEnabled { get; private set; }

        /// <summary>
        /// Off (the default): the fog follows the game's weather. On: <see cref="FogAmount"/>
        /// sets it, for OUR fog only. (Play It's fog slider writes the game's m_currentFog, which
        /// our fog follows while this is off -- and which also greys the game's own screen fog
        /// and reaches the savegame. This one is visual, and ours alone.)
        /// </summary>
        public static BoolSetting FogOverride { get; private set; }

        /// <summary>0..1: the share of the map that has fog on it. 1 = everywhere.</summary>
        public static FloatSetting FogAmount { get; private set; }

        /// <summary>Multiplier on how thick the fog is inside (how far you can see in it). With a clock (1.5.0).</summary>
        public static FloatSetting FogDensity { get; private set; }
        public static FloatSetting FogDensitySunset { get; private set; }
        public static FloatSetting FogDensityNight { get; private set; }

        /// <summary>
        /// Off (the default): the fog is LEVEL, measured up from the map's sea level like the
        /// game's own fog -- valleys fill, hills stand out of it. On: it is measured from the
        /// ground under it, so the layer drapes over hills. (Until 2026-09-21 that was the only
        /// behaviour; it is liked, and it is the opt-in because level is what fog does.)
        /// </summary>
        public static BoolSetting FogFollowsGround { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0), with <see cref="FogFollowsGround"/>: fog gathers in valleys and low ground,
        /// filling them up towards the level of the land round them, and leaves open high ground.
        /// 1 = fog only in hollows (Sky.FogPlaces). 0, the default, is the fog as it always was.
        /// </summary>
        public static FloatSetting FogInValleys { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0): the share of the water with fog banks on it, drifting ashore with the wind.
        /// Fog of its own, whatever the weather's; it takes the layer's look. 0 = none.
        /// </summary>
        public static FloatSetting FogOverWater { get; private set; }

        /// <summary>
        /// Metres from the reference (sea level, or the ground) to the UNDERSIDE of the fog.
        /// 0 = it starts at the reference; 200 = fog only from 200 m up.
        /// </summary>
        public static FloatSetting FogBase { get; private set; }

        /// <summary>Metres from the underside of the fog to its top: the layer's thickness.</summary>
        public static FloatSetting FogHeight { get; private set; }

        /// <summary>
        /// Metres: how far away the fog is drawn (1.3.1). 9 km, the default and the least, is the fog
        /// as it always was, thinning from the camera on; farther keeps it whole further out and
        /// costs more (Sky.CloudFog.Reach).
        /// </summary>
        public static FloatSetting FogDistance { get; private set; }

        /// <summary>0 = solid, 1 = wispy: how hard fine noise eats into it. The fog's "Break-up".</summary>
        public static FloatSetting FogBreakup { get; private set; }

        /// <summary>Multiplier on how fast the fog drifts and churns. 0 = still.</summary>
        public static FloatSetting FogSpeed { get; private set; }

        /// <summary>
        /// (1.5.0) The three changing-fog sliders below in one switch: off, the fog is the sliders'
        /// as it always was, whatever the three say (they keep their values, greyed out). On, the
        /// default, they do what they say -- so the new row changes nobody's fog.
        /// </summary>
        public static BoolSetting DynamicFog { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0): how much the weather's fog (the game's, or the override's) changes its look
        /// with the time of day and how strong the fog is -- thicker at night and in a big spell,
        /// thinner, lower and wispier on a sunny afternoon. Never more than the fog sliders
        /// (Sky.FogSources). 0, the default, is the fog as it always was.
        /// </summary>
        public static FloatSetting FogChangesWithWeather { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0): the most of the map a morning's fog can cover. It forms overnight, low and
        /// dense, and lifts in the morning (Sky.FogSources). Needs the day/night cycle. 0 = none.
        /// </summary>
        public static FloatSetting MorningFog { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0): the most of the map light mist covers after rain, while the game's ground is
        /// wet (Sky.FogSources). None after snow. 0 = none.
        /// </summary>
        public static FloatSetting MistAfterRain { get; private set; }

        /// <summary>
        /// Multiplier on the fog's own light. Since the brightness decoupling it really is the
        /// fog's brightness: the clouds' brightness no longer reaches it.
        /// </summary>
        public static FloatSetting FogBrightness { get; private set; }
        public static FloatSetting FogBrightnessSunset { get; private set; }
        public static FloatSetting FogBrightnessNight { get; private set; }

        // THE WEATHER (1.5.0, Sky.Overcast): a row with a cloud button has these too -- each time of
        // day's value under an overcast sky (the name of its Clear sky value + "Overcast"), blended
        // with the Clear sky one by the cloud cover. Equal to them for every existing player (a file
        // without them is read as such: Row.OlderFile).
        public static FloatSetting FogBrightnessOvercast { get; private set; }
        public static FloatSetting FogBrightnessSunsetOvercast { get; private set; }
        public static FloatSetting FogBrightnessNightOvercast { get; private set; }

        /// <summary>-1 cool blue-grey .. 0 neutral .. +1 warm. The fog's lean, on top of the light it is in.</summary>
        public static FloatSetting FogTint { get; private set; }
        public static FloatSetting FogTintSunset { get; private set; }
        public static FloatSetting FogTintNight { get; private set; }
        public static FloatSetting FogTintOvercast { get; private set; }
        public static FloatSetting FogTintSunsetOvercast { get; private set; }
        public static FloatSetting FogTintNightOvercast { get; private set; }

        /// <summary>
        /// The fog's colour (1.1.0), on top of the light it is in and the lean above: hue and
        /// saturation only (Sky.CloudTint), so white, the default, changes nothing. The glow of
        /// the city's lights inside the fog keeps the lights' own colours.
        /// </summary>
        public static ColorSetting FogColor { get; private set; }
        public static ColorSetting FogColorSunset { get; private set; }
        public static ColorSetting FogColorNight { get; private set; }
        public static ColorSetting FogColorOvercast { get; private set; }
        public static ColorSetting FogColorSunsetOvercast { get; private set; }
        public static ColorSetting FogColorNightOvercast { get; private set; }

        /// <summary>
        /// The city's lights (lamps, buildings, vehicles) light our fog round them. On by
        /// default -- it only ever runs while the volumetric fog does, at night. Off: nothing
        /// of it runs (FogLampMap is not even created).
        /// </summary>
        public static BoolSetting FogLampsEnabled { get; private set; }

        /// <summary>
        /// How strongly the city's lights light the fog round them, in their own colours. The
        /// halos are a separate thing and are not touched.
        /// </summary>
        public static FloatSetting FogLampLight { get; private set; }

        /// <summary>Metres from a lamp at which its light in the fog is down to 5%.</summary>
        public static FloatSetting FogLampRadius { get; private set; }

        /// <summary>
        /// 0..1 (1.5.0): the same as <see cref="CloudNightOpacity"/>, by day. At 1 the sky behind
        /// a far cloud cannot be seen through it -- a cubemap's painted sun included. 0, the
        /// default until New Defaults 1.6.1 (0.5 since), is the clouds as they always were: by day they fade into the sky behind.
        /// Since the clock (1.5.0) the Day value of "Clouds hide the sky"; the other two below.
        /// </summary>
        public static FloatSetting CloudDayOpacity { get; private set; }

        /// <summary>"Clouds hide the sky" at sunset (1.5.0).</summary>
        public static FloatSetting CloudSunsetOpacity { get; private set; }

        /// <summary>
        /// How much of the clouds' distance transparency is taken away at night, 0..1. At 1
        /// the stars cannot be seen through a cloud. "Clouds hide the sky" at night since 1.5.0
        /// (it meant that already: the name stays).
        /// </summary>
        public static FloatSetting CloudNightOpacity { get; private set; }

        /// <summary>"Clouds hide the sky" under an overcast sky (1.5.0), by day, at sunset, at night.</summary>
        public static FloatSetting CloudDayOpacityOvercast { get; private set; }
        public static FloatSetting CloudSunsetOpacityOvercast { get; private set; }
        public static FloatSetting CloudNightOpacityOvercast { get; private set; }

        /// <summary>Multiplier on the faint pale glow under the clouds at night. 0 = off.</summary>
        public static FloatSetting NightGlow { get; private set; }

        /// <summary>Multiplier on how fast cloud shadows drift.</summary>
        public static FloatSetting WindSpeed { get; private set; }

        /// <summary>
        /// Which way the clouds, the fog and the rain move (1.5.0): Sky.CloudWeather.WindFollow (the
        /// game's wind, as always), WindSlowly (the game's wind, turning gradually) or WindFixed
        /// (<see cref="WindAngle"/>). Stored by value, append-only.
        /// </summary>
        public static IntSetting WindDirection { get; private set; }

        /// <summary>
        /// With a fixed wind direction (1.5.0): degrees, in the game's own convention -- the weather
        /// moves along (sin a, 0, cos a), as WeatherManager.m_windDirection says.
        /// </summary>
        public static FloatSetting WindAngle { get; private set; }

        /// <summary>
        /// Clouds that form, hold and dissolve while they drift (Sky.CloudLifecycle, 2026-11-25): 0% = off (the plain
        /// sky, bit for bit), 100% = one full cycle per place every 8 minutes of game time at 1x, 0-200%. Now tab, not
        /// profiled. Stored as a float, append-only.
        /// </summary>
        public static FloatSetting CloudsFormAndFade { get; private set; }

        /// <summary>
        /// The Now tab's wind (2026-10-30): on, the city's wind (Sky.WeatherWind: the trees, and other
        /// mods' wind such as Real Flag's) is <see cref="WindStrength"/> instead of the weather's (the
        /// Trees rows still scale how the trees answer it). The weather of the moment: not in a profile.
        /// </summary>
        public static BoolSetting WindOverride { get; private set; }

        /// <summary>The overriding wind, in breezes (Sky.TreeWind: 1 = a breezy fair day, 3 a gale).</summary>
        public static FloatSetting WindStrength { get; private set; }

        /// <summary>
        /// World-space size of one weather tile, in metres. Shared by the shadow cookie and
        /// the raymarched clouds so both repeat at the same scale.
        /// </summary>
        public static FloatSetting WeatherTileSize { get; private set; }

        /// <summary>
        /// LARGER WEATHER PATTERN (1.5.0, off): the weather map 4x wider in texels and in metres, so
        /// it repeats 4x further apart with the clouds the same size (Sky.CloudDensityField.LargerScale).
        /// For zooming far out (ACME). Off by default so no city's pattern changes with the update.
        /// </summary>
        public static BoolSetting LargerWeatherPattern { get; private set; }

        /// <summary>
        /// CURVED CLOUDS (trial, 2026-10-23, off): the layer follows the curved Earth and the clouds go down
        /// to the horizon (Sky.CurvedClouds). The stored value is the strength: 1 = the real Earth (100%),
        /// up to 4 (a tighter curve); 0 = off. Its final form waits on the author's look in-game. With a
        /// clock and a cloud button (2026-11-06): read it through <see cref="CurvedCloudsNow"/>. This one
        /// is the Day, Clear sky value.
        /// </summary>
        public static FloatSetting CurvedClouds { get; private set; }
        public static FloatSetting CurvedCloudsSunset { get; private set; }
        public static FloatSetting CurvedCloudsNight { get; private set; }
        public static FloatSetting CurvedCloudsOvercast { get; private set; }
        public static FloatSetting CurvedCloudsSunsetOvercast { get; private set; }
        public static FloatSetting CurvedCloudsNightOvercast { get; private set; }

        /// <summary>Clouds cast shadows on the ground.</summary>
        public static BoolSetting CloudShadows { get; private set; }

        /// <summary>How much direct sunlight thick cloud removes from the ground below it, 0..1. With a clock (1.5.0).</summary>
        public static FloatSetting CloudShadowDarkness { get; private set; }
        public static FloatSetting CloudShadowDarknessSunset { get; private set; }
        public static FloatSetting CloudShadowDarknessNight { get; private set; }

        /// <summary>
        /// Multiplier on cloud optical depth for shadows only. Above 1, thin cloud and cloud
        /// edges cast a fuller shadow, so more of the ground reads as shaded.
        /// </summary>
        public static FloatSetting CloudShadowFullness { get; private set; }

        // The 1.5.0 test switches (skip the empty sky, clouds to the horizon, grain changes every
        // frame, tint smoother clouds) were removed before release: the skip is always on, the jitter
        // stays as it was, no tint. Never in a released file. The far deck came back as a real row,
        // CloudsToHorizon (not the test switch's name), released in 1.5.0, removed 2026-11-06 (the
        // author: Curved clouds at high overcast does it): SettingsXml.Retired, never reuse the name.

        /// <summary>Texels per side of the shadow map. A fixed GPU cost, so it is a lever on a weak card.</summary>
        public static IntSetting ShadowMapResolution { get; private set; }

        /// <summary>How many times a second the shadow map is re-marched.</summary>
        public static IntSetting ShadowMapRate { get; private set; }

        /// <summary>
        /// 0 Low, 1 Medium, 2 High, 3 Custom. Writes the three rows above plus the step count;
        /// touching any of them by hand moves it to Custom. Describes the MACHINE, so it is
        /// never part of a shared preset.
        /// </summary>
        public static IntSetting QualityPreset { get; private set; }

        /// <summary>
        /// THE CLOUD STYLE (Sky.CloudStyle, 1.2), stored by VALUE (append only): 0 Classic, the
        /// cloud layer the mod has always drawn; 1 Cumulus, EVE-Redux V5's model -- every cloud
        /// carved from one big noise, each with its own height; 2 Mixed (1.5.0, Sky.CloudMix),
        /// Soft's puffs with the Classic layer coming in as the intensity rises; 3 Soft (1.5.0,
        /// Sky.CloudSoft), puffs with soft, wispy edges, the layer at high intensity; 4 Auto
        /// (Sky.CloudAuto), Soft becoming Cumulus as the cover rises. Classic by default, for
        /// everyone: the others are chosen on the panel. A settings file from before the row
        /// existed means Classic too, whatever the default (Row.OlderFileInt).
        /// </summary>
        public static IntSetting CloudStyle { get; private set; }

        /// <summary>
        /// Under Cumulus, how much of the Classic layer is mixed in among the heaps, 0..1 (1.3.0,
        /// asked for: "For Cumulus we combined them with our classic style... Maybe we can give the
        /// user the control for this too?"). The layer's share of the cover: 1 = the combination as
        /// it shipped in 1.2 (the default, so nobody's sky changes), 0 = the heaps alone. Under Mixed
        /// and Soft (1.5.0) the same share of their layer.
        /// </summary>
        public static FloatSetting CumulusLayer { get; private set; }

        /// <summary>
        /// 1.5.0, the author: "can we add more variety? ... Same goes for cumulus". The CUMULUS rows,
        /// Cumulus's heaps (Sky.CloudStyle): their size (width and height, 0.5..2), their height alone
        /// (0.5..2) and their amount at a given intensity (0..2). 1 = the heaps as they were (the
        /// defaults: nobody's sky changes). (Mixed's three rows of its own, Big clouds, Cloud shapes and
        /// Texture variety, went with its separate clouds before release, 2026-10-17.)
        /// </summary>
        public static FloatSetting CumulusSize { get; private set; }
        public static FloatSetting CumulusHeight { get; private set; }
        public static FloatSetting CumulusAmount { get; private set; }

        /// <summary>
        /// 2026-11-16, the author: the Cumulus clouds are "too flat on the bottom". ROUNDED CUMULUS BASES
        /// (Sky.CloudStyle.ShapeFor), 0..1: the heaps' undersides formed like their tops, the widest level
        /// higher. 0 = EVE's flat bases exactly (the default: nobody's sky changes).
        /// </summary>
        public static FloatSetting CumulusBases { get; private set; }

        /// <summary>
        /// 2026-11-16, the author: the Cumulus clouds are "just blocks", the Soft style's "like cotton candy". SOFTER
        /// CUMULUS (Sky.CloudStyle.SofterDensity), 0..1: the heaps' edges soft, frayed and pushed about as the puffs'
        /// are. Drawn by the cloud shader's extras variant only. 0 = the heaps exactly as they were (the default:
        /// nobody's sky changes).
        /// </summary>
        public static FloatSetting CumulusSoftness { get; private set; }

        /// <summary>
        /// 2026-11-19, the author, of a reference picture's clouds ("have even more variety than ours"): CLOUD VARIETY (Sky.CloudVariety), 0..1: some
        /// stretches of sky grow towering heaps, others keep flat small ones, the bases on one level. Drawn by the cloud
        /// shader's extras variant only. 0 = the heaps exactly as they were (the default: nobody's sky changes).
        /// </summary>
        public static FloatSetting CloudVariety { get; private set; }

        /// <summary>Vertical extent of the cloud layer, in metres.</summary>
        public static FloatSetting CloudThickness { get; private set; }

        /// <summary>
        /// 2026-11-17, the author: the Classic clouds need their look improved "a LOT", kept as a style of their own.
        /// NATURAL CLASSIC CLOUDS (Sky.ClassicShape), 0..1: the Classic layer's clouds thin towards their edges, domed
        /// on top, their undersides rounding up at the rim, instead of one slab of the same thickness to the edge;
        /// wherever the layer is drawn (Classic, and beside the other styles' clouds). Drawn by the cloud shader's
        /// extras variant only. 0 = the layer exactly as it was (the default: nobody's sky changes).
        /// </summary>
        public static FloatSetting ClassicShape { get; private set; }

        /// <summary>
        /// CLOUD DETAIL (Sky.CloudDetail, 1.2): how sculpted the clouds are, 0..1 -- crisp edges,
        /// puffy billows and the light and shade that show them. 0 is off: the soft look from
        /// before, exactly. On with the update for everyone (the author's call, 2026-09-26).
        /// </summary>
        public static FloatSetting CloudDetail { get; private set; }

        /// <summary>
        /// How hard fine noise erodes the clouds: 0 leaves smooth solid masses, the 0.3
        /// default gives soft cumulus, higher tears them into ragged tufts and opens gaps.
        /// </summary>
        public static FloatSetting CloudBreakup { get; private set; }

        /// <summary>Frequency of that erosion noise: low tears off big chunks, high makes fine wisps.</summary>
        public static FloatSetting CloudBreakupScale { get; private set; }

        /// <summary>
        /// CLOUD FRAGMENTS (Sky.CloudFragments): the share of the sky, 0..1, covered by small, thin
        /// shreds clustered round the big clouds, in the same layer. 0 is off and nothing of it runs.
        /// </summary>
        public static FloatSetting CloudFragments { get; private set; }

        /// <summary>
        /// Their style, stored by VALUE (append only): 0 Clustered (round the big clouds),
        /// 1 Scattered, 2 Wispy (thinner, fainter, more torn). See Sky.CloudFragments.
        /// </summary>
        public static IntSetting CloudFragmentStyle { get; private set; }

        /// <summary>
        /// The colour of the light on the clouds' SUNLIT side (the moon's at night): tops, sunny
        /// flanks, the bright rim towards the sun. Hue and saturation only (Sky.CloudTint);
        /// white, the default, changes nothing.
        /// </summary>
        public static ColorSetting CloudSunlitColor { get; private set; }

        /// <summary>
        /// The colour of the clouds' SHADED side: the sky light on undersides and shadowed
        /// flanks, and the glow under the base at night (city light, in real life often orange).
        /// </summary>
        public static ColorSetting CloudShadeColor { get; private set; }

        // THE TIME OF DAY (1.5.0, Sky.TimeOfDay): a row with a clock has its Day value (the setting
        // above it, under its old name) and these two, blended by the sun's height. The three are
        // equal for every existing player (a file without them is read as such: Row.OlderFile).
        // "Different colours at night" (1.3.0: CloudNightColors, CloudMoonlitColor,
        // CloudNightShadeColor) became the two colours' Night values; its names are retired
        // (SettingsXml.Retired), read only to carry an older file's night over. Never reuse them.
        public static ColorSetting CloudSunlitColorSunset { get; private set; }
        public static ColorSetting CloudSunlitColorNight { get; private set; }
        public static ColorSetting CloudShadeColorSunset { get; private set; }
        public static ColorSetting CloudShadeColorNight { get; private set; }
        public static ColorSetting CloudSunlitColorOvercast { get; private set; }
        public static ColorSetting CloudSunlitColorSunsetOvercast { get; private set; }
        public static ColorSetting CloudSunlitColorNightOvercast { get; private set; }
        public static ColorSetting CloudShadeColorOvercast { get; private set; }
        public static ColorSetting CloudShadeColorSunsetOvercast { get; private set; }
        public static ColorSetting CloudShadeColorNightOvercast { get; private set; }

        /// <summary>
        /// DISTANT CLOUDS (1.5.0, Sky/SkyLayer; its own panel tab): photographed skies behind the clouds,
        /// one amount per kind, 0..1; they add up. 0 is off, and with all four at 0 nothing of it exists.
        /// A kind's amount is how much of ITS PICTURE of the moment shows (a cut: thin parts first; since
        /// 2026-11-25, Sky/SkyLayerMix; before, the amount walked through the kind's pictures).
        /// </summary>
        /// <summary>On: the four below are not read; the mod mixes the kinds itself, changing as the sky travels.</summary>
        public static BoolSetting DynamicDistantClouds { get; private set; }
        public static FloatSetting SkyCirrus { get; private set; }
        public static FloatSetting SkySheepClouds { get; private set; }
        public static FloatSetting SkyFarClouds { get; private set; }
        public static FloatSetting SkyCloudLayers { get; private set; }

        /// <summary>Multiplier on cloud optical density (by day; with a clock since 1.5.0).</summary>
        public static FloatSetting CloudDensity { get; private set; }
        public static FloatSetting CloudDensitySunset { get; private set; }
        public static FloatSetting CloudDensityNight { get; private set; }
        public static FloatSetting CloudDensityOvercast { get; private set; }
        public static FloatSetting CloudDensitySunsetOvercast { get; private set; }
        public static FloatSetting CloudDensityNightOvercast { get; private set; }

        /// <summary>
        /// The light inside the clouds, one setting for three parts (the author, 2026-10-04: "merge
        /// them"): sunlight soaking through thin and middling cloud (Sky/LightThrough), the sky light
        /// in the shade and the sunlit ground's light on the undersides (Sky/CloudShade). 0 = the
        /// light from before, 1 = the look chosen, 2 = all three at twice that.
        /// </summary>
        public static FloatSetting LightInsideClouds { get; private set; }
        public static FloatSetting LightInsideCloudsSunset { get; private set; }
        public static FloatSetting LightInsideCloudsNight { get; private set; }
        public static FloatSetting LightInsideCloudsOvercast { get; private set; }
        public static FloatSetting LightInsideCloudsSunsetOvercast { get; private set; }
        public static FloatSetting LightInsideCloudsNightOvercast { get; private set; }

        /// <summary>
        /// The clouds keep the low sun's light, redder, until it has set for them (Sky/SunsetLight):
        /// 0 = the game's sun as before, 1 = the look chosen, 2 = as if the clouds stood twice as high.
        /// </summary>
        public static FloatSetting SunsetLight { get; private set; }

        /// <summary>
        /// "Cloud brightness" (1.5.0): how brightly the clouds are lit, under a clear sky and under a
        /// full overcast, at each time of day -- a multiplier on their light. One row with a clock and a
        /// cloud button where 1.4.0 had four: "Brightness follows the cloud intensity" (Auto) with its
        /// "clear sky" and "full overcast", and the fixed brightness. Their names are retired
        /// (SettingsXml.Retired; never reuse them) and read once to carry an older file over exactly
        /// (SettingsCatalog.OlderLight): Auto on, its clear sky and full overcast; Auto off, the fixed
        /// value under both, the overcast one dimmed by "Clouds dim at full overcast to" as it was.
        /// </summary>
        public static FloatSetting CloudLight { get; private set; }
        public static FloatSetting CloudLightSunset { get; private set; }
        public static FloatSetting CloudLightNight { get; private set; }
        public static FloatSetting CloudLightOvercast { get; private set; }
        public static FloatSetting CloudLightSunsetOvercast { get; private set; }
        public static FloatSetting CloudLightNightOvercast { get; private set; }

        /// <summary>
        /// "Brightness difference between clouds" (2026-11-16, Sky.CloudStyle.CloudLightScale), 0..1, under Mixed and
        /// Auto only: 1 = the sky as before (soft clouds where the sky does not lean to heaps lit at their own lower
        /// level), 0 = soft clouds and heaps equally bright where the sun reaches them. Stored as "CloudLightGap"
        /// since 2026-11-18 (default 0, even; 50% since New Defaults 1.6.1, 2026-11-20, for new installs and a Reset
        /// only): its first name, "CloudLightDifference" (default 100%), only dev builds
        /// wrote, and it is retired (SettingsXml.Retired) so the even sky reaches the files that hold 100%.
        /// </summary>
        public static FloatSetting CloudLightDifference { get; private set; }

        /// <summary>Raymarch steps per pixel. Cost scales linearly.</summary>
        public static FloatSetting CloudQuality { get; private set; }

        /// <summary>Let scene geometry hide clouds behind it. Diagnostic escape hatch.</summary>
        public static BoolSetting CloudDepthOcclusion { get; private set; }

        /// <summary>
        /// Smoother clouds (1.5.0, Sky/CloudTemporal): the clouds marched at half size and blended over the
        /// frames for the main camera. On by default since 2026-11-07 (see Defaults.Temporal).
        /// </summary>
        public static BoolSetting CloudTemporal { get; private set; }

        /// <summary>
        /// (2026-11-17) How large Smoother clouds marches the clouds (Sky/SmootherSize), stored by value, append-only:
        /// 0 half the screen each way (the default, as before), 1 by the screen's size (half up to 1440 lines, a third
        /// above), 2 a third, 3 a quarter. The machine's choice: never in a profile.
        /// </summary>
        public static IntSetting SmootherCloudsSize { get; private set; }

        /// <summary>
        /// Simpler clouds (2026-11-02, Sky/CloudShaders): the light cloud shaders (about 1.4.0's) first, for an
        /// older or weaker graphics card. Read when a city loads. Off by default: the mod picks them by itself
        /// only where the whole ones draw nothing.
        /// </summary>
        public static BoolSetting SimplerClouds { get; private set; }

        /// <summary>
        /// World illumination at 100% coverage, 0..1. Overcast, not night. The CLOUD never takes it
        /// since 1.5.0 (Cloud brightness has its own Overcast values; with Auto brightness on it never
        /// did): it dims only the fog's sunlight. Kept for the players who set it,
        /// out of the panel (the author: "keep it since it's an old setting").
        /// </summary>
        public static FloatSetting MinIllumination { get; private set; }

        // "Brightness differs at night" (1.3.0: CloudNightBrightness and its three night values)
        // became the brightness's Night values in 1.5.0; its names are retired
        // (SettingsXml.Retired), read only to carry an older file's night over. Never reuse them.

        /// <summary>Draw the clouds at all. Off: no clouds, no shadows, no rain from them.</summary>
        public static BoolSetting CloudsVisible { get; private set; }

        /// <summary>Cloud layer height above sea level, in metres.</summary>
        public static FloatSetting CloudAltitude { get; private set; }

        /// <summary>
        /// The one halo switch: the ported replacement shader (brightness, tightness and size
        /// exposed; no NaN "box") on every street, building and vehicle light. Off = the game's
        /// lights untouched. The fog the halos see is the world's (Lighting.HaloOverride).
        /// </summary>
        public static BoolSetting HaloEnabled { get; private set; }

        /// <summary>Multiplier on glow amplitude.</summary>
        public static FloatSetting HaloBrightness { get; private set; }

        /// <summary>
        /// Multiplier on the falloff exponent: above 1 keeps the bright core and sheds the wide
        /// haze, which is what makes a halo read as small. Replacement shader only.
        /// </summary>
        public static FloatSetting HaloTightness { get; private set; }

        /// <summary>Multiplier on the glow's world radius. Replacement shader only.</summary>
        public static FloatSetting HaloRadius { get; private set; }

        /// <summary>
        /// Lamps closer to the camera than this (metres) get the three "near" multipliers below
        /// in full, fading out to none at twice the distance. A halo has a fixed world size, so
        /// what makes a distant lamp a crisp dot makes one 100 m away a blob. 0 = off.
        /// Replacement shader only.
        /// </summary>
        public static FloatSetting HaloNearLightDistance { get; private set; }

        /// <summary>Near lamps: multiplier on top of <see cref="HaloBrightness"/>.</summary>
        public static FloatSetting HaloNearLightBrightness { get; private set; }

        /// <summary>Near lamps: multiplier on top of <see cref="HaloTightness"/>.</summary>
        public static FloatSetting HaloNearLightTightness { get; private set; }

        /// <summary>Near lamps: multiplier on top of <see cref="HaloRadius"/>.</summary>
        public static FloatSetting HaloNearLightRadius { get; private set; }

        /// <summary>
        /// The close glare round lamps near the camera (1.5.2): a soft glow that hugs the lamp,
        /// as DLSS 5 draws it on the author's night shots. 1 = the designed strength, 0 = none.
        /// Replacement shader only (LightHalo.shader's header has the shape).
        /// </summary>
        public static FloatSetting HaloGlare { get; private set; }

        /// <summary>The glare's world size: 1 = a 0.25 m core, gone by 1.5 m.</summary>
        public static FloatSetting HaloGlareSize { get; private set; }

        /// <summary>
        /// Lamps closer than this (metres) get the glare in full, fading to none at twice the
        /// distance, so far lamps never sum into a haze. 0 = no glare anywhere.
        /// </summary>
        public static FloatSetting HaloGlareDistance { get; private set; }

        /// <summary>
        /// The close glare grows in fog and rain as the halo does (its amplitude and spread from the
        /// same fog and rain streaks); off, it is the same in any weather (1.5.2's).
        /// </summary>
        public static BoolSetting HaloGlareDynamic { get; private set; }

        /// <summary>
        /// The flare round lamps nearer than <see cref="HaloNearLightDistance"/> (2026-11-17): thin
        /// rays out from each lamp in screen pixels, as another mod's warning lights have. 1 = the designed
        /// strength, 0 = none. Blended to <see cref="HaloFlareFar"/> by twice that distance, as the
        /// near rows are. Replacement shader only (LightHalo.shader's header has the shape).
        /// </summary>
        public static FloatSetting HaloFlareNear { get; private set; }

        /// <summary>The flare round lamps further than twice the near lights' distance; 0 = none.</summary>
        public static FloatSetting HaloFlareFar { get; private set; }

        /// <summary>
        /// The flare's size on near lamps: its rays' length, against the designed 4 px of a 1080-line
        /// view (1). Blended to <see cref="HaloFlareSizeFar"/> as the strengths are.
        /// </summary>
        public static FloatSetting HaloFlareSizeNear { get; private set; }

        /// <summary>The flare's size on distant lamps (1 = the designed length).</summary>
        public static FloatSetting HaloFlareSizeFar { get; private set; }

        /// <summary>How thick each ray is, against the designed 0.5 px sigma (1).</summary>
        public static FloatSetting HaloFlareThickness { get; private set; }

        /// <summary>
        /// The long spikes against the fine rays: 0 only the fine rays, 1 both as designed, 2 only the
        /// spikes (each side at full up to 1, then the other fades out).
        /// </summary>
        public static FloatSetting HaloFlareSpikes { get; private set; }

        /// <summary>How many long spikes: 4, 6 (as designed) or 8. Stored as the number itself.</summary>
        public static IntSetting HaloFlareSpikeCount { get; private set; }

        /// <summary>
        /// The flare on VEHICLES' lights (2026-11-17), drawn in the replacement dynamic halo: lights drawn while
        /// Vehicle.RenderInstance runs (Lighting/HaloPatches.cs). 1 = the designed strength, 0 = none. Not
        /// near/far blended: a vehicle is never far enough to need it (they are drawn to a few hundred metres).
        /// </summary>
        public static FloatSetting HaloFlareVehicles { get; private set; }

        /// <summary>The vehicles' rays' length, against the designed 4 px (1).</summary>
        public static FloatSetting HaloFlareSizeVehicles { get; private set; }

        // REMOVED in 1.1.1, both on the Halos tab; their element names stay retired, never reuse
        // them:
        // - "Adjust dynamic lights (vehicles)" (HaloAdjustEnabled) with HaloRangeScale,
        //   DynamicHaloCutoff and the hidden HaloIntensityScale. They scaled the range and
        //   brightness of EVERY light going through LightSystem.DrawLight -- Intersection Marking
        //   Tool's lamps and other props too, not just vehicles -- and the range is the light
        //   itself, not only its halo, so switching it on put those lights out.
        // - "Vehicle light halos" (HaloVehicleBrightness). It reached the shader (~57k dynamic
        //   lights a second, all with a halo requested), but 0% and 300% looked the same in-game
        //   (2026-09-24): at the lamps' tightness a vehicle's spot-light glow is invisible either
        //   way. The shader still takes a brightness for untagged lights: HaloOverride pins it.

        /// <summary>
        /// Every default, in one place. Re-snapshotted for release from the author's
        /// VolumetricClouds.xml on 2026-09-21, read by eye. Left out, because they are
        /// per-machine or promises the Workshop page makes rather than a look: the file had
        /// "Ignore the game's weather" ON (the clouds follow the weather out of the box), halos
        /// ON (off until asked for), "Show advanced options" and "Detailed logging" ON (the
        /// author's machine), and the preset at Custom with exactly the High preset's numbers.
        /// </summary>
        public static class Defaults
        {
            // ---- housekeeping ----
            public const int IconPlace = IconPlaces.UnifiedUI;
            public const bool DetailedLogging = false;

            /// <summary>Frosted glass (ModsLibCS1.UI.Skin.Frosted), for existing players too (the author's call).</summary>
            public const int PanelSkin = 3;

            /// <summary>Where the button always stood before it could be dragged.</summary>
            public const float HudButtonX = 10f;
            public const float HudButtonY = 60f;

            /// <summary>The game's own language.</summary>
            public const int Language = 0;

            /// <summary>No profile: the settings file alone, which is what every player had before profiles.</summary>
            public const string Profile = "";

            /// <summary>
            /// The panel's groups open until the player folds them (advanced options on only): each tab's
            /// first, and the few the author picked besides (Clouds: the shape, not the colour; Light:
            /// shadows and brightness; Weather: the first two; Halos: both). Reaches existing players too
            /// (a new row), which is the point.
            /// </summary>
            public const string PanelOpenGroups = "CloudShape,SkyLayer,FogShape,Shadows,Brightness,WeatherMapping,CloudPosition,Halos,NearLights";

            // ---- the weather and the cover ----

            /// <summary>What the override asks for when it is first switched on.</summary>
            public const float Coverage = 0.97f;

            public const bool CoverageOverride = false;

            /// <summary>Following the weather: a clear day. Scattered cloud, not an empty sky.</summary>
            public const float FairCoverage = 0.47f;

            /// <summary>Following the weather: rain, or a full cloudy spell.</summary>
            public const float OvercastCoverage = 0.98f;

            public const float WindSpeed = 3f;

            /// <summary>
            /// Following the game's wind (1.5.0): what every player had, so the new row changes
            /// nothing until they pick. Asked for by the author: "the whole clouds just shift
            /// direction suddenly", so a way to stop it.
            /// </summary>
            public const int WindDirection = 0;
            public const float WindAngle = 0f;

            /// <summary>Clouds form and fade (2026-11-25): off, so existing players see the same sky until they pick a speed.</summary>
            public const float CloudsFormAndFade = 0f;

            /// <summary>The Now tab's wind: off (the weather's); 1 breeze when someone ticks it.</summary>
            public const bool WindOverride = false;
            public const float WindStrength = 1f;

            public const float WeatherTileSize = 13500f;

            /// <summary>Off: every city keeps the pattern it had (the author: "By default let's not change it").</summary>
            public const bool LargerWeatherPattern = false;

            /// <summary>Off (a trial, 2026-10-23): a new row's default reaches every existing file as off.</summary>
            public const float CurvedClouds = 0f;
            public const float CurvedCloudsSunset = CurvedClouds;
            public const float CurvedCloudsNight = CurvedClouds;
            // 2026-11-18 (the author: "Make the New Defaults profile the mod's default settings"), as every
            // default marked "New Defaults" below: new installs, a Reset and "(Mod defaults)". A file or a
            // profile without the row reads it as its value before (SettingsCatalog.GuardNewDefaults).
            public const float CurvedCloudsOvercast = 1.5f;
            public const float CurvedCloudsSunsetOvercast = 1.5f;
            public const float CurvedCloudsNightOvercast = 1.5f;

            // ---- the clouds ----
            public const bool CloudsVisible = true;

            /// <summary>
            /// Auto (New Defaults, 2026-11-18; Classic before, for everyone). A settings file written
            /// before the row existed stands for <see cref="CloudStyleForOlderFiles"/>, whatever this
            /// default is: an update never swaps a player's clouds for new ones.
            /// </summary>
            public const int CloudStyle = 4;
            public const int CloudStyleForOlderFiles = 0;

            /// <summary>All of it: Cumulus as it shipped in 1.2 (a new row's default reaches every file).</summary>
            public const float CumulusLayer = 1f;

            /// <summary>The cumulus rows (1.5.0; New Defaults: 100% each before).</summary>
            public const float CumulusSize = 1.05f, CumulusHeight = 2f, CumulusAmount = 1.8f;

            /// <summary>Rounded cumulus bases (2026-11-16; New Defaults: 0, EVE's flat bases, before).</summary>
            public const float CumulusBases = 0.7f;

            /// <summary>Softer cumulus (2026-11-16; New Defaults: 0, the heaps' edges as they were, before).</summary>
            public const float CumulusSoftness = 0.6f;

            /// <summary>
            /// Cloud variety (2026-11-19): 50% in New Defaults (his profile saved again that evening). A file
            /// or profile without the row reads 0, the heaps as they were (SettingsCatalog.GuardNewDefaults).
            /// </summary>
            public const float CloudVariety = 0.5f;

            /// <summary>New Defaults (750 m and 400 m before).</summary>
            public const float Altitude = 1300f;
            public const float Thickness = 700f;

            /// <summary>Natural Classic clouds (2026-11-17; New Defaults: 0, the layer's slab as it was, before).</summary>
            public const float ClassicShape = 0.7f;
            /// <summary>
            /// ON, at full: players asked for it, and the author chose to give it to everyone
            /// with the update. A new row, so its default reaches every existing file too (a
            /// missing element is its default); 0% is the soft look from before, exactly.
            /// </summary>
            public const float Detail = 0.5f;        // New Defaults (100% before)

            public const float Breakup = 0.5f;
            public const float BreakupScale = 4.5f;  // New Defaults (4x before)
            public const float Fragments = 0f;       // off: an update never adds fragments to a sky
            public const int FragmentStyle = 0;      // Clustered (New Defaults; Scattered, 1, before)
            public const float Density = 1.5f;

            /// <summary>
            /// The light inside the clouds and the sunset light, both at 100%: the look chosen, and
            /// the author's call that it reaches new installs AND existing players. New rows, so a
            /// settings file or a profile without them gets 100% (a missing element is its default);
            /// 0% is the light from before, exactly.
            /// </summary>
            public const float LightInsideClouds = 1.5f;   // New Defaults (100% before, as every time and weather)
            public const float SunsetLight = 1f;

            /// <summary>
            /// White: no tint, the clouds exactly as they were before colours existed (a struct
            /// cannot be a const; nothing ever writes these).
            /// </summary>
            public static readonly Color32 SunlitColor = new Color32(255, 255, 255, 255);
            public static readonly Color32 ShadeColor = new Color32(255, 255, 255, 255);

            // ---- the time of day (1.5.0): each row with a clock, at sunset and at night ----
            // These reach new installs, a Reset and "(Mod defaults)" only: an existing settings file
            // or profile without them carries its own Day value (and an older night) over
            // (Row.OlderFile). For now each is today's Day default, so a new install's sky is the
            // same at every hour until the author picks the times' own.
            public static readonly Color32 SunlitColorSunset = SunlitColor;
            public static readonly Color32 SunlitColorNight = SunlitColor;
            public static readonly Color32 ShadeColorSunset = ShadeColor;
            public static readonly Color32 ShadeColorNight = ShadeColor;
            public const float DensitySunset = Density;
            public const float DensityNight = Density;
            public const float LightInsideCloudsSunset = 1.7f;
            public const float LightInsideCloudsNight = 1f;   // New Defaults 1.6.1 (150% before)
            public const float SunsetOpacity = 0.5f;          // New Defaults 1.6.1 (0% before, = the Day's)
            public const float ShadowDarknessSunset = ShadowDarkness;
            public const float ShadowDarknessNight = ShadowDarkness;
            public const float FogDensitySunset = FogDensity;
            public const float FogDensityNight = FogDensity;
            // Not "= FogBrightness": New Defaults raised the day's alone (150% each before).
            public const float FogBrightnessSunset = 1.5f;
            public const float FogBrightnessNight = 1.5f;
            public const float FogTintSunset = FogTint;
            public const float FogTintNight = FogTint;
            // Written out, not "= FogColor": static fields start in the order they are written, and
            // FogColor's comes further down.
            public static readonly Color32 FogColorSunset = new Color32(255, 255, 255, 255);
            public static readonly Color32 FogColorNight = new Color32(255, 255, 255, 255);

            // ---- the weather (1.5.0): each row with a cloud button, under a full overcast ----
            // New installs, a Reset and "(Mod defaults)" only: an existing file or profile without them
            // carries its Clear sky values over (Row.OlderFile). Each is its Clear sky default for now --
            // the same sky in every weather -- but Cloud density (the author: 80% overcast) and Cloud
            // brightness (its old "full overcast"), until the author sends his values.
            public static readonly Color32 SunlitColorOvercast = SunlitColor;
            public static readonly Color32 SunlitColorSunsetOvercast = SunlitColor;
            public static readonly Color32 SunlitColorNightOvercast = SunlitColor;
            public static readonly Color32 ShadeColorOvercast = ShadeColor;
            public static readonly Color32 ShadeColorSunsetOvercast = ShadeColor;
            public static readonly Color32 ShadeColorNightOvercast = ShadeColor;
            public const float DensityOvercast = 0.8f;
            public const float DensitySunsetOvercast = DensityOvercast;
            public const float DensityNightOvercast = DensityOvercast;
            // New Defaults 1.6.1 (2026-11-20): the light inside 100% at night and under a full overcast by day and
            // at night (150% before), "Clouds hide the sky" 50% (0% by day and at sunset, 100% at night, before).
            public const float LightInsideCloudsOvercast = 1f;
            public const float LightInsideCloudsSunsetOvercast = 2f;
            public const float LightInsideCloudsNightOvercast = 1f;
            public const float DayOpacityOvercast = 0.5f;
            public const float SunsetOpacityOvercast = 0.5f;
            public const float NightOpacityOvercast = 0.5f;
            public const float FogBrightnessOvercast = 1.85f;   // New Defaults 2026-11-19 (165% the day before)
            public const float FogBrightnessSunsetOvercast = 1.5f;
            public const float FogBrightnessNightOvercast = 1.5f;
            public const float FogTintOvercast = FogTint;
            public const float FogTintSunsetOvercast = FogTint;
            public const float FogTintNightOvercast = FogTint;
            public static readonly Color32 FogColorOvercast = new Color32(255, 255, 255, 255);
            public static readonly Color32 FogColorSunsetOvercast = new Color32(255, 255, 255, 255);
            public static readonly Color32 FogColorNightOvercast = new Color32(255, 255, 255, 255);

            /// <summary>
            /// Cloud brightness (1.5.0, the four rows merged). New Defaults (2026-11-18); before, a new
            /// install's sky was 1.4.0's: <see cref="BrightnessClear"/> (150%) clear and
            /// <see cref="BrightnessOvercast"/> (50%) overcast at every hour.
            /// </summary>
            public const float Light = 2.05f;
            public const float LightSunset = 2f;
            public const float LightNight = 1.5f;
            public const float LightOvercast = 2f;
            public const float LightSunsetOvercast = 2f;
            public const float LightNightOvercast = 1f;

            /// <summary>
            /// The light the rain curtains stand at (CloudVolume): Cloud brightness's default when they were
            /// tuned (150%), never the row (2026-11-13) -- kept apart when that default moved (New Defaults).
            /// </summary>
            public const float RainCurtainLevel = 1.5f;

            /// <summary>Every row's clock closed (the author's call): a player's opening is kept in the file.</summary>
            public const string PanelOpenClocks = "";

            /// <summary>Every row's cloud button closed, as the clocks.</summary>
            public const string PanelOpenWeather = "";

            /// <summary>
            /// "Dynamic distant clouds" (1.5.0): the four below are set by the mod
            /// (Sky.SkyLayerMix.Dynamic), a mix that changes as the sky travels. On by default in
            /// 1.5.0-1.5.1, OFF since 1.5.2 (the author's call): new installs and a Reset only; a file
            /// written by 1.5.x keeps its own value. Off with the sliders at 0 nothing of it is loaded.
            /// </summary>
            public const bool DynamicDistantClouds = false;   // off since 1.5.2 (on in the 2026-11-18 New Defaults, off again in his 2026-11-19 profile)

            /// <summary>Distant clouds (1.5.0): the sliders all at 0, read only with DynamicDistantClouds off.</summary>
            public const float SkyCirrus = 0f;
            public const float SkySheepClouds = 0f;
            public const float SkyFarClouds = 0f;
            public const float SkyCloudLayers = 0f;

            // The 1.4.0 brightness rows' defaults (their settings are retired): what a file or profile
            // written then means where it lacks one (SettingsCatalog.OlderLight). Never change them.

            /// <summary>The manual brightness, used when the curve below was switched off.</summary>
            public const float Brightness = 0.25f;

            public const bool BrightnessAuto = true;

            /// <summary>
            /// The curve's two ends, in the same units as <see cref="Brightness"/>. The clear end
            /// was 300% until 1.3.0; the new default reaches only new installs and a Reset.
            /// </summary>
            public const float BrightnessClear = 1.5f;
            public const float BrightnessOvercast = 0.5f;

            /// <summary>1 = off. Dims the fog's sunlight at full overcast (never the clouds' since 1.5.0).</summary>
            public const float MinIllumination = 1f;

            /// <summary>
            /// Brightness difference between clouds: 0%, soft clouds as bright as the heaps beside them (2026-11-18, the
            /// author: soft clouds "super dark compared to other clouds"). It was 100% (the sky of 1.5.3) under its first name.
            /// </summary>
            // New Defaults 1.6.1 (2026-11-20): 50% (0% before).
            public const float CloudLightDifference = 0.5f;

            /// <summary>
            /// 0 (1.5.0): by day the far clouds fade into the sky behind them, as they always have.
            /// Asked for by a player whose cubemap (and its sun) showed through a full overcast.
            /// The price of 100%: a solid far deck loses its haze into the distance -- why the night's
            /// twin was night-only.
            /// </summary>
            // New Defaults 1.6.1 (2026-11-20): "Clouds hide the sky" 50% at every time and weather (Day 0% and
            // Night 100% before; a file without the night's element still means 100%: SettingsCatalog).
            public const float DayOpacity = 0.5f;
            public const float NightOpacity = 0.5f;
            public const float NightGlow = 1.05f;   // New Defaults (50% before)

            // ---- shadows ----
            public const bool CloudShadows = true;
            public const float ShadowDarkness = 0.85f;
            /// <summary>New Defaults (2026-11-19): 0.5x (3x before); New Defaults 1.6.1 (2026-11-20): 1.75x.</summary>
            public const float ShadowFullness = 1.75f;

            /// <summary>The Medium preset's (2026-11-18; High's 2048 before: <see cref="HighShadowMap"/>).</summary>
            public const int ShadowMapResolution = 1024;
            public const int ShadowMapRate = 20;

            // ---- rendering (the machine, never a shared preset) ----
            public const bool DepthOcclusion = true;

            /// <summary>
            /// Smoother clouds: ON since 2026-11-07 (the author's call), once its double march was fixed and it
            /// became the faster way to draw the clouds (Auto at the horizon, 4K: 14 ms against 44 off). Off when
            /// it came in (1.5.0). To reach EVERY player, not just new installs, it is stored under a new name,
            /// SmootherClouds: no existing file has it, so all of them read as on once (invariant 15).
            /// </summary>
            public const bool Temporal = true;

            /// <summary>Smoother clouds' size: half the screen each way, exactly as before the row (invariant 15).</summary>
            public const int SmootherCloudsSize = 0;

            /// <summary>Simpler clouds: off, so the new row changes nothing for anyone (invariant 15).</summary>
            public const bool SimplerClouds = false;

            /// <summary>
            /// Raymarch steps at the High preset. 96 is the slider's maximum, what the author runs, and
            /// the shader's hard limit: CloudRaymarch.shader marches `for (int s = 0; s &lt; 96; s++)`
            /// while the step length is (exit - enter) / steps, so a higher number here only shortens
            /// the step and leaves the far end of every slab unmarched. Raising it means editing that
            /// loop bound first.
            /// </summary>
            public const float HighSteps = 96f;

            /// <summary>The shadow map's size at the High preset.</summary>
            public const int HighShadowMap = 2048;

            /// <summary>
            /// Raymarch steps: the Medium preset's (2026-11-18, the author: Medium by default "since now we
            /// have the cumulus clouds which are heavy on by default"; High's 96 before). A new install gets
            /// the preset picked for the computer (UI.QualityChoice) and its rows from it.
            /// </summary>
            public const float Quality = 64f;

            /// <summary>Medium (High before 2026-11-18). A new install's is picked for the computer (UI.QualityChoice). See <see cref="QualityPreset"/>.</summary>
            public const int Preset = 1;

            // ---- rain ----
            public const bool RainEnabled = true;
            /// <summary>New Defaults 1.6.1 (2026-11-20): 200% (100% before).</summary>
            public const float RainCurtains = 2f;
            public const float RainCurtainLight = 1f;
            // A clock's children are literals (2026-11-18 rule): New Defaults 1.6.1 moved the night's alone, 200% (100% before).
            public const float RainCurtainLightSunset = 1f;
            public const float RainCurtainLightNight = 2f;
            public const float RainStreaks = 1f;
            public const float RainStreakHeight = 500f;

            // 1.2 (the author: "make the streaks much smaller and slightly less bright"): half the
            // length and width and 80% of the brightness of the streaks before 1.1.1's settings, which
            // 100% still is. A changed default reaches new installs and a Reset only: a settings file
            // already lists these rows (invariant 15). New Defaults (2026-11-18): 25% / 25% / 70% (50 / 50 / 80 before).
            public const float RainStreakLength = 0.25f;
            public const float RainStreakWidth = 0.25f;
            public const float RainStreakOpacity = 0.7f;
            /// <summary>White: the streaks' colour exactly as before the setting existed.</summary>
            public static readonly Color32 RainStreakColor = new Color32(255, 255, 255, 255);
            /// <summary>New Defaults (2026-11-19): 155% (100% before).</summary>
            public const float RainFallSpeed = 1.55f;
            // 2026-11-15: seen in game ("The new settings are perfect"), on for every player at their middle
            // value (the design's 100%), as Lightning variety (the author's call the same day).
            // New Defaults (2026-11-19, his profile saved again): Wind on the rain 105% (100% before; 50% in the
            // 2026-11-18 round), Wet roads and puddles 100% (as before; 150% in the 2026-11-18 round).
            public const float RainWind = 1.05f;
            public const bool RainDetail = true;
            public const float StormMist = 1f;
            public const bool WetGroundOn = true;
            public const float WetGround = 1f;
            public const float WetTerrain = 0.1f;
            public const float WetTrees = 0.1f;
            public const float WheelSpray = 1f;
            public const bool RainLocalised = true;

            // ---- rainbows (1.3.0) ----
            // ON for everyone, new rows reaching every settings file (the author: "Default on, as
            // long as it's light on performance"), at nature's strength and chance.
            public const float Rainbows = 1f;
            public const float RainbowChance = 1f;

            // ---- waterspouts (1.5.0) ----
            // Reaches every settings file, on purpose (the author, 2026-10-18): at real life's rarity.
            public const float WaterspoutChance = 1f;

            // ---- lightning ----
            public const bool LightningEnabled = true;
            public const bool LightningReplaceBolt = true;
            public const float LightningBrightness = 2f;   // New Defaults (100% before)
            public const bool LightningOverride = false;
            public const float LightningActivity = 0.5f;
            public const float LightningStormScale = 1f;
            // 2026-11-15: the author asked for "a LOT" more variety; 100% for every player (confirmed the same day).
            // New Defaults (2026-11-18): 140%.
            public const float LightningVariety = 1.4f;
            // Travelling storms for every player (the author, 2026-11-15: "make this the default for our mod's lightning").
            public const int StormMovement = 1;

            // ---- trees in the wind (2026-10-30) ----
            // Off for everyone until the author had judged it in-game; ON in the 2026-11-18 New Defaults, OFF again in
            // his profile of 2026-11-19 (the defaults follow it). ON again for 1.6.1 (the author, 2026-11-20: "turn on tree
            // movement by default, use moderate values though"): three quarters of the design's breezy fair day, its gusts,
            // flutter, leaves and dust; rain and storms strengthen it as designed; every tree takes the whole wind. Existing
            // players keep theirs (SettingsCatalog.BeforeNewDefaults).
            public const bool TreeWind = true;
            public const float TreeWindStrength = 0.75f;
            public const bool TreeWindEverywhere = true;
            public const float TreeGusts = 0.75f;
            public const float TreeFlutter = 0.75f;
            public const float TreeStorms = 1f;
            public const float TreeLeaves = 0.75f;
            public const float TreeDust = 0.75f;

            // ---- fallen leaves in storms (2026-12-04) ----
            // Off until the author has seen them in game here (a new look is built off by default); the rest is the
            // look he liked as the painted leaves' first: red oak, one autumn orange, 18 cm, a stormy wind's 2 breezes,
            // three minutes to thin out.
            public const float FallenLeaves = 0f;
            public const float FallenLeavesWind = 2f;
            public const float FallenLeavesStay = 3f;
            public const int FallenLeavesKind = 0;
            public const int FallenLeavesColors = 1;
            public const float FallenLeavesSize = 18f;
            public const float FallenLeavesVariety = 0.2f;

            // ---- fog ----

            /// <summary>
            /// OFF. The heaviest thing the mod draws, so it is the user's call; everything
            /// else about the fog ships tuned, ready for the moment they tick it.
            /// </summary>
            public const bool FogEnabled = false;

            public const bool FogOverride = false;
            public const float FogAmount = 0.22f;
            public const float FogDensity = 0.35f;
            public const bool FogFollowsGround = false;
            public const float FogBase = 0f;
            public const float FogHeight = 370f;

            /// <summary>
            /// 9 km: what the fog has always reached, so a file without the setting (every one
            /// written before 1.3.1) gets the fog it had, at the cost it had (the author: "by default
            /// to what it is now so performance doesn't degrade").
            /// </summary>
            public const float FogDistance = 9000f;

            public const float FogBreakup = 0.7f;
            public const float FogSpeed = 3.6f;

            /// <summary>
            /// All three 0 and the switch off (1.5.0): off for new AND existing players (the author's
            /// condition for every new fog option), and at 0 the fog is exactly what it was, bit for bit.
            /// </summary>
            public const bool DynamicFog = false;
            public const float FogChangesWithWeather = 0f;
            public const float MorningFog = 0f;
            public const float MistAfterRain = 0f;

            /// <summary>Both 0 (1.5.0), for the same reason: the shader's branches for them are off at 0.</summary>
            public const float FogInValleys = 0f;
            public const float FogOverWater = 0f;

            /// <summary>
            /// 150% (1.4.0, the author's own value): brighter than the 95% that put a new
            /// subscriber's fog where the tuned one looked before the decoupling (190% under a
            /// cloud brightness of 25%, lit since through the fixed
            /// <see cref="Sky.CloudVolume.FogLightScale"/> of 0.5). Like every default, it reaches
            /// only new installs and a Reset: a file that holds the element keeps its number.
            /// New Defaults: 200% by day (2026-11-19; 205% in the 2026-11-18 round).
            /// </summary>
            public const float FogBrightness = 2f;

            public const float FogTint = -0.4f;

            /// <summary>White: no colour, the fog exactly as it was before colours existed.</summary>
            public static readonly Color32 FogColor = new Color32(255, 255, 255, 255);

            public const bool FogLampsEnabled = true;
            public const float FogLampLight = 1f;
            public const float FogLampRadius = 8f;

            // ---- light halos ----

            /// <summary>
            /// ON in New Defaults (2026-11-18, the author's call). Off before: "a night that looks nothing
            /// like vanilla is not something to do to someone who never asked". Everything below it is the
            /// author's night rather than a neutral one -- ticking the box has to DO something.
            /// </summary>
            public const bool HaloEnabled = true;

            // New Defaults (2026-11-18): size 100%, near lights closer than 470 m, brightness 200%, tightness
            // 300% (120% / 280 m / 90% / 175% before).
            public const float HaloBrightness = 3f;
            public const float HaloTightness = 6f;
            public const float HaloRadius = 1f;
            public const float HaloNearDistance = 470f;
            public const float HaloNearBrightness = 2f;
            public const float HaloNearTightness = 3f;
            public const float HaloNearRadius = 0.1f;

            // The close glare (1.5.2). It reaches existing players who opted into the halos:
            // the halos are the author's night, and this is part of it. Values = his own
            // (2026-10-30): faint, wide, reaching far.
            // New Defaults (2026-11-18): 15%, 70% (10%, 170% before).
            public const float HaloGlare = 0.15f;
            public const float HaloGlareSize = 0.7f;
            public const float HaloGlareDistance = 600f;

            /// <summary>The author, 2026-10-29: "make it by default dynamic ... affected by fog basically just as the light halo".</summary>
            public const bool HaloGlareDynamic = true;

            // The flare (2026-11-17). Like the glare, it reaches existing players who opted into
            // the halos (the halos stay off until asked for): at the designed strength near and far.
            // New Defaults (2026-11-18): far lights 70%; sizes 40% near, 65% far, 60% vehicles; rays 50% thick
            // (100% each, vehicles 75%, before). New Defaults 1.6.1 (2026-11-20): far lights 100% again.
            public const float HaloFlareNear = 1f;
            public const float HaloFlareFar = 1f;

            // Its shape (2026-11-17, the author: "more control over flares, especially size").
            public const float HaloFlareSizeNear = 0.4f;
            public const float HaloFlareSizeFar = 0.65f;
            public const float HaloFlareThickness = 0.5f;
            public const float HaloFlareSpikes = 1f;
            public const int HaloFlareSpikeCount = 6;

            // Vehicles' lights (2026-11-17, "add the flare onto vehicle lights"): slight by default, the
            // author's brief -- half the strength, three quarters of the length.
            public const float HaloFlareVehicles = 0.5f;
            public const float HaloFlareSizeVehicles = 0.6f;

            /// <summary>
            /// The mod's version that last ran with this settings file AND had its news shown (2026-11-18,
            /// UI.NewDefaultsNotice): empty in every file written before it, which is how an existing
            /// player is told apart from a new install.
            /// </summary>
            public const string ModVersion = "";
        }

        private static bool _initialised;

        /// <summary>True once every setting exists (the file is read straight after).</summary>
        public static bool IsInitialised
        {
            get { return _initialised; }
        }

        /// <summary>
        /// Constructs every setting with its default, then reads VolumetricClouds.xml over
        /// them. Called from Mod.OnEnabled, and defensively from everything that needs a
        /// setting before that could have run.
        /// </summary>
        public static void Init()
        {
            if (_initialised)
                return;

            try
            {
                // Looked up first because a reloaded mod finds it already there, and adding a
                // name twice throws. (Not finding it writes one warning to output_log.txt, as
                // the old .cgs registration did every session.)
                if (GameSettings.FindSettingsFileByName(InMemory) == null)
                    GameSettings.AddSettingsFile(new SettingsFile { fileName = InMemory, dontSave = true });

                IconPlace = new IntSetting("IconPlace", Defaults.IconPlace);
                ToggleKey = new SavedInputKey("ToggleKey", InMemory, DefaultToggleKey, false);
                WeatherKey = new SavedInputKey("WeatherKey", InMemory, DefaultWeatherKey, false);
                PanelSkin = new IntSetting("PanelSkin", Defaults.PanelSkin);
                DetailedLogging = new BoolSetting("DetailedLogging", Defaults.DetailedLogging);
                Language = new IntSetting("Language", Defaults.Language);

                Coverage = new FloatSetting("Coverage", Defaults.Coverage);
                CoverageOverride = new BoolSetting("CoverageOverride", Defaults.CoverageOverride);
                WeatherFairCoverage = new FloatSetting("WeatherFairCoverage", Defaults.FairCoverage);
                // Was "WeatherRainCoverage" in the .cgs, a new key at the time rather than
                // "WeatherOvercastCoverage": that one is saved as 0 on the one machine that has
                // it. It was dragged to nothing while the row still lived on the F4 panel, and the
                // polish pass then moved the row to Options -> Weather, where nobody looked at it
                // again. A rain end BELOW the clear end inverts the whole mapping -- the wetter
                // the game's weather, the emptier our sky. The XML name is new, so no old value
                // can reach it but the imported one.
                WeatherOvercastCoverage = new FloatSetting("WeatherOvercastCoverage", Defaults.OvercastCoverage, "WeatherRainCoverage");

                RainEnabled = new BoolSetting("RainEnabled", Defaults.RainEnabled);
                RainCurtains = new FloatSetting("RainCurtains", Defaults.RainCurtains);
                RainCurtainLight = new FloatSetting("RainCurtainLight", Defaults.RainCurtainLight);
                RainCurtainLightSunset = new FloatSetting("RainCurtainLightSunset", Defaults.RainCurtainLightSunset);
                RainCurtainLightNight = new FloatSetting("RainCurtainLightNight", Defaults.RainCurtainLightNight);
                RainStreaks = new FloatSetting("RainStreaks", Defaults.RainStreaks);
                RainStreakHeight = new FloatSetting("RainStreakHeight", Defaults.RainStreakHeight);
                RainStreakLength = new FloatSetting("RainStreakLength", Defaults.RainStreakLength);
                RainStreakWidth = new FloatSetting("RainStreakWidth", Defaults.RainStreakWidth);
                RainStreakOpacity = new FloatSetting("RainStreakOpacity", Defaults.RainStreakOpacity);
                RainStreakColor = new ColorSetting("RainStreakColor", Defaults.RainStreakColor);
                RainFallSpeed = new FloatSetting("RainFallSpeed", Defaults.RainFallSpeed);
                RainWind = new FloatSetting("RainWind", Defaults.RainWind);
                RainDetail = new BoolSetting("RainDetail", Defaults.RainDetail);
                StormMist = new FloatSetting("StormMist", Defaults.StormMist);
                WetGroundOn = new BoolSetting("WetGroundOn", Defaults.WetGroundOn);
                WetGround = new FloatSetting("WetGround", Defaults.WetGround);
                WetTerrain = new FloatSetting("WetTerrain", Defaults.WetTerrain);
                WetTrees = new FloatSetting("WetTrees", Defaults.WetTrees);
                WheelSpray = new FloatSetting("WheelSpray", Defaults.WheelSpray);
                RainLocalised = new BoolSetting("RainLocalised", Defaults.RainLocalised);
                Rainbows = new FloatSetting("Rainbows", Defaults.Rainbows);
                RainbowChance = new FloatSetting("RainbowChance", Defaults.RainbowChance);
                WaterspoutChance = new FloatSetting("WaterspoutChance", Defaults.WaterspoutChance);

                LightningEnabled = new BoolSetting("LightningEnabled", Defaults.LightningEnabled);
                LightningReplaceBolt = new BoolSetting("LightningReplaceBolt", Defaults.LightningReplaceBolt);
                LightningBrightness = new FloatSetting("LightningBrightness", Defaults.LightningBrightness);
                LightningOverride = new BoolSetting("LightningOverride", Defaults.LightningOverride);
                // Keeps its name although the slider now reaches 400%: below 100% every value
                // means exactly what it meant, so a saved one is still the sky it described.
                LightningActivity = new FloatSetting("LightningActivity", Defaults.LightningActivity);
                LightningStormScale = new FloatSetting("LightningStormScale", Defaults.LightningStormScale);
                LightningVariety = new FloatSetting("LightningVariety", Defaults.LightningVariety);
                StormMovement = new IntSetting("StormMovement", Defaults.StormMovement);

                TreeWind = new BoolSetting("TreeWind", Defaults.TreeWind);
                TreeWindStrength = new FloatSetting("TreeWindStrength", Defaults.TreeWindStrength);
                TreeWindEverywhere = new BoolSetting("TreeWindEverywhere", Defaults.TreeWindEverywhere);
                TreeGusts = new FloatSetting("TreeGusts", Defaults.TreeGusts);
                TreeFlutter = new FloatSetting("TreeFlutter", Defaults.TreeFlutter);
                TreeStorms = new FloatSetting("TreeStorms", Defaults.TreeStorms);
                TreeLeaves = new FloatSetting("TreeLeaves", Defaults.TreeLeaves);
                TreeDust = new FloatSetting("TreeDust", Defaults.TreeDust);

                FallenLeaves = new FloatSetting("FallenLeaves", Defaults.FallenLeaves);
                FallenLeavesWind = new FloatSetting("FallenLeavesWind", Defaults.FallenLeavesWind);
                FallenLeavesStay = new FloatSetting("FallenLeavesStay", Defaults.FallenLeavesStay);
                FallenLeavesKind = new IntSetting("FallenLeavesKind", Defaults.FallenLeavesKind);
                FallenLeavesColors = new IntSetting("FallenLeavesColors", Defaults.FallenLeavesColors);
                FallenLeavesSize = new FloatSetting("FallenLeavesSize", Defaults.FallenLeavesSize);
                FallenLeavesVariety = new FloatSetting("FallenLeavesVariety", Defaults.FallenLeavesVariety);

                // "VolumetricFogEnabled" in the .cgs, not the older "FogEnabled" key: that one is
                // saved as true on the one machine that has it, from before the switch became an
                // opt-in that costs frames. Only the newer key is imported.
                FogEnabled = new BoolSetting("FogEnabled", Defaults.FogEnabled, "VolumetricFogEnabled");
                FogOverride = new BoolSetting("FogOverride", Defaults.FogOverride);
                FogAmount = new FloatSetting("FogAmount", Defaults.FogAmount);
                // The third fog means different things by its numbers than the first two did:
                // density multiplies an extinction nearly four times higher than the old
                // "FogThickness", and the old "FogHeight" key was an e-folding scale. Their .cgs
                // keys were new for that reason. "FogDensityScale", not "FogDensity", because 100%
                // used to be an extinction of 0.028 /m ("just looks like the clouds but at the
                // terrain level"); 100% is now a third of that.
                FogDensity = new FloatSetting("FogDensity", Defaults.FogDensity, "FogDensityScale");
                FogDensitySunset = new FloatSetting("FogDensitySunset", Defaults.FogDensitySunset);
                FogDensityNight = new FloatSetting("FogDensityNight", Defaults.FogDensityNight);
                FogFollowsGround = new BoolSetting("FogFollowsGround", Defaults.FogFollowsGround);
                FogInValleys = new FloatSetting("FogInValleys", Defaults.FogInValleys);
                FogBase = new FloatSetting("FogBase", Defaults.FogBase, "FogBaseHeight");
                // The layer's THICKNESS. Its .cgs key "FogTopHeight" was kept when that changed,
                // because with the base at 0 (every saved file) the two are the same number.
                FogHeight = new FloatSetting("FogHeight", Defaults.FogHeight, "FogTopHeight");
                FogDistance = new FloatSetting("FogDistance", Defaults.FogDistance);
                // Keeps its name: what it means has not changed, it has only stopped ALSO
                // carrying the clouds' brightness. See CloudVolume.FogLightScale.
                FogBrightness = new FloatSetting("FogBrightness", Defaults.FogBrightness);
                FogBrightnessSunset = new FloatSetting("FogBrightnessSunset", Defaults.FogBrightnessSunset);
                FogBrightnessNight = new FloatSetting("FogBrightnessNight", Defaults.FogBrightnessNight);
                FogBrightnessOvercast = new FloatSetting("FogBrightnessOvercast", Defaults.FogBrightnessOvercast);
                FogBrightnessSunsetOvercast = new FloatSetting("FogBrightnessSunsetOvercast", Defaults.FogBrightnessSunsetOvercast);
                FogBrightnessNightOvercast = new FloatSetting("FogBrightnessNightOvercast", Defaults.FogBrightnessNightOvercast);
                FogTint = new FloatSetting("FogTint", Defaults.FogTint);
                FogTintSunset = new FloatSetting("FogTintSunset", Defaults.FogTintSunset);
                FogTintNight = new FloatSetting("FogTintNight", Defaults.FogTintNight);
                FogTintOvercast = new FloatSetting("FogTintOvercast", Defaults.FogTintOvercast);
                FogTintSunsetOvercast = new FloatSetting("FogTintSunsetOvercast", Defaults.FogTintSunsetOvercast);
                FogTintNightOvercast = new FloatSetting("FogTintNightOvercast", Defaults.FogTintNightOvercast);
                FogColor = new ColorSetting("FogColor", Defaults.FogColor);
                FogColorSunset = new ColorSetting("FogColorSunset", Defaults.FogColorSunset);
                FogColorNight = new ColorSetting("FogColorNight", Defaults.FogColorNight);
                FogColorOvercast = new ColorSetting("FogColorOvercast", Defaults.FogColorOvercast);
                FogColorSunsetOvercast = new ColorSetting("FogColorSunsetOvercast", Defaults.FogColorSunsetOvercast);
                FogColorNightOvercast = new ColorSetting("FogColorNightOvercast", Defaults.FogColorNightOvercast);
                FogBreakup = new FloatSetting("FogBreakup", Defaults.FogBreakup);
                FogSpeed = new FloatSetting("FogSpeed", Defaults.FogSpeed);
                DynamicFog = new BoolSetting("DynamicFog", Defaults.DynamicFog);
                FogChangesWithWeather = new FloatSetting("FogChangesWithWeather", Defaults.FogChangesWithWeather);
                MorningFog = new FloatSetting("MorningFog", Defaults.MorningFog);
                MistAfterRain = new FloatSetting("MistAfterRain", Defaults.MistAfterRain);
                FogOverWater = new FloatSetting("FogOverWater", Defaults.FogOverWater);
                FogLampsEnabled = new BoolSetting("FogLampsEnabled", Defaults.FogLampsEnabled);
                FogLampLight = new FloatSetting("FogLampLight", Defaults.FogLampLight);
                FogLampRadius = new FloatSetting("FogLampRadius", Defaults.FogLampRadius);

                CloudDayOpacity = new FloatSetting("CloudDayOpacity", Defaults.DayOpacity);
                CloudSunsetOpacity = new FloatSetting("CloudSunsetOpacity", Defaults.SunsetOpacity);
                CloudNightOpacity = new FloatSetting("CloudNightOpacity", Defaults.NightOpacity);
                CloudDayOpacityOvercast = new FloatSetting("CloudDayOpacityOvercast", Defaults.DayOpacityOvercast);
                CloudSunsetOpacityOvercast = new FloatSetting("CloudSunsetOpacityOvercast", Defaults.SunsetOpacityOvercast);
                CloudNightOpacityOvercast = new FloatSetting("CloudNightOpacityOvercast", Defaults.NightOpacityOvercast);
                // "NightCloudGlow" in the .cgs, not "CityGlow": that scaled an orange projection of
                // the city's buildings. This is an even pale luminance, and a much smaller one.
                NightGlow = new FloatSetting("NightGlow", Defaults.NightGlow, "NightCloudGlow");
                WindSpeed = new FloatSetting("WindSpeed", Defaults.WindSpeed);
                WindDirection = new IntSetting("WindDirection", Defaults.WindDirection);
                WindAngle = new FloatSetting("WindAngle", Defaults.WindAngle);
                CloudsFormAndFade = new FloatSetting("CloudsFormAndFade", Defaults.CloudsFormAndFade);
                WindOverride = new BoolSetting("WindOverride", Defaults.WindOverride);
                WindStrength = new FloatSetting("WindStrength", Defaults.WindStrength);
                // Not the old "CookieTileSize": its 2000 m default was saved into existing
                // settings files and is far too small for cloud-sized features.
                WeatherTileSize = new FloatSetting("WeatherTileSize", Defaults.WeatherTileSize);
                LargerWeatherPattern = new BoolSetting("LargerWeatherPattern", Defaults.LargerWeatherPattern);
                CurvedClouds = new FloatSetting("CurvedClouds", Defaults.CurvedClouds);
                CurvedCloudsSunset = new FloatSetting("CurvedCloudsSunset", Defaults.CurvedCloudsSunset);
                CurvedCloudsNight = new FloatSetting("CurvedCloudsNight", Defaults.CurvedCloudsNight);
                CurvedCloudsOvercast = new FloatSetting("CurvedCloudsOvercast", Defaults.CurvedCloudsOvercast);
                CurvedCloudsSunsetOvercast = new FloatSetting("CurvedCloudsSunsetOvercast", Defaults.CurvedCloudsSunsetOvercast);
                CurvedCloudsNightOvercast = new FloatSetting("CurvedCloudsNightOvercast", Defaults.CurvedCloudsNightOvercast);
                CloudShadows = new BoolSetting("CloudShadows", Defaults.CloudShadows);
                // Not the old "CloudShadowStrength": that slider had almost no effect at high
                // coverage, so saved values of it are not meaningful.
                CloudShadowDarkness = new FloatSetting("CloudShadowDarkness", Defaults.ShadowDarkness);
                CloudShadowDarknessSunset = new FloatSetting("CloudShadowDarknessSunset", Defaults.ShadowDarknessSunset);
                CloudShadowDarknessNight = new FloatSetting("CloudShadowDarknessNight", Defaults.ShadowDarknessNight);
                CloudShadowFullness = new FloatSetting("CloudShadowFullness", Defaults.ShadowFullness);
                ShadowMapResolution = new IntSetting("ShadowMapResolution", Defaults.ShadowMapResolution);
                ShadowMapRate = new IntSetting("ShadowMapRate", Defaults.ShadowMapRate);
                QualityPreset = new IntSetting("QualityPreset", Defaults.Preset);
                CloudStyle = new IntSetting("CloudStyle", Defaults.CloudStyle);
                CumulusLayer = new FloatSetting("CumulusLayer", Defaults.CumulusLayer);
                CumulusSize = new FloatSetting("CumulusSize", Defaults.CumulusSize);
                CumulusHeight = new FloatSetting("CumulusHeight", Defaults.CumulusHeight);
                CumulusBases = new FloatSetting("CumulusBases", Defaults.CumulusBases);
                CumulusSoftness = new FloatSetting("CumulusSoftness", Defaults.CumulusSoftness);
                CumulusAmount = new FloatSetting("CumulusAmount", Defaults.CumulusAmount);
                CloudVariety = new FloatSetting("CloudVariety", Defaults.CloudVariety);
                CloudThickness = new FloatSetting("CloudThickness", Defaults.Thickness);
                ClassicShape = new FloatSetting("ClassicShape", Defaults.ClassicShape);
                CloudDensity = new FloatSetting("CloudDensity", Defaults.Density);
                CloudDensitySunset = new FloatSetting("CloudDensitySunset", Defaults.DensitySunset);
                CloudDensityNight = new FloatSetting("CloudDensityNight", Defaults.DensityNight);
                CloudDensityOvercast = new FloatSetting("CloudDensityOvercast", Defaults.DensityOvercast);
                CloudDensitySunsetOvercast = new FloatSetting("CloudDensitySunsetOvercast", Defaults.DensitySunsetOvercast);
                CloudDensityNightOvercast = new FloatSetting("CloudDensityNightOvercast", Defaults.DensityNightOvercast);
                LightInsideClouds = new FloatSetting("LightInsideClouds", Defaults.LightInsideClouds);
                LightInsideCloudsSunset = new FloatSetting("LightInsideCloudsSunset", Defaults.LightInsideCloudsSunset);
                LightInsideCloudsNight = new FloatSetting("LightInsideCloudsNight", Defaults.LightInsideCloudsNight);
                LightInsideCloudsOvercast = new FloatSetting("LightInsideCloudsOvercast", Defaults.LightInsideCloudsOvercast);
                LightInsideCloudsSunsetOvercast = new FloatSetting("LightInsideCloudsSunsetOvercast", Defaults.LightInsideCloudsSunsetOvercast);
                LightInsideCloudsNightOvercast = new FloatSetting("LightInsideCloudsNightOvercast", Defaults.LightInsideCloudsNightOvercast);
                SunsetLight = new FloatSetting("SunsetLight", Defaults.SunsetLight);
                CloudDetail = new FloatSetting("CloudDetail", Defaults.Detail);
                CloudBreakup = new FloatSetting("CloudBreakup", Defaults.Breakup);
                CloudBreakupScale = new FloatSetting("CloudBreakupScale", Defaults.BreakupScale);
                CloudFragments = new FloatSetting("CloudFragments", Defaults.Fragments);
                CloudFragmentStyle = new IntSetting("CloudFragmentStyle", Defaults.FragmentStyle);
                // Not CloudBrightness*: those were the four rows this one replaced, retired (new
                // meaning, new name).
                CloudLight = new FloatSetting("CloudLight", Defaults.Light);
                CloudLightSunset = new FloatSetting("CloudLightSunset", Defaults.LightSunset);
                CloudLightNight = new FloatSetting("CloudLightNight", Defaults.LightNight);
                CloudLightOvercast = new FloatSetting("CloudLightOvercast", Defaults.LightOvercast);
                CloudLightSunsetOvercast = new FloatSetting("CloudLightSunsetOvercast", Defaults.LightSunsetOvercast);
                CloudLightNightOvercast = new FloatSetting("CloudLightNightOvercast", Defaults.LightNightOvercast);
                CloudLightDifference = new FloatSetting("CloudLightGap", Defaults.CloudLightDifference);
                CloudQuality = new FloatSetting("CloudQuality", Defaults.Quality);
                CloudDepthOcclusion = new BoolSetting("CloudDepthOcclusion", Defaults.DepthOcclusion);
                // Stored as "SmootherClouds" since 2026-11-07: a new name so every existing file reads as on once
                // (its old "CloudTemporal" is retired, SettingsXml.Retired); a player who turns it off stays off.
                CloudTemporal = new BoolSetting("SmootherClouds", Defaults.Temporal);
                SmootherCloudsSize = new IntSetting("SmootherCloudsSize", Defaults.SmootherCloudsSize);
                SimplerClouds = new BoolSetting("SimplerClouds", Defaults.SimplerClouds);
                MinIllumination = new FloatSetting("MinIllumination", Defaults.MinIllumination);

                CloudsVisible = new BoolSetting("CloudsVisible", Defaults.CloudsVisible);
                CloudAltitude = new FloatSetting("CloudAltitude", Defaults.Altitude);
                CloudSunlitColor = new ColorSetting("CloudSunlitColor", Defaults.SunlitColor);
                CloudSunlitColorSunset = new ColorSetting("CloudSunlitColorSunset", Defaults.SunlitColorSunset);
                CloudSunlitColorNight = new ColorSetting("CloudSunlitColorNight", Defaults.SunlitColorNight);
                CloudShadeColor = new ColorSetting("CloudShadeColor", Defaults.ShadeColor);
                CloudShadeColorSunset = new ColorSetting("CloudShadeColorSunset", Defaults.ShadeColorSunset);
                CloudShadeColorNight = new ColorSetting("CloudShadeColorNight", Defaults.ShadeColorNight);
                CloudSunlitColorOvercast = new ColorSetting("CloudSunlitColorOvercast", Defaults.SunlitColorOvercast);
                CloudSunlitColorSunsetOvercast = new ColorSetting("CloudSunlitColorSunsetOvercast", Defaults.SunlitColorSunsetOvercast);
                CloudSunlitColorNightOvercast = new ColorSetting("CloudSunlitColorNightOvercast", Defaults.SunlitColorNightOvercast);
                CloudShadeColorOvercast = new ColorSetting("CloudShadeColorOvercast", Defaults.ShadeColorOvercast);
                CloudShadeColorSunsetOvercast = new ColorSetting("CloudShadeColorSunsetOvercast", Defaults.ShadeColorSunsetOvercast);
                CloudShadeColorNightOvercast = new ColorSetting("CloudShadeColorNightOvercast", Defaults.ShadeColorNightOvercast);
                // Not "HighCloud*": that was September's rejected concept (none is in any file, checked
                // 2026-10-12, but the names stay clear of it).
                DynamicDistantClouds = new BoolSetting("DynamicDistantClouds", Defaults.DynamicDistantClouds);
                // 2026-11-25 (one picture at a time, Sky/SkyLayerMix): the amount is a cut of ONE picture now, not a
                // walk through the kind's pictures, so the rows have new names; the old ones (SkyCirrus,
                // SkySheepClouds, SkyFarClouds, SkyCloudLayers) are retired and their values converted
                // (SettingsCatalog: Row.OlderFile, SkyLayerMix.ConvertOld). C# names kept.
                SkyCirrus = new FloatSetting("DistantCirrus", Defaults.SkyCirrus);
                SkySheepClouds = new FloatSetting("DistantSheepClouds", Defaults.SkySheepClouds);
                SkyFarClouds = new FloatSetting("DistantFarClouds", Defaults.SkyFarClouds);
                SkyCloudLayers = new FloatSetting("DistantCloudLayers", Defaults.SkyCloudLayers);

                // Not the old HaloFogEnabled/HaloFogValue, which belonged to an experiment where
                // values like -5 were normal; here -5 would simply mean "no glow", and an old
                // "enabled" must not switch on a replacement shader nobody has opted into.
                // (1.1.0 dropped HaloReplaceShader and HaloFogAmount: one switch, the world's fog.
                // Gone with them: UseVolumetric, CloudPuffCount, CloudPuffSize -- the billboard
                // clouds -- and DebugChecker. A file that still has them is read past them.)
                HaloEnabled = new BoolSetting("HaloEnabled", Defaults.HaloEnabled);
                HaloBrightness = new FloatSetting("HaloBrightness", Defaults.HaloBrightness);
                HaloTightness = new FloatSetting("HaloTightness", Defaults.HaloTightness);
                HaloRadius = new FloatSetting("HaloRadius", Defaults.HaloRadius);
                HaloGlare = new FloatSetting("HaloGlare", Defaults.HaloGlare);
                HaloGlareSize = new FloatSetting("HaloGlareSize", Defaults.HaloGlareSize);
                HaloGlareDistance = new FloatSetting("HaloGlareDistance", Defaults.HaloGlareDistance);
                HaloGlareDynamic = new BoolSetting("HaloGlareDynamic", Defaults.HaloGlareDynamic);
                HaloFlareNear = new FloatSetting("HaloFlareNear", Defaults.HaloFlareNear);
                HaloFlareFar = new FloatSetting("HaloFlareFar", Defaults.HaloFlareFar);
                HaloFlareSizeNear = new FloatSetting("HaloFlareSizeNear", Defaults.HaloFlareSizeNear);
                HaloFlareSizeFar = new FloatSetting("HaloFlareSizeFar", Defaults.HaloFlareSizeFar);
                HaloFlareThickness = new FloatSetting("HaloFlareThickness", Defaults.HaloFlareThickness);
                HaloFlareSpikes = new FloatSetting("HaloFlareSpikes", Defaults.HaloFlareSpikes);
                HaloFlareSpikeCount = new IntSetting("HaloFlareSpikeCount", Defaults.HaloFlareSpikeCount);
                HaloFlareVehicles = new FloatSetting("HaloFlareVehicles", Defaults.HaloFlareVehicles);
                HaloFlareSizeVehicles = new FloatSetting("HaloFlareSizeVehicles", Defaults.HaloFlareSizeVehicles);

                HaloNearLightDistance = new FloatSetting("HaloNearLightDistance", Defaults.HaloNearDistance);
                HaloNearLightBrightness = new FloatSetting("HaloNearLightBrightness", Defaults.HaloNearBrightness);
                HaloNearLightTightness = new FloatSetting("HaloNearLightTightness", Defaults.HaloNearTightness);
                HaloNearLightRadius = new FloatSetting("HaloNearLightRadius", Defaults.HaloNearRadius);


                // There is deliberately no debug switch of any kind. DebugSkipDrawLight
                // suppressed every dynamic light, was saved as true during one experiment, and
                // then lost its checkbox when the settings moved into the panel -- so it stayed
                // on, unseen, hiding vehicle lights for every session after. A debug switch that
                // can change the picture must never outlive its UI; the last one, the shadow
                // checkerboard, went in 1.1.0.
                HudButtonX = new FloatSetting("HudButtonX", Defaults.HudButtonX);
                HudButtonY = new FloatSetting("HudButtonY", Defaults.HudButtonY);

                // The element is "Profile", a name that stays for good (invariant 15).
                CurrentProfile = new StringSetting("Profile", Defaults.Profile);
                ModVersion = new StringSetting("ModVersion", Defaults.ModVersion);
                PanelOpenGroups = new StringSetting("PanelOpenGroups", Defaults.PanelOpenGroups);
                PanelOpenClocks = new StringSetting("PanelOpenClocks", Defaults.PanelOpenClocks);
                PanelOpenWeather = new StringSetting("PanelOpenWeather", Defaults.PanelOpenWeather);

                // Before the file is read: reading it walks the catalog, and building the
                // catalog calls Init.
                _initialised = true;
            }
            catch (Exception e)
            {
                Debug.LogError("[VolumetricClouds] Could not initialise settings.");
                Debug.LogException(e);
                return;
            }

            SettingsXml.Load();
        }

        /// <summary>F4. A property because SavedInputKey.Encode is a method, so it cannot be a const.</summary>
        public static int DefaultToggleKey
        {
            get { return SavedInputKey.Encode(KeyCode.F4, false, false, false); }
        }

        /// <summary>
        /// Shift+F4. Free in the game: its F-key defaults are F1 quick save, F7 debug output, F12 and
        /// Shift+F12 screenshots (DefaultSettings..cctor IL, 2026-10-20).
        /// </summary>
        public static int DefaultWeatherKey
        {
            get { return SavedInputKey.Encode(KeyCode.F4, false, true, false); }
        }

        /// <summary>
        /// How brightly the clouds are lit right now (1.5.0): Cloud brightness, each time of day's
        /// Clear sky and Overcast values blended by the cover (Sky.Overcast, the share
        /// CloudVolume.ApplyLighting has just set from the same cover), then the three by the sun's
        /// height (Sky.TimeOfDay) -- the sum 1.4.0's curve made for each time (Mathf.Lerp of its clear
        /// sky and full overcast, then the times), so a file carried over draws what it drew.
        /// </summary>
        public static float EffectiveBrightness()
        {
            return Now(CloudLight, CloudLightSunset, CloudLightNight,
                CloudLightOvercast, CloudLightSunsetOvercast, CloudLightNightOvercast, Defaults.Light);
        }

        private static float ValueOf(FloatSetting setting, float fallback)
        {
            return setting != null ? setting.value : fallback;
        }

        /// <summary>
        /// A row with a clock right now (1.5.0): its Day, Sunset and Night values blended by the sun's
        /// height (Sky.TimeOfDay). The three equal -- every existing player's -- is the Day value exactly.
        /// </summary>
        public static float Now(FloatSetting day, FloatSetting sunset, FloatSetting night, float fallback)
        {
            float d = ValueOf(day, fallback);
            return Sky.TimeOfDay.Blend(d, ValueOf(sunset, d), ValueOf(night, d));
        }

        /// <summary>
        /// A row with a clock and a cloud button right now (1.5.0): at each time of day its Clear sky
        /// and Overcast values blended by the cover (Sky.Overcast), then the three by the sun's height.
        /// Each Overcast value the same as its Clear sky one -- every existing player's -- is exactly
        /// the clock alone.
        /// </summary>
        public static float Now(FloatSetting day, FloatSetting sunset, FloatSetting night,
            FloatSetting dayOvercast, FloatSetting sunsetOvercast, FloatSetting nightOvercast, float fallback)
        {
            float d = ValueOf(day, fallback);
            float s = ValueOf(sunset, d);
            float n = ValueOf(night, d);
            return Sky.TimeOfDay.Blend(Sky.Overcast.Blend(d, ValueOf(dayOvercast, d)),
                Sky.Overcast.Blend(s, ValueOf(sunsetOvercast, s)), Sky.Overcast.Blend(n, ValueOf(nightOvercast, n)));
        }

        /// <summary>A colour row with a clock right now, as the light multiplier it makes (Sky.CloudTint.Blend3).</summary>
        public static Color TintNow(ColorSetting day, ColorSetting sunset, ColorSetting night, Color32 fallback)
        {
            Color32 d = day != null ? day.value : fallback;
            return Sky.CloudTint.Blend3(d, sunset != null ? sunset.value : d, night != null ? night.value : d,
                Sky.TimeOfDay.Day, Sky.TimeOfDay.Sunset, Sky.TimeOfDay.Night);
        }

        /// <summary>A colour row with a clock and a cloud button right now (1.5.0, Sky.CloudTint.Blend6).</summary>
        public static Color TintNow(ColorSetting day, ColorSetting sunset, ColorSetting night,
            ColorSetting dayOvercast, ColorSetting sunsetOvercast, ColorSetting nightOvercast, Color32 fallback)
        {
            Color32 d = day != null ? day.value : fallback;
            Color32 s = sunset != null ? sunset.value : d;
            Color32 n = night != null ? night.value : d;
            return Sky.CloudTint.Blend6(d, s, n, dayOvercast != null ? dayOvercast.value : d,
                sunsetOvercast != null ? sunsetOvercast.value : s, nightOvercast != null ? nightOvercast.value : n,
                Sky.Overcast.Share, Sky.TimeOfDay.Day, Sky.TimeOfDay.Sunset, Sky.TimeOfDay.Night);
        }

        /// <summary>
        /// Curved clouds' strength right now, as stored (1 = 100%). As <see cref="Now(FloatSetting, FloatSetting, FloatSetting, FloatSetting, FloatSetting, FloatSetting, float)"/>
        /// but for the cover's share: this row's Overcast values come in late (Sky.CurvedClouds.OvercastShare),
        /// so Clear sky 0% and Overcast 100% is flat clouds in fair weather, not half a curve.
        /// </summary>
        public static float CurvedCloudsNow
        {
            get
            {
                float share = Sky.CurvedClouds.OvercastShare(Sky.Overcast.Share);
                float d = ValueOf(CurvedClouds, Defaults.CurvedClouds);
                float s = ValueOf(CurvedCloudsSunset, d);
                float n = ValueOf(CurvedCloudsNight, d);
                return Sky.TimeOfDay.Blend(Sky.Overcast.Blend(d, ValueOf(CurvedCloudsOvercast, d), share),
                    Sky.Overcast.Blend(s, ValueOf(CurvedCloudsSunsetOvercast, s), share),
                    Sky.Overcast.Blend(n, ValueOf(CurvedCloudsNightOvercast, n), share));
            }
        }

        /// <summary>The clouds' density right now (the visible clouds; their shadows take the clear sky's by day).</summary>
        public static float CloudDensityNow
        {
            get
            {
                return Now(CloudDensity, CloudDensitySunset, CloudDensityNight,
                    CloudDensityOvercast, CloudDensitySunsetOvercast, CloudDensityNightOvercast, Defaults.Density);
            }
        }

        /// <summary>
        /// The clouds' density by day under a clear sky: what the shadow map is drawn with, whatever the
        /// hour and the weather (a thinner overcast deck must not lighten the ground under it: invariant 3).
        /// </summary>
        public static float CloudDensityDay
        {
            get { return ValueOf(CloudDensity, Defaults.Density); }
        }

        /// <summary>
        /// The day's brightness and the night's, blended: pure, tested offline
        /// (tools/test-placement.ps1). Exactly the day's at 0 and exactly the night's at 1 --
        /// no rounding of a lerp at either end -- and straight in between: a brightness is a
        /// multiplier on the light, like the colours CloudTint.Blend lerps.
        /// </summary>
        public static float DayAndNight(float day, float atNight, float night)
        {
            if (night <= 0f)
                return day;
            if (night >= 1f)
                return atNight;

            return day + (atNight - day) * night;
        }

        /// <summary>
        /// Whether shadows are being cast right now: the shadow switch AND "Show clouds". A
        /// shadow with no cloud above it is a dark patch nothing explains, so hiding the clouds
        /// takes their shadows with them, and showing them again brings the shadows back. The
        /// saved shadow switch is never touched. Everything that casts, marches or reads the
        /// shadows asks this, not <see cref="CloudShadows"/>.
        /// </summary>
        public static bool ShadowsCast
        {
            get
            {
                return (CloudShadows == null || CloudShadows.value) && WeatherShown;
            }
        }

        /// <summary>
        /// The curve itself: pure, so it can be exercised offline. Straight in slider
        /// coverage, which is not linear in sky covered (the GPU gamma-decodes the weather
        /// texture) -- if the middle ever looks too dim for how little cloud there is,
        /// bend this rather than pulling the endpoints apart.
        /// </summary>
        public static float BrightnessCurve(float clear, float overcast, float coverage)
        {
            return Mathf.Lerp(clear, overcast, Mathf.Clamp01(coverage));
        }
    }
}
