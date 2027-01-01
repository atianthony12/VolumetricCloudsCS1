using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using ColossalFramework;
using ColossalFramework.IO;
using UnityEngine;
using VolumetricClouds.UI;

namespace VolumetricClouds
{
    /// <summary>
    /// VolumetricClouds.xml, next to the log: every setting, in a file a player can open and
    /// edit -- with the game running, too.
    /// </summary>
    /// <remarks>
    /// Until 2026-09-21 the settings lived in VolumetricClouds.cgs, the game's binary format
    /// (reading it took tools/read-settings.ps1). The first run without an XML file imports
    /// whatever that file holds, once; see <see cref="ImportFromCgs"/>.
    ///
    /// The catalog is the list: one element per row that holds a value, in catalog order,
    /// under a heading for the tab it is on. Numbers are written the way the slider shows
    /// them, so a percentage is 47, not 0.47 -- the number someone reads off the screen is
    /// the number they look for in the file.
    ///
    /// When it is read:
    /// - at startup;
    /// - within a second of it changing on disk (<see cref="Tick"/>), applied exactly as if
    ///   each changed row had been moved in the UI (AfterChange runs, both UIs refresh).
    /// When it is written:
    /// - a switch, a key, a reset or "Follow the game": at once (<see cref="SaveNow"/>). A
    ///   switch is a decision; "I ticked it and it was off next time" must never happen;
    /// - a slider: a second after the last change, so a drag is one write, not sixty;
    /// - on quitting, and when the mod is disabled.
    /// It is written to a temporary file that then replaces it, so a crash never leaves half
    /// a file, and not at all when the text would be the same.
    ///
    /// A value that is out of range is pulled into it, one that cannot be read is ignored,
    /// an unknown name is ignored, a missing one keeps its current value -- each said once
    /// in the log. A file that cannot be read AT ALL is never saved over: it may hold an
    /// afternoon of tuning with one bracket missing, and writing the defaults over it would
    /// also switch off the fog, which only the player's own click may do (invariant 12).
    ///
    /// PROFILES (1.3.0): a profile's file is written only by the panel's "+" and "Save", from the
    /// same walk of the catalog, with only the rows a profile carries (<see cref="Profiles"/>).
    /// This file stays the whole truth of the sky, unsaved changes included: it gains one
    /// element, &lt;Profile&gt;, the pick.
    /// </remarks>
    public static class SettingsXml
    {
        public const string FileName = "VolumetricClouds.xml";

        /// <summary>The retired binary settings file: the game's SettingsFile name, no extension.</summary>
        private const string CgsName = "VolumetricClouds";

        /// <summary>
        /// Set in the .cgs by the import, so that deleting the XML file resets to the defaults
        /// instead of bringing the old values back. Older builds ignore an unknown key.
        /// </summary>
        private const string ImportedMarker = "MovedToVolumetricCloudsXml";

        private const float SaveDelay = 1f;
        private const float FileCheckInterval = 1f;

        private static string _path;

        // Set from the setters, which only ever run on the main thread; volatile anyway, since
        // nothing here is worth a torn read.
        private static volatile bool _dirty;
        private static volatile int _changeStamp;
        private static int _seenStamp;
        private static float _quietSince;
        private static float _nextFileCheck;

        /// <summary>True while values are being taken FROM a file: those are not changes to save.</summary>
        private static bool _loading;

        /// <summary>This file on disk: its text, and whether it can be read (nothing is written until it can).</summary>
        private static WatchedFile _live;
        private static bool _warnedBrokenSave;

        /// <summary>
        /// Startup has reconciled the disk file with the live settings. Until the deferred
        /// save succeeds, a replacement file may still hold the pre-migration profile name.
        /// Read that name as a pick, never as a request to apply a profile over the file.
        /// </summary>
        private static bool _startupComplete;

        private static int _savedKey;
        private static bool _replaceFailed;
        private static string _lastSaveError;
        private static GameObject _saver;
        private static SavedBool _pendingImport;

        public static string Path
        {
            get
            {
                if (_path == null)
                    _path = System.IO.Path.Combine(DataLocation.localApplicationData, FileName);

                return _path;
            }
        }

        private static string TempPath
        {
            get { return TempOf(Path); }
        }

        private static string TempOf(string path)
        {
            return path + ".tmp";
        }

        private static WatchedFile Live
        {
            get
            {
                if (_live == null)
                    _live = new WatchedFile(Path);

                return _live;
            }
        }

        /// <summary>A value changed. Saved a second after the last one; see <see cref="Tick"/>.</summary>
        public static void MarkDirty()
        {
            if (_loading)
                return;
            if (Bench.BenchCuts.HoldsSettings) return; // BENCH

            _dirty = true;
            _changeStamp++;
        }

        // ---- startup --------------------------------------------------------------------------

        /// <summary>Called once, at the end of Settings.Init, with every setting constructed.</summary>
        public static void Load()
        {
            WarnAboutRowlessSettings();

            try
            {
                if (File.Exists(Path))
                {
                    LoadAtStartup(Path, "loaded");
                }
                else if (File.Exists(TempPath))
                {
                    // Only possible if the game died between writing the new file and moving it
                    // into place -- and then the temporary file IS the latest save.
                    Log.Warn("settings: " + FileName + " is missing but an unfinished save of it is there; using that");
                    LoadAtStartup(TempPath, "recovered");
                }
                else if (!ImportFromCgs())
                {
                    SettingsCatalog.FirstRun();
                    NewDefaultsNotice.AtStartup(false);   // the welcome (1.6.1)
                    SaveNow();
                    Log.Msg("settings: no settings file yet; starting with every default");
                }
            }
            catch (Exception e)
            {
                Log.Error("settings: could not load " + Path + "; running on the defaults", e);
            }

            // The picked profile's file, READ (never applied): does the sky still match it?
            Profiles.Startup();

            // The first start after the defaults moved (1.7.0): a sky still on the ones before gets today's.
            if (NewDefaultsNotice.DefaultsMoved)
                Profiles.MoveToTodaysDefaults();

            _savedKey = CurrentKey();
        }

        private static void LoadAtStartup(string file, string verb)
        {
            string text = File.ReadAllText(file);
            if (file == Path)
                Live.Remember(text);

            string error;
            ReadResult result = Read(text, out error, null, false, true, null);
            if (result == null)
            {
                Live.Broken = true;
                Log.Warn("settings: " + file + " cannot be read (" + error + "). Running on the defaults, " +
                         "and NOT saving over it: fix it or delete it, and it is read again within a second.");
                return;
            }

            Log.Msg("settings: " + verb + " " + result.Applied + " values from " + file + result.Describe());
            result.LogProblems("settings");

            // An existing player: stamped now, or the welcome not answered yet (UI.NewDefaultsNotice).
            NewDefaultsNotice.AtStartup(true);

            // A file from before the presets set the clouds' drawing size (1.6.1): the preset's size, or Custom
            // where the size was chosen by hand. The save below writes it.
            SettingsCatalog.ReconcilePreset();

            // Lists every setting, with its comment: a file from an older version gains the new
            // ones, and a clamped value is written as it now is. Skipped when nothing differs.
            SaveNow();
        }

        // ---- the running game -----------------------------------------------------------------

        /// <summary>Every frame, from <see cref="SettingsSaver"/>, at the main menu and in a city.</summary>
        public static void Tick()
        {
            if (ReadOnly || !Settings.IsInitialised)
                return;

            float now = Time.realtimeSinceStartup;

            // The files first, then the pending save: a hand edit is read before anything is
            // written (and the saves themselves never write over one they have not read).
            if (now >= _nextFileCheck)
            {
                _nextFileCheck = now + FileCheckInterval;

                // Unified UI holds our key too; anything that sets it bypasses every UI path.
                if (CurrentKey() != _savedKey)
                    MarkDirty();

                CheckFile();
                Profiles.Check();
            }

            if (_dirty)
            {
                int stamp = _changeStamp;
                if (stamp != _seenStamp)
                {
                    _seenStamp = stamp;
                    _quietSince = now;
                }
                else if (now - _quietSince >= SaveDelay)
                {
                    SaveNow();
                }
            }
        }

        /// <summary>Writes a pending change now: quitting, the mod being disabled.</summary>
        public static void Flush()
        {
            Bench.BenchRun.Stop("the game or the mod is closing", true); // BENCH: the player's values back first

            if (_dirty)
                SaveNow();
        }

        /// <summary>From Mod.OnDisabled or GameUpdate.SwitchOff.</summary>
        public static void Shutdown()
        {
            Flush();

            if (_saver != null)
                UnityEngine.Object.Destroy(_saver);

            _saver = null;
        }

        /// <summary>After Harmony succeeds, including on re-enable. Save the final startup values once.</summary>
        public static void StartSaver()
        {
            if (_saver != null || ReadOnly)
                return;

            Flush();
            _saver = new GameObject("VolumetricCloudsSettings");
            UnityEngine.Object.DontDestroyOnLoad(_saver);
            _saver.AddComponent<SettingsSaver>();
        }

        private static void CheckFile()
        {
            FileInfo info;
            try
            {
                info = new FileInfo(Path);
                if (!info.Exists)
                {
                    if (Live.DiskText != null || Live.Broken)
                    {
                        Log.Msg("settings: " + FileName + " was deleted while the game runs; writing it again from " +
                                "the settings in use (delete it with the game closed to go back to the defaults)");
                    }

                    Live.DiskText = null;
                    Live.Broken = false;
                    SaveNow();
                    return;
                }

                if (!Live.Moved(info))
                    return;
            }
            catch (Exception e)
            {
                Log.Detail("settings: could not look at " + Path + ": " + e.Message);
                return;
            }

            Reload();
        }

        /// <summary>The file changed on disk and it was not us: take what it says.</summary>
        private static void Reload()
        {
            string text;
            try
            {
                text = File.ReadAllText(Path);
            }
            catch (Exception)
            {
                return; // an editor is still writing it or holds it; look again in a second
            }

            // Saved again unchanged, or only its date moved: nothing to take.
            bool same = text == Live.DiskText;
            Live.Remember(text);
            if (same)
                return;

            string error;
            var changed = new List<Row>();
            bool firstRead = !_startupComplete;
            ReadResult result = Read(text, out error, null, false, firstRead, changed);
            if (result == null)
            {
                Live.Broken = true;
                Live.DiskText = null;
                Log.Warn("settings: " + FileName + " was edited and cannot be read (" + error + "). Nothing was " +
                         "taken from it, and it will not be saved over until it can be read again.");
                return;
            }

            bool wasBroken = Live.Broken;
            _startupComplete = true;
            Live.Broken = false;
            _warnedBrokenSave = false;

            Log.Msg("settings: " + FileName + " was edited" + (wasBroken ? " and can be read again" : "") +
                    (firstRead ? " (its <Profile> is only read, as at startup)" : "") + " -- " +
                    (changed.Count == 0 ? "no value changed" : changed.Count + " changed: " + result.Changes()) +
                    result.Describe());
            result.LogProblems("settings");

            // Recovery after a failed read, or an edit while waiting for Harmony. Applying the
            // old profile name as a new selection would discard the player's edits.
            if (firstRead)
            {
                changed.RemoveAll(IsProfileRow);
                NewDefaultsNotice.AtStartup(true);
                SettingsCatalog.ReconcilePreset();
            }

            // As if each row had been moved in the UI, in catalog order -- which puts the quality
            // preset before the three rows it writes, and the picked profile (the last row) after
            // every value it might then replace.
            RunAfterChange(changed, "the file");

            if (firstRead)
            {
                Profiles.Reread();
                if (NewDefaultsNotice.DefaultsMoved)
                    Profiles.MoveToTodaysDefaults();
            }

            _savedKey = CurrentKey();
            SettingsCatalog.RefreshAllUIs();
        }

        private static bool IsProfileRow(Row row)
        {
            return row.Text != null && row.Text == Settings.CurrentProfile;
        }

        /// <summary>
        /// Each changed row's live-apply hook, as if it had been moved in the UI, in catalog order.
        /// One that throws is logged and the rest still run.
        /// </summary>
        internal static void RunAfterChange(List<Row> changed, string source)
        {
            foreach (Row row in changed)
            {
                if (row.AfterChange == null)
                    continue;

                try
                {
                    row.AfterChange();
                }
                catch (Exception e)
                {
                    Log.Error("settings: applying '" + row.Name + "' from " + source + " failed", e);
                }
            }
        }

        // ---- saving ---------------------------------------------------------------------------

        /// <summary>
        /// Loading settings can precede even OnEnabled (the options page). Keep startup migration
        /// in memory until every patch succeeds. A failed or disabled mod never writes either file.
        /// </summary>
        public static bool ReadOnly
        {
            get { return GameUpdate.Off || !Patcher.IsPatched || Bench.BenchCuts.HoldsSettings; } // BENCH
        }

        /// <summary>
        /// Writes the file now, if what it would hold differs from what is there. Never a
        /// profile's file: those are written by "+" and "Save" alone (<see cref="Profiles"/>).
        /// </summary>
        public static void SaveNow()
        {
            if (ReadOnly)
            {
                _dirty = true;
                return;
            }

            _dirty = false;
            _seenStamp = _changeStamp;

            if (Settings.IsInitialised)
                SaveLive();
        }

        private static void SaveLive()
        {
            if (Live.Broken)
            {
                if (!_warnedBrokenSave)
                {
                    _warnedBrokenSave = true;
                    Log.Warn("settings: NOT saved -- " + FileName + " cannot be read, and saving would throw away " +
                             "whatever is in it. Fix it or delete it; the mod reads it again within a second.");
                }

                return;
            }

            try
            {
                // Edited on disk since we last read or wrote it: that edit is read first
                // (CheckFile, within a second) and this save comes after it -- never write over
                // an edit unread. (A save and a hand edit inside the same second used to lose the
                // edit; now the edit wins what it holds, and the rest is saved a second later.)
                if (File.Exists(Path) && (Live.DiskText == null || Live.Moved(new FileInfo(Path))))
                {
                    // A new file may have appeared while Harmony was pending.
                    _pendingImport = null;
                    MarkDirty();
                    return;
                }

                string text = Compose(null, Localization.Get("File.Header"));
                _savedKey = CurrentKey();

                if (text == Live.DiskText && File.Exists(Path))
                {
                    _startupComplete = true;
                    return;
                }

                WriteReplacing(Path, text);
                Live.Remember(text);
                _startupComplete = true;
                _lastSaveError = null;

                if (_pendingImport != null)
                {
                    // Never mark the old file imported before its replacement is on disk.
                    _pendingImport.value = true;
                    _pendingImport = null;
                    GameSettings.SaveAll();
                    Log.Msg("settings: marked " + CgsName + ".cgs as imported");
                }

                if (Log.Detailed)
                    Log.Detail("settings: saved " + Path);
            }
            catch (Exception e)
            {
                // Once per distinct failure: this runs every second while the file is missing.
                if (e.Message != _lastSaveError)
                {
                    _lastSaveError = e.Message;
                    Log.Warn("settings: could not save " + Path + ": " + e.Message);
                }
            }
        }

        /// <summary>
        /// Writes a temporary file, then moves it into place: a crash never leaves half a file.
        /// UTF-8 without a byte-order mark. Throws what the file system throws.
        /// </summary>
        internal static void WriteReplacing(string path, string text)
        {
            if (ReadOnly)
                throw new IOException("not written: " + Mod.DisplayName + " has switched itself off");

            string temp = TempOf(path);
            File.WriteAllText(temp, text, new UTF8Encoding(false));

            if (!File.Exists(path))
            {
                File.Move(temp, path);
                return;
            }

            if (!_replaceFailed)
            {
                try
                {
                    File.Replace(temp, path, null);
                    return;
                }
                catch (Exception e)
                {
                    _replaceFailed = true;
                    Log.Msg("settings: File.Replace failed (" + e.Message + "); copying over the file from now on");
                }
            }

            File.Copy(temp, path, true);
            File.Delete(temp);
        }

        /// <summary>
        /// The file's text: one commented element per row that <paramref name="filter"/> takes
        /// (null: every row), in catalog order.
        /// </summary>
        internal static string ComposeForBench() { return Compose(null, "bench"); } // BENCH: the settings file's text now

        private static string Compose(Predicate<Row> filter, string header)
        {
            var entries = new List<SettingsXmlFormat.Entry>();
            var seen = new HashSet<object>();

            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting == null || !seen.Add(setting))
                    continue;

                if (filter != null && !filter(row))
                    continue;

                entries.Add(new SettingsXmlFormat.Entry
                {
                    Section = SectionOf(row),
                    Group = row.GroupTitle,
                    Name = row.Name,
                    Value = ValueText(row),
                    Comment = CommentFor(row),
                });
            }

            // The comments are in the player's language (Localization); the names are not.
            return SettingsXmlFormat.Write(entries, header);
        }

        // ---- profiles -------------------------------------------------------------------------

        /// <summary>A row a profile carries: one with a value, and Row.Profiled (invariant 11).</summary>
        internal static bool IsProfiled(Row row)
        {
            return row.Profiled && SettingOf(row) != null;
        }

        /// <summary>How many values a profile's file holds.</summary>
        internal static int ProfiledCount
        {
            get
            {
                int count = 0;
                var seen = new HashSet<object>();
                foreach (Row row in SettingsCatalog.Rows)
                {
                    object setting = SettingOf(row);
                    if (setting != null && seen.Add(setting) && row.Profiled)
                        count++;
                }

                return count;
            }
        }

        /// <summary>A profile's file as the sky is now: the rows a profile carries, commented like this file.</summary>
        internal static string ComposeProfile()
        {
            return Compose(IsProfiled, Localization.Get("File.ProfileHeader"));
        }

        /// <summary>
        /// The sky as a profile holds it: each row a profile carries, by name, with its value as
        /// the file writes it. What "unsaved changes" compares (<see cref="Profiles"/>): values,
        /// never the text, whose comments follow the language and the version.
        /// </summary>
        internal static Dictionary<string, string> ProfileValues()
        {
            var values = new Dictionary<string, string>();
            var seen = new HashSet<object>();

            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting == null || !seen.Add(setting) || !row.Profiled)
                    continue;

                values[row.Name] = ValueText(row);
            }

            return values;
        }

        /// <summary>
        /// What picking a profile of this text would put in, as <see cref="ProfileValues"/> gives
        /// it, worked out without changing the sky: the values are taken the way a pick takes them,
        /// read back, and put back in the same call. Nothing sees them in between: the settings
        /// are read on the main thread, and the simulation thread reads snapshots made there
        /// (CloudRain). Null (and why) if the text is not a settings file.
        /// </summary>
        internal static Dictionary<string, string> ProfileValuesOf(string text, out string error)
        {
            var held = new List<KeyValuePair<Row, object>>();
            var seen = new HashSet<object>();
            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting != null && seen.Add(setting) && row.Profiled)
                    held.Add(new KeyValuePair<Row, object>(row, RawValue(row)));
            }

            try
            {
                if (Read(text, out error, IsProfiled, true, false, null) == null)
                    return null;

                return ProfileValues();
            }
            finally
            {
                // Read clears _loading when it is done: set again, so putting the values back
                // is no change to save.
                _loading = true;
                try
                {
                    foreach (KeyValuePair<Row, object> pair in held)
                        SetRawValue(pair.Key, pair.Value);
                }
                finally
                {
                    _loading = false;
                }
            }
        }

        /// <summary>
        /// Takes a profile's values: only the rows a profile carries, and a name that belongs to
        /// any other row is named in the log and left alone. A profile is a complete sky, so a
        /// value it lacks goes back to its default. Null (and why) if the text is not a settings
        /// file.
        /// </summary>
        internal static ReadResult ReadProfile(string text, out string error, List<Row> changedRows)
        {
            return Read(text, out error, IsProfiled, true, false, changedRows);
        }

        /// <summary>
        /// The built-in "(old defaults)" profile (1.6.1, Profiles.OldDefaults): Resources\OldDefaults.xml, every
        /// profiled row's default in the last build before the new mod defaults (docs' make-old-defaults.ps1), read
        /// as any profile is -- a row newer than it gets what an older profile means. Not an empty profile: that
        /// reads a clock's or cloud button's child as a file from before the child existed (Overcast = Clear
        /// sky), and three rows differed from the old defaults (overcast cloud density 150% for 80%). Should the
        /// resource be missing, an empty profile.
        /// </summary>
        internal static string OldDefaultsText
        {
            get
            {
                if (_oldDefaultsText == null)
                {
                    try
                    {
                        using (Stream stream = typeof(SettingsXml).Assembly.GetManifestResourceStream("VolumetricClouds.Resources.OldDefaults.xml"))
                        using (var reader = new StreamReader(stream, Encoding.UTF8))
                            _oldDefaultsText = reader.ReadToEnd();
                    }
                    catch (Exception e)
                    {
                        Log.Warn("profiles: the old defaults' file is not in the mod (" + e.Message + "); an empty profile stands in");
                        _oldDefaultsText = "<?xml version=\"1.0\" encoding=\"utf-8\"?>\r\n<" + SettingsXmlFormat.RootName + " version=\"" +
                            SettingsXmlFormat.Version.ToString(CultureInfo.InvariantCulture) + "\">\r\n</" + SettingsXmlFormat.RootName + ">\r\n";
                    }
                }

                return _oldDefaultsText;
            }
        }

        private static string _oldDefaultsText;

        /// <summary>
        /// Puts in the look of a quality preset's defaults over rows that are all at their own default (1.7.0: a new install
        /// and "Reset all"): High's ARE the rows' defaults, so only the lighter ones change anything, and those under Light and
        /// Shade's sky. No pick, no save.
        /// </summary>
        internal static void TakeDefaultLook(int preset)
        {
            bool lighter = QualityChoice.LighterDefaults(preset, false), lightAndShade = Profiles.LightAndShadeNow;
            if (!lighter && !lightAndShade)
                return;

            string error;
            if (ReadProfile(Profiles.TextOf(lighter ? Profiles.OldDefaults : Profiles.NewDefaults, lightAndShade), out error, null) == null)
                Log.Warn("settings: the lighter defaults could not be put in (" + error + "); the sky is High's");
        }

        /// <summary>
        /// The mod's defaults as <see cref="ProfileValues"/> gives a sky (1.5.0, the built-in
        /// "(Mod defaults)" entry; since 1.6.1 "(new defaults)"): each row a profile carries at its default,
        /// worked out without changing the sky, as <see cref="ProfileValuesOf"/> does.
        /// </summary>
        internal static Dictionary<string, string> DefaultProfileValues()
        {
            var held = new List<KeyValuePair<Row, object>>();
            var seen = new HashSet<object>();
            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting != null && seen.Add(setting) && row.Profiled)
                    held.Add(new KeyValuePair<Row, object>(row, RawValue(row)));
            }

            _loading = true;
            try
            {
                foreach (KeyValuePair<Row, object> pair in held)
                    pair.Key.ResetToDefault();

                return ProfileValues();
            }
            finally
            {
                try
                {
                    foreach (KeyValuePair<Row, object> pair in held)
                        SetRawValue(pair.Key, pair.Value);
                }
                finally
                {
                    _loading = false;
                }
            }
        }

        /// <summary>
        /// Puts every row a profile carries back to its default (1.5.0, picking "(Mod defaults)"; "(new defaults)" since 1.6.1):
        /// what an empty profile would put in, but the default itself even for a row with a
        /// <see cref="Row.OlderFileInt"/>. The rows a profile does not carry -- the computer's,
        /// the Now tab -- are left alone (invariant 11). What changed, as "Name was -> now".
        /// </summary>
        internal static List<string> ResetProfiled(List<Row> changedRows)
        {
            var changes = new List<string>();
            var seen = new HashSet<object>();
            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting == null || !seen.Add(setting) || !row.Profiled)
                    continue;

                string was = ValueText(row);
                row.ResetToDefault();
                string now = ValueText(row);
                if (now != was)
                {
                    changes.Add(row.Name + " " + was + " -> " + now);
                    changedRows.Add(row);
                }
            }

            return changes;
        }

        // ---- applying values ------------------------------------------------------------------

        /// <summary>What one read of a file did, for the log.</summary>
        internal sealed class ReadResult
        {
            public int Applied;
            public readonly List<string> Missing = new List<string>();
            public readonly List<string> Defaulted = new List<string>();
            public readonly List<string> OlderFile = new List<string>();
            public readonly List<string> Unknown = new List<string>();
            public readonly List<string> NotProfiled = new List<string>();
            public readonly List<string> Retired = new List<string>();
            public readonly List<string> Problems = new List<string>();
            public readonly List<string> ChangeList = new List<string>();
            public List<string> Duplicates = new List<string>();
            public int Version;

            public string Describe()
            {
                string text = "";
                if (Missing.Count > 0)
                    text += "; " + Missing.Count + " not in it, left as they were: " + List(Missing);
                if (Defaulted.Count > 0)
                    text += "; " + Defaulted.Count + " not in it, set to their defaults: " + List(Defaulted);
                if (OlderFile.Count > 0)
                    text += "; written before these existed, so set to what an older file means: " + List(OlderFile);
                if (Unknown.Count > 0)
                    text += "; ignored names the mod does not know: " + List(Unknown);
                if (NotProfiled.Count > 0)
                    text += "; ignored, not part of a profile: " + List(NotProfiled);
                if (Retired.Count > 0)
                    text += "; retired, read only for what an older file meant: " + List(Retired);
                if (Duplicates.Count > 0)
                    text += "; written twice, the last one taken: " + List(Duplicates);
                if (Version > SettingsXmlFormat.Version)
                    text += "; the file is from a NEWER version of the mod (format " + Version + ")";

                return text;
            }

            public string Changes()
            {
                return List(ChangeList);
            }

            /// <summary>One warning for every value not taken as written. <paramref name="prefix"/> starts the line ("settings", "profile").</summary>
            public void LogProblems(string prefix)
            {
                if (Problems.Count > 0)
                    Log.Warn(prefix + ": not taken as written -- " + string.Join("; ", Problems.ToArray()));
            }

            private static string List(List<string> items)
            {
                const int Shown = 12;
                if (items.Count <= Shown)
                    return string.Join(", ", items.ToArray());

                return string.Join(", ", items.GetRange(0, Shown).ToArray()) + " and " + (items.Count - Shown) + " more";
            }
        }

        /// <summary>
        /// Takes every value the text holds for the rows <paramref name="filter"/> takes (null:
        /// every row). Null (and why) if it is not a settings file.
        /// <paramref name="startup"/>: the settings file as the game starts, where a row with an
        /// <see cref="Row.OlderFileInt"/> that the file lacks was added after it was written.
        /// <paramref name="missingMeansDefault"/>: a row the text lacks goes back to its default
        /// (or to what an older file means, where the row says) instead of staying as it is.
        /// </summary>
        private static ReadResult Read(string text, out string error, Predicate<Row> filter, bool missingMeansDefault,
            bool startup, List<Row> changedRows)
        {
            error = null;
            var result = new ReadResult();

            Dictionary<string, string> values;
            try
            {
                values = SettingsXmlFormat.Parse(text, out result.Version, result.Duplicates);
            }
            catch (FormatException e)
            {
                error = e.Message;
                return null;
            }

            var seen = new HashSet<object>();
            var heldBack = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Every element as written, for the rows whose missing value is worked out from the rest
            // of the file (Row.OlderFile); `values` loses each one as its row takes it.
            var written = new Dictionary<string, string>(values, StringComparer.OrdinalIgnoreCase);
            _loading = true;
            try
            {
                foreach (Row row in SettingsCatalog.Rows)
                {
                    object setting = SettingOf(row);
                    if (setting == null || !seen.Add(setting))
                        continue;

                    if (filter != null && !filter(row))
                    {
                        heldBack.Add(row.Name);
                        continue;
                    }

                    string value;
                    bool found = values.TryGetValue(row.Name, out value);
                    if (!found && (startup || missingMeansDefault) && row.OlderFile != null)
                    {
                        // Written before the row existed (1.5.0, a clock's Sunset and Night, a cloud
                        // button's Overcast values): what the file meant, from the file itself -- its Day
                        // value, an older night, its Clear sky value. Those rows come first in the
                        // catalog, so they have just been read.
                        string was = ValueText(row);
                        string derived = row.OlderFile(written);
                        if (derived == null && (row.OvercastOf ?? row.TimeOf) != null)
                            derived = ValueText(row.OvercastOf ?? row.TimeOf);

                        if (derived != null)
                        {
                            string derivedProblem = ApplyText(row, derived);
                            if (derivedProblem != null)
                                result.Problems.Add(row.Name + " '" + derived + "' " + derivedProblem);

                            string now = ValueText(row);
                            result.OlderFile.Add(row.Name + " " + now);
                            if (now != was)
                            {
                                result.ChangeList.Add(row.Name + " " + was + " -> " + now);
                                if (changedRows != null)
                                    changedRows.Add(row);
                            }
                            continue;
                        }
                    }

                    if (!found)
                    {
                        // A row whose default is not what an existing player had: a file
                        // without it is older than the row and means that value, not the
                        // default. (A hand edit that deletes the element later is read as
                        // "unchanged", like any other.)
                        if (startup && row.OlderFileInt.HasValue && row.Int != null)
                        {
                            row.Int.value = row.OlderFileInt.Value;
                            result.OlderFile.Add(row.Name + " " + ValueText(row));
                        }
                        else if (missingMeansDefault)
                        {
                            string was = ValueText(row);
                            if (row.OlderFileInt.HasValue && row.Int != null)
                                row.Int.value = row.OlderFileInt.Value;
                            else
                                row.ResetToDefault();

                            result.Defaulted.Add(row.Name);
                            string now = ValueText(row);
                            if (now != was)
                            {
                                result.ChangeList.Add(row.Name + " " + was + " -> " + now);
                                if (changedRows != null)
                                    changedRows.Add(row);
                            }
                        }
                        else
                        {
                            result.Missing.Add(row.Name);
                        }
                        continue;
                    }

                    values.Remove(row.Name);
                    result.Applied++;

                    string before = ValueText(row);
                    string problem = ApplyText(row, value);
                    if (problem != null)
                        result.Problems.Add(row.Name + " '" + value + "' " + problem);

                    string after = ValueText(row);
                    if (after != before)
                    {
                        result.ChangeList.Add(row.Name + " " + before + " -> " + after);
                        if (changedRows != null)
                            changedRows.Add(row);
                    }
                }
            }
            finally
            {
                _loading = false;
            }

            foreach (string name in values.Keys)
            {
                if (Retired.Contains(name))
                    result.Retired.Add(name);
                else if (heldBack.Contains(name))
                    result.NotProfiled.Add(name);
                else
                    result.Unknown.Add(name);
            }

            return result;
        }

        /// <summary>
        /// Names no row has any more, read only for what an older file meant by them (Row.OlderFile),
        /// and never used again for anything. 1.5.0: the 1.3.0 night switches and their values, now the
        /// Night values of the rows with a clock -- "Brightness differs at night" and its three,
        /// "Different colors at night" and its two; and the four brightness rows that became Cloud
        /// brightness (CloudLight) -- "Brightness follows the cloud intensity", its clear sky and full
        /// overcast, the fixed brightness, each with its Sunset and Night. A file of 1.4.0 or before has
        /// the first seven, one of the clock's days the rest; the first save leaves them out.
        /// 1.5.2: "ShowInUnifiedUI", the switch IconPlace replaced. 2026-11-06: "CloudsToHorizon", the far
        /// deck, taken out (Curved clouds at high overcast does its work; nothing to carry over).
        /// 2026-11-07: "CloudTemporal", Smoother clouds' old name; now "SmootherClouds", on for everyone once
        /// (the author's call: it became the faster way to draw the clouds). Its old value is NOT carried over.
        /// 2026-11-11: "LightThroughClouds" and its five (Sunset, Night, Overcast, SunsetOvercast, NightOvercast),
        /// a trial row never released (only dev builds wrote them), now the top half of "LightInsideClouds".
        /// 2026-11-18: "CloudLightDifference", Brightness difference between clouds at its first default (100%, soft
        /// clouds half as bright as heaps), never released; now "CloudLightGap", default 0% (even). Not carried over.
        /// 2026-11-19: "SmootherCloudsSharp", the test row for Smoother clouds' blend against smearing (2026-11-15,
        /// never released): the author kept that blend, for everyone, and the row went. Not carried over.
        /// 2026-11-19: "ShowAdvancedInPanel", "Show advanced options in the in-game panel" (1.0 to 1.5.3): the
        /// panel has every tab for everyone now (the author's call). Not carried over.
        /// 2026-11-25: "SkyCirrus", "SkySheepClouds", "SkyFarClouds", "SkyCloudLayers", the Distant clouds rows
        /// (1.5.0 to 1.6.1), whose amount walked through a kind's pictures; now "Distant*" (one picture, faded).
        /// CARRIED OVER: the same mean cloud (SettingsCatalog.OlderDistant, Sky.SkyLayerMix.ConvertOld).
        /// 2026-12-13: "CloudsFormAndFade", the Now tab's Clouds form and fade (0-200%, never released): the clouds form
        /// and fade at 100% for everyone now, wherever the extras draw (the author's call: "this is just how clouds are in
        /// real life"). Not carried over.
        /// 2026-12-22: "ClassicShape", Natural Classic clouds (1.6.0 to 1.6.1): the Classic layer has that shape at 100% for
        /// everyone now, wherever the extras draw (the author's call; Sky.CloudStyle.ClassicShapeDrawn). Not carried over.
        /// 2026-12-22: "WaterspoutChance" (1.5.0 to 1.6.1): the waterspouts went, with their row. Not carried over.
        /// </summary>
        internal static readonly HashSet<string> Retired = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "ClassicShape",
            "WaterspoutChance",
            "ShowInUnifiedUI",
            "CloudsFormAndFade",
            "CloudsToHorizon",
            "CloudTemporal",
            "CloudLightDifference",
            "SmootherCloudsSharp",
            "ShowAdvancedInPanel",
            "SkyCirrus", "SkySheepClouds", "SkyFarClouds", "SkyCloudLayers",
            "LightThroughClouds", "LightThroughCloudsSunset", "LightThroughCloudsNight",
            "LightThroughCloudsOvercast", "LightThroughCloudsSunsetOvercast", "LightThroughCloudsNightOvercast",
            "CloudNightBrightness", "CloudNightBrightnessClear", "CloudNightBrightnessOvercast", "CloudNightBrightnessFixed",
            "CloudNightColors", "CloudMoonlitColor", "CloudNightShadeColor",
            "CloudBrightnessAuto",
            "CloudBrightnessClear", "CloudBrightnessClearSunset", "CloudBrightnessClearNight",
            "CloudBrightnessOvercast", "CloudBrightnessOvercastSunset", "CloudBrightnessOvercastNight",
            "CloudBrightness", "CloudBrightnessSunset", "CloudBrightnessNight",
        };

        /// <summary>Stores one value written as text. Returns what went wrong, or null.</summary>
        private static string ApplyText(Row row, string text)
        {
            if (row.Float != null)
            {
                double number;
                if (!SettingsXmlFormat.TryParseNumber(text, out number))
                    return "ignored: not a number (decimals take a dot: 0.5)";

                return ApplyDisplay(row, number);
            }

            if (row.Bool != null)
            {
                bool flag;
                if (!SettingsXmlFormat.TryParseBool(text, out flag))
                    return "ignored: not true or false";

                row.Bool.value = flag;
                return null;
            }

            if (row.Int != null)
                return ApplyInt(row, text);

            if (row.Key != null)
            {
                int encoded;
                if (!SettingsXmlFormat.TryParseKey(text, out encoded))
                    return "ignored: not a key (F4, Ctrl+Shift+C, None)";

                row.Key.value = encoded;
                return null;
            }

            if (row.Colour != null)
            {
                Color32 colour;
                if (!ColorText.TryParse(text, out colour))
                    return "ignored: not a colour (#RRGGBB, or r, g, b)";

                row.Colour.value = colour;
                return null;
            }

            // Stored as written (trimmed); what it may hold is its user's business -- a profile's
            // name is checked by Profiles when it is used.
            if (row.Text != null)
            {
                row.Text.value = text;
                return null;
            }

            return null;
        }

        /// <summary>A number in slider units, pulled into the slider's range.</summary>
        private static string ApplyDisplay(Row row, double display)
        {
            string problem = null;

            if (row.Max > row.Min && (display < row.Min || display > row.Max))
            {
                double clamped = Math.Max(row.Min, Math.Min(row.Max, display));
                problem = "pulled into its range " + SettingsXmlFormat.FormatNumber(row.Min) + " to " +
                          SettingsXmlFormat.FormatNumber(row.Max) + ": " + SettingsXmlFormat.FormatNumber(clamped);
                display = clamped;
            }

            row.Store((float)display);
            return problem;
        }

        private static string ApplyInt(Row row, string text)
        {
            string trimmed = text.Trim();

            if (row.ChoiceValues != null)
            {
                int number;
                bool isNumber = int.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out number);

                for (int i = 0; i < row.ChoiceValues.Length; i++)
                {
                    bool byName = row.Choices != null && i < row.Choices.Length &&
                                  string.Equals(row.Choices[i], trimmed, StringComparison.OrdinalIgnoreCase);

                    if (byName || (isNumber && row.ChoiceValues[i] == number))
                    {
                        row.Int.value = row.ChoiceValues[i];
                        return null;
                    }
                }

                // A pick an update removed: read as the one that took its place, not as a mistake in the file.
                if (isNumber && row.RetiredChoices != null)
                {
                    for (int i = 0; i + 1 < row.RetiredChoices.Length; i += 2)
                    {
                        if (row.RetiredChoices[i] == number)
                        {
                            row.Int.value = row.RetiredChoices[i + 1];
                            return null;
                        }
                    }
                }

                return "ignored: not one of " + ChoiceList(row);
            }

            double value;
            if (!SettingsXmlFormat.TryParseNumber(trimmed, out value))
                return "ignored: not a number";

            string problem = null;
            if (row.Max > row.Min && (value < row.Min || value > row.Max))
            {
                value = Math.Max(row.Min, Math.Min(row.Max, value));
                problem = "pulled into its range: " + SettingsXmlFormat.FormatNumber(value);
            }

            row.Int.value = (int)Math.Round(value);
            return problem;
        }

        // ---- the one-time import --------------------------------------------------------------

        /// <summary>
        /// The first run without an XML file takes every value the old .cgs holds, under each
        /// setting's <see cref="Setting.LegacyKey"/>, through the same range checks as the file.
        /// The .cgs is left where it is, so an older build still finds its values, and is only
        /// marked: deleting the XML file must mean the defaults, not the values of the day the
        /// mod moved house.
        /// </summary>
        private static bool ImportFromCgs()
        {
            string cgsPath = System.IO.Path.Combine(DataLocation.localApplicationData, CgsName + ".cgs");
            if (!File.Exists(cgsPath))
                return false;

            // Registering only reads it. The game's saver writes a settings file only when a
            // value in it is SET (SettingsFile.SetValue marks it dirty; SaveAll skips the rest).
            if (GameSettings.FindSettingsFileByName(CgsName) == null)
                GameSettings.AddSettingsFile(new SettingsFile { fileName = CgsName });

            var marker = new SavedBool(ImportedMarker, CgsName, false, false);
            if (marker.value)
            {
                // The new file was deleted since: a fresh start, as a new install.
                SettingsCatalog.FirstRun();
                NewDefaultsNotice.AtStartup(false);   // the welcome (1.6.1)
                SaveNow();
                Log.Msg("settings: " + CgsName + ".cgs was imported before; starting with every default");
                return true;
            }

            int imported = 0;
            var renamed = new List<string>();
            var problems = new List<string>();
            var seen = new HashSet<object>();

            _loading = true;
            try
            {
                foreach (Row row in SettingsCatalog.Rows)
                {
                    object setting = SettingOf(row);
                    if (setting == null || !seen.Add(setting))
                        continue;

                    string key = LegacyKeyOf(row);
                    string problem;
                    if (!ImportOne(row, key, out problem))
                    {
                        // Newer than the .cgs: what an older file means (Row.OlderFileInt; a clock's
                        // Sunset and Night, its Day value, imported just before them; an Overcast value,
                        // its Clear sky one).
                        string older = row.OlderFile != null && !row.OlderFileInt.HasValue
                            ? row.OlderFile(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase))
                            : null;
                        if (row.OlderFileInt.HasValue && row.Int != null)
                            row.Int.value = row.OlderFileInt.Value;
                        else if (older != null)
                            ApplyText(row, older);   // a row New Defaults moved: its value before (2026-11-18)
                        else if ((row.OvercastOf ?? row.TimeOf) != null)
                            ApplyText(row, ValueText(row.OvercastOf ?? row.TimeOf));
                        continue;
                    }

                    imported++;
                    if (key != row.Name)
                        renamed.Add(key + " -> " + row.Name);
                    if (problem != null)
                        problems.Add(row.Name + " " + problem);
                }
            }
            finally
            {
                _loading = false;
            }

            // An existing player (of 1.0): stamped now.
            NewDefaultsNotice.AtStartup(true);
            _pendingImport = marker;
            SaveNow();

            Log.Msg("settings: read " + imported + " values from " + cgsPath +
                    (renamed.Count > 0 ? " (under new names: " + string.Join(", ", renamed.ToArray()) + ")" : ""));

            if (problems.Count > 0)
                Log.Warn("settings: imported but not as saved -- " + string.Join("; ", problems.ToArray()));

            return true;
        }

        private static bool ImportOne(Row row, string key, out string problem)
        {
            problem = null;

            if (row.Float != null)
            {
                var saved = new SavedFloat(key, CgsName, 0f, false);
                float value = saved.value;
                if (!saved.exists)
                    return false;

                problem = ApplyDisplay(row, row.Kind == RowKind.Percent ? value * 100.0 : value);
                return true;
            }

            if (row.Bool != null)
            {
                var saved = new SavedBool(key, CgsName, false, false);
                bool value = saved.value;
                if (!saved.exists)
                    return false;

                row.Bool.value = value;
                return true;
            }

            if (row.Int != null)
            {
                var saved = new SavedInt(key, CgsName, 0, false);
                int value = saved.value;
                if (!saved.exists)
                    return false;

                problem = ApplyInt(row, value.ToString(CultureInfo.InvariantCulture));
                return true;
            }

            if (row.Key != null)
            {
                var saved = new SavedInputKey(key, CgsName, 0, false);
                int value = saved.value;
                if (!saved.exists)
                    return false;

                row.Key.value = value;
                return true;
            }

            return false;
        }

        // ---- rows -----------------------------------------------------------------------------

        private static object SettingOf(Row row)
        {
            if (row.Float != null) return row.Float;
            if (row.Bool != null) return row.Bool;
            if (row.Int != null) return row.Int;
            if (row.Key != null) return row.Key;
            if (row.Colour != null) return row.Colour;
            if (row.Text != null) return row.Text;
            return null;
        }

        /// <summary>A row's setting as it is held, to be put back with <see cref="SetRawValue"/>. Null for a key: never in a profile.</summary>
        private static object RawValue(Row row)
        {
            if (row.Float != null) return row.Float.value;
            if (row.Bool != null) return row.Bool.value;
            if (row.Int != null) return row.Int.value;
            if (row.Key != null) return null;
            if (row.Colour != null) return row.Colour.value;
            if (row.Text != null) return row.Text.value;
            return null;
        }

        private static void SetRawValue(Row row, object value)
        {
            if (value == null)
                return;

            if (row.Float != null) row.Float.value = (float)value;
            else if (row.Bool != null) row.Bool.value = (bool)value;
            else if (row.Int != null) row.Int.value = (int)value;
            else if (row.Colour != null) row.Colour.value = (Color32)value;
            else if (row.Text != null) row.Text.value = (string)value;
        }

        private static string LegacyKeyOf(Row row)
        {
            if (row.Float != null) return row.Float.LegacyKey;
            if (row.Bool != null) return row.Bool.LegacyKey;
            if (row.Int != null) return row.Int.LegacyKey;
            return row.Name;
        }

        private static int CurrentKey()
        {
            return Settings.ToggleKey != null ? (int)Settings.ToggleKey.value : 0;
        }

        /// <summary>A row's value as the file writes it: what the picked profile's (Profiles.KeptValueOf) is compared with.</summary>
        internal static string ValueOf(Row row)
        {
            return ValueText(row);
        }

        /// <summary>Stores a value written as the file writes it (a row's reset to its profile's value). Returns what went wrong, or null.</summary>
        internal static string ApplyValue(Row row, string text)
        {
            return ApplyText(row, text);
        }

        /// <summary>The value exactly as the file holds it.</summary>
        private static string ValueText(Row row)
        {
            if (row.Float != null)
                return SettingsXmlFormat.FormatNumber(row.Display);
            if (row.Bool != null)
                return SettingsXmlFormat.FormatBool(row.Bool.value);
            if (row.Int != null)
                return row.Int.value.ToString(CultureInfo.InvariantCulture);
            if (row.Key != null)
                return SettingsXmlFormat.FormatKey(row.Key.value);
            if (row.Colour != null)
                return ColorText.Format(row.Colour.value);
            if (row.Text != null)
                return row.Text.value;

            return string.Empty;
        }

        private static string SectionOf(Row row)
        {
            // First: the quality rows are on the Now tab too, and stand among the options page's.
            if (row.Options == OptionsPage.General)
                return Localization.Get("File.Section.Options");
            if (row.Panel != PanelPage.None)
                return Localization.Get("File.Section.Panel", SettingsCatalog.TabName(row.Panel));
            if (row.Options != OptionsPage.None)
                return Localization.Get("File.Section.Panel", SettingsCatalog.TabName(row.Options));

            return Localization.Get("File.Section.None");
        }

        /// <summary>"Cloud altitude. 200 to 3000 (slider: 200 m to 3000 m), default 750."</summary>
        private static string CommentFor(Row row)
        {
            // A row with a clock: its own element is its Day value, the two after it say so too.
            string label = row.HasClock ? Localization.Get("Time.ByDay", row.Label) : row.Label;
            string text;

            if (row.Float != null)
            {
                string fallback = SettingsXmlFormat.FormatNumber(row.Kind == RowKind.Percent ? row.DefaultFloat * 100f : row.DefaultFloat);
                string min = SettingsXmlFormat.FormatNumber(row.Min);
                string max = SettingsXmlFormat.FormatNumber(row.Max);

                if (!(row.Max > row.Min))
                    text = Localization.Get("File.AnyNumber", label, fallback);
                else if (row.Kind == RowKind.Percent)
                    text = Localization.Get("File.Percent", label, min, max, fallback);
                else
                    text = Localization.Get("File.Number", label, min, max, Readout(row), fallback);
            }
            else if (row.Bool != null)
            {
                text = Localization.Get("File.Toggle", label, SettingsXmlFormat.FormatBool(row.DefaultBool));
            }
            else if (row.Int != null)
            {
                string fallback = row.DefaultInt.ToString(CultureInfo.InvariantCulture);
                text = row.ChoiceValues != null
                    ? Localization.Get("File.Choice", label, ChoiceList(row), fallback)
                    : Localization.Get("File.AnyNumber", label, fallback);
            }
            else if (row.Colour != null)
            {
                text = Localization.Get("File.Colour", label, ColorText.Format(row.DefaultColour));
            }
            else if (row.Text != null)
            {
                text = Localization.Get("File.Text", label);
            }
            else
            {
                text = Localization.Get("File.Key", label, SettingsXmlFormat.FormatKey(row.DefaultKey));
            }

            if (row.HasNote)
                text += " " + row.Note;

            return text;
        }

        /// <summary>
        /// What the slider shows at its ends, where that is not just the number, with the space
        /// in front of it (a language file cannot hold a leading space: its texts are trimmed).
        /// </summary>
        private static string Readout(Row row)
        {
            string low = row.FormatDisplay(row.Min);
            string high = row.FormatDisplay(row.Max);

            if (low == SettingsXmlFormat.FormatNumber(row.Min) && high == SettingsXmlFormat.FormatNumber(row.Max))
                return string.Empty;

            return " " + Localization.Get("File.Readout", low, high);
        }

        private static string ChoiceList(Row row)
        {
            var parts = new List<string>();
            for (int i = 0; i < row.ChoiceValues.Length; i++)
            {
                string value = row.ChoiceValues[i].ToString(CultureInfo.InvariantCulture);
                string name = row.Choices != null && i < row.Choices.Length ? row.Choices[i] : value;
                parts.Add(name == value ? value : value + " (" + name + ")");
            }

            return string.Join(", ", parts.ToArray());
        }

        /// <summary>
        /// A setting with no catalog row is never saved (invariant 7 now has teeth). Said once,
        /// always, so it is found the first time anyone reads a log.
        /// </summary>
        private static void WarnAboutRowlessSettings()
        {
            var inCatalog = new HashSet<object>();
            foreach (Row row in SettingsCatalog.Rows)
            {
                object setting = SettingOf(row);
                if (setting != null)
                    inCatalog.Add(setting);
            }

            var missing = new List<string>();
            foreach (Setting setting in Setting.All)
            {
                if (!inCatalog.Contains(setting))
                    missing.Add(setting.name);
            }

            if (missing.Count > 0)
            {
                Log.Warn("settings: no row in SettingsCatalog, so NEVER saved: " +
                         string.Join(", ", missing.ToArray()));
            }
        }
    }

    /// <summary>
    /// Drives <see cref="SettingsXml.Tick"/>. Lives for the whole session, main menu included:
    /// the options page changes settings there too.
    /// </summary>
    internal sealed class SettingsSaver : MonoBehaviour
    {
        private bool _failed;

        private void Update() // BENCH
        { // BENCH
            if (!Bench.Perf.On) { UpdateTimed(); return; } // BENCH
            long bench = Bench.Perf.Begin(); // BENCH
            try { UpdateTimed(); } finally { Bench.Perf.End(Bench.Perf.SettingsSaver, bench); } // BENCH
        } // BENCH

        private void UpdateTimed() // BENCH
        {
            try
            {
                SettingsXml.Tick();
            }
            catch (Exception e)
            {
                // Once: this runs every frame, and a repeating error would bury the log.
                if (!_failed)
                    Log.Error("settings: the saver failed; changes may not reach " + SettingsXml.FileName, e);

                _failed = true;
            }
        }

        private void OnApplicationQuit()
        {
            SettingsXml.Flush();
        }

        private void OnDestroy()
        {
            SettingsXml.Flush();
        }
    }
}
