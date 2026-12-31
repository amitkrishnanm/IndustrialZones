using System.IO;
using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Colossal.UI;
using Game;
using Game.Modding;
using Game.Prefabs;
using Game.SceneFlow;
using Game.UI.InGame;

namespace IndustrialZones
{
    public class Mod : IMod
    {
        public static readonly ILog log = LogManager.GetLogger($"{nameof(IndustrialZones)}.{nameof(Mod)}").SetShowsErrorsInUI(false);

        public static Setting Settings { get; private set; }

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

            Settings = new Setting(this);
            Settings.RegisterInOptionsUI();
            ModLocalization.RegisterBaseZones();
            ModLocalization.RegisterSettings(Settings);
            AssetDatabase.global.LoadSettings(nameof(IndustrialZones), Settings, new Setting(this));
            IndustrialToolbarSyncSystem.RequestSync();
            WarehousePollutionSyncSystem.RequestSync();
            LightManufacturingPollutionSyncSystem.RequestSync();

            updateSystem.UpdateBefore<IndustrialZoneRegistrationSystem, PrefabInitializeSystem>(SystemUpdatePhase.PrefabUpdate);
            updateSystem.UpdateBefore<IndustrialToolbarSyncSystem, ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateBefore<WarehousePollutionSyncSystem, ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateBefore<LightManufacturingPollutionSyncSystem, ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateBefore<IndustrialZonePaintSystem, Game.Zones.CellCheckSystem>(SystemUpdatePhase.Modification5);
            updateSystem.UpdateBefore<IndustrialBuildingSpawnSystem>(SystemUpdatePhase.Modification1);
            updateSystem.UpdateAt<IndustrialBuildingCheckSystem>(SystemUpdatePhase.Modification2);
            updateSystem.UpdateBefore<IndustrialSectorEnforcementSystem, Game.Simulation.PropertyProcessingSystem>(SystemUpdatePhase.GameSimulation);

            log.Info("IndustrialZones loaded.");
        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            if (Settings != null)
            {
                Settings.UnregisterInOptionsUI();
                Settings = null;
            }
            if (!string.IsNullOrEmpty(m_IconsHostDirectory))
            {
                Colossal.UI.UIManager.defaultUISystem.RemoveHostLocation("industrialzones", m_IconsHostDirectory);
                m_IconsHostDirectory = null;
            }
            ModLocalization.UnloadAll();
        }
    }
}
