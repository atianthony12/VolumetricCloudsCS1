using System.Collections.Generic;
using UnityEngine;

namespace VolumetricClouds
{
    /// <summary>
    /// One saved setting: a value held in memory and written to VolumetricClouds.xml by
    /// <see cref="SettingsXml"/>. These replaced the game's SavedFloat / SavedBool / SavedInt,
    /// which live in its binary .cgs format; the lower-case <c>value</c> and <c>name</c> are
    /// theirs, kept so that no call site had to change.
    /// </summary>
    /// <remarks>
    /// Like a Saved*, a setting does not remember its default: the constructor's value is only
    /// what it holds until the file is read. <see cref="Settings.Defaults"/> and the catalog
    /// are what can put a default back.
    ///
    /// A value is read from any thread (the rain patch runs on the simulation thread) and
    /// written on the main thread only -- by the UIs, a reset, a preset, or a reload of the
    /// file. A plain field is all that needs.
    /// </remarks>
    public abstract class Setting
    {
        private static readonly List<Setting> Registry = new List<Setting>();

        protected Setting(string name, string legacyKey)
        {
            this.name = name;
            LegacyKey = legacyKey ?? name;
            _reachesClouds = !DrawsNoCloud(name);
            Registry.Add(this);
        }

        private readonly bool _reachesClouds;

        /// <summary>
        /// Settings that cannot reach the clouds' density, their shadow map or their column map (1.6.1): the panel's own
        /// state (open headings, clocks and cloud buttons, its look, the button's place, the language, the log), which
        /// profile is picked and the version stamp, and the light halos (their own shaders, never the clouds'). Every
        /// other setting counts, fog, rain, light and lightning rows included: none of them is proven not to reach the
        /// clouds through some reader, and counting one too many only costs a draw.
        /// </summary>
        private static bool DrawsNoCloud(string name)
        {
            if (name == null)
                return false;
            return name.StartsWith("PanelOpen") || name == "PanelSkin" || name.StartsWith("HudButton") || name == "IconPlace" ||
                   name == "Language" || name == "DetailedLogging" || name == "Profile" || name == "ModVersion" || name == "DefaultsForLightAndShade" ||
                   name.StartsWith("Halo");
        }

        /// <summary>The element name in VolumetricClouds.xml and in a profile's file.</summary>
        public string name { get; private set; }

        /// <summary>
        /// The key it had in the retired VolumetricClouds.cgs, read once by the import. Differs
        /// from <see cref="name"/> only where the old key had outlived its meaning.
        /// </summary>
        public string LegacyKey { get; private set; }

        /// <summary>Every setting ever constructed, so the file can say which one has no catalog row.</summary>
        public static IList<Setting> All
        {
            get { return Registry; }
        }

        /// <summary>
        /// Counts every change of any setting's value (2026-11-17): what reads many of them can tell in one look that
        /// none has moved (the cloud shadow map, which skips a draw nothing moved for). Main thread only, as the writes.
        /// </summary>
        public static int Revision { get; private set; }

        /// <summary>
        /// The same, counting only the settings that can reach the clouds as drawn (all but the panel's own state, the
        /// profile's name, the version stamp and the halos: <see cref="DrawsNoCloud"/>), 1.6.1: what the cloud shadow map
        /// and the cloud column map are redrawn for at once. A halo slider or a heading opened no longer redraws them.
        /// </summary>
        public static int CloudRevision { get; private set; }

        protected void Changed()
        {
            Revision++;
            if (_reachesClouds)
                CloudRevision++;
            SettingsXml.MarkDirty();
        }
    }

    public sealed class FloatSetting : Setting
    {
        private float _value;

        public FloatSetting(string name, float value, string legacyKey = null)
            : base(name, legacyKey)
        {
            _value = value;
        }

        public float value
        {
            get { return _value; }
            set
            {
                if (_value.Equals(value))
                    return;

                _value = value;
                Changed();
            }
        }
    }

    public sealed class BoolSetting : Setting
    {
        private bool _value;

        public BoolSetting(string name, bool value, string legacyKey = null)
            : base(name, legacyKey)
        {
            _value = value;
        }

        public bool value
        {
            get { return _value; }
            set
            {
                if (_value == value)
                    return;

                _value = value;
                Changed();
            }
        }
    }

    public sealed class IntSetting : Setting
    {
        private int _value;

        public IntSetting(string name, int value, string legacyKey = null)
            : base(name, legacyKey)
        {
            _value = value;
        }

        public int value
        {
            get { return _value; }
            set
            {
                if (_value == value)
                    return;

                _value = value;
                Changed();
            }
        }
    }

    /// <summary>
    /// A colour as the player picked it: sRGB, 0..255 a channel, always opaque. Written to the
    /// file as #RRGGBB (<see cref="ColorText"/>). What it DOES to the picture is its user's
    /// business -- the cloud colours go through <see cref="Sky.CloudTint"/>.
    /// </summary>
    public sealed class ColorSetting : Setting
    {
        private Color32 _value;

        public ColorSetting(string name, Color32 value)
            : base(name, null)
        {
            _value = Opaque(value);
        }

        public Color32 value
        {
            get { return _value; }
            set
            {
                value = Opaque(value);
                if (ColorText.Same(_value, value))
                    return;

                _value = value;
                Changed();
            }
        }

        private static Color32 Opaque(Color32 colour)
        {
            return new Color32(colour.r, colour.g, colour.b, 255);
        }
    }

    /// <summary>
    /// A line of text, stored trimmed and never null (1.3.0: the name of the profile picked at the
    /// top of the in-game panel). Neither UI draws one; what it means is its user's business.
    /// </summary>
    public sealed class StringSetting : Setting
    {
        private string _value;

        public StringSetting(string name, string value)
            : base(name, null)
        {
            _value = Tidy(value);
        }

        public string value
        {
            get { return _value; }
            set
            {
                value = Tidy(value);
                if (_value == value)
                    return;

                _value = value;
                Changed();
            }
        }

        private static string Tidy(string text)
        {
            return text == null ? string.Empty : text.Trim();
        }
    }
}
