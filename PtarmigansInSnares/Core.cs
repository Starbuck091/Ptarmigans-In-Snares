using MelonLoader;

[assembly: MelonInfo(typeof(PtarmigansInSnares.Core), "Ptarmigans In Snares", "1.0.0", "Starbuck097", null)]
[assembly: MelonGame("Hinterland", "TheLongDark")]

namespace PtarmigansInSnares
{
    public class Core : MelonMod
    {
        public override void OnInitializeMelon()
        {
            Settings.Init();
            HarmonyInstance.PatchAll();
            ModLog.Msg("PtarmigansInSnares: initialized");
        }

        public override void OnUpdate()
        {
            SnareZoneTick.ProcessPending();
        }

        public override void OnSceneWasLoaded(int buildIndex, string sceneName)
        {
            SnareZoneTick.Reset();
        }
    }
}
