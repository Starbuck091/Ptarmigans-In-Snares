using MelonLoader;
using UnityEngine;

namespace PtarmigansInSnares
{
    internal static class Settings
    {
        private static MelonPreferences_Entry<float> _share;
        private static MelonPreferences_Entry<float> _waitHours;
        private static MelonPreferences_Entry<bool> _verbose;

        internal static void Init()
        {
            if (_share != null) return;

            var category = MelonPreferences.CreateCategory("PtarmigansInSnares", "Ptarmigans in Snares");

            _share = category.CreateEntry(
                "PtarmiganShare",
                40f,
                "Ptarmigan share, %",
                "Share of catches that become ptarmigans where both rabbits and ptarmigans live.");

            _waitHours = category.CreateEntry(
                "WaitHours",
                12f,
                "Hours between checks",
                "How many in-game hours a snare waits before a check. Vanilla value is 12.");

            _verbose = category.CreateEntry(
                "Verbose",
                false,
                "Verbose log",
                "Write every snare catch roll to the log.");
        }

        internal static float SharePercent => Mathf.Clamp(_share != null ? _share.Value : 40f, 0f, 100f);

        internal static float WaitHours => Mathf.Clamp(_waitHours != null ? _waitHours.Value : 12f, 0.1f, 72f);

        internal static bool Verbose => _verbose != null && _verbose.Value;
    }
}
