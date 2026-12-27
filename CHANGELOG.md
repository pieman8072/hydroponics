# Changelog

All notable changes to Hydroponics are listed here (newest first).

## [1.0.1] - 2026-12-27
### Fixed
- A partly full tray that refills itself from water next to it shows the new amount straight away. It used to show the old one for several minutes.
- A typing mistake in `ModConfig/hydroponics.json` no longer makes the mod overwrite the whole file with the defaults.

## [1.0.0] - 2026-12-06
### Added
- **Hydroponic tray.** Plant seeds in it like farmland, no soil or hoe needed. It holds 50 litres of water and keeps the crop fully watered while it has any. Pour in water with a bucket, jug or bowl, or put the tray next to water and it refills itself.
- **Nutrient concentrate.** Crafted from potash, saltpeter and bone meal (makes 4). Right-click a tray with it to fill the tray's nutrient reserve; the tray keeps nitrogen, phosphorus and potassium high until the reserve runs out.
- **Grow lamp.** A very bright lamp panel (hang it from a ceiling or stand it on the floor). Crops in trays count lamp light as sunlight, so grow rooms work underground.
- Crops in trays grow 25% faster than in farmland, and no weeds sprout in trays. Frost and heat still harm crops, as in vanilla.
- Everything is in its own **Hydroponics** creative tab, and the handbook explains how trays and lamps work.
- Server settings in `ModConfig/hydroponics.json`: tray size, water use, growth bonus, nutrient levels, and whether lamp light counts for growth.
