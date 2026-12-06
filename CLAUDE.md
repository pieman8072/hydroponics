# Hydroponics: notes for future sessions

Mod workflow, CI, releases: see the project doc `claude/mod-workflow.md`. This repo copies modern-machinery's tools and
build.yml (push with `[release]` in the commit message to publish a release).

## How it works
- `BlockEntityHydroponicTray : BlockEntityFarmland` (VSSurvivalMod). All vanilla crop growth, frost/heat damage,
  fertilisers, greenhouse bonus and crop info come from the base class. We wrap `beginIntervalledUpdate` to:
  refill from adjacent water, force `moistureLevel = 1` while the reservoir has water, top up N/P/K from the
  reserve, pass `max(sun factor, lamp factor)` as the light factor, use water, and remove weeds the base grew.
- Growth bonus: `growthRateMul *= GrowthSpeedMultiplier` after `base.Initialize` (which set it from the world's
  `cropGrowthRateMul`).
- `UpdateFarmlandBlock` is overridden: the base builds codes from `state`/`fertility` variants the tray doesn't have.
  Ours switches `water-empty`/`water-filled` with `ExchangeBlock` (keeps the block entity).
- `BlockHydroponicTray : BlockFarmland`. **Its code must start with `farmland`** (`hydroponics:farmland-hydroponic-*`):
  vanilla `BlockCrop.IsNotOnFarmland` checks `FirstCodePart() == "farmland"`, otherwise crops also grow on random
  ticks (wild-crop growth) on top of the block entity's growth. `BlockFarmland.GetPlacedBlockName` uses the `state`
  variant, so the tray overrides it.
- Crops are drawn 1/16 lower on any `BlockFarmland`, so the tray is 15 voxels tall like farmland.
- Right-clicks with water containers / concentrate: both the tray (`BlockFarmland.OnBlockInteractStart`) and the crop
  (`BlockCrop.OnBlockInteractStart`) call the non-virtual `BlockEntitySoilNutrition.OnBlockInteract`, so it gets a
  Harmony prefix (`PatchSoilNutritionInteract`). Server does the work, client returns true so the bucket doesn't
  pour water on top. `TakeWaterFrom` is the testable part (`SplitStackAndPerformAction` handles stacked bowls).
- Lamp light factor uses the game's own sunlight rule (`FarmingConfig.DelayGrowthBelowSunLight` 19,
  `LossPerLevel` 0.1) with `OnlyBlockLight` at the crop. Lamp `lightHsv` V = 22.
- Seeds: `ItemPlantableSeed` plants on any `BlockEntityFarmland` subclass (`is` check). Its interaction help only
  lists blocks whose entity class is exactly `BlockEntityFarmland`, so trays don't show the "plant" hint (harmless).

## Testing
- `src/SelfTest.cs` runs on the CI server (registry, recipes, Harmony patch, placing/filling/feeding/planting, a
  4-day fast-forward via `FastForwardForTest`, weeds, refill from water, saving, lamp light after relight).
- Growth over 4 days is a PASS, or an INFO if the CI spawn is too cold (growth pauses in vanilla too).
- Not testable in CI: the actual right-click, client visuals (tray/lamp models, glow, info text), handbook layout.
