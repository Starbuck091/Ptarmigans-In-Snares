using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.AI;
using MelonLoader;
using UnityEngine;

namespace PtarmigansInSnares
{
    // Ванильный капкан проверяется только внутри зон обитания кроликов, поэтому
    // в «гнёздах куропаток» он молчит. Здесь повторяем ту же механику для зон,
    // где в списке спавна есть куропатка: 12 часов, 50% добыча, 15% поломка.
    internal static class SnareZoneTick
    {
        private const float CatchChance = 0.5f;
        private const float BreakChance = 0.15f;

        private static readonly Dictionary<int, float> _nextCheck = new Dictionary<int, float>();
        private static readonly Dictionary<int, float> _armedAt = new Dictionary<int, float>();
        private static readonly HashSet<int> _noted = new HashSet<int>();
        private static readonly HashSet<int> _dueNoted = new HashSet<int>();
        private static readonly HashSet<int> _blockedNoted = new HashSet<int>();
        private static readonly HashSet<int> _stateNoted = new HashSet<int>();
        private static bool _warnedApi;

        // Куропатки, которых только что создал капкан и которым нужно поправить режим ИИ.
        private sealed class PendingFix
        {
            public Vector3 Position;
            public HashSet<int> Known;
            public float Expire;
            public int BirdId;
            public int Fixes;
        }

        private static readonly List<PendingFix> _pending = new List<PendingFix>();
        private static float _nextPendingScan;

        internal static void OnUpdate(SnareItem snare)
        {
            try
            {
                Tick(snare);
            }
            catch (Exception e)
            {
                if (!_warnedApi)
                {
                    _warnedApi = true;
                    MelonLogger.Warning("PtarmigansInSnares: тик капкана: " + e);
                }
            }
        }

        internal static void Reset()
        {
            _nextCheck.Clear();
            _armedAt.Clear();
            _noted.Clear();
            _dueNoted.Clear();
            _blockedNoted.Clear();
            _stateNoted.Clear();
            _pending.Clear();
        }

        // Капкан переставили — отсчёт начинается заново.
        internal static void OnPlaced(SnareItem snare)
        {
            if (snare == null) return;

            var tod = TimeOfDay.Instance;
            if (tod == null) return;

            int id = snare.GetInstanceID();
            _armedAt[id] = tod.GetHoursPlayedNotPaused();
            _dueNoted.Remove(id);
            _blockedNoted.Remove(id);
            _stateNoted.Remove(id);
        }

        internal static bool IsInPtarmiganZone(SnareItem snare)
        {
            if (snare == null) return false;
            return PtarmiganRef.AnyInZone(snare.transform.position);
        }

        // Раз в полсекунды проверяем, не появилась ли новая птица рядом с капканом,
        // и переводим её в мёртвое состояние (иначе она остаётся «полуживой»).
        internal static void ProcessPending()
        {
            if (_pending.Count == 0) return;

            float realtime = Time.realtimeSinceStartup;
            if (realtime < _nextPendingScan) return;
            _nextPendingScan = realtime + 0.5f;

            for (int i = _pending.Count - 1; i >= 0; i--)
            {
                var pending = _pending[i];
                Watch(pending);

                if (realtime > pending.Expire || pending.BirdId == -1) _pending.RemoveAt(i);
            }
        }

        private static void Watch(PendingFix pending)
        {
            var birds = UnityEngine.Object.FindObjectsOfType<AiPtarmigan>();
            if (birds == null) return;

            if (pending.BirdId == 0)
            {
                AiPtarmigan best = null;
                float bestDistance = 2.5f;

                foreach (var bird in birds)
                {
                    if (bird == null) continue;
                    if (pending.Known.Contains(bird.GetInstanceID())) continue;

                    float distance = Vector3.Distance(bird.transform.position, pending.Position);
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = bird;
                    }
                }

                if (best == null) return;

                pending.BirdId = best.GetInstanceID();
                FixDead(best, true);
                return;
            }

            AiPtarmigan found = null;
            foreach (var bird in birds)
            {
                if (bird == null) continue;
                if (bird.GetInstanceID() != pending.BirdId) continue;
                found = bird;
                break;
            }

            if (found == null)
            {
                // птица уже превратилась в тушку-предмет и исчезла как ИИ
                pending.BirdId = -1;
                return;
            }

            // Игра может вернуть её из Dead обратно в поведение — поправляем снова.
            if (found.m_CurrentMode == AiMode.Dead) return;

            pending.Fixes++;
            if (pending.Fixes <= 3)
            {
                FixDead(found, false);
                return;
            }

            // Если режим всё равно сбрасывается, просто замораживаем ИИ: тушка уже есть.
            found.enabled = false;
            pending.BirdId = -1;
            ModLog.Msg("PtarmigansInSnares: поведение куропатки отключено, оставлена тушка");
        }

        private static void FixDead(AiPtarmigan bird, bool log)
        {
            try
            {
                AiMode was = bird.m_CurrentMode;

                bird.m_IsFlying = false;
                bird.m_Altitude = 0f;
                bird.m_FallingSpeed = 0f;
                bird.m_RunningCountdown = 0f;
                bird.m_CurrentHP = 0f;
                bird.m_ForceToCorpse = true;
                bird.SetAiMode(AiMode.Dead);
                bird.m_TimeInDeadMode = 0f;

                // Даже если режим уже был Dead, анимация могла остаться в беге/полёте.
                // Принудительно синхронизируем параметры аниматора с мёртвым состоянием.
                try { bird.SetAiStateParameter(); } catch { }
                try { bird.SetAnimationParameters(); } catch { }

                if (log)
                    ModLog.Msg($"PtarmigansInSnares: куропатка переведена в состояние тушки (было {was}, стало {bird.m_CurrentMode})");
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: не удалось умертвить куропатку: " + e.Message);
            }
        }

        private static HashSet<int> CollectBirds()
        {
            var set = new HashSet<int>();
            var birds = UnityEngine.Object.FindObjectsOfType<AiPtarmigan>();
            if (birds == null) return set;

            foreach (var bird in birds)
                if (bird != null) set.Add(bird.GetInstanceID());

            return set;
        }

        private static bool IsInRabbitZone(SnareItem snare)
        {
            if (snare == null || snare.m_RabbitAssetReference == null) return false;

            var manager = Manager();
            if (manager == null) return false;

            try
            {
                return manager.PointInsideSpawnRegion(snare.transform.position, snare.m_RabbitAssetReference) != null;
            }
            catch
            {
                return false;
            }
        }

        private static SpawnRegionManager Manager()
        {
            try { return GameManager.GetSpawnRegionManager(); }
            catch { return null; }
        }

        private static void Tick(SnareItem snare)
        {
            if (snare == null) return;

            int id = snare.GetInstanceID();

            if (snare.GetState() != SnareState.Set)
            {
                if (_stateNoted.Add(id) && IsInPtarmiganZone(snare))
                {
                    ModLog.Msg($"PtarmigansInSnares: капкан {id} стоит в зоне куропаток, но состояние {snare.GetState()} — не взведён");
                }

                _armedAt.Remove(id);
                _dueNoted.Remove(id);
                _blockedNoted.Remove(id);
                return;
            }

            float realtime = Time.realtimeSinceStartup;
            if (_nextCheck.TryGetValue(id, out float next) && realtime < next) return;
            _nextCheck[id] = realtime + 2f;

            var tod = TimeOfDay.Instance;
            if (tod == null) return;

            bool rabbitZone = IsInRabbitZone(snare);
            bool ptarmiganZone = IsInPtarmiganZone(snare);

            if (_noted.Add(id))
            {
                ModLog.Msg($"PtarmigansInSnares: капкан {id}: зона кроликов={rabbitZone}, зона куропаток={ptarmiganZone}");
            }

            // В кроличьей зоне розыгрыш делает сама игра, второй не нужен.
            if (rabbitZone) return;
            if (!ptarmiganZone) return;

            var ptarmigan = PtarmiganRef.Get();
            if (ptarmigan == null) return;

            float now = tod.GetHoursPlayedNotPaused();

            if (!_armedAt.TryGetValue(id, out float armedAt))
            {
                float saved = snare.m_HoursAtLastRoll;
                armedAt = (saved > 0f && saved <= now) ? saved : now;
                _armedAt[id] = armedAt;

                ModLog.Msg(
                    $"PtarmigansInSnares: капкан {id} в зоне куропаток, отсчёт с {armedAt:F1} ч " +
                    $"(now={now:F1}, last={saved:F1}, before={snare.m_HoursBeforeRoll:F1})");
            }

            float elapsed = now - armedAt;
            if (elapsed < Settings.WaitHours) return;

            if (snare.SkipCheckDueToPlayerProximity() && PlayerIsNear(snare))
            {
                if (_blockedNoted.Add(id))
                    ModLog.Msg($"PtarmigansInSnares: капкан {id} готов к проверке ({elapsed:F1} ч), но игрок рядом — ждём");
                return;
            }

            _dueNoted.Remove(id);
            _blockedNoted.Remove(id);
            Roll(snare, now, ptarmigan, elapsed);
        }

        private static bool PlayerIsNear(SnareItem snare)
        {
            try
            {
                var player = GameManager.GetPlayerTransform();
                if (player == null) return true;
                return Vector3.Distance(player.position, snare.transform.position) < 15f;
            }
            catch
            {
                return true;
            }
        }

        private static GearItem SpawnCarcass(Vector3 position)
        {
            try
            {
                var playerManager = GameManager.GetPlayerManagerComponent();
                if (playerManager == null)
                {
                    MelonLogger.Warning("PtarmigansInSnares: PlayerManager недоступен, беру живой ИИ");
                    return null;
                }

                GearItem carcass = null;
                string usedName = null;

                foreach (var name in new[] { "GEAR_PtarmiganCarcass", "PtarmiganCarcass" })
                {
                    carcass = playerManager.InstantiateItemAtLocation(name, 1, position, true);
                    if (carcass != null)
                    {
                        usedName = name;
                        break;
                    }
                }

                if (carcass == null)
                {
                    MelonLogger.Warning("PtarmigansInSnares: префаб тушки куропатки не найден, беру живой ИИ");
                    return null;
                }

                // Свежая добыча — 100% состояния, без случайного износа и порчи «с начала игры».
                try { carcass.SkipSpawnChanceRollInitialDecayAndAutoEvolve(); } catch { }
                try { carcass.SetNormalizedHP(1f, true); } catch { }
                try { carcass.InitializeLastUpdatedTodHours(); } catch { }

                ModLog.Msg(
                    $"PtarmigansInSnares: тушка создана ({usedName}) в {carcass.transform.position}, " +
                    $"состояние {carcass.GetNormalizedCondition() * 100f:F0}%");

                return carcass;
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: не удалось создать тушку: " + e);
                return null;
            }
        }
        private static void Roll(SnareItem snare, float now, AssetReferenceBaseAi ptarmigan, float elapsed)
        {
            float roll = UnityEngine.Random.value;
            _armedAt[snare.GetInstanceID()] = now;
            snare.m_HoursAtLastRoll = now;

            if (roll < CatchChance)
            {
                var position = snare.m_RabbitSpawnPoint != null
                    ? snare.m_RabbitSpawnPoint.transform.position
                    : snare.transform.position;

                var carcass = SpawnCarcass(position);
                if (carcass != null)
                {
                    snare.SetState(SnareState.WithRabbit);
                    ModLog.Msg($"PtarmigansInSnares: капкан сработал через {elapsed:F1} ч — в нём тушка куропатки");
                    return;
                }

                // Запасной путь: если готовую тушку получить не удалось, берём живой ИИ
                // и принудительно переводим его в мёртвое состояние.
                var known = CollectBirds();

                snare.SpawnDeadRabbitOnSnare(ptarmigan);
                snare.SetState(SnareState.WithRabbit);

                var pending = new PendingFix
                {
                    Position = position,
                    Known = known,
                    Expire = Time.realtimeSinceStartup + 20f
                };

                Watch(pending);
                _pending.Add(pending);

                ModLog.Msg($"PtarmigansInSnares: капкан сработал через {elapsed:F1} ч — в нём куропатка (ИИ)");
                return;
            }

            if (roll < CatchChance + BreakChance)
            {
                snare.SetState(SnareState.Broken);
                ModLog.Msg($"PtarmigansInSnares: капкан сломался через {elapsed:F1} ч");
                return;
            }

            ModLog.Msg($"PtarmigansInSnares: проверка через {elapsed:F1} ч пустая, ждём ещё {Settings.WaitHours:F0} ч");
        }
    }
}
