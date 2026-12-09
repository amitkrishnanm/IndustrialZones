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

    /// <summary>
    /// Persistent mod options exposed in Options -> Mod Settings -> Better Industrial Zoning.
    /// </summary>
    [FileLocation(nameof(IndustrialZones))]
    [SettingsUIGroupOrder(kToolbarGroup, kFilterGroup)]
    [SettingsUIShowGroupName(kToolbarGroup, kFilterGroup)]
    public class Setting : ModSetting
    {
        public const string kSection = "Main";
        public const string kToolbarGroup = "ToolbarLayout";
        public const string kFilterGroup = "Filters";

        private ZoneGroupDisplayMode _manufacturingMode = ZoneGroupDisplayMode.ByCategory;
        private ZoneGroupDisplayMode _warehouseMode = ZoneGroupDisplayMode.ByCategory;
        private bool _includeGeneralBrushes = true;

        public Setting(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        [SettingsUISection(kSection, kToolbarGroup)]
        public ZoneGroupDisplayMode ManufacturingMode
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

        public override void SetDefaults()
        {
            _manufacturingMode = ZoneGroupDisplayMode.ByCategory;
            _warehouseMode = ZoneGroupDisplayMode.ByCategory;
            _includeGeneralBrushes = true;
            IndustrialToolbarSyncSystem.RequestSync();
        }
    }
}
