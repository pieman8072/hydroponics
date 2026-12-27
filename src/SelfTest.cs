using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Hydroponics
{
    /// <summary>
    /// Checks the mod against the live game on a real server. Enabled by "SelfTestOnStart" in ModConfig/hydroponics.json
    /// (CI writes it). Writes ModData/hydroponics/selftest.txt with one PASS/FAIL/INFO line per check and a final DONE line.
    /// Right-clicks need a real player, so the interaction is tested through the methods it calls.
    /// </summary>
    public class SelfTest
    {
        private const string M = HydroponicsModSystem.ModId;
        private readonly ICoreServerAPI sapi;
        private readonly ILogger log;
        private readonly List<string> lines = new List<string>();
        private int passed, failed;
        private bool finished;

        public SelfTest(ICoreServerAPI sapi, ILogger log)
        {
            this.sapi = sapi;
            this.log = log;
        }

        public void Schedule()
        {
            sapi.Event.ServerRunPhase(EnumServerRunPhase.RunGame, () =>
            {
                Guard("registry checks", RunRegistryTests);
                StartWorldTests();
                sapi.Event.RegisterCallback(_ =>
                {
                    if (!finished)
                    {
                        Fail("world tests", "did not finish within 120 s");
                        Finish();
                    }
                }, 120000);
            });
        }

        // ---------------- registries ----------------

        private Block trayEmpty, trayFilled, lampCeiling, lampFloor;
        private Item concentrate;

        private void RunRegistryTests()
        {
            IWorldAccessor world = sapi.World;
            trayEmpty = world.GetBlock(new AssetLocation(M, "farmland-hydroponic-empty"));
            trayFilled = world.GetBlock(new AssetLocation(M, "farmland-hydroponic-filled"));
            lampCeiling = world.GetBlock(new AssetLocation(M, "growlamp-ceiling"));
            lampFloor = world.GetBlock(new AssetLocation(M, "growlamp-floor"));
            concentrate = world.GetItem(new AssetLocation(M, "nutrientconcentrate"));

            foreach (Block tray in new[] { trayEmpty, trayFilled })
            {
                string name = tray?.Code?.Path ?? "tray";
                Check($"{name} registered as BlockHydroponicTray", tray is BlockHydroponicTray, tray?.GetType().FullName ?? "missing");
                if (tray == null) continue;
                Check($"{name} is farmland to the game (BlockFarmland)", tray is BlockFarmland, tray.GetType().FullName);
                Type beType = tray.EntityClass == null ? null : world.ClassRegistry.GetBlockEntity(tray.EntityClass);
                Check($"{name} block entity is BlockEntityHydroponicTray", beType == typeof(BlockEntityHydroponicTray), beType?.FullName ?? "none");
                Check($"{name} has fertility (crops can stand on it)", tray.Fertility > 0, $"fertility {tray.Fertility}");
                // vanilla BlockCrop grows crops on random ticks unless the block below has a code starting with "farmland"
                Check($"{name} code starts with 'farmland' (no double growth from wild-crop ticks)", tray.FirstCodePart() == "farmland", tray.FirstCodePart());
                ItemStack[] drops = tray.Drops?.Select(d => d.ResolvedItemstack).Where(s => s != null).ToArray() ?? new ItemStack[0];
                Check($"{name} drops an empty tray", drops.Length == 1 && drops[0].Collectible == trayEmpty, string.Join(", ", drops.Select(s => s.Collectible.Code)));
            }
            foreach (Block lamp in new[] { lampCeiling, lampFloor })
            {
                string name = lamp?.Code?.Path ?? "growlamp";
                Check($"{name} registered as BlockGrowLamp", lamp is BlockGrowLamp, lamp?.GetType().FullName ?? "missing");
                if (lamp == null) continue;
                Check($"{name} gives light 22", lamp.LightHsv[2] == 22, $"light {lamp.LightHsv[2]}");
                ItemStack[] drops = lamp.Drops?.Select(d => d.ResolvedItemstack).Where(s => s != null).ToArray() ?? new ItemStack[0];
                Check($"{name} drops a (ceiling) grow lamp", drops.Length == 1 && drops[0].Collectible == lampCeiling, string.Join(", ", drops.Select(s => s.Collectible.Code)));
            }
            Check("nutrient concentrate item registered", concentrate != null, "missing");
            if (concentrate != null)
            {
                Check("nutrient concentrate is recognised as concentrate", BlockEntityHydroponicTray.IsConcentrate(new ItemStack(concentrate)), "IsConcentrate false");
                Check("nutrient concentrate is not a vanilla fertiliser (the tray handles it)",
                    concentrate.Attributes?["fertilizerProps"].Exists != true, "has fertilizerProps");
            }

            // creative tab: one entry each for tray, lamp and concentrate
            var inTab = new List<string>();
            foreach (CollectibleObject c in world.Blocks.Cast<CollectibleObject>().Concat(world.Items.Cast<CollectibleObject>()))
            {
                if (c?.Code?.Domain != M) continue;
                if (c.CreativeInventoryTabs != null && c.CreativeInventoryTabs.Contains(M)) inTab.Add(c.Code.Path);
            }
            inTab.Sort();
            Check("creative tab holds the tray, the lamp and the concentrate",
                string.Join(",", inTab) == "farmland-hydroponic-empty,growlamp-ceiling,nutrientconcentrate", string.Join(",", inTab));
            Check("creative tab name translated", Lang.Get("game:tabname-" + M) == "Hydroponics", $"got '{Lang.Get("game:tabname-" + M)}'");

            CheckLang();
            CheckRecipes();
            CheckHarmony();
            CheckLampPlacementChoice();

            Item water = world.GetItem(new AssetLocation("game:waterportion"));
            Check("vanilla water portion counts as fresh water", water != null && BlockEntityHydroponicTray.IsFreshWater(new ItemStack(water)), "missing or refused");
            Item salt = world.GetItem(new AssetLocation("game:saltwaterportion"));
            Check("salt water does not count as fresh water", salt == null || !BlockEntityHydroponicTray.IsFreshWater(new ItemStack(salt)), "accepted");
        }

        private void CheckLang()
        {
            // block names come from wildcard lang keys, which the game resolves through GetHeldItemName
            foreach (Block b in new[] { trayEmpty, trayFilled, lampCeiling, lampFloor })
            {
                if (b == null) continue;
                string want = b is BlockGrowLamp ? "Grow lamp" : "Hydroponic tray";
                string got = b.GetHeldItemName(new ItemStack(b));
                Check($"{b.Code.Path} is named '{want}'", got == want, $"got '{got}'");
            }
            foreach (string k in new[] { "item-nutrientconcentrate",
                         "tray-full", "nutrients-full", "info-nowater", "help-addwater", "help-addnutrients",
                         "handbook-tray-title", "handbook-tray-text", "handbook-lamp-title", "handbook-lamp-text" })
            {
                string full = M + ":" + k;
                Check($"lang '{k}' translated", Lang.Get(full) != full, "missing");
            }
            string w = Lang.Get(M + ":info-water", 12.5, 50);
            Check("water info text", w == "Water: 12.5 / 50 L", $"got '{w}'");
            string n = Lang.Get(M + ":info-nutrients", 75);
            Check("nutrient info text", n == "Nutrient reserve: 75", $"got '{n}'");
            string g = Lang.Get(M + ":info-growthbonus", 25);
            Check("growth bonus info text", g == "Hydroponic growth bonus: +25%", $"got '{g}'");
        }

        private void CheckRecipes()
        {
            IEnumerable recipes = Member(sapi.World, "GridRecipes") as IEnumerable;
            if (recipes == null)
            {
                foreach (string name in new[] { "RecipeRegistry", "Recipes" })
                {
                    object reg = Member(sapi.World, name) ?? Member(sapi, name);
                    if (Member(reg, "GridRecipes") is IEnumerable r) { recipes = r; break; }
                }
            }
            if (recipes == null) { Fail("crafting recipes loaded", "grid recipe list not found"); return; }
            var outputs = new List<string>();
            int total = 0;
            foreach (object r in recipes)
            {
                total++;
                ItemStack s = FindOutputStack(r);
                string name = Member(r, "Name")?.ToString() ?? "";
                if (s?.Collectible?.Code?.Domain == M || name.StartsWith(M + ":")) outputs.Add(s?.Collectible?.Code?.Path ?? "(unresolved)");
            }
            string[] want = { "farmland-hydroponic-empty", "growlamp-ceiling", "nutrientconcentrate" };
            var missing = want.Where(wn => !outputs.Contains(wn)).ToList();
            Check("all 3 crafting recipes loaded with resolved outputs", missing.Count == 0 && outputs.Count == 3,
                $"missing {string.Join(", ", missing)}; ours: [{string.Join(", ", outputs)}] of {total}");
        }

        private void CheckHarmony()
        {
            MethodInfo target = typeof(BlockEntitySoilNutrition).GetMethod(nameof(BlockEntitySoilNutrition.OnBlockInteract));
            Patches info = target == null ? null : Harmony.GetPatchInfo(target);
            Check("interaction patch on BlockEntitySoilNutrition.OnBlockInteract is applied",
                info != null && info.Prefixes.Any(p => p.owner == M), target == null ? "method not found" : "no prefix from " + M);
        }

        private void CheckLampPlacementChoice()
        {
            // pure decision, no world needed for up/down faces
            Check("lamp clicked on a ceiling hangs", BlockGrowLamp.ChoosePosition(sapi.World.BlockAccessor, new BlockPos(0, 100, 0), BlockFacing.DOWN) == "ceiling", "not ceiling");
            Check("lamp clicked on a floor stands", BlockGrowLamp.ChoosePosition(sapi.World.BlockAccessor, new BlockPos(0, 100, 0), BlockFacing.UP) == "floor", "not floor");
        }

        private static ItemStack FindOutputStack(object recipe)
        {
            foreach (string outName in new[] { "Output", "Outputs" })
            {
                object output = Member(recipe, outName);
                if (output is IEnumerable list && !(output is string))
                {
                    foreach (object o in list) { output = o; break; }
                }
                foreach (string stackName in new[] { "ResolvedItemstack", "ResolvedItemStack", "Resolved" })
                {
                    if (Member(output, stackName) is ItemStack s) return s;
                }
            }
            return null;
        }

        private static object Member(object obj, string name)
        {
            if (obj == null) return null;
            const BindingFlags F = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
            for (Type t = obj.GetType(); t != null; t = t.BaseType)
            {
                PropertyInfo p = t.GetProperty(name, F);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
                FieldInfo f = t.GetField(name, F);
                if (f != null) return f.GetValue(obj);
            }
            foreach (Type i in obj.GetType().GetInterfaces())
            {
                PropertyInfo p = i.GetProperty(name);
                if (p != null && p.GetIndexParameters().Length == 0) return p.GetValue(obj);
            }
            return null;
        }

        // ---------------- in the world ----------------

        private void StartWorldTests()
        {
            if (trayEmpty == null || lampCeiling == null) { Fail("world tests", "mod blocks missing"); Finish(); return; }
            BlockPos spawn = sapi.World.DefaultSpawnPosition.AsBlockPos;
            int cs = GlobalConstants.ChunkSize;
            sapi.WorldManager.LoadChunkColumnPriority(spawn.X / cs, spawn.Z / cs, new ChunkLoadOptions
            {
                OnLoaded = () => sapi.Event.EnqueueMainThreadTask(() =>
                {
                    if (!finished) Guard("world tests", RunWorldTests, true);
                }, "hydroponics-selftest")
            });
        }

        private BlockPos floor;

        private BlockPos At(int dx, int dy, int dz) => floor.AddCopy(dx, dy, dz);

        private void RunWorldTests()
        {
            IWorldAccessor world = sapi.World;
            IBlockAccessor ba = world.BlockAccessor;
            floor = world.DefaultSpawnPosition.AsBlockPos;
            floor.Y = Math.Min(ba.MapSizeY - 20, world.SeaLevel + 60);
            Block granite = world.GetBlock(new AssetLocation("game:rock-granite"));
            if (granite == null) { Fail("world setup", "granite missing"); Finish(); return; }
            for (int dx = -4; dx <= 4; dx++)
                for (int dz = -4; dz <= 4; dz++)
                {
                    ba.SetBlock(granite.Id, At(dx, 0, dz));
                    for (int dy = 1; dy <= 5; dy++) ba.SetBlock(0, At(dx, dy, dz));
                }

            // ---- tray 1: placing, filling, nutrients, planting, growing
            BlockPos p1 = At(0, 1, 0);
            ba.SetBlock(trayEmpty.Id, p1, new ItemStack(trayEmpty));
            var tray = ba.GetBlockEntity(p1) as BlockEntityHydroponicTray;
            Check("placed tray has its block entity", tray != null, ba.GetBlockEntity(p1)?.GetType().FullName ?? "none");
            if (tray == null) { Finish(); return; }
            var cfg = HydroponicsModSystem.Config;
            Check("new tray starts with the base nutrients", tray.Nutrients.All(v => Math.Abs(v - cfg.BaseNutrients) < 0.01f),
                string.Join("/", tray.Nutrients));
            Check("new tray is dry and shows empty", !tray.HasWater && ba.GetBlock(p1) == trayEmpty, $"water {tray.WaterLitres}, block {ba.GetBlock(p1).Code}");
            Check("tray capacity comes from the config", Math.Abs(tray.Capacity - cfg.ReservoirLitres) < 0.01f, $"{tray.Capacity}");
            float worldMul = (float)world.Config.GetDecimal("cropGrowthRateMul", 1);
            Check("tray growth is multiplied by the hydroponics bonus", Math.Abs(tray.GrowthRateMulForTest - worldMul * cfg.GrowthSpeedMultiplier) < 0.001f,
                $"growthRateMul {tray.GrowthRateMulForTest}, world {worldMul}");

            float added = tray.AddWater(10);
            Check("adding 10 L of water", Math.Abs(added - 10) < 0.01f && Math.Abs(tray.WaterLitres - 10) < 0.01f, $"added {added}, has {tray.WaterLitres}");
            Check("a tray with water shows filled", ba.GetBlock(p1) == trayFilled, ba.GetBlock(p1).Code.ToString());
            Check("the block entity survives the switch to filled", ba.GetBlockEntity(p1) == tray, "block entity replaced");
            Check("water makes the tray fully moist", tray.MoistureForTest >= 0.999f, $"moisture {tray.MoistureForTest}");
            added = tray.AddWater(1000);
            Check("water is capped at the capacity", Math.Abs(tray.WaterLitres - tray.Capacity) < 0.01f && Math.Abs(added - (tray.Capacity - 10)) < 0.01f,
                $"added {added}, has {tray.WaterLitres}");

            CheckBucketPour(tray);

            Check("nutrient concentrate is accepted", tray.AddConcentrate(), "refused");
            float target = cfg.NutrientTarget;
            Check("nutrients are topped up to the target from the reserve", tray.Nutrients.All(v => Math.Abs(v - target) < 0.01f),
                string.Join("/", tray.Nutrients));
            float expectReserve = cfg.NutrientsPerConcentrate - 3 * (target - cfg.BaseNutrients);
            Check("the top-up came out of the reserve", Math.Abs(tray.NutrientReserve - expectReserve) < 0.01f, $"reserve {tray.NutrientReserve}, expected {expectReserve}");
            int accepted = 0;
            while (accepted < 20 && tray.AddConcentrate()) accepted++;
            Check("the nutrient reserve has a limit", accepted < 20 && tray.NutrientReserve <= Math.Max(cfg.NutrientsPerConcentrate, cfg.MaxNutrientReserve),
                $"accepted {accepted} more, reserve {tray.NutrientReserve}");

            Block flax = world.GetBlock(new AssetLocation("game:crop-flax-1"));
            if (flax == null) { Fail("planting", "game:crop-flax-1 missing"); Finish(); return; }
            bool planted = tray.TryPlant(flax, null, null, null);
            Check("flax can be planted in the tray", planted && ba.GetBlock(p1.UpCopy()) == flax, ba.GetBlock(p1.UpCopy()).Code.ToString());
            float rate = tray.GetGrowthRate(flax.CropProps.RequiredNutrient);
            Check("watered, fed tray grows at the best soil rate or better", rate >= 1.0f, $"growth rate {rate:0.###}");

            CompareWithFarmland(flax, tray);

            int stageBefore = tray.GetCropStage(ba.GetBlock(p1.UpCopy()));
            float waterBefore = tray.WaterLitres;
            float nBefore = tray.Nutrients[(int)flax.CropProps.RequiredNutrient];
            tray.FastForwardForTest(96);
            Block cropNow = ba.GetBlock(p1.UpCopy());
            int stageAfter = cropNow.CropProps != null ? tray.GetCropStage(cropNow) : -1;
            float used = waterBefore - tray.WaterLitres;
            Check("a growing crop uses water (about 1.5 L a day)", used > 3f && used < 7f, $"used {used:0.##} L in 4 days");
            Check("the tray stays fully moist while it has water", tray.MoistureForTest >= 0.999f, $"moisture {tray.MoistureForTest}");
            float nAfter = tray.Nutrients[(int)flax.CropProps.RequiredNutrient];
            Check("the crop's nutrient stays topped up", nAfter >= target - 0.01f, $"{nBefore} -> {nAfter}, reserve {tray.NutrientReserve}");
            ClimateCondition conds = ba.GetClimateAt(p1, EnumGetClimateMode.NowValues);
            if (stageAfter > stageBefore)
            {
                Pass($"flax grew in 4 days ({stageBefore} -> {stageAfter})");
            }
            else if (conds != null && conds.Temperature < 5)
            {
                Add($"INFO flax did not grow in 4 days (stage {stageBefore} -> {stageAfter}); spawn is cold ({conds.Temperature:0.#} °C), as in vanilla");
            }
            else
            {
                Fail("flax grew in 4 days", $"stage {stageBefore} -> {stageAfter}, temperature {conds?.Temperature:0.#} °C, block {cropNow.Code}");
            }

            // ---- tray 2: weeds and refilling from water
            BlockPos p2 = At(3, 1, 0);
            ba.SetBlock(trayEmpty.Id, p2, new ItemStack(trayEmpty));
            var tray2 = ba.GetBlockEntity(p2) as BlockEntityHydroponicTray;
            var weeds = sapi.ModLoader.GetModSystem<ModSystemFarming>()?.Config?.WeedBlockCodes;
            Block weed = weeds?.Select(w => world.GetBlock(w.Code)).FirstOrDefault(b => b != null && b.Id != 0);
            if (tray2 == null) Fail("second tray", "no block entity");
            else
            {
                if (weed == null) Fail("weed removal", "no vanilla weed block found in the farming config");
                else
                {
                    ba.SetBlock(weed.Id, p2.UpCopy());
                    tray2.RemoveWeeds();
                    Check($"weeds ({weed.Code}) don't grow in trays", ba.GetBlock(p2.UpCopy()).Id == 0, ba.GetBlock(p2.UpCopy()).Code.ToString());
                }
                tray.RemoveWeeds();
                Check("weed removal leaves crops alone", ba.GetBlock(p1.UpCopy()).CropProps != null, ba.GetBlock(p1.UpCopy()).Code.ToString());

                Check("a tray with no water next to it doesn't refill", !tray2.RefillFromAdjacentWater() && !tray2.HasWater, $"water {tray2.WaterLitres}");
                Block water = world.GetBlock(new AssetLocation("game:water-still-7"));
                if (water == null) Fail("refill from water", "game:water-still-7 missing");
                else
                {
                    ba.SetBlock(water.Id, p2.EastCopy(), BlockLayersAccess.Fluid);
                    bool refilled = tray2.RefillFromAdjacentWater();
                    tray2.AddWater(0);
                    Check("a tray next to water fills itself", refilled && Math.Abs(tray2.WaterLitres - tray2.Capacity) < 0.01f, $"water {tray2.WaterLitres}");
                    CheckRefillIsSent(tray2);
                    ba.SetBlock(0, p2.EastCopy(), BlockLayersAccess.Fluid);
                }
                tray2.SetWaterForTest(0);
                Check("a tray that runs dry shows empty again", ba.GetBlock(p2) == trayEmpty, ba.GetBlock(p2).Code.ToString());
            }

            // ---- saving: write the live tray's state, change it, read it back
            var tree = new TreeAttribute();
            tray.ToTreeAttributes(tree);
            float savedWater = tray.WaterLitres, savedReserve = tray.NutrientReserve;
            tray.SetWaterForTest(1);
            tray.FromTreeAttributes(tree, world);
            Check("water, reserve and capacity are saved", Math.Abs(tray.WaterLitres - savedWater) < 0.001f
                && Math.Abs(tray.NutrientReserve - savedReserve) < 0.001f && Math.Abs(tray.Capacity - cfg.ReservoirLitres) < 0.001f,
                $"{tray.WaterLitres}/{tray.NutrientReserve}/{tray.Capacity}, saved {savedWater}/{savedReserve}");
            tray.MarkDirty(true);

            // ---- lamp: light at the crop, after the server has relit
            ba.SetBlock(lampCeiling.Id, p1.UpCopy(2));
            sapi.Event.RegisterCallback(_ => Guard("lamp light", () => CheckLampLight(tray, p1), true), 3000);
        }

        /// <summary>
        /// Growth over a few days depends on the weather at the CI spawn, so also compare the time to the next growth stage
        /// with vanilla farmland (medium fertility, watered) holding the same crop. The tray should be about twice as fast.
        /// </summary>
        private void CompareWithFarmland(Block crop, BlockEntityHydroponicTray tray)
        {
            IWorldAccessor world = sapi.World;
            IBlockAccessor ba = world.BlockAccessor;
            Block farmland = world.GetBlock(new AssetLocation("game:farmland-dry-medium"));
            if (farmland == null) { Fail("compare with farmland", "game:farmland-dry-medium missing"); return; }
            BlockPos fp = At(-3, 1, 0);
            ba.SetBlock(farmland.Id, fp, new ItemStack(farmland));
            var be = ba.GetBlockEntity(fp) as BlockEntityFarmland;
            if (be == null) { Fail("compare with farmland", "farmland has no block entity"); return; }
            be.WaterFarmland(1, false);
            be.TryPlant(crop, null, null, null);
            double vanilla = 0, ours = 0;
            for (int i = 0; i < 20; i++) { vanilla += be.GetHoursForNextStage(); ours += tray.GetHoursForNextStage(); }
            Add($"INFO hours to the next flax stage: tray {ours / 20:0.#}, watered medium farmland {vanilla / 20:0.#} (moisture {be.MoistureLevel:0.##})");
            Check("crops in a tray reach the next stage much sooner than in watered farmland", ours < vanilla * 0.8, $"tray {ours / 20:0.#} h, farmland {vanilla / 20:0.#} h");
            ba.SetBlock(0, fp.UpCopy());
            ba.SetBlock(0, fp);
        }

        /// <summary>The block info is drawn by the players' games, so they have to be told when a tray fills up by itself.</summary>
        private void CheckRefillIsSent(BlockEntityHydroponicTray trayByWater)
        {
            trayByWater.SetWaterForTest(20);
            int before = trayByWater.SentForTest;
            trayByWater.ShortUpdateForTest();
            Check("players see it when a partly full tray fills itself", Math.Abs(trayByWater.WaterLitres - trayByWater.Capacity) < 0.01f && trayByWater.SentForTest == before + 1,
                $"water {trayByWater.WaterLitres}, sent {trayByWater.SentForTest - before} times");
            before = trayByWater.SentForTest;
            for (int i = 0; i < 5; i++) trayByWater.ShortUpdateForTest();
            Check("a full tray next to water isn't sent over and over", trayByWater.SentForTest == before, $"sent {trayByWater.SentForTest - before} times");
        }

        private void CheckBucketPour(BlockEntityHydroponicTray tray)
        {
            var bucket = sapi.World.GetBlock(new AssetLocation("game:woodbucket")) as BlockLiquidContainerBase;
            Item water = sapi.World.GetItem(new AssetLocation("game:waterportion"));
            if (bucket == null || water == null) { Fail("pouring a bucket", "game:woodbucket or waterportion missing"); return; }
            var props = BlockLiquidContainerBase.GetContainableProps(new ItemStack(water));
            var stack = new ItemStack(bucket);
            bucket.SetContent(stack, new ItemStack(water, (int)(10 * props.ItemsPerLitre)));
            tray.SetWaterForTest(tray.Capacity - 4);
            int moved = tray.TakeWaterFrom(bucket, stack, out float litres);
            float left = bucket.GetCurrentLitres(stack);
            Check("pouring a full bucket into a tray with room for 4 L takes 4 L", Math.Abs(litres - 4) < 0.02f && Math.Abs(left - 6) < 0.02f
                && Math.Abs(tray.WaterLitres - tray.Capacity) < 0.02f, $"moved {moved} items = {litres} L, bucket left {left} L, tray {tray.WaterLitres}");
            moved = tray.TakeWaterFrom(bucket, stack, out litres);
            Check("a full tray takes nothing", moved == 0 && Math.Abs(bucket.GetCurrentLitres(stack) - 6) < 0.02f, $"moved {moved}");
            Item salt = sapi.World.GetItem(new AssetLocation("game:saltwaterportion"));
            if (salt != null)
            {
                tray.SetWaterForTest(0);
                var saltStack = new ItemStack(bucket);
                bucket.SetContent(saltStack, new ItemStack(salt, (int)(10 * props.ItemsPerLitre)));
                moved = tray.TakeWaterFrom(bucket, saltStack, out litres);
                Check("salt water is refused", moved == 0 && !tray.HasWater, $"moved {moved}");
            }
            tray.SetWaterForTest(tray.Capacity);
        }

        private void CheckLampLight(BlockEntityHydroponicTray tray, BlockPos p1)
        {
            IBlockAccessor ba = sapi.World.BlockAccessor;
            int atCrop = ba.GetLightLevel(p1.UpCopy(), EnumLightLevelType.OnlyBlockLight);
            int twoBelow = ba.GetLightLevel(p1, EnumLightLevelType.OnlyBlockLight);
            Add($"INFO block light from a grow lamp: {atCrop} right below it, {twoBelow} two below");
            Check("a grow lamp right above a crop lights it like full sun (block light 19+)", atCrop >= 19, $"light {atCrop}");
            double factor = tray.LampGrowthFactor();
            Check("lamp light gives full-speed growth", factor >= 0.999, $"factor {factor:0.###}");

            // cleanup
            for (int dx = -4; dx <= 4; dx++)
                for (int dz = -4; dz <= 4; dz++)
                    for (int dy = 0; dy <= 5; dy++) ba.SetBlock(0, At(dx, dy, dz));
            Finish();
        }

        // ---------------- reporting ----------------

        /// <summary>Runs a group of checks; an exception fails the group (and, for world tests, ends the test).</summary>
        private void Guard(string what, Action action, bool finishOnError = false)
        {
            try { action(); }
            catch (Exception e)
            {
                Fail(what, "exception: " + e);
                if (finishOnError) Finish();
            }
        }

        private void Check(string name, bool ok, string detail)
        {
            if (ok) Pass(name); else Fail(name, detail);
        }

        private void Pass(string name)
        {
            passed++;
            Add("PASS " + name);
        }

        private void Fail(string name, string detail)
        {
            failed++;
            Add($"FAIL {name}: {detail}");
        }

        private void Add(string line)
        {
            lines.Add(line);
            log.Notification("[selftest] " + line);
        }

        private void Finish()
        {
            if (finished) return;
            finished = true;
            Add($"DONE {passed} passed, {failed} failed (game {GameVersion.OverallVersion})");
            try
            {
                string dir = Path.Combine(GamePaths.DataPath, "ModData", M);
                Directory.CreateDirectory(dir);
                File.WriteAllLines(Path.Combine(dir, "selftest.txt"), lines);
            }
            catch (Exception e)
            {
                log.Error("[selftest] could not write selftest.txt: {0}", e);
            }
        }
    }
}
