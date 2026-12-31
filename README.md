# Better Industrial Zoning

[![Paradox Mods](https://img.shields.io/badge/Paradox%20Mods-171051-blue.svg)](https://mods.paradoxplaza.com/mods/171051/Windows)
[![Cities: Skylines II](https://img.shields.io/badge/Cities:%20Skylines%20II-Mod-orange.svg)](https://www.paradoxinteractive.com/games/cities-skylines-ii)
[![Version](https://img.shields.io/badge/Version-1.2.0-green.svg)](https://mods.paradoxplaza.com/mods/171051/Windows)
[![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved-red.svg)](LICENSE.md)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-kl09joker-yellow.svg)](https://buymeacoffee.com/kl09joker)

**[Available on Paradox Mods](https://mods.paradoxplaza.com/mods/171051/Windows)** · **[Paradox Forum Discussion](https://forum.paradoxplaza.com/forum/threads/better-industrial-zoning.1954113/)** · **[GitHub Repository](https://github.com/amitkrishnanm/IndustrialZones)** · **[Buy Me a Coffee](https://buymeacoffee.com/kl09joker)**

**Better Industrial Zoning** splits generic industrial zoning directly inside the native **Zones → Industrial** toolbar into separate **Manufacturing**, **Warehouses**, **sector category zones**, and **specific 1-by-1 item zones** — with configurable toolbar views in **Options → Mod Settings**, zero external mod dependencies, and **100% save compatibility (safe to uninstall anytime)**.

---

## Options & Toolbar Display Modes

Open **Options → Mod Settings → Better Industrial Zoning** (from the Main Menu or Pause Menu) to customize how zones appear in **Zones → Industrial** live without restarting or breaking existing city blocks:

- **Manufacturing Zones**: Choose `Hidden`, `General Only`, `Light & Heavy Manufacturing`, `By Category (Sectors)`, or `Specific Items (1 by 1)`.
- **Warehouse Zones**: Independently choose `Hidden`, `General Only`, `By Category (Sectors)`, or `Specific Items (1 by 1)` — so you can mix them freely (for example, Manufacturing set to *1 by 1* and Warehouses set to *By Category*).
- **Include General Brushes in Other Modes**: Keep the general *Industrial (Manufacturing)* and *Industrial (Warehouses)* brushes visible alongside Light & Heavy, Category, or Specific Items views.
- **Include Light & Heavy Manufacturing**: Keep the *Light Manufacturing* and *Heavy Manufacturing* brushes visible in General, Category, and Specific Items modes too.
- **Light Manufacturing Pollution**: Choose ground, air, and noise pollution output for Light Manufacturing buildings (`Default (Vanilla)`, `Low` *(default)*, or `Zero`).
- **Disable Ground Pollution on Warehouses**: Optionally set ground pollution output to zero for all warehouse buildings (both existing and newly built; existing soil pollution fades out over time).
- **Warehouse Air Pollution**: Independently set warehouse air pollution to `Default (Vanilla)`, `Low`, or `Zero`.
- **Warehouse Noise Pollution**: Independently set warehouse noise pollution to `Default (Vanilla)`, `Low`, or `Zero`.

---

## Zones Added (60 Total Prefab Brushes)

### General & Light/Heavy Brushes (4)
| Zone | Icon | What Spawns & Operates Here |
| :--- | :--- | :--- |
| **Industrial (Manufacturing)** | Orange Factory | Manufacturing factories only (excludes warehouses and storage facilities). |
| **Light Manufacturing** | Teal Workshop (No Chimneys) | Chimney-free factories with reduced pollution for *Food, Convenience Food, Beverages, Meals, Textiles, Furniture, Pharmaceuticals,* and *Electronics*. |
| **Heavy Manufacturing** | Rust Smokestack Factory | Smokestack factories for *Timber, Paper, Petrochemicals, Chemicals, Plastics, Minerals, Concrete, Steel, Metals, Machinery,* and *Vehicles*. |
| **Industrial (Warehouses)** | Blue Warehouse | Warehouses and freight storage facilities only (excludes manufacturing factories). |

### Category Brushes (8)
| Zone | Icon | What Spawns & Operates Here |
| :--- | :--- | :--- |
| **Agriculture Manufacturing** | Green Grain | Factories only for *Food, Convenience Food, Beverages, Meals, and Textiles*. |
| **Forestry Manufacturing** | Pine Tree | Factories only for *Timber, Paper, and Furniture*. |
| **Oil & Chemical Manufacturing** | Purple Drop | Factories only for *Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics*. |
| **Ore & Metal Manufacturing** | Terracotta Crystal | Factories only for *Minerals, Concrete, Steel, Metals, Machinery, and Vehicles*. |
| **Agriculture Warehouses** | Blue Warehouse + Green Grain | Warehouses only for *Grain, Livestock, Vegetables, Cotton, Fish, Food, Convenience Food, Beverages, Meals, and Textiles*. |
| **Forestry Warehouses** | Blue Warehouse + Pine Tree | Warehouses only for *Wood, Timber, Paper, and Furniture*. |
| **Oil & Chemical Warehouses** | Blue Warehouse + Purple Drop | Warehouses only for *Oil, Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics*. |
| **Ore & Metal Warehouses** | Blue Warehouse + Terracotta Crystal | Warehouses only for *Ore, Coal, Stone, Minerals, Concrete, Steel, Metals, Machinery, and Vehicles*. |

### Specific Item Brushes (19 Manufacturing + 29 Warehouses)
- **Specific Manufacturing (19)**: Individual zones for *Food, Convenience Food, Beverages, Meals, Textiles, Timber, Paper, Furniture, Petrochemicals, Chemicals, Pharmaceuticals, Plastics, Electronics, Minerals, Concrete, Steel, Metals, Machinery,* and *Vehicles*.
- **Specific Warehouses (29)**: Individual storage zones for all 19 manufactured goods above plus all 10 raw materials (*Grain, Livestock, Vegetables, Cotton, Fish, Wood, Oil, Ore, Coal,* and *Stone*).

---

## How It Works & Save Safety

- **Toolbar-Only Custom Brushes**: Custom SVG icons and tooltips live exclusively in the **Zones → Industrial** toolbar (`ZonePrefab` brushes).
- **100% Vanilla Ground, Buildings & Companies**: Painted zone cells and vacant lots immediately resolve to vanilla **Industrial Manufacturing** under the hood while tracking the selected specialization (`1–58`) per cell (`IndustrialSectorCell`) and building (`IndustrialBuildingSector`). Changing toolbar views in Options never breaks already-zoned areas or existing buildings.
- **Runtime Enforcement**: Newly spawned buildings incompatible with the zoned specialization (e.g., a warehouse spawning in a Manufacturing zone) are automatically replaced with compatible vanilla buildings, and mismatched renter companies are evicted and replaced with demand-weighted matching vanilla companies.
- **Safe to Uninstall Anytime**: Because all ground zones, spawned buildings, building headers, and companies are 100% vanilla CS2 prefabs, unsubscribing or removing this mod leaves zero missing prefabs, zero white boxes, and zero condemned buildings.

---

## Building

1. Ensure the *Cities: Skylines II* modding toolchain is installed (`CSII_TOOLPATH` user environment variable configured).
2. Run:
   ```powershell
   dotnet build IndustrialZones.csproj -c Release
   ```
   The build deploys `IndustrialZones.dll` and `Icons/*.svg` to your local CS2 `Mods/IndustrialZones` directory.

---

## License

This project is **All Rights Reserved** (free for players & monetized gameplay videos/livestreams and GitHub contributions; no reselling, paywalling, redistribution, or patent grant). See [LICENSE.md](LICENSE.md) for details.
