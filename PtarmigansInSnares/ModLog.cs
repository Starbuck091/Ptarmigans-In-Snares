using MelonLoader;

namespace PtarmigansInSnares
{
    internal static class ModLog
    {
        // Обычные сообщения пишутся только при включённом Verbose в настройках.
        internal static void Msg(string message)
        {
            if (Settings.Verbose) MelonLogger.Msg(message);
        }

        // Предупреждения оставляем: они появляются только при реальных сбоях.
        internal static void Warn(string message)
        {
            MelonLogger.Warning(message);
        }
    }
}
