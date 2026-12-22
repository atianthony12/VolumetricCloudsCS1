using System;

namespace VolumetricClouds.UI
{
    /// <summary>
    /// Whether a player is shown the welcome the first time the panel opens (1.6.1, UI.NewDefaultsNotice). Pure
    /// (tools\test-quality.ps1 checks it).
    /// </summary>
    /// <remarks>
    /// A NEW install (the author: "For users installing the mod for the first time, we can show this same modal ... Like a
    /// welcome modal basically. Again only shows the first time they open the panel") is stamped <see cref="NewInstall"/>
    /// in &lt;ModVersion&gt; until the welcome is answered, so it is still shown when the panel is first opened in a later
    /// session. Any other file is an existing player's and is told nothing: 1.6.0 to 1.6.1 offered them the new defaults
    /// once, taken out in 1.7.0 (the author: "we don't have old/new defaults now. Let's just remove it").
    /// </remarks>
    public static class NoticeRule
    {
        /// <summary>
        /// The version whose defaults replaced the ones before it (the defaults follow the quality preset): a sky still on the
        /// defaults of a version older than this moves to today's, once (<see cref="DefaultsMoved"/>).
        /// </summary>
        public const string DefaultsMovedIn = "1.7.0";

        /// <summary>The stamp of a new install that has not answered the welcome yet. Never a version.</summary>
        public const string NewInstall = "new install";

        public enum Kind
        {
            /// <summary>Nothing to show.</summary>
            None,

            /// <summary>A new install: the welcome, with the High preset offered.</summary>
            Welcome,
        }

        /// <summary>
        /// What a settings file that was there at startup (<paramref name="fileExisted"/>; false: made just now
        /// for a new install), stamped <paramref name="stamped"/> (empty: before stamps), should be shown.
        /// </summary>
        public static Kind Decide(bool fileExisted, string stamped)
        {
            return !fileExisted || (stamped != null && string.Equals(stamped.Trim(), NewInstall, StringComparison.OrdinalIgnoreCase))
                ? Kind.Welcome : Kind.None;
        }

        /// <summary>
        /// A file that was there at startup, stamped <paramref name="stamped"/>, last ran a version from before
        /// <see cref="DefaultsMovedIn"/>. No version in it (none, a welcome not answered yet, unreadable) counts as before: a sky
        /// that is already today's has nothing to move.
        /// </summary>
        public static bool DefaultsMoved(string stamped)
        {
            try
            {
                return string.IsNullOrEmpty(stamped) || new Version(stamped.Trim()) < new Version(DefaultsMovedIn);
            }
            catch (Exception)
            {
                return true;
            }
        }
    }
}
