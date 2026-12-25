using HarmonyLib;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Hydroponics
{
    public class HydroponicsModSystem : ModSystem
    {
        public const string ModId = "hydroponics";

        /// <summary>Server settings (ModConfig/hydroponics.json). Clients keep the defaults.</summary>
        public static ModConfig Config { get; private set; } = new ModConfig();

        private static Harmony harmony;

        public override void Start(ICoreAPI api)
        {
            base.Start(api);
            api.RegisterBlockClass("hydroponics.HydroponicTray", typeof(BlockHydroponicTray));
            api.RegisterBlockEntityClass("hydroponics.HydroponicTray", typeof(BlockEntityHydroponicTray));
            api.RegisterBlockClass("hydroponics.GrowLamp", typeof(BlockGrowLamp));

            // Client and server share one process in single player: patch once.
            if (harmony == null)
            {
                harmony = new Harmony(ModId);
                harmony.PatchAll(typeof(HydroponicsModSystem).Assembly);
            }
        }

        public override void StartServerSide(ICoreServerAPI sapi)
        {
            base.StartServerSide(sapi);
            ModConfig config = null;
            bool unreadable = false;
            try
            {
                config = sapi.LoadModConfig<ModConfig>(ModId + ".json");
            }
            catch (System.Exception e)
            {
                unreadable = true; // keep the file: one typo must not cost the owner all their settings
                Mod.Logger.Warning("Could not read ModConfig/{0}.json, using the defaults: {1}", ModId, e.Message);
            }
            if (config == null)
            {
                config = new ModConfig();
                if (!unreadable) try { sapi.StoreModConfig(config, ModId + ".json"); } catch (System.Exception) { }
            }
            Config = config;

            if (config.SelfTestOnStart)
            {
                Mod.Logger.Notification("SelfTestOnStart is on: the self-test will run once the world is loaded.");
                new SelfTest(sapi, Mod.Logger).Schedule();
            }
        }

        public override void Dispose()
        {
            Config = new ModConfig();
            harmony?.UnpatchAll(ModId);
            harmony = null;
            base.Dispose();
        }
    }

    /// <summary>
    /// Water buckets, jugs and nutrient concentrate used on a tray, or on the crop growing in it. The game sends both
    /// to BlockEntitySoilNutrition.OnBlockInteract (vanilla fertilisers go the same way), which isn't virtual.
    /// </summary>
    [HarmonyPatch(typeof(BlockEntitySoilNutrition), nameof(BlockEntitySoilNutrition.OnBlockInteract))]
    public static class PatchSoilNutritionInteract
    {
        public static bool Prefix(BlockEntitySoilNutrition __instance, IPlayer byPlayer, ref bool __result)
        {
            if (__instance is BlockEntityHydroponicTray tray && tray.TryTrayInteract(byPlayer))
            {
                __result = true;
                return false;
            }
            return true;
        }
    }

    /// <summary>ModConfig/hydroponics.json on the server.</summary>
    public class ModConfig
    {
        /// <summary>How much water a tray holds (litres). A bucket holds 10.</summary>
        public float ReservoirLitres { get; set; } = 50f;

        /// <summary>Litres a tray uses per game day while a crop grows in it.</summary>
        public float WaterLitresPerDayGrowing { get; set; } = 1.5f;

        /// <summary>Litres a tray loses per game day with nothing growing in it (evaporation).</summary>
        public float WaterLitresPerDayIdle { get; set; } = 0.25f;

        /// <summary>Crops in trays grow this much faster than in farmland with the same water and nutrients.</summary>
        public float GrowthSpeedMultiplier { get; set; } = 1.25f;

        /// <summary>Nutrient level (N, P and K) of a new tray: the growing medium itself has hardly any.</summary>
        public int BaseNutrients { get; set; } = 10;

        /// <summary>The tray keeps N, P and K topped up to this level from its nutrient reserve (above 75 = best growth).</summary>
        public float NutrientTarget { get; set; } = 85f;

        /// <summary>Nutrient reserve added by one nutrient concentrate.</summary>
        public float NutrientsPerConcentrate { get; set; } = 300f;

        /// <summary>Most nutrient reserve a tray can hold.</summary>
        public float MaxNutrientReserve { get; set; } = 1200f;

        /// <summary>Lamp light (any block light) counts as sunlight for crops in trays, so grow rooms work underground.</summary>
        public bool BlockLightCountsForGrowth { get; set; } = true;

        /// <summary>Run the self-test after the world loads (only CI turns this on).</summary>
        public bool SelfTestOnStart { get; set; } = false;
    }
}
