# Better Industrial Zoning

[![Paradox Mods](https://img.shields.io/badge/Paradox%20Mods-171051-blue.svg)](https://mods.paradoxplaza.com/mods/171051/Windows)
[![Cities: Skylines II](https://img.shields.io/badge/Cities:%20Skylines%20II-Mod-orange.svg)](https://www.paradoxinteractive.com/games/cities-skylines-ii)
[![Version](https://img.shields.io/badge/Version-1.0.1-green.svg)](https://mods.paradoxplaza.com/mods/171051/Windows)
[![License: All Rights Reserved](https://img.shields.io/badge/License-All%20Rights%20Reserved-red.svg)](LICENSE.md)
[![Buy Me a Coffee](https://img.shields.io/badge/Buy%20Me%20a%20Coffee-kl09joker-yellow.svg)](https://buymeacoffee.com/kl09joker)

**[Available on Paradox Mods](https://mods.paradoxplaza.com/mods/171051/Windows)** · **[Paradox Forum Discussion](https://forum.paradoxplaza.com/forum/threads/better-industrial-zoning.1954113/)** · **[GitHub Repository](https://github.com/amitkrishnanm/IndustrialZones)** · **[Buy Me a Coffee](https://buymeacoffee.com/kl09joker)**

**Better Industrial Zoning** splits generic industrial zoning directly inside the native **Zones → Industrial** toolbar into separate **Manufacturing**, **Warehouses**, and **specialized sector zones** — with zero extra UI windows, zero external mod dependencies, and **100% save compatibility (safe to uninstall anytime)**.

---

## Zones Added

Alongside vanilla Industrial zoning, the **Zones → Industrial** toolbar adds 6 specialized zoning brushes:

| Zone | Icon | What Spawns & Operates Here |
| :--- | :--- | :--- |
| **Industrial (Manufacturing)** | Orange Factory | Manufacturing factories only (excludes warehouses and storage facilities). |
| **Industrial (Warehouses)** | Blue Warehouse | Warehouses and freight storage facilities only (excludes manufacturing factories). |
| **Agriculture Manufacturing** | Green Grain | Factories only for *Food, Convenience Food, Beverages, Meals, and Textiles*. |
| **Forestry Manufacturing** | Pine Tree | Factories only for *Timber, Paper, and Furniture*. |
| **Oil & Chemical Manufacturing** | Purple Drop | Factories only for *Petrochemicals, Chemicals, Pharmaceuticals, Plastics, and Electronics*. |
| **Ore & Metal Manufacturing** | Terracotta Crystal | Factories only for *Minerals, Concrete, Steel, Metals, Machinery, and Vehicles*. |

---

## How It Works & Save Safety

- **Toolbar-Only Custom Brushes**: Custom SVG icons and tooltips live exclusively in the **Zones → Industrial** toolbar (`ZonePrefab` brushes).
- **100% Vanilla Ground, Buildings & Companies**: Painted zone cells and vacant lots immediately resolve to vanilla **Industrial Manufacturing** under the hood while tracking the selected specialization (`1–6`) per cell (`IndustrialSectorCell`) and building (`IndustrialBuildingSector`).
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
