using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.IO;
using VolumetricClouds.UI;

namespace VolumetricClouds
{
    /// <summary>
    /// PROFILES (1.3.0): whole skies saved under a name and picked at the top of the in-game
    /// panel. Asked for "the way Render It! does": every setting of the sky, the opt-ins such as
    /// the volumetric fog included, in files of their own.
    /// </summary>
    /// <remarks>
    /// THE MODEL: a profile is a SAVED sky. Picking one puts its values in; what is changed after
    /// that belongs to the sky (VolumetricClouds.xml, as always) until "Save" writes it into the
    /// picked profile. "+" saves the sky as it is as a new profile and picks it; "-" deletes the
    /// picked one's file, the sky staying as it is; "Reset all" lets go -- which is where every
    /// player was before profiles (1.5.0: the list's "(no profile)" is gone). While the sky differs from the picked profile the bar says so,
    /// and picking another profile then asks first: it would throw those changes away.
    ///
    /// (The first build wrote every change into the picked profile too: no Save button, nothing
    /// ever unsaved. It failed the author's first test, 2026-09-29: he made "Cumulus", switched
    /// the style to Classic to make "Normal", and the switch went into "Cumulus" as well, so both
    /// held the same sky -- "when I switched to Cumulus from Normal everything just stayed on the
    /// Normal". He asked for a Save button.)
    ///
    /// Picking one puts ALL its values in (a value it lacks goes back to its default: a profile is
    /// a complete sky), the fog switch included: the player's own click on a sky they saved or
    /// chose, like "Reset all" (invariant 12).
    ///
    /// THE TWO BUILT-IN PROFILES (1.6.1, the author: "The mod defaults in 1.6.1 go in as a new profile, "(new
    /// defaults)". The old mod defaults go in as a profile "(old defaults)". So these two profiles will always be
    /// available", in place of 1.5.0's "(mod defaults)" entry): "(new defaults)" is the mod's defaults
    /// (Settings.Defaults); "(old defaults)" is the mod's defaults before 1.6 (SettingsXml.OldDefaultsText, a
    /// profile built into the mod, read as any profile is), for a computer the new sky is too heavy for.
    /// Picked like any profile and kept in &lt;Profile&gt; under these
    /// English names whatever the language (the list shows them translated): unsaved changes, Revert and the
    /// rows' reset buttons follow them. They have no file of their own in the folder, cannot be saved over (Save names a new profile, as
    /// "+" does) nor deleted. An older version reading one in &lt;Profile&gt; finds no such file and lets it go.
    /// A new install, "Reset all", and a sky with no profile picked that is one of them at startup, are put
    /// on that entry. A file in the folder with one of these names is not listed.
    ///
    /// UNDER LIGHT AND SHADE'S SKY (1.7.0) each of the two holds that mod's values as well (LightAndShadeDefaults): the same
    /// entry and name, another sky. &lt;DefaultsForLightAndShade&gt; says which one the pick was put in as; a city's load
    /// moves an unchanged one over when that mod came or went (<see cref="FollowLightAndShade"/>).
    ///
    /// Each profile is VolumetricCloudsProfiles\&lt;name&gt;.xml beside the settings file, in the
    /// settings file's own format: a player can send one to a friend, write one by hand, or drop
    /// one in the folder with the game running (the list is read again each time it opens). The
    /// name IS the file's name (<see cref="ProfileName"/>).
    ///
    /// The settings file stays the whole truth of the sky, unsaved changes included, across a
    /// restart; its &lt;Profile&gt; only names the pick. At startup the picked profile's file is
    /// READ, never applied: only to know whether the sky still matches it. While the game runs it
    /// is watched once a second: a hand edit of it is taken as if it were picked again, and a file
    /// deleted on disk is let go, never written back. A file that cannot be read is never written
    /// over, except by the player's own Save.
    ///
    /// ERROR-PROOF (the author: "if someone messes up the xml file manually, the mod shouldn't
    /// crash"): every file operation is caught, logged with the file and what was being done,
    /// and leaves the sky working.
    /// </remarks>
    public static class Profiles
    {
        public const string FolderName = "VolumetricCloudsProfiles";
        private const string Extension = ".xml";

        /// <summary>The built-in profile of the mod's defaults (1.6.1), as &lt;Profile&gt; keeps it. Never renamed.</summary>
        public const string NewDefaults = "(new defaults)";

        /// <summary>The built-in profile of the defaults before 1.6 (1.6.1), as &lt;Profile&gt; keeps it. Never renamed.</summary>
        public const string OldDefaults = "(old defaults)";

        /// <summary>
        /// THE ONE "(mod defaults)" ENTRY (1.7.0): the defaults follow the quality preset, "(old defaults)" for Low and Medium
        /// and "(new defaults)" for High (QualityChoice.LighterDefaults). The two names stay what the file keeps, so no file
        /// changes meaning and an older version still reads it; the player sees "(mod defaults)" for either.
        /// </summary>
        public static string DefaultsFor(int preset)
        {
            return UI.QualityChoice.LighterDefaults(preset, _builtIn == NewDefaults) ? OldDefaults : NewDefaults;
        }

        /// <summary><see cref="DefaultsFor"/> the preset of the moment.</summary>
        public static string DefaultsNow
        {
            get { return DefaultsFor(Settings.QualityPreset != null ? Settings.QualityPreset.value : Settings.Defaults.Preset); }
        }

        /// <summary>The entry the list shows: the built-in profile in force, else the one the preset goes with.</summary>
        public static string DefaultsEntry
        {
            get { return _builtIn ?? DefaultsNow; }
        }

        /// <summary>
        /// The player picked a quality preset (their click on the options page, nothing else): the defaults follow it, but
        /// only from a sky that is a built-in profile's with nothing changed. Any other sky stays as it is.
        /// </summary>
        public static void FollowPreset()
        {
            if (Settings.QualityPreset == null)
                return;

            string wanted = DefaultsNow;
            string why = _builtIn == null ? "the sky is not the mod defaults"
                : _builtIn == wanted ? null
                : HasUnsavedChanges ? "the mod defaults have unsaved changes" : null;
            if (_builtIn == null || _builtIn == wanted || why != null)
            {
                if (why != null)
                    Log.Msg("quality preset: the look is left as it is (" + why + ")");
                return;
            }

            try
            {
                SelectBuiltIn(wanted, "the quality preset's");
            }
            catch (Exception e)
            {
                Log.Error("profile: putting in the quality preset's defaults failed; the sky is left as it is", e);
            }
        }

        /// <summary>
        /// True: this version's defaults have Light and Shade's values under that mod's sky. That mod reads this by name (its
        /// 0.1.5) and makes no profile of its own here then: never rename it.
        /// </summary>
        public static bool HasLightAndShadeDefaults
        {
            get { return true; }
        }

        /// <summary>Light and Shade draws its sky, as the last city loaded found it; null before the first one.</summary>
        private static bool? _lightAndShade;

        /// <summary>The defaults put in now hold Light and Shade's values: as the last city found it, before one as last time.</summary>
        internal static bool LightAndShadeNow
        {
            get { return _lightAndShade ?? LightAndShadeInForce; }
        }

        /// <summary>The built-in profile that is the pick was put in with Light and Shade's values.</summary>
        private static bool LightAndShadeInForce
        {
            get { return Settings.DefaultsForLightAndShade != null && Settings.DefaultsForLightAndShade.value; }
            set
            {
                if (Settings.DefaultsForLightAndShade != null && Settings.DefaultsForLightAndShade.value != value)
                    Settings.DefaultsForLightAndShade.value = value;
            }
        }

        /// <summary>
        /// The first start after the defaults moved (SettingsXml.Load, UI.NoticeRule.DefaultsMoved): a sky that is still the mod
        /// defaults of the version before, with nothing changed, gets the ones the quality preset goes with now (the author:
        /// "move them to the new defaults, since (new defaults) is just (mod defaults) now"; Custom: today's of the pick in
        /// force). A saved profile, unsaved changes and a sky in no profile stay as they are. Never throws.
        /// </summary>
        internal static void MoveToTodaysDefaults()
        {
            try
            {
                if (_builtIn == null || HasUnsavedChanges)
                {
                    Log.Msg("defaults: the first start since they moved; the look is left as it is (" +
                            (_builtIn == null ? "the sky is not the mod defaults" : "the mod defaults have unsaved changes") + ")");
                    return;
                }

                SelectBuiltIn(DefaultsNow, "the mod defaults moved in " + UI.NoticeRule.DefaultsMovedIn);
            }
            catch (Exception e)
            {
                Log.Error("defaults: moving to today's failed; the sky is left as it is", e);
            }
        }

        /// <summary>
        /// A city loaded (Loader): the mod defaults follow whether Light and Shade draws its sky, only from a sky that is a
        /// built-in profile's with nothing changed. A saved profile, unsaved changes and a sky in no profile stay as they are
        /// (the author: "let them keep their profile, only the mod defaults are affected"), and so does a sky still as the
        /// defaults were before 1.7.0 (<see cref="KeepMoved"/>). The cloud style is the pick's, so it stays too. Never throws.
        /// </summary>
        internal static void FollowLightAndShade(bool drawn, string why)
        {
            _lightAndShade = drawn;
            try
            {
                if (_builtIn == null || LightAndShadeInForce == drawn)
                {
                    Log.Msg("defaults: " + why + "; " + (_builtIn == null ? "the sky is not the mod defaults and stays as it is"
                        : "the mod defaults in force are the ones for " + (drawn ? "its sky" : "the game's sky")));
                    return;
                }

                bool changed = HasUnsavedChanges;
                if (changed || !SameValues(_kept, ValuesOf(_builtIn, LightAndShadeInForce)))
                {
                    Log.Msg("defaults: " + why + "; the look is left as it is (" + (changed ? "the mod defaults have unsaved changes"
                        : "the mod defaults as they were before 1.7.0") + ")");
                    return;
                }

                SelectBuiltIn(_builtIn, why);
            }
            catch (Exception e)
            {
                Log.Error("defaults: following Light and Shade failed; the sky is left as it is", e);
            }
        }

        /// <summary>
        /// Rows whose default moved after "(new defaults)" had been out (1.6.1), with what it held for them, in the file's words:
        /// a sky picked on it then and never touched still holds these, and is not an "unsaved change" of the player's.
        /// 1.7.0: Curved clouds off at any cover, the horizon haze (Sky.HorizonHaze) in their place; lighter clear-sky
        /// clouds; distant clouds on.
        /// </summary>
        private static readonly string[] MovedSince161 =
        {
            "CurvedCloudsOvercast", "150", "CurvedCloudsSunsetOvercast", "150", "CurvedCloudsNightOvercast", "150",
            "CloudLight", "205", "DynamicDistantClouds", "false",
        };

        /// <summary>The same for "(old defaults)", Low's and Medium's (Resources\OldDefaults.xml): moved for the first time in 1.7.0.</summary>
        private static readonly string[] LighterMovedSince161 =
        {
            "CloudAltitude", "750", "CloudThickness", "400", "CloudLight", "150", "CloudLightSunset", "150",
            "DynamicDistantClouds", "false",

            // On for everyone (the author: "the light halo shader should be on by default for everyone, same for wet ground,
            // trees etc."), at High's values. Not among the rows that tell an older sky (TellingRows).
            "HaloEnabled", "false", "HaloRadius", "120", "HaloGlare", "10", "HaloGlareSize", "170",
            "HaloFlareSizeNear", "100", "HaloFlareSizeFar", "100", "HaloFlareThickness", "100", "HaloFlareSizeVehicles", "75",
            "HaloNearLightDistance", "280", "HaloNearLightTightness", "175", "HaloNearLightBrightness", "90", "WetGroundOn", "false",
            "TreeWind", "false", "TreeWindEverywhere", "false", "TreeWindStrength", "100", "TreeGusts", "100",
            "TreeFlutter", "100", "TreeLeaves", "100", "TreeDust", "100",
        };

        /// <summary>
        /// How many of the rows above, from the first, say that a sky is still the defaults of 1.6.1: the clouds'. A player of
        /// 1.6.1 who had turned the halos on made a change to those defaults, not to today's.
        /// </summary>
        private const int TellingRows = 5;

        private static string[] MovedOf(string builtIn)
        {
            return ProfileName.Same(builtIn, OldDefaults) ? LighterMovedSince161 : MovedSince161;
        }

        /// <summary>
        /// <paramref name="kept"/>, what <paramref name="builtIn"/> holds, with the values above where the sky still has every one of
        /// the first <see cref="TellingRows"/>. How many. All or none: one alone (distant clouds off) is a change the player made to
        /// the defaults of today.
        /// </summary>
        private static int KeepMoved(string builtIn, Dictionary<string, string> kept)
        {
            Dictionary<string, string> sky = SettingsXml.ProfileValues();
            string[] before = MovedOf(builtIn);
            for (int i = 0; i + 1 < before.Length && i < 2 * TellingRows; i += 2)
            {
                string now;
                if (!sky.TryGetValue(before[i], out now) || now != before[i + 1])
                    return 0;
            }

            for (int i = 0; i + 1 < before.Length; i += 2)
                kept[before[i]] = before[i + 1];

            return before.Length / 2;
        }

        /// <summary>What <paramref name="builtIn"/> held until 1.6.1.</summary>
        private static Dictionary<string, string> ValuesBefore(string builtIn)
        {
            var values = new Dictionary<string, string>(ValuesOf(builtIn, false));
            string[] before = MovedOf(builtIn);
            for (int i = 0; i + 1 < before.Length; i += 2)
            {
                if (values.ContainsKey(before[i]))
                    values[before[i]] = before[i + 1];
            }

            return values;
        }

        /// <summary>One of the two built-in profiles, by any case.</summary>
        public static bool IsBuiltIn(string name)
        {
            return ProfileName.Same(name, NewDefaults) || ProfileName.Same(name, OldDefaults);
        }

        /// <summary>A built-in profile is the pick.</summary>
        public static bool BuiltInPicked
        {
            get { return _builtIn != null; }
        }

        /// <summary>The built-in profile in force (its constant), null when the pick is a file or none.</summary>
        private static string _builtIn;

        private static Dictionary<string, string> _oldDefaults;
        private static bool _loggedBuiltInFile;

        public enum Status
        {
            /// <summary>No profile picked: the settings file alone.</summary>
            None,

            /// <summary>Picked, and its file read.</summary>
            Selected,

            /// <summary>Picked, but its file cannot be read: left alone until it can, or until Save.</summary>
            Unreadable,
        }

        private static string _folder;

        /// <summary>The picked profile's file; null while none is picked.</summary>
        private static WatchedFile _file;
        private static Status _state;
        private static string _problem;

        /// <summary>
        /// The picked profile's file could not even be opened at startup (held by another program):
        /// when it opens, it is only read, as startup would have -- that is not an edit of it.
        /// </summary>
        private static bool _neverRead;

        /// <summary>
        /// The sky as it was last known to be kept -- in the picked profile's file (what picking it
        /// puts in), or the defaults right after "Reset all" -- as each profiled row's value in the
        /// file's words; null when it is kept nowhere (a profile gone, or unreadable). What
        /// "unsaved changes" is measured against. Kept when "(no profile)" lets go: the sky is
        /// still the one that profile holds until something changes.
        /// </summary>
        private static Dictionary<string, string> _kept;

        /// <summary>
        /// The mod's defaults in <see cref="SettingsXml.ProfileValues"/>'s words, worked out once
        /// (they are constants): what "(new defaults)" holds.
        /// </summary>
        private static Dictionary<string, string> _defaults;

        private static string _lastListError;
        private static bool _loggedOddFile;

        /// <summary>Beside VolumetricClouds.xml and the log, on every system (DataLocation.localApplicationData).</summary>
        public static string Folder
        {
            get
            {
                if (_folder == null)
                    _folder = Path.Combine(DataLocation.localApplicationData, FolderName);

                return _folder;
            }
        }

        /// <summary>The picked profile's name; empty for none.</summary>
        public static string Selected
        {
            get { return Settings.CurrentProfile != null ? Settings.CurrentProfile.value : string.Empty; }
        }

        public static Status State
        {
            get { return _state; }
        }

        /// <summary>
        /// The sky is not what the picked profile holds -- or, with none picked, not what the last
        /// one held: what lights up Save, and what picking a profile would throw away.
        /// </summary>
        public static bool HasUnsavedChanges
        {
            get
            {
                // (1.6.1: with none picked the sky is kept nowhere. Until then a sky at the mod's defaults
                // counted as kept by "(Mod defaults)"; the two built-in profiles are picks now.)
                Dictionary<string, string> now = SettingsXml.ProfileValues();
                return _kept == null || !SameValues(now, _kept);
            }
        }

        private static Dictionary<string, string> DefaultValues
        {
            get
            {
                if (_defaults == null)
                    _defaults = SettingsXml.DefaultProfileValues();

                return _defaults;
            }
        }

        /// <summary>What "(old defaults)" holds, worked out once (null if it could not be: then it matches no sky).</summary>
        private static Dictionary<string, string> OldDefaultValues
        {
            get
            {
                if (_oldDefaults == null)
                {
                    string error;
                    _oldDefaults = SettingsXml.ProfileValuesOf(SettingsXml.OldDefaultsText, out error);
                    if (_oldDefaults == null)
                    {
                        Log.Warn("profiles: the old defaults could not be worked out (" + error + ")");
                        _oldDefaults = new Dictionary<string, string>();
                    }
                }

                return _oldDefaults;
            }
        }

        /// <summary>
        /// What a built-in profile holds, in <see cref="SettingsXml.ProfileValues"/>'s words; <paramref name="lightAndShade"/>:
        /// under that mod's sky.
        /// </summary>
        private static Dictionary<string, string> ValuesOf(string builtIn, bool lightAndShade)
        {
            bool old = ProfileName.Same(builtIn, OldDefaults);
            Dictionary<string, string> values = old ? OldDefaultValues : DefaultValues;
            if (!lightAndShade)
                return values;

            int at = old ? 0 : 1;
            if (_lightAndShadeValues[at] == null)
            {
                string error;
                _lightAndShadeValues[at] = SettingsXml.ProfileValuesOf(Text(LightAndShadeDefaults.Over(values)), out error);
                if (_lightAndShadeValues[at] == null)
                {
                    Log.Warn("profiles: " + builtIn + " for Light and Shade's sky could not be worked out (" + error + "); the game sky's stand in");
                    _lightAndShadeValues[at] = values;
                }
            }

            return _lightAndShadeValues[at];
        }

        private static readonly Dictionary<string, string>[] _lightAndShadeValues = new Dictionary<string, string>[2];

        /// <summary>A built-in profile as a profile's text, to be read like one.</summary>
        internal static string TextOf(string builtIn, bool lightAndShade)
        {
            return !lightAndShade && ProfileName.Same(builtIn, OldDefaults) ? SettingsXml.OldDefaultsText : Text(ValuesOf(builtIn, lightAndShade));
        }

        private static string Text(Dictionary<string, string> values)
        {
            var text = new System.Text.StringBuilder("<" + SettingsXmlFormat.RootName + " version=\"" + SettingsXmlFormat.Version + "\">");
            foreach (KeyValuePair<string, string> pair in values)
                text.Append('<').Append(pair.Key).Append('>').Append(pair.Value).Append("</").Append(pair.Key).Append('>');
            return text.Append("</" + SettingsXmlFormat.RootName + ">").ToString();
        }

        /// <summary>
        /// The built-in profile the sky is exactly, or was until 1.6.1 (a player who never touched the sky, updating), or null.
        /// <paramref name="lightAndShade"/>: with that mod's values.
        /// </summary>
        private static string BuiltInMatching(Dictionary<string, string> sky, out bool lightAndShade)
        {
            lightAndShade = true;
            if (SameValues(sky, ValuesOf(NewDefaults, true)))
                return NewDefaults;
            if (SameValues(sky, ValuesOf(OldDefaults, true)))
                return OldDefaults;

            lightAndShade = false;
            if (SameValues(sky, DefaultValues))
                return NewDefaults;
            if (OldDefaultValues.Count > 0 && (SameValues(sky, OldDefaultValues) || SameValues(sky, ValuesBefore(OldDefaults))))
                return OldDefaults;
            if (SameValues(sky, ValuesBefore(NewDefaults)))
                return NewDefaults;
            return null;
        }

        /// <summary>The name the list shows for a pick: a built-in profile's in the player's language.</summary>
        public static string Shown(string name)
        {
            return IsBuiltIn(name) ? Localization.Get("Profiles.ModDefaults") : name;
        }

        /// <summary>
        /// What a row's reset button puts back (1.5.0): the value the picked profile holds for it,
        /// in the file's words -- what picking the profile again would put in, a value its file
        /// lacks included. The author: "The Reset button ... should reset the setting back to how it
        /// is in the user's profile. It should only reset back to mod default if the user doesn't
        /// have a profile". With none picked, what the quality preset's defaults hold (1.7.0). Null --
        /// the row's own default, then -- for High's, a file unreadable, or a row no profile carries (the Now tab).
        /// </summary>
        public static string KeptValueOf(Row row)
        {
            if (!SettingsXml.IsProfiled(row))
                return null;

            string value;
            if (_state == Status.None)
            {
                // No profile picked: the quality preset's defaults (1.7.0; High's are the rows' own, but for Light and Shade's).
                string builtIn = DefaultsNow;
                bool lightAndShade = LightAndShadeNow;
                return (builtIn == OldDefaults || lightAndShade) && ValuesOf(builtIn, lightAndShade).TryGetValue(row.Name, out value) ? value : null;
            }

            if (_state != Status.Selected || _kept == null)
                return null;

            return _kept.TryGetValue(row.Name, out value) ? value : null;
        }

        private static bool SameValues(Dictionary<string, string> a, Dictionary<string, string> b)
        {
            if (a.Count != b.Count)
                return false;

            foreach (KeyValuePair<string, string> pair in a)
            {
                string other;
                if (!b.TryGetValue(pair.Key, out other) || other != pair.Value)
                    return false;
            }

            return true;
        }

        public static string PathOf(string name)
        {
            return Path.Combine(Folder, name + Extension);
        }

        /// <summary>For the log's features line: which profile, and whether its file is well.</summary>
        public static string Describe()
        {
            switch (_state)
            {
                case Status.Selected:
                    return "'" + Selected + "'" + (HasUnsavedChanges ? " (the sky has changes not saved in it)" : "");
                case Status.Unreadable:
                    return "'" + Selected + "' (its file cannot be read: " + _problem + ")";
                default:
                    return "none";
            }
        }

        // ---- the folder ------------------------------------------------------------------------

        /// <summary>
        /// Every profile in the folder, by name, sorted without regard to case; empty when there is
        /// no folder yet. Never throws: a folder that cannot be read is logged (once per reason)
        /// and lists nothing.
        /// </summary>
        public static List<string> List()
        {
            var names = new List<string>();

            try
            {
                if (!Directory.Exists(Folder))
                    return names;

                foreach (string path in Directory.GetFiles(Folder, "*" + Extension))
                {
                    // "*.xml" also matches "a.xmlx" on Windows (its rule for three-letter extensions).
                    if (!string.Equals(Path.GetExtension(path), Extension, StringComparison.OrdinalIgnoreCase))
                        continue;

                    string name = Path.GetFileNameWithoutExtension(path);
                    if (!ProfileName.IsListable(name))
                    {
                        if (!_loggedOddFile)
                        {
                            _loggedOddFile = true;
                            // Whole: the name may hold half of a character; it leaves the mod with a '?' there instead.
                            Log.Msg("profiles: '" + TextCut.Whole(Path.GetFileName(path)) + "' in " + Folder + " is not listed: its name is " +
                                    "empty, starts or ends with a space, holds a control character or half of a character " +
                                    "(a broken emoji, say), and could not be kept as the picked profile (rename the file)");
                        }

                        continue;
                    }

                    // The built-in profiles' names are theirs (1.6.1): a file so named (made by hand, or before
                    // 1.5.0 refused names in parentheses) is not listed.
                    if (IsBuiltIn(name))
                    {
                        if (!_loggedBuiltInFile)
                        {
                            _loggedBuiltInFile = true;
                            Log.Msg("profiles: '" + Path.GetFileName(path) + "' in " + Folder + " is not listed: " + name +
                                    " is a built-in profile's name (rename the file to see it)");
                        }

                        continue;
                    }

                    names.Add(name);
                }

                _lastListError = null;
            }
            catch (Exception e)
            {
                if (e.Message != _lastListError)
                {
                    _lastListError = e.Message;
                    Log.Warn("profiles: could not list " + Folder + ": " + e.Message);
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            return names;
        }

        /// <summary>The name as the folder spells it, when a profile of that name is there; else null.</summary>
        private static string Listed(string name)
        {
            foreach (string listed in List())
            {
                if (ProfileName.Same(listed, name))
                    return listed;
            }

            return null;
        }

        // ---- the player's clicks ---------------------------------------------------------------

        /// <summary>
        /// Picks a profile from the list: every value it holds is put in (a value it lacks goes
        /// back to its default), and the settings file records the pick. False when its file cannot
        /// be read, and then nothing has changed; the log says why. Never throws. Asking first
        /// about unsaved changes is the bar's business.
        /// </summary>
        public static bool Select(string name)
        {
            try
            {
                return IsBuiltIn(name) ? SelectBuiltIn(name, "picked in the panel") : SelectFrom(name, "picked in the panel");
            }
            catch (Exception e)
            {
                Log.Error("profile: picking '" + name + "' failed; the sky is left as it is", e);
                return false;
            }
        }

        /// <summary>
        /// A built-in profile (1.6.1): "(new defaults)" puts every value a profile carries back to the mod's
        /// default; "(old defaults)" puts in the built-in profile of the defaults before 1.6. A profile pick's rows only: the Now tab
        /// and the computer's rows stay (invariant 11). The player's own click, as a profile pick is, so the
        /// volumetric fog goes off with it (invariant 12). Asking first about unsaved changes is the caller's
        /// business. False when nothing could be put in; the log says why.
        /// </summary>
        private static bool SelectBuiltIn(string name, string how)
        {
            if (Settings.CurrentProfile == null)
                return false;

            bool old = ProfileName.Same(name, OldDefaults), lightAndShade = LightAndShadeNow;
            string builtIn = old ? OldDefaults : NewDefaults;
            string previous = Selected;

            var changed = new List<Row>();
            string changes;
            if (old || lightAndShade)
            {
                string error;
                SettingsXml.ReadResult result = SettingsXml.ReadProfile(TextOf(builtIn, lightAndShade), out error, changed);
                if (result == null)
                {
                    Log.Warn("profile: " + builtIn + " could not be put in (" + error + "); nothing was changed");
                    return false;
                }

                changes = changed.Count == 0 ? "no value changed" : changed.Count + " changed: " + result.Changes();
            }
            else
            {
                List<string> list = SettingsXml.ResetProfiled(changed);
                changes = list.Count == 0 ? "no value changed" : list.Count + " changed: " + Joined(list);
            }

            Settings.CurrentProfile.value = builtIn;
            LightAndShadeInForce = lightAndShade;
            _builtIn = builtIn;
            _file = null;
            _state = Status.Selected;
            _problem = null;
            _neverRead = false;

            Log.Msg("profile: picked " + builtIn + (lightAndShade ? " with the values for Light and Shade's sky" : "") + " (" + how +
                    (previous.Length > 0 && previous != builtIn ? "; was '" + previous + "'" + (IsBuiltIn(previous) ? "" : ", its file kept") : "") +
                    ") -- " + changes + "; what a profile does not carry (the Now tab, quality, the panel) is left as it is");

            SettingsXml.RunAfterChange(changed, builtIn);
            _kept = SettingsXml.ProfileValues();

            SettingsXml.SaveNow();
            SettingsCatalog.RefreshAllUIs();
            return true;
        }

        /// <summary>
        /// Lets the picked profile go ("Reset all"). No value changes and its file stays: the
        /// settings file alone runs the sky again. The caller saves.
        /// </summary>
        public static void Detach(string why)
        {
            string previous = Selected;
            if (previous.Length == 0 && _file == null)
                return;

            LetGo();
            Log.Msg("profile: no profile picked (" + why + ")" +
                    (previous.Length > 0 && !IsBuiltIn(previous) ? "; '" + previous + "' keeps its file" : "") + "; the sky stays as it is");
        }

        /// <summary>
        /// "+": a new profile of the sky as it is now, which is then the picked one. False when
        /// the name cannot be used or the file cannot be written -- <paramref name="error"/> is
        /// then a sentence for the player -- and nothing has changed. Never throws.
        /// </summary>
        public static bool Add(string typed, out string error)
        {
            try
            {
                return AddAs(typed, "made with +", out error);
            }
            catch (Exception e)
            {
                error = Localization.Get("Profiles.Failed");
                Log.Error("profile: making '" + typed + "' failed", e);
                return false;
            }
        }

        /// <summary>
        /// "Save": the sky as it is now into the picked profile's file, over what it held -- over a
        /// file that cannot be read, too: the player's own click. False when none is picked or the
        /// file cannot be written; the log says why. Never throws.
        /// </summary>
        public static bool SaveSelected()
        {
            string name = Selected;
            // Read-only: off after a game update (GameUpdate), nothing is written.
            if (name.Length == 0 || _file == null || SettingsXml.ReadOnly)
                return false;

            try
            {
                List<string> changes = ChangesSinceKept();
                bool wasUnreadable = _state == Status.Unreadable;

                // Gone with the folder a moment ago (the watcher lets a deleted file go within a
                // second): the click still means "keep this sky under this name".
                if (!Directory.Exists(Folder))
                    Directory.CreateDirectory(Folder);

                string text = SettingsXml.ComposeProfile();
                SettingsXml.WriteReplacing(_file.Path, text);
                _file.Remember(text);
                _file.Broken = false;
                _state = Status.Selected;
                _problem = null;
                _neverRead = false;
                _kept = SettingsXml.ProfileValues();

                Log.Msg("profile: saved '" + name + "' (" + SettingsXml.ProfiledCount + " values, the sky as it is) -> " + _file.Path +
                        " -- " + (wasUnreadable ? "over a file that could not be read"
                                  : changes.Count == 0 ? "no value changed"
                                  : changes.Count + " changed since it was saved: " + Joined(changes)));
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("profile: could not save '" + name + "' (" + _file.Path + "): " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// "Revert" (1.5.0, asked for by the author): the picked profile's saved sky put back, the
        /// changes made since thrown away -- picking it again, as the dropdown would. False when none
        /// is picked or its file cannot be read, and then nothing has changed; the log says why. The
        /// button is the player's own "throw them away", so the bar asks nothing. "(mod defaults)" come back as the quality
        /// preset has them now (1.7.0): another one picked meanwhile left the changed sky alone (<see cref="FollowPreset"/>).
        /// Never throws.
        /// </summary>
        public static bool Revert()
        {
            string name = Selected;
            if (name.Length == 0 || (_file == null && _builtIn == null) || _state != Status.Selected)
                return false;

            try
            {
                if (_builtIn != null)
                {
                    return _kept != null && !SameValues(_kept, ValuesOf(_builtIn, LightAndShadeInForce))
                        ? PutBackEarlier()
                        : SelectBuiltIn(DefaultsNow, "Revert: its sky put back");
                }

                return SelectFrom(name, "Revert: its saved sky put back");
            }
            catch (Exception e)
            {
                Log.Error("profile: reverting to '" + name + "' failed; the sky is left as it is", e);
                return false;
            }
        }

        /// <summary>
        /// "Revert" for a player still on a built-in profile as it was before its defaults moved (<see cref="KeepMoved"/>): that
        /// sky, not today's defaults, which an update never puts in by itself.
        /// </summary>
        private static bool PutBackEarlier()
        {
            string error;
            var changed = new List<Row>();
            SettingsXml.ReadResult result = SettingsXml.ReadProfile(Text(_kept), out error, changed);
            if (result == null)
            {
                Log.Warn("profile: the sky before the changes could not be put back (" + error + "); nothing was changed");
                return false;
            }

            Log.Msg("profile: Revert: " + _builtIn + " as it was before its defaults moved put back -- " +
                    (changed.Count == 0 ? "no value changed" : changed.Count + " changed: " + result.Changes()));
            SettingsXml.RunAfterChange(changed, _builtIn);
            _kept = SettingsXml.ProfileValues();
            SettingsXml.SaveNow();
            SettingsCatalog.RefreshAllUIs();
            return true;
        }

        /// <summary>
        /// "-": deletes a profile's file. When it is the picked one it is let go, and the sky stays
        /// as it is (kept nowhere now). False when the file cannot be deleted; the log says why.
        /// Never throws.
        /// </summary>
        public static bool Remove(string name)
        {
            try
            {
                // The built-in profiles cannot be deleted (1.6.1); none while off after a game update (GameUpdate).
                if (!ProfileName.IsFileName(name) || IsBuiltIn(name) || SettingsXml.ReadOnly)
                    return false;

                string path = PathOf(name);
                bool had = File.Exists(path);
                if (had)
                    File.Delete(path);

                bool wasPicked = ProfileName.Same(Selected, name);
                string now = null;
                if (wasPicked)
                {
                    LetGo();
                    _kept = null;
                    now = TakeMatchingBuiltIn();
                }

                Log.Msg("profile: " + (had ? "removed '" + name + "' (" + path + ")" : "'" + name + "' had no file left to remove (" + path + ")") +
                        (wasPicked ? (now != null ? "; the sky is " + now + ", which is now the pick" : "; no profile picked, the sky stays as it is") : ""));

                SettingsXml.SaveNow();
                return true;
            }
            catch (Exception e)
            {
                Log.Warn("profile: could not remove '" + name + "' (" + PathOf(name) + "): " + e.Message);
                return false;
            }
        }

        /// <summary>
        /// After "Reset all" (which lets the pick go first): the sky is the quality preset's defaults, so they
        /// are the pick (1.6.1; before, nothing was picked and the bar showed "(mod defaults)"), and it counts
        /// as kept -- picking a profile right after one throws nothing away.
        /// </summary>
        public static void AfterReset()
        {
            _kept = SettingsXml.ProfileValues();
            if (Settings.CurrentProfile == null)
                return;

            string builtIn = DefaultsNow;
            Settings.CurrentProfile.value = builtIn;
            LightAndShadeInForce = LightAndShadeNow;
            _builtIn = builtIn;
            _file = null;
            _state = Status.Selected;
            _problem = null;
            _neverRead = false;
        }

        /// <summary>
        /// With no profile picked, a sky that IS one of the built-in profiles is put on it (no value changes);
        /// its name, or null. The caller saves.
        /// </summary>
        private static string TakeMatchingBuiltIn()
        {
            if (Settings.CurrentProfile == null || Selected.Length > 0)
                return null;

            Dictionary<string, string> sky = SettingsXml.ProfileValues();
            bool lightAndShade;
            string builtIn = BuiltInMatching(sky, out lightAndShade);
            if (builtIn == null)
                return null;

            Settings.CurrentProfile.value = builtIn;
            LightAndShadeInForce = lightAndShade;
            _builtIn = builtIn;
            _file = null;
            _state = Status.Selected;
            _problem = null;
            _neverRead = false;
            _kept = sky;
            return builtIn;
        }

        // ---- the settings file's side ----------------------------------------------------------

        /// <summary>
        /// Once, when the settings file has been read (SettingsXml.Load): the picked profile's
        /// file is READ -- never applied -- to know whether the sky still matches it. Gone: let go.
        /// Cannot be read: kept picked and left alone. Never throws.
        /// </summary>
        internal static void Startup()
        {
            try
            {
                ReadAtStartup();
            }
            catch (Exception e)
            {
                Log.Error("profiles: could not read the picked profile at startup; running on the settings file", e);
            }
        }

        /// <summary>
        /// The settings file could not be read at startup and can be now (SettingsXml.Reload): its
        /// &lt;Profile&gt; is the pick it held then, and is read the way startup reads it -- never put
        /// in over the file's values. Whatever was picked in the panel meanwhile is let go first:
        /// the file names the pick now. Never throws.
        /// </summary>
        internal static void Reread()
        {
            _file = null;
            _builtIn = null;
            _state = Status.None;
            _problem = null;
            _neverRead = false;
            _kept = null;
            Startup();
        }

        private static void ReadAtStartup()
        {
            string name = Selected;
            string where = Directory.Exists(Folder)
                ? List().Count + " in " + Folder
                : "no folder yet (" + Folder + ")";

            if (name.Length == 0)
            {
                // (1.6.1) A sky that is one of the built-in profiles is put on it: a new install, a player who
                // never touched the sky (the old defaults), one who had picked "(mod defaults)".
                string matching = TakeMatchingBuiltIn();
                if (matching != null)
                {
                    Log.Msg("profiles: " + where + "; none picked, and the sky is " + matching + ", which is now the pick");
                    SettingsXml.SaveNow();
                    return;
                }

                Log.Msg("profiles: " + where + "; none picked");
                return;
            }

            if (IsBuiltIn(name))
            {
                // A built-in profile (1.6.1): no file; what it holds is worked out.
                string builtIn = ProfileName.Same(name, OldDefaults) ? OldDefaults : NewDefaults;
                if (name != builtIn)
                    Settings.CurrentProfile.value = builtIn;

                _builtIn = builtIn;
                _file = null;
                _state = Status.Selected;
                _problem = null;
                bool lightAndShade = LightAndShadeInForce;
                _kept = new Dictionary<string, string>(ValuesOf(builtIn, lightAndShade));
                int moved = lightAndShade ? 0 : KeepMoved(builtIn, _kept);

                List<string> differ = ChangesSinceKept();
                Log.Msg("profiles: " + where + "; " + builtIn + (lightAndShade ? " with the values for Light and Shade's sky" : "") + " picked -- " +
                        (differ.Count == 0 ? "the sky is the one it holds"
                         : "the sky has " + differ.Count + " change(s) not saved in it: " + Joined(differ)) +
                        (moved > 0 ? " (" + moved + " value(s) as it held them before 1.7.0, kept)" : ""));
                return;
            }

            if (!ProfileName.IsListable(name))
            {
                LetGo();
                Log.Warn("profiles: " + where + "; " + SettingsXml.FileName + " names '" + name +
                         "', which cannot be a profile's file name; no profile picked");
                SettingsXml.SaveNow();
                return;
            }

            string listed = Listed(name);
            if (listed == null)
            {
                LetGo();
                Log.Msg("profiles: " + where + "; '" + name + "' was picked, but its file is gone (" + PathOf(name) +
                        "); no profile picked");
                SettingsXml.SaveNow();
                return;
            }

            if (listed != name)
                Settings.CurrentProfile.value = listed;

            _file = new WatchedFile(PathOf(listed));
            _state = Status.Unreadable; // until it has been read

            string text;
            try
            {
                text = File.ReadAllText(_file.Path);
            }
            catch (Exception e)
            {
                // Not remembered, so the watcher tries again every second, quietly, and then only
                // reads it (_neverRead).
                _problem = e.Message;
                _neverRead = true;
                Log.Warn("profiles: " + where + "; '" + listed + "' is picked, but its file cannot be opened (" + e.Message +
                         "); the sky is the settings file's, and the profile's file is left alone until it can be read");
                return;
            }

            if (!TakeKept(text))
            {
                Log.Warn("profiles: " + where + "; '" + listed + "' is picked, but its file cannot be read (" + _problem +
                         "); the sky is the settings file's, and the profile's file is left alone until it can be read. " +
                         "Fix it and it is read within a second.");
                return;
            }

            List<string> changes = ChangesSinceKept();
            Log.Msg("profiles: " + where + "; '" + listed + "' picked -- " +
                    (changes.Count == 0 ? "the sky is the one it holds"
                     : "the sky has " + changes.Count + " change(s) not saved in it: " + Joined(changes)));
        }

        /// <summary>Once a second (SettingsXml.Tick): has the picked profile's file been edited, or deleted?</summary>
        internal static void Check()
        {
            if (_file == null)
                return;

            try
            {
                var info = new FileInfo(_file.Path);
                if (!info.Exists)
                {
                    Deleted();
                    return;
                }

                if (!_file.Moved(info))
                    return;
            }
            catch (Exception e)
            {
                if (Log.Detailed)
                    Log.Detail("profile: could not look at " + _file.Path + ": " + e.Message);
                return;
            }

            try
            {
                Reload();
            }
            catch (Exception e)
            {
                Log.Error("profile: taking the edit of '" + Selected + "' failed", e);
            }
        }

        /// <summary>
        /// The Profile row's AfterChange: &lt;Profile&gt; was edited by hand in the settings file
        /// (the panel's bar sets it directly and never comes here). A name whose file is there is
        /// picked, as the dropdown would; a new name makes a profile of the sky as it is -- a
        /// typed name is a wish for one; empty lets go. Never throws.
        /// </summary>
        internal static void OnSelectionEdited()
        {
            string current = _builtIn ?? (_file != null ? Path.GetFileNameWithoutExtension(_file.Path) : string.Empty);

            try
            {
                string wanted = Selected;
                if (wanted == current)
                    return;

                if (wanted.Length == 0)
                {
                    LetGo();
                    Log.Msg("profile: <Profile> was emptied in " + SettingsXml.FileName + "; no profile picked, the sky stays as it is");
                    return;
                }

                if (IsBuiltIn(wanted))
                {
                    if (!SelectBuiltIn(wanted, "named in " + SettingsXml.FileName))
                        Restore(current);
                    return;
                }

                if (!ProfileName.IsListable(wanted))
                {
                    Log.Warn("profile: <Profile> in " + SettingsXml.FileName + " names '" + wanted +
                             "', which cannot be a profile's file name; left as it was");
                    Restore(current);
                    return;
                }

                string listed = Listed(wanted);
                if (listed != null)
                {
                    if (!SelectFrom(listed, "named in " + SettingsXml.FileName))
                        Restore(current);
                    return;
                }

                string error;
                if (!AddAs(wanted, "named in " + SettingsXml.FileName + ", which had no file of that name", out error))
                {
                    Log.Warn("profile: <Profile> in " + SettingsXml.FileName + " names '" + wanted +
                             "', which has no file, and none could be made (" + error + "); left as it was");
                    Restore(current);
                }
            }
            catch (Exception e)
            {
                Log.Error("profile: taking <Profile> from " + SettingsXml.FileName + " failed", e);
                Restore(current);
            }
        }

        // ---- inside --------------------------------------------------------------------------

        private static bool SelectFrom(string name, string how)
        {
            if (Settings.CurrentProfile == null || !ProfileName.IsListable(name))
                return false;

            string path = PathOf(name);
            string text;
            try
            {
                text = File.ReadAllText(path);
            }
            catch (Exception e)
            {
                Log.Warn("profile: '" + name + "' cannot be opened (" + path + ": " + e.Message + "); nothing was changed");
                return false;
            }

            var changed = new List<Row>();
            string error;
            SettingsXml.ReadResult result = SettingsXml.ReadProfile(text, out error, changed);
            if (result == null)
            {
                Log.Warn("profile: '" + name + "' cannot be read (" + error + ", in " + path +
                         "); nothing was changed, and the file is left as it is");
                return false;
            }

            string previous = Selected;
            Settings.CurrentProfile.value = name;
            _builtIn = null;
            _file = new WatchedFile(path);
            _file.Remember(text);
            _state = Status.Selected;
            _problem = null;
            _neverRead = false;

            Log.Msg("profile: picked '" + name + "' (" + how +
                    (previous.Length > 0 && previous != name ? "; was '" + previous + "'" : "") + ") -- " +
                    (changed.Count == 0 ? "no value changed" : changed.Count + " changed: " + result.Changes()) +
                    result.Describe());
            result.LogProblems("profile");

            SettingsXml.RunAfterChange(changed, "the profile");
            _kept = SettingsXml.ProfileValues();

            // Records the pick. The profile's own file is left as it is: picking never writes it.
            SettingsXml.SaveNow();
            SettingsCatalog.RefreshAllUIs();
            return true;
        }

        private static bool AddAs(string typed, string how, out string error)
        {
            error = null;
            // Read-only: off after a game update (GameUpdate), no profile is made.
            if (Settings.CurrentProfile == null || SettingsXml.ReadOnly)
            {
                error = Localization.Get("Profiles.Failed");
                return false;
            }

            string why = ProfileName.Why(typed);
            if (why != null)
            {
                error = Localization.Get(why);
                return false;
            }

            string name = ProfileName.Clean(typed);
            if (Listed(name) != null)
            {
                error = Localization.Get("Profiles.Invalid.Exists");
                return false;
            }

            string path = PathOf(name);
            string text;
            try
            {
                if (!Directory.Exists(Folder))
                {
                    Directory.CreateDirectory(Folder);
                    Log.Msg("profiles: made the folder " + Folder);
                }

                // Made by someone else since the list was read: never write over a profile.
                if (File.Exists(path))
                {
                    error = Localization.Get("Profiles.Invalid.Exists");
                    return false;
                }

                text = SettingsXml.ComposeProfile();
                SettingsXml.WriteReplacing(path, text);
            }
            catch (Exception e)
            {
                error = Localization.Get("Profiles.Failed");
                Log.Warn("profile: could not make '" + name + "' (" + path + "): " + e.Message);
                return false;
            }

            string previous = Selected;
            Settings.CurrentProfile.value = name;
            _builtIn = null;
            _file = new WatchedFile(path);
            _file.Remember(text);
            _state = Status.Selected;
            _problem = null;
            _neverRead = false;
            _kept = SettingsXml.ProfileValues();

            Log.Msg("profile: added '" + name + "' (" + how + "; " + SettingsXml.ProfiledCount + " values, the sky as it is) -> " +
                    path + (previous.Length > 0 && previous != name ? "; '" + previous + "' is no longer picked" : "") +
                    "; it is now the picked profile");

            SettingsXml.SaveNow();
            return true;
        }

        /// <summary>
        /// The file changed on disk and it was not us: taken as if it were picked again (a value it
        /// lacks goes back to its default). A file that could not even be opened at startup is only
        /// read, as startup would have.
        /// </summary>
        private static void Reload()
        {
            string text;
            try
            {
                text = File.ReadAllText(_file.Path);
            }
            catch (Exception)
            {
                return; // an editor is still writing it or holds it; look again in a second
            }

            string name = Selected;

            if (_neverRead)
            {
                if (TakeKept(text))
                {
                    List<string> changes = ChangesSinceKept();
                    Log.Msg("profile: '" + name + "' can be opened now -- " +
                            (changes.Count == 0 ? "the sky is the one it holds"
                             : "the sky has " + changes.Count + " change(s) not saved in it: " + Joined(changes)));
                }
                else
                {
                    Log.Warn("profile: '" + name + "' can be opened now, but cannot be read (" + _problem + "); it is left alone until it can be read");
                }

                SettingsCatalog.RefreshAllUIs();
                return;
            }

            // Saved again unchanged, or only its date moved: nothing to take.
            bool same = text == _file.DiskText;
            _file.Remember(text);
            if (same)
                return;

            var changed = new List<Row>();
            string error;
            SettingsXml.ReadResult result = SettingsXml.ReadProfile(text, out error, changed);
            if (result == null)
            {
                MarkUnreadable(error);
                Log.Warn("profile: '" + name + "' was edited and cannot be read (" + error + "). Nothing was taken from it, " +
                         "and it will not be saved over until it can be read again, or until you press Save.");
                SettingsCatalog.RefreshAllUIs();
                return;
            }

            bool wasUnreadable = _state == Status.Unreadable;
            _file.Broken = false;
            _state = Status.Selected;
            _problem = null;

            Log.Msg("profile: '" + name + "' was edited" + (wasUnreadable ? " and can be read again" : "") + ", and is put in as if picked -- " +
                    (changed.Count == 0 ? "no value changed" : changed.Count + " changed: " + result.Changes()) +
                    result.Describe());
            result.LogProblems("profile");

            SettingsXml.RunAfterChange(changed, "the profile's file");
            _kept = SettingsXml.ProfileValues();

            // The settings file follows at once; the profile's file stays as the player wrote it.
            SettingsXml.SaveNow();
            SettingsCatalog.RefreshAllUIs();
        }

        /// <summary>
        /// Reads a profile's text into <see cref="_kept"/> without putting it in (startup, and a file
        /// that could not be opened then). False when it cannot be read: then it is left alone.
        /// </summary>
        private static bool TakeKept(string text)
        {
            string error;
            Dictionary<string, string> kept = SettingsXml.ProfileValuesOf(text, out error);
            _neverRead = false;

            if (kept == null)
            {
                MarkUnreadable(error);
                return false;
            }

            _file.Remember(text);
            _file.Broken = false;
            _state = Status.Selected;
            _problem = null;
            _kept = kept;
            return true;
        }

        /// <summary>The picked profile's file is gone from disk: let it go, never write it back.</summary>
        private static void Deleted()
        {
            string name = Selected;
            LetGo();
            _kept = null;
            string now = TakeMatchingBuiltIn();
            Log.Msg("profile: '" + name + "' was deleted on disk; " +
                    (now != null ? "the sky is " + now + ", which is now the pick" : "no profile picked, the sky stays as it is"));

            SettingsXml.SaveNow();
            SettingsCatalog.RefreshAllUIs();
        }

        /// <summary>
        /// Kept picked, but not read and never written until it reads again (or Save). Its write
        /// time and length are remembered with no text, so the next look reads it only once it
        /// changes. What it held is not known any more: the sky counts as kept nowhere.
        /// </summary>
        private static void MarkUnreadable(string error)
        {
            _file.Remember(null);
            _file.Broken = true;
            _state = Status.Unreadable;
            _problem = error;
            _kept = null;
        }

        /// <summary>No profile picked. What the sky was kept as stays known (<see cref="_kept"/>).</summary>
        private static void LetGo()
        {
            if (Settings.CurrentProfile != null)
                Settings.CurrentProfile.value = string.Empty;

            _file = null;
            _builtIn = null;
            _state = Status.None;
            _problem = null;
            _neverRead = false;
        }

        /// <summary>What differs from the kept sky, for the log: "Coverage 97 -> 70".</summary>
        private static List<string> ChangesSinceKept()
        {
            var changes = new List<string>();
            if (_kept == null)
                return changes;

            foreach (KeyValuePair<string, string> pair in SettingsXml.ProfileValues())
            {
                string kept;
                if (!_kept.TryGetValue(pair.Key, out kept))
                    changes.Add(pair.Key + " " + pair.Value);
                else if (kept != pair.Value)
                    changes.Add(pair.Key + " " + kept + " -> " + pair.Value);
            }

            return changes;
        }

        private static string Joined(List<string> items)
        {
            const int Shown = 12;
            if (items.Count <= Shown)
                return string.Join(", ", items.ToArray());

            return string.Join(", ", items.GetRange(0, Shown).ToArray()) + " and " + (items.Count - Shown) + " more";
        }

        /// <summary>Puts &lt;Profile&gt; back to what the watcher follows, after a hand edit that could not be taken.</summary>
        private static void Restore(string current)
        {
            try
            {
                if (Settings.CurrentProfile != null)
                    Settings.CurrentProfile.value = current;

                SettingsXml.SaveNow();
            }
            catch (Exception e)
            {
                Log.Error("profile: could not put <Profile> back to '" + current + "'", e);
            }
        }
    }
}
