using System;
using System.Collections.Generic;
using UnityEngine;
using VolumetricClouds.UI;

namespace VolumetricClouds.Bench
{
    /// <summary>
    /// The settings over a run: the player's values taken before it, the presets' worked out, a case's put in, the
    /// player's put back and compared.
    /// </summary>
    /// <remarks>
    /// Everything here runs with <see cref="BenchCuts.HoldsSettings"/> up: no change is marked for saving and neither the
    /// settings file nor a profile can be written. Values are set directly, never through the UIs or a row's
    /// AfterChange, so the quality preset does not fall to Custom and no profile is picked.
    /// </remarks>
    internal static class BenchSettings
    {
        private static readonly List<Row> _rows = new List<Row>();
        private static readonly Dictionary<string, Row> _byName = new Dictionary<string, Row>();
        private static readonly Dictionary<string, object[]> _presets = new Dictionary<string, object[]>();
        private static object[] _player;
        private static string _playerText, _playerProfile;

        /// <summary>The player's values, then each preset's. Throws when a preset cannot be made; the caller gives back.</summary>
        public static void Take()
        {
            _rows.Clear();
            _byName.Clear();
            _presets.Clear();

            var seen = new HashSet<object>();
            foreach (Row row in SettingsCatalog.Rows)
            {
                // Keys are never changed by a case, so they are not held; the compared text has them all the same.
                object setting = SettingOf(row);
                if (setting == null || !seen.Add(setting))
                    continue;
                _rows.Add(row);
                _byName[row.Name] = row;
            }

            _player = Values();
            _playerText = SettingsXml.ComposeForBench();
            _playerProfile = ProfileState();

            string[] names = { "Low", "Medium", "High" };
            for (int preset = 0; preset < names.Length; preset++)
            {
                Put(_player);

                // The look of the preset's mod defaults, the rows a profile carries, read as a pick reads them; no pick is made.
                // Always the PLAIN defaults, never the ones chosen for another mod's sky: those hold the glow in the clouds
                // at 100% by day where the plain High defaults have 150% (the heavier cloud program), so a baseline made
                // from them would cost less than most players'.
                string error;
                string look = QualityChoice.LighterDefaults(preset, false) ? Profiles.OldDefaults : Profiles.NewDefaults;
                if (SettingsXml.ReadProfile(Profiles.TextOf(look, false), out error, null) == null)
                    throw new InvalidOperationException("the defaults of " + names[preset] + " could not be read: " + error);

                Settings.QualityPreset.value = preset;
                SettingsCatalog.ApplyPreset(preset);
                Change(BenchPlan.Fixed);
                _presets[names[preset]] = Values();
            }

            Put(_player);
        }

        /// <summary>A case's settings: its preset's (or the player's), its weather's rows, its own changes.</summary>
        public static void Apply(BenchCase c, BenchState weather)
        {
            object[] preset;
            Put(_presets.TryGetValue(c.Preset, out preset) ? preset : _player);
            Change(weather.Changes);
            Change(c.Changes);
        }

        /// <summary>
        /// The player's values again, compared one by one and as the file's text; tried twice. False: what still
        /// differs is in <paramref name="differs"/>.
        /// </summary>
        public static bool GiveBack(out string differs)
        {
            differs = "";
            if (_player == null)
                return true; // nothing was taken, so nothing was changed

            for (int attempt = 0; attempt < 2; attempt++)
            {
                Put(_player);
                differs = Differences();
                if (differs.Length == 0)
                    return true;
            }

            return false;
        }

        /// <summary>The run is over and the player's values are back: nothing more to hold.</summary>
        public static void Forget()
        {
            _player = null;
            _playerText = null;
            _presets.Clear();
        }

        /// <summary>The picked profile and its unsaved mark read as before the run (asked after <see cref="GiveBack"/>).</summary>
        public static bool ProfileAsBefore(out string now)
        {
            now = ProfileState();
            return now == _playerProfile;
        }

        public static string ProfileBefore
        {
            get { return _playerProfile; }
        }

        private static string ProfileState()
        {
            return "'" + Profiles.Selected + "' (" + Profiles.State + ", unsaved changes: " + (Profiles.HasUnsavedChanges ? "yes" : "no") + ")";
        }

        private static string Differences()
        {
            var names = new List<string>();
            object[] now = Values();
            for (int i = 0; i < _rows.Count; i++)
                if (!Same(now[i], _player[i]))
                    names.Add(_rows[i].Name);

            if (names.Count == 0 && SettingsXml.ComposeForBench() != _playerText)
                names.Add("(the file's text, though every value held is the same: a key?)");
            return string.Join(", ", names.ToArray());
        }

        private static bool Same(object a, object b)
        {
            // Color32 in Unity 5.6 has no Equals of its own; the boxed struct's compares its fields.
            return a == null ? b == null : a.Equals(b);
        }

        private static void Change(string[] pairs)
        {
            for (int i = 0; i + 1 < pairs.Length; i += 2)
            {
                Row row;
                if (!_byName.TryGetValue(pairs[i], out row))
                    throw new InvalidOperationException("no setting is called '" + pairs[i] + "'");

                string problem = SettingsXml.ApplyValue(row, pairs[i + 1]);
                if (problem != null)
                    throw new InvalidOperationException("'" + pairs[i] + "' = " + pairs[i + 1] + ": " + problem);
            }
        }

        private static object[] Values()
        {
            var values = new object[_rows.Count];
            for (int i = 0; i < values.Length; i++)
                values[i] = Value(_rows[i]);
            return values;
        }

        private static void Put(object[] values)
        {
            for (int i = 0; i < values.Length; i++)
                Set(_rows[i], values[i]);
        }

        private static object SettingOf(Row row)
        {
            if (row.Float != null) return row.Float;
            if (row.Bool != null) return row.Bool;
            if (row.Int != null) return row.Int;
            if (row.Colour != null) return row.Colour;
            return row.Text;
        }

        private static object Value(Row row)
        {
            if (row.Float != null) return row.Float.value;
            if (row.Bool != null) return row.Bool.value;
            if (row.Int != null) return row.Int.value;
            if (row.Colour != null) return row.Colour.value;
            return row.Text.value;
        }

        private static void Set(Row row, object value)
        {
            if (row.Float != null) row.Float.value = (float)value;
            else if (row.Bool != null) row.Bool.value = (bool)value;
            else if (row.Int != null) row.Int.value = (int)value;
            else if (row.Colour != null) row.Colour.value = (Color32)value;
            else row.Text.value = (string)value;
        }
    }
}
