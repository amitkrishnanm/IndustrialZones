using System.IO;
using Colossal.Logging;
using Colossal.UI;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;

namespace IndustrialZones
{
    public class Mod : IMod
    {
        public static readonly ILog log = LogManager.GetLogger($"{nameof(IndustrialZones)}.{nameof(Mod)}").SetShowsErrorsInUI(false);

        private string m_IconsHostDirectory;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info(nameof(OnLoad));

            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
            {
                string modDir = Path.GetDirectoryName(asset.path);
                if (!string.IsNullOrEmpty(modDir))
                {
                    string iconsDir = Path.Combine(modDir, "Icons");
                    if (Directory.Exists(iconsDir))
                    {
                        m_IconsHostDirectory = iconsDir;
                        UIManager.defaultUISystem.AddHostLocation("industrialzones", iconsDir, false, 0);
                        log.Info($"Registered UI icons host location at {iconsDir}");
                    }
                    else
                    {
                        log.Warn($"Icons directory not found at {iconsDir}");
                    }
                }
            }

            ModLocalization.RegisterBaseZones();

            updateSystem.UpdateBefore<IndustrialZoneRegistrationSystem, PrefabInitializeSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateBefore<IndustrialZonePaintSystem, Game.Zones.CellCheckSystem>(SystemUpdatePhase.Modification5);
            updateSystem.UpdateBefore<IndustrialBuildingSpawnSystem, Game.Tools.GenerateObjectsSystem>(SystemUpdatePhase.Modification1);
            updateSystem.UpdateBefore<IndustrialBuildingCheckSystem, Game.Buildings.ZoneCheckSystem>(SystemUpdatePhase.ModificationEnd);
            updateSystem.UpdateBefore<IndustrialSectorEnforcementSystem, Game.Simulation.PropertyProcessingSystem>(SystemUpdatePhase.GameSimulation);

            log.Info("IndustrialZones loaded.");
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            if (!string.IsNullOrEmpty(m_IconsHostDirectory))
            {
                UIManager.defaultUISystem.RemoveHostLocation("industrialzones", m_IconsHostDirectory);
                m_IconsHostDirectory = null;
            }
            ModLocalization.UnloadAll();
        }
    }
}
