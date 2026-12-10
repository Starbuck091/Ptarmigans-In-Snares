using System;
using System.Collections.Generic;
using Il2Cpp;
using Il2CppTLD.AI;
using MelonLoader;
using UnityEngine;

namespace PtarmigansInSnares
{
    // Ссылки на префаб куропатки берём у самой игры: они лежат в списках спавна
    // SpawnRegion. Собираем все встреченные экземпляры AssetReference — у разных
    // зон это могут быть разные объекты с одним и тем же ассетом.
    internal static class PtarmiganRef
    {
        private static readonly List<AssetReferenceBaseAi> _refs = new List<AssetReferenceBaseAi>();
        private static readonly HashSet<string> _probed = new HashSet<string>();
        private static readonly HashSet<string> _ptarmiganGuids = new HashSet<string>();

        private static string _scene = string.Empty;
        private static bool _scanned;

        internal static AssetReferenceBaseAi Get()
        {
            EnsureScanned();
            return _refs.Count > 0 ? _refs[0] : null;
        }

        internal static bool AnyInZone(Vector3 position)
        {
            EnsureScanned();
            if (_refs.Count == 0) return false;

            var manager = Manager();
            if (manager == null) return false;

            foreach (var reference in _refs)
            {
                if (reference == null) continue;

                try
                {
                    if (manager.PointInsideSpawnRegion(position, reference) != null) return true;
                }
                catch
                {
                    // одна битая ссылка не должна ломать проверку остальных
                }
            }

            return false;
        }

        private static void EnsureScanned()
        {
            string scene = ActiveSceneName();
            if (scene != _scene)
            {
                _scene = scene;
                _scanned = false;
                _refs.Clear();
                _probed.Clear();
                _ptarmiganGuids.Clear();
            }

            if (_scanned) return;
            _scanned = true;

            try
            {
                // Живая птица уже в сцене и знает свою ссылку — самый дешёвый путь.
                var birds = UnityEngine.Object.FindObjectsOfType<AiPtarmigan>();
                if (birds != null)
                {
                    foreach (var bird in birds)
                    {
                        if (bird == null) continue;
                        Collect(bird.m_AssetReference);
                    }
                }

                var regions = UnityEngine.Object.FindObjectsOfType<SpawnRegion>(true);
                if (regions != null)
                {
                    foreach (var region in regions)
                    {
                        if (region == null) continue;

                        var list = region.m_SpawnList;
                        if (list == null) continue;

                        for (int i = 0; i < list.Count; i++)
                        {
                            var entry = list[i];
                            if (entry == null) continue;

                            Collect(entry.m_Normal);
                            Collect(entry.m_Aurora);
                        }
                    }
                }
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: поиск префаба куропатки: " + e.Message);
            }

            if (_refs.Count == 0)
            {
                ModLog.Msg("PtarmigansInSnares: в этой сцене куропатки не водятся, силки работают как обычно");
            }
            else
            {
                ModLog.Msg($"PtarmigansInSnares: найдено ссылок на куропатку — {_refs.Count}");
            }
        }

        private static void Collect(AssetReferenceBaseAi reference)
        {
            if (reference == null) return;

            string key = Key(reference);
            if (string.IsNullOrEmpty(key)) return;

            if (_ptarmiganGuids.Contains(key))
            {
                if (!_refs.Contains(reference)) _refs.Add(reference);
                return;
            }

            if (!_probed.Add(key)) return;

            try
            {
                var prefab = reference.GetOrLoadAsset();
                if (prefab == null) return;

                if (prefab.GetComponent<AiPtarmigan>() == null) return;

                _ptarmiganGuids.Add(key);
                if (!_refs.Contains(reference)) _refs.Add(reference);
            }
            catch (Exception e)
            {
                MelonLogger.Warning("PtarmigansInSnares: префаб " + key + " не проверен: " + e.Message);
            }
        }

        private static string Key(AssetReferenceBaseAi reference)
        {
            try
            {
                string guid = reference.AssetGUID;
                if (!string.IsNullOrEmpty(guid)) return guid;
            }
            catch { }

            try
            {
                return reference.RuntimeKey != null ? reference.RuntimeKey.ToString() : null;
            }
            catch
            {
                return null;
            }
        }

        private static SpawnRegionManager Manager()
        {
            try { return GameManager.GetSpawnRegionManager(); }
            catch { return null; }
        }

        private static string ActiveSceneName()
        {
            try { return UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; }
            catch { return string.Empty; }
        }
    }
}
