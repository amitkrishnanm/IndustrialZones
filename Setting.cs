using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;

namespace IndustrialZones
{
    public enum ZoneGroupDisplayMode
    {
        Hidden,
        GeneralOnly,
        ByCategory,
        ByItem
    }

    public enum ManufacturingDisplayMode
    {
        Hidden,
        GeneralOnly,
        LightAndHeavy,
        ByCategory,
        ByItem
    }

    public enum WarehousePollutionLevel
    {
        Default,
        Low,
        Zero
    }

    /// <summary>
    /// Persistent mod options exposed in Options -> Mod Settings -> Better Industrial Zoning.
    /// </summary>
    [FileLocation(nameof(IndustrialZones))]
    [SettingsUIGroupOrder(kToolbarGroup, kFilterGroup, kSimulationGroup)]
    [SettingsUIShowGroupName(kToolbarGroup, kFilterGroup, kSimulationGroup)]
    public class Setting : ModSetting
    {
        public const string kSection = "Main";
        public const string kToolbarGroup = "ToolbarLayout";
        public const string kFilterGroup = "Filters";
        public const string kSimulationGroup = "Simulation";

        private ManufacturingDisplayMode _manufacturingMode = ManufacturingDisplayMode.ByCategory;
        private ZoneGroupDisplayMode _warehouseMode = ZoneGroupDisplayMode.ByCategory;
        private bool _includeGeneralBrushes = true;
        private bool _includeLightHeavyManufacturing = true;
        private bool _disableWarehouseGroundPollution;
        private WarehousePollutionLevel _warehouseAirPollution = WarehousePollutionLevel.Default;
        private WarehousePollutionLevel _warehouseNoisePollution = WarehousePollutionLevel.Default;
        private WarehousePollutionLevel _lightManufacturingPollution = WarehousePollutionLevel.Low;

        public Setting(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        [SettingsUISection(kSection, kToolbarGroup)]
        public ManufacturingDisplayMode ManufacturingMode
        {
            get => _manufacturingMode;
            set
            {
                if (_manufacturingMode != value)
                {
                    _manufacturingMode = value;
                    IndustrialToolbarSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kToolbarGroup)]
        public ZoneGroupDisplayMode WarehouseMode
        {
            get => _warehouseMode;
            set
            {
                if (_warehouseMode != value)
                {
                    _warehouseMode = value;
                    IndustrialToolbarSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kFilterGroup)]
        public bool IncludeGeneralBrushes
        {
            get => _includeGeneralBrushes;
            set
            {
                if (_includeGeneralBrushes != value)
                {
                    _includeGeneralBrushes = value;
                    IndustrialToolbarSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kFilterGroup)]
        public bool IncludeLightHeavyManufacturing
        {
            get => _includeLightHeavyManufacturing;
            set
            {
                if (_includeLightHeavyManufacturing != value)
                {
                    _includeLightHeavyManufacturing = value;
                    IndustrialToolbarSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kSimulationGroup)]
        public bool DisableWarehouseGroundPollution
        {
            get => _disableWarehouseGroundPollution;
            set
            {
                if (_disableWarehouseGroundPollution != value)
                {
                    _disableWarehouseGroundPollution = value;
                    WarehousePollutionSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kSimulationGroup)]
        public WarehousePollutionLevel WarehouseAirPollution
        {
            get => _warehouseAirPollution;
            set
            {
                if (_warehouseAirPollution != value)
                {
                    _warehouseAirPollution = value;
                    WarehousePollutionSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kSimulationGroup)]
        public WarehousePollutionLevel WarehouseNoisePollution
        {
            get => _warehouseNoisePollution;
            set
            {
                if (_warehouseNoisePollution != value)
                {
                    _warehouseNoisePollution = value;
                    WarehousePollutionSyncSystem.RequestSync();
                }
            }
        }

        [SettingsUISection(kSection, kSimulationGroup)]
        public WarehousePollutionLevel LightManufacturingPollution
        {
            get => _lightManufacturingPollution;
            set
            {
                if (_lightManufacturingPollution != value)
                {
                    _lightManufacturingPollution = value;
                    LightManufacturingPollutionSyncSystem.RequestSync();
                }
            }
        }

        public override void SetDefaults()
        {
            _manufacturingMode = ManufacturingDisplayMode.ByCategory;
            _warehouseMode = ZoneGroupDisplayMode.ByCategory;
            _includeGeneralBrushes = true;
            _includeLightHeavyManufacturing = true;
            _disableWarehouseGroundPollution = false;
            _warehouseAirPollution = WarehousePollutionLevel.Default;
            _warehouseNoisePollution = WarehousePollutionLevel.Default;
            _lightManufacturingPollution = WarehousePollutionLevel.Low;
            IndustrialToolbarSyncSystem.RequestSync();
            WarehousePollutionSyncSystem.RequestSync();
            LightManufacturingPollutionSyncSystem.RequestSync();
        }
    }
}
