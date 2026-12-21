using System;
using System.Collections.Generic;
using System.IO;
using ColossalFramework.UI;
using ModsLibCS1.UI;
using UnityEngine;

namespace VolumetricClouds.UI
{
    /// <summary>
    /// (1.7.0: the defaults follow the quality preset, Profiles.DefaultsFor. The welcome says which preset the computer got and
    /// offers High; an existing player is offered their preset's defaults, and told nothing when their sky is already that.)
    /// The one-time message the first time the panel is opened: the new defaults for EXISTING players (2026-11-18,
    /// the author: "For existing users, let's show a one-time popup, alerting them of the new mod defaults ... The
    /// modal should be ours, made in ModsLibCS1 with the panel look that the user chose"), and since 1.6.1 a
    /// WELCOME for a new install ("Thanks for installing Volumetric Weather! ...").
    /// </summary>
    /// <remarks>
    /// Decided at startup from the settings file's &lt;ModVersion&gt; (NoticeRule); shown the first time the
    /// player opens the panel in a city (never on its own at a load: the author's call, 2026-11-19), in the
    /// picked panel look (ModsLibCS1 Dialog). Either answer -- the close button and Escape are "No thanks" /
    /// "Keep Medium" -- stamps the file with this version, so it is never shown again for these defaults.
    /// A city closed while it is open leaves it unanswered: it comes back when the panel is next opened.
    ///
    /// Both carry a paragraph in yellow on performance (1.6.1, the author: the new defaults cost some speed;
    /// "don't say it costs 'a lot of performance', we don't want to exaggerate and scare users away").
    ///
    /// "Try them" picks the built-in profile of the player's preset (Profiles: the sky only; the quality preset, the Now
    /// tab and the computer's rows stay, the author's call); "Switch to High" picks that preset with its own. With unsaved changes it never throws them away: a second dialog saves them first -- into the
    /// picked profile, or, with none picked (or a built-in one, which has no file, or the picked one
    /// unreadable, never written over from here), as a new profile named "Unsaved profile pre-&lt;version&gt;"
    /// (the author's name). If the save fails nothing changes and the first question comes back.
    /// </remarks>
    internal static class NewDefaultsNotice
    {
        private static NoticeRule.Kind _pending;
        private static Dialog _open;

        /// <summary>
        /// When the settings file has been read at startup (SettingsXml): shown this session, or stamped
        /// now. <paramref name="fileExisted"/>: a file (or the old .cgs) was there, so an existing player;
        /// false: a new install's file made just now.
        /// </summary>
        public static void AtStartup(bool fileExisted)
        {
            string stamped = Settings.ModVersion != null ? Settings.ModVersion.value : string.Empty;
            _pending = NoticeRule.Decide(fileExisted, stamped);
            if (_pending == NoticeRule.Kind.Welcome)
            {
                Log.Msg("new defaults: a new install -- the welcome will show when the panel is first opened");
                return;
            }

            if (_pending == NoticeRule.Kind.Existing)
            {
                Log.Msg("new defaults: the notice will show when the panel is first opened (the settings file is stamped '" + stamped +
                        "'; the defaults moved in " + NoticeRule.DefaultsChangedIn + ")");
                return;
            }

            Stamp();
        }

        /// <summary>
        /// From ModController.Update: shows it once the player has opened the panel (F4, the button or
        /// Unified UI) and no other modal is up. Never on its own at a city load (the author's call,
        /// 2026-11-19: only when the panel is first opened).
        /// </summary>
        public static void Tick(bool panelOpen)
        {
            if (_pending == NoticeRule.Kind.None || _open != null || !panelOpen)
                return;

            if (UIView.HasModalInput())
                return;

            if (_pending == NoticeRule.Kind.Existing && Profiles.SkyIs(Offered))
            {
                Answered("nothing to offer: the sky is already the quality preset's defaults");
                return;
            }

            ShowQuestion();
        }

        /// <summary>From ModController.OnDestroy: the city is going; an open dialog goes with it, unanswered.</summary>
        public static void CityClosing()
        {
            if (_open != null)
            {
                _open.Close();
                _open = null;
                Log.Msg("new defaults: the city closed with the message open; it comes back when the panel is next opened");
            }
        }

        private static void ShowQuestion()
        {
            bool welcome = _pending == NoticeRule.Kind.Welcome;
            if (welcome)
            {
                int preset = Preset;
                bool offerHigh = preset == QualityChoice.Low || preset == QualityChoice.Medium;
                if (offerHigh)
                {
                    // The stronger computer's choice in the plain look, keeping the one picked for this computer the accent.
                    string name = PresetShown(preset);
                    _open = Show(new[]
                        {
                            new Dialog.Paragraph(Localization.Get("Welcome.Thanks")),
                            new Dialog.Paragraph(Localization.Get("Welcome.Quality", name)),
                            new Dialog.Paragraph(Localization.Get("Welcome.High"), Dialog.WarningYellow),
                            new Dialog.Paragraph(Localization.Get("Welcome.Change")),
                        },
                        new[] { Localization.Get("Welcome.SwitchHigh"), Localization.Get("Welcome.KeepQuality", name) }, 1, answer =>
                        {
                            _open = null;
                            if (answer == 0)
                                TryProfile(Profiles.NewDefaults, "Switch to High", QualityChoice.High);
                            else
                                Answered("Keep " + SettingsCatalog.PresetName(preset) + (answer == Dialog.Closed ? " (closed)" : ""));
                        });
                }
                else
                {
                    // High or Custom picked on the options page before the panel was ever opened: nothing to offer.
                    _open = Show(new[]
                        {
                            new Dialog.Paragraph(Localization.Get("Welcome.Thanks")),
                            new Dialog.Paragraph(Localization.Get("Welcome.Change")),
                        },
                        new[] { Localization.Get("NewDefaults.Ok") }, 0, answer =>
                        {
                            _open = null;
                            Answered("welcome read, quality " + SettingsCatalog.PresetName(preset));
                        });
                }
            }
            else
            {
                int preset = Preset;
                string wanted = Offered;
                string ask = preset >= QualityChoice.Low && preset <= QualityChoice.High
                    ? Localization.Get("NewDefaults.Ask", PresetShown(preset))
                    : Localization.Get("NewDefaults.AskCustom");
                var paragraphs = new List<Dialog.Paragraph>
                {
                    new Dialog.Paragraph(Localization.Get("NewDefaults.Text")),
                    new Dialog.Paragraph(ask),
                };
                // Not for a sky already on High's: what changes there costs nothing.
                if (ProfileName.Same(wanted, Profiles.NewDefaults) && !ProfileName.Same(Profiles.Selected, Profiles.NewDefaults))
                    paragraphs.Add(new Dialog.Paragraph(Localization.Get("NewDefaults.Performance"), Dialog.WarningYellow));

                _open = Show(paragraphs.ToArray(),
                    new[] { Localization.Get("NewDefaults.Keep"), Localization.Get("NewDefaults.Try") }, 1, answer =>
                    {
                        _open = null;
                        if (answer == 1)
                            TryProfile(wanted, "Try them", -1);
                        else
                            Answered("No thanks" + (answer == Dialog.Closed ? " (closed)" : "") + ": the sky is left as it is");
                    });
            }

            if (_open != null)
                Log.Msg("new defaults: " + (welcome ? "welcome" : "notice") + " shown (panel look " + PanelLook.Skin + ")");
            else
                _pending = NoticeRule.Kind.None;   // no UI to show it in: tried again next session
        }

        private static int Preset
        {
            get { return Settings.QualityPreset != null ? Settings.QualityPreset.value : Settings.Defaults.Preset; }
        }

        /// <summary>
        /// The defaults an existing player is offered: their preset's; under Custom the lighter ones (what its text says),
        /// whichever are in force.
        /// </summary>
        private static string Offered
        {
            get
            {
                int preset = Preset;
                return preset >= QualityChoice.Low && preset <= QualityChoice.High ? Profiles.DefaultsFor(preset) : Profiles.OldDefaults;
            }
        }

        /// <summary>A preset's name for the player.</summary>
        private static string PresetShown(int preset)
        {
            return Localization.Get("QualityPreset." + SettingsCatalog.PresetName(preset));
        }

        /// <summary>
        /// Picks a built-in profile, saving the sky first when it has changes kept nowhere else; with it the quality
        /// preset <paramref name="preset"/> (-1: the preset stays).
        /// </summary>
        private static void TryProfile(string builtIn, string answer, int preset)
        {
            if (!Profiles.HasUnsavedChanges)
            {
                Switch(builtIn, answer, preset, "nothing unsaved");
                return;
            }

            string picked = Profiles.Selected;
            bool intoPicked = picked.Length > 0 && Profiles.State == Profiles.Status.Selected && !Profiles.BuiltInPicked;
            string newName = intoPicked ? null : FreeName();
            string shown = Profiles.Shown(builtIn);
            string text = intoPicked
                ? Localization.Get("NewDefaults.SavePicked", picked, shown)
                : Localization.Get("NewDefaults.SaveNew", newName, shown);

            _open = Show(new[] { new Dialog.Paragraph(text) },
                new[] { Localization.Get("NewDefaults.Back"), Localization.Get("NewDefaults.SaveAndSwitch") }, 1,
                reply =>
                {
                    _open = null;
                    if (reply != 1)
                    {
                        ShowQuestion();   // Back (or closed): the first question again
                        return;
                    }

                    if (intoPicked)
                    {
                        if (Profiles.SaveSelected())
                            Switch(builtIn, answer, preset, "'" + picked + "' saved first");
                        else
                            SaveFailed("'" + picked + "' could not be saved");
                    }
                    else
                    {
                        string error;
                        if (Profiles.Add(newName, out error))
                            Switch(builtIn, answer, preset, "the sky saved first as the new profile '" + newName + "'");
                        else
                            SaveFailed("the profile '" + newName + "' could not be made (" + error + ")");
                    }
                });
        }

        private static void Switch(string builtIn, string answer, int preset, string how)
        {
            if (Profiles.Select(builtIn))
            {
                if (preset >= 0)
                {
                    SettingsCatalog.PickPreset(preset);
                    SettingsCatalog.RefreshAllUIs();
                }

                Answered(answer + ": " + how + ", then " + builtIn + " picked");
                return;
            }

            SaveFailed(builtIn + " could not be put in");
        }

        private static void SaveFailed(string what)
        {
            Log.Warn("new defaults: " + what + "; nothing else changed, the question is asked again");
            _open = Show(new[] { new Dialog.Paragraph(Localization.Get("NewDefaults.SaveFailed")) },
                new[] { Localization.Get("NewDefaults.Ok") }, 0, answer =>
                {
                    _open = null;
                    ShowQuestion();
                });
        }

        /// <summary>"Unsaved profile pre-1.6.0", or with " 2", " 3"... after it when a profile has that name.</summary>
        private static string FreeName()
        {
            string name = Localization.Get("NewDefaults.SavedName", Mod.Version);
            if (ProfileName.Why(name) != null)
                name = "Unsaved profile pre-" + Mod.Version;

            string candidate = name;
            for (int n = 2; n < 100 && File.Exists(Profiles.PathOf(candidate)); n++)
                candidate = name + " " + n;
            return candidate;
        }

        private static void Answered(string what)
        {
            _pending = NoticeRule.Kind.None;
            Stamp();
            SettingsXml.SaveNow();
            Log.Msg("new defaults: " + what + "; the file is stamped " + Mod.Version + ", the message will not show again");
        }

        private static void Stamp()
        {
            if (Settings.ModVersion != null && Settings.ModVersion.value != Mod.Version)
                Settings.ModVersion.value = Mod.Version;
        }

        private static Dialog Show(Dialog.Paragraph[] paragraphs, string[] buttons, int accent, Action<int> onAnswer)
        {
            try
            {
                return Dialog.Show(PanelLook.NewBuilder(), Mod.DisplayName, paragraphs, buttons, accent, onAnswer);
            }
            catch (Exception e)
            {
                Log.Error("new defaults: could not show the message", e);
                return null;
            }
        }
    }
}
