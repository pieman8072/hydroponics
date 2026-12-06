# Hydroponics

Grow crops without soil. Hydroponic trays keep your crops watered and fed, grow lamps light them anywhere, and everything works with the game's own farming: the same seeds, the same crops, the same frost and heat.

## What it adds

**Hydroponic tray**: plant any crop seed in it, just like farmland.
- Holds 50 litres of water. Right-click it (or the crop in it) with a bucket, jug or bowl of fresh water to fill it. A growing crop drinks about 1.5 litres a day.
- A tray next to water, or on top of it, refills itself. Run a water channel along a row of trays and they never run dry.
- While it has water, the crop is always fully watered.
- Crops grow 25% faster than in farmland, and no weeds sprout.
- Breaking a tray gives it back empty.

**Nutrient concentrate**: a new tray has hardly any nutrients. Right-click it with concentrate to fill its nutrient reserve. The tray then keeps nitrogen, phosphorus and potassium high by itself until the reserve runs out. Vanilla fertilisers work too.

**Grow lamp**: a very bright lamp panel. Crops in trays count lamp light as sunlight, so a lamp hung right above a crop (or up to three blocks higher) lets it grow at full speed in a cellar or cave. Click the underside of a block to hang it; click the top of a block to stand it on the floor.

Frost and heat still harm crops, so grow indoors or in a greenhouse over winter.

## Crafting

| Item | Recipe |
| --- | --- |
| Hydroponic tray | 5 planks + 1 resin (planks, resin, planks on top; three planks below) |
| Nutrient concentrate (x4) | Potash + saltpeter + bone meal, any arrangement |
| Grow lamp (x2) | 3 plain glass on top; copper ingot, clear quartz, copper ingot below |

Everything is in the **Hydroponics** tab of the creative inventory, and the handbook pages for the tray and the lamp explain how they work.

## Server settings

`ModConfig/hydroponics.json` on the server:

| Setting | Default | What it does |
| --- | --- | --- |
| `ReservoirLitres` | 50 | Water a tray holds |
| `WaterLitresPerDayGrowing` | 1.5 | Water used per day while a crop grows |
| `WaterLitresPerDayIdle` | 0.25 | Water lost per day with nothing growing |
| `GrowthSpeedMultiplier` | 1.25 | How much faster crops grow in trays |
| `BaseNutrients` | 10 | N, P and K of a new tray |
| `NutrientTarget` | 85 | Level the tray tops N, P and K up to from its reserve |
| `NutrientsPerConcentrate` | 300 | Reserve added by one concentrate |
| `MaxNutrientReserve` | 1200 | Most reserve a tray can hold |
| `BlockLightCountsForGrowth` | true | Lamp light counts as sunlight for crops in trays |

## Installing

Drop the zip, still zipped, into the `Mods` folder on the server and on every client. Needs Vintage Story 1.22 or newer.
