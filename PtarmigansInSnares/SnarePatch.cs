using System;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace PtarmigansInSnares
{
    // В зоне кроликов розыгрыш делает игра, но добычу можно подменить на куропатку —
    // если в этом же месте обитают и куропатки.
    [HarmonyPatch(typeof(SnareItem), "SpawnDeadRabbitOnSnare")]
    internal static class SpawnDeadRabbitOnSnarePatch
    {
        private static void Prefix(SnareItem __instance, ref AssetReferenceBaseAi rabbitPrefab)
        {
            try
            {
                float share = Settings.SharePercent;
                if (share <= 0f) return;

                if (UnityEngine.Random.value * 100f >= share) return;

                var ptarmigan = PtarmiganRef.Get();
                if (ptarmigan == null) return;

                if (rabbitPrefab == ptarmigan) return;

                if (!SnareZoneTick.IsInPtarmiganZone(__instance)) return;

                rabbitPrefab = ptarmigan;

                if (Settings.Verbose)
                    ModLog.Msg("PtarmigansInSnares: добычей выбрана куропатка");
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: сбой подмены добычи: " + e);
            }
        }
    }

    [HarmonyPatch(typeof(SnareItem), nameof(SnareItem.Update))]
    internal static class SnareUpdatePatch
    {
        private static void Postfix(SnareItem __instance)
        {
            SnareZoneTick.OnUpdate(__instance);
        }
    }

    // Перемещение капкана сбрасывает 12-часовой отсчёт — как в игре.
    [HarmonyPatch(typeof(SnareItem), nameof(SnareItem.OnSnarePlaced))]
    internal static class SnarePlacedPatch
    {
        private static void Postfix(SnareItem __instance)
        {
            try
            {
                if (__instance == null) return;
                if (__instance.GetState() != SnareState.Set) return;

                var tod = TimeOfDay.Instance;
                if (tod == null) return;

                __instance.m_HoursAtLastRoll = tod.GetHoursPlayedNotPaused();
                SnareZoneTick.OnPlaced(__instance);
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: установка капкана: " + e.Message);
            }
        }
    }
}
