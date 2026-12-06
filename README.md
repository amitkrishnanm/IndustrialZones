# Industrial Zones

A lightweight *Cities: Skylines II* mod that separates **Manufacturing** and **Warehouses** and adds **specialized sector manufacturing zones** directly inside the native **Zones → Industrial** toolbar—with zero extra custom UI windows, zero external mod dependencies, and **100% save compatibility (safe to uninstall anytime)**.

## Zones Added
Alongside vanilla Industrial zoning, the **Zones → Industrial** menu gains:
1. **Industrial (Manufacturing)** — Manufacturing factories only (excludes warehouses).
2. **Industrial (Warehouses)** — Warehouses and freight storage only (excludes manufacturing factories).
3. **Agriculture Manufacturing** — Factories only for *Food, Convenience Food, Beverages, Meals, Textiles*.
4. **Forestry Manufacturing** — Factories only for *Timber, Paper, Furniture*.
5. **Oil & Chemical Manufacturing** — Factories only for *Petrochemicals, Chemicals, Pharmaceuticals, Plastics, Electronics*.
6. **Ore & Metal Manufacturing** — Factories only for *Minerals, Concrete, Steel, Metals, Machinery, Vehicles*.

## Building
1. Ensure *Cities: Skylines II* modding toolchain is installed (`CSII_TOOLPATH` user environment variable configured).
2. Run:
   ```powershell
   dotnet build IndustrialZones.csproj -c Release
   ```
   The build deploys `IndustrialZones.dll` and `Icons/*.svg` to the local CS2 `Mods/IndustrialZones` directory.

## License
This project is **All Rights Reserved** (free for players & monetized gameplay videos/livestreams and GitHub contributions; no reselling, paywalling, redistribution, or patent grant). See [LICENSE.md](LICENSE.md) for details.
