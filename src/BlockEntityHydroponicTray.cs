using System;
using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace Hydroponics
{
    /// <summary>
    /// A hydroponic tray: vanilla farmland (crop growth, frost/heat damage, fertilisers, greenhouses all work as usual),
    /// plus a water reservoir that keeps the crop fully watered, a nutrient reserve that keeps N, P and K topped up,
    /// lamp light counting as sunlight, a growth speed bonus and no weeds.
    /// </summary>
    public class BlockEntityHydroponicTray : BlockEntityFarmland
    {
        /// <summary>Water in the reservoir (litres).</summary>
        public float WaterLitres { get; private set; }

        /// <summary>Reservoir size; saved with the tray so clients show the server's value.</summary>
        public float Capacity { get; private set; } = 50f;

        /// <summary>Nutrients waiting to be released into the water.</summary>
        public float NutrientReserve { get; private set; }

        /// <summary>The tray's growth bonus (from the server config, saved so clients can show it).</summary>
        public float GrowthBonus { get; private set; } = 1f;

        public bool HasWater => WaterLitres > 0.001f;

        private static ModConfig Cfg => HydroponicsModSystem.Config;

        public override void Initialize(ICoreAPI api)
        {
            base.Initialize(api);
            if (api.Side == EnumAppSide.Server)
            {
                Capacity = Math.Max(1f, Cfg.ReservoirLitres);
                GrowthBonus = Math.Max(0.01f, Cfg.GrowthSpeedMultiplier);
                WaterLitres = Math.Min(WaterLitres, Capacity);
            }
            // base.Initialize set growthRateMul from the world's crop growth setting; the tray adds its own bonus on top
            growthRateMul *= GrowthBonus;
        }

        public override void OnCreatedFromSoil(Block block, TreeAttribute existingFertilityData = null)
        {
            base.OnCreatedFromSoil(block, existingFertilityData);
            if (existingFertilityData == null)
            {
                int n = Math.Max(0, Cfg.BaseNutrients);
                for (int i = 0; i < 3; i++)
                {
                    originalFertility[i] = n;
                    nutrients[i] = n;
                }
            }
            MarkDirty(true);
        }

        // ---------------------------------------------------------------- growth

        protected override void beginIntervalledUpdate(out FarmlandFastForwardUpdate onInterval, out FarmlandUpdateEnd onEnd)
        {
            IBlockAccessor ba = Api.World.BlockAccessor;
            bool airAbove = ba.GetBlock(upPos).BlockMaterial == EnumBlockMaterial.Air;
            bool hasCrop = GetCrop() != null;
            double lampFactor = Cfg.BlockLightCountsForGrowth ? LampGrowthFactor() : 0;

            base.beginIntervalledUpdate(out FarmlandFastForwardUpdate prevInterval, out FarmlandUpdateEnd prevEnd);

            onInterval = (hours, conds, lightFactor, paused) =>
            {
                RefillFromAdjacentWater();
                if (HasWater)
                {
                    moistureLevel = 1;
                    TopUpNutrients();
                }
                prevInterval?.Invoke(hours, conds, Math.Max(lightFactor, lampFactor), paused);
                UseWater(hours, hasCrop);
                if (HasWater) moistureLevel = 1;
            };

            onEnd = () =>
            {
                prevEnd?.Invoke();
                if (airAbove) RemoveWeeds();
                UpdateFarmlandBlock();
                MarkDirty(true);
            };
        }

        protected override void ShortUpdate(float dt)
        {
            base.ShortUpdate(dt);
            bool had = HasWater;
            bool refilled = RefillFromAdjacentWater();
            if (HasWater) moistureLevel = 1;
            bool changedLook = had != HasWater;
            if (changedLook) UpdateFarmlandBlock();
            // A partly full tray that fills up looks the same, but the block info shows the litres.
            if (refilled || changedLook) MarkDirty(changedLook);
        }

        /// <summary>How fast the crop may grow from block light alone (1 = full speed), using the game's own sunlight rule.</summary>
        public double LampGrowthFactor()
        {
            FarmingConfig fc = msFarming?.Config;
            if (fc == null) return 0;
            int light = Api.World.BlockAccessor.GetLightLevel(upPos, EnumLightLevelType.OnlyBlockLight);
            return GameMath.Clamp(1 - (fc.DelayGrowthBelowSunLight - light) * fc.LossPerLevel, 0, 1);
        }

        /// <summary>A tray next to (or on top of) fresh water refills itself.</summary>
        public bool RefillFromAdjacentWater()
        {
            if (WaterLitres >= Capacity) return false;
            IBlockAccessor ba = Api.World.BlockAccessor;
            foreach (BlockFacing face in WaterFaces)
            {
                Block fluid = ba.GetBlock(Pos.AddCopy(face), BlockLayersAccess.Fluid);
                if (fluid != null && fluid.LiquidCode == "water")
                {
                    WaterLitres = Capacity;
                    moistureLevel = 1;
                    return true;
                }
            }
            return false;
        }

        private static readonly BlockFacing[] WaterFaces = { BlockFacing.NORTH, BlockFacing.EAST, BlockFacing.SOUTH, BlockFacing.WEST, BlockFacing.DOWN };

        private void UseWater(double hours, bool hasCrop)
        {
            if (!HasWater) return;
            float perDay = hasCrop ? Cfg.WaterLitresPerDayGrowing : Cfg.WaterLitresPerDayIdle;
            WaterLitres = Math.Max(0, WaterLitres - (float)(hours / Api.World.Calendar.HoursPerDay * perDay));
        }

        /// <summary>Releases nutrients from the reserve until N, P and K reach the target level.</summary>
        public void TopUpNutrients()
        {
            float target = Cfg.NutrientTarget;
            for (int i = 0; i < 3 && NutrientReserve > 0; i++)
            {
                float need = target - nutrients[i];
                if (need <= 0) continue;
                float take = Math.Min(need, NutrientReserve);
                nutrients[i] += take;
                NutrientReserve -= take;
            }
        }

        /// <summary>Hydroponics has no soil for weeds to sprout from: remove any the farmland code grew this update.</summary>
        public void RemoveWeeds()
        {
            Block above = Api.World.BlockAccessor.GetBlock(upPos);
            if (above.Id == 0 || above.CropProps != null || !IsWeed(above)) return;
            Api.World.BlockAccessor.SetBlock(0, upPos);
        }

        private bool IsWeed(Block block)
        {
            var weeds = msFarming?.Config?.WeedBlockCodes;
            if (weeds == null) return false;
            foreach (var w in weeds)
            {
                if (w?.Code != null && block.WildCardMatch(w.Code)) return true;
            }
            return false;
        }

        /// <summary>Shows the water in the tray: switches between the "empty" and "filled" variants.</summary>
        protected override void UpdateFarmlandBlock()
        {
            if (Api == null || Api.Side != EnumAppSide.Server) return;
            Block here = Api.World.BlockAccessor.GetBlock(Pos);
            if (!(here is BlockHydroponicTray)) return;
            Block want = Api.World.GetBlock(here.CodeWithVariant("water", HasWater ? "filled" : "empty"));
            if (want != null && want.Id != here.Id)
            {
                Api.World.BlockAccessor.ExchangeBlock(want.Id, Pos);
                Api.World.BlockAccessor.MarkBlockEntityDirty(Pos);
                Api.World.BlockAccessor.MarkBlockDirty(Pos);
            }
        }

        // ---------------------------------------------------------------- filling

        /// <summary>Adds water (litres); returns how much fitted.</summary>
        public float AddWater(float litres)
        {
            float added = GameMath.Clamp(litres, 0, Capacity - WaterLitres);
            if (added <= 0) return 0;
            WaterLitres += added;
            moistureLevel = 1;
            UpdateFarmlandBlock();
            MarkDirty(true);
            return added;
        }

        /// <summary>Adds the nutrients of one concentrate; false if the reserve is too full for it.</summary>
        public bool AddConcentrate()
        {
            float add = Cfg.NutrientsPerConcentrate;
            if (NutrientReserve + add > Math.Max(add, Cfg.MaxNutrientReserve)) return false;
            NutrientReserve += add;
            if (HasWater) TopUpNutrients();
            MarkDirty(true);
            return true;
        }

        public static bool IsConcentrate(ItemStack stack)
        {
            return stack?.Collectible?.Code != null && stack.Collectible.Code.Domain == HydroponicsModSystem.ModId
                && stack.Collectible.Code.Path == "nutrientconcentrate";
        }

        public static bool IsFreshWater(ItemStack content)
        {
            return content?.Collectible?.Code != null && content.Collectible.Code.Domain == "game"
                && content.Collectible.Code.Path == "waterportion";
        }

        /// <summary>
        /// Pours as much fresh water from one container stack into the tray as fits. Returns the number of liquid items
        /// taken (what SplitStackAndPerformAction expects) and the litres added.
        /// </summary>
        public int TakeWaterFrom(BlockLiquidContainerBase container, ItemStack containerStack, out float litres)
        {
            litres = 0;
            ItemStack c = container.GetContent(containerStack);
            if (!IsFreshWater(c)) return 0;
            var props = BlockLiquidContainerBase.GetContainableProps(c);
            if (props == null || props.ItemsPerLitre <= 0) return 0;
            float want = Math.Min(c.StackSize / props.ItemsPerLitre, Capacity - WaterLitres);
            int items = (int)Math.Floor(want * props.ItemsPerLitre + 0.001f);
            if (items <= 0) return 0;
            ItemStack taken = container.TryTakeContent(containerStack, items);
            int moved = taken?.StackSize ?? 0;
            litres = AddWater(moved / props.ItemsPerLitre);
            return moved;
        }

        /// <summary>Right-click on the tray (or its crop) with water or nutrient concentrate. True = handled.</summary>
        public bool TryTrayInteract(IPlayer byPlayer)
        {
            ItemSlot slot = byPlayer?.InventoryManager?.ActiveHotbarSlot;
            ItemStack stack = slot?.Itemstack;
            if (stack == null) return false;

            if (stack.Collectible is BlockLiquidContainerBase container)
            {
                ItemStack content = container.GetContent(stack);
                if (!IsFreshWater(content)) return false;
                if (Capacity - WaterLitres < 0.1f)
                {
                    (Api as ICoreClientAPI)?.TriggerIngameError(this, "trayfull", Lang.Get("hydroponics:tray-full"));
                    return true;   // don't let the bucket pour water on top of the tray instead
                }
                if (Api.Side != EnumAppSide.Server) return true;

                float litresMoved = 0;
                container.SplitStackAndPerformAction(byPlayer.Entity, slot, s =>
                {
                    int moved = TakeWaterFrom(container, s, out float litres);
                    litresMoved = litres;
                    return moved;
                });
                if (litresMoved > 0)
                {
                    slot.MarkDirty();
                    Api.World.PlaySoundAt(new AssetLocation("sounds/environment/smallsplash"), Pos, 0.5, null, true, 16);
                }
                return true;
            }

            if (IsConcentrate(stack))
            {
                if (Api.Side != EnumAppSide.Server) return true;
                if (!AddConcentrate())
                {
                    (byPlayer as IServerPlayer)?.SendIngameError("nutrientsfull", Lang.Get("hydroponics:nutrients-full"));
                    return true;
                }
                if (byPlayer.WorldData?.CurrentGameMode != EnumGameMode.Creative)
                {
                    slot.TakeOut(1);
                    slot.MarkDirty();
                }
                Api.World.PlaySoundAt(new AssetLocation("sounds/block/dirt"), Pos, 0.25, null, true, 12);
                return true;
            }
            return false;
        }

        // ---------------------------------------------------------------- saving / info

        public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldForResolving)
        {
            base.FromTreeAttributes(tree, worldForResolving);
            WaterLitres = tree.GetFloat("hydroWater");
            NutrientReserve = tree.GetFloat("hydroReserve");
            Capacity = tree.GetFloat("hydroCapacity", Capacity);
            GrowthBonus = tree.GetFloat("hydroGrowthBonus", GrowthBonus);
        }

        public override void ToTreeAttributes(ITreeAttribute tree)
        {
            base.ToTreeAttributes(tree);
            tree.SetFloat("hydroWater", WaterLitres);
            tree.SetFloat("hydroReserve", NutrientReserve);
            tree.SetFloat("hydroCapacity", Capacity);
            tree.SetFloat("hydroGrowthBonus", GrowthBonus);
        }

        public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
        {
            dsc.AppendLine(Lang.Get("hydroponics:info-water", Math.Round(WaterLitres, 1), Math.Round(Capacity, 0)));
            if (!HasWater) dsc.AppendLine(Lang.Get("hydroponics:info-nowater"));
            dsc.AppendLine(Lang.Get("hydroponics:info-nutrients", (int)Math.Round(NutrientReserve)));
            if (Math.Abs(GrowthBonus - 1) > 0.001f)
            {
                dsc.AppendLine(Lang.Get("hydroponics:info-growthbonus", (int)Math.Round((GrowthBonus - 1) * 100)));
            }
            base.GetBlockInfo(forPlayer, dsc);
        }

        // ---------------------------------------------------------------- self-test helpers

        /// <summary>Pretends <paramref name="hours"/> passed without an update, then runs the farmland update.</summary>
        internal void FastForwardForTest(double hours)
        {
            totalHoursLastUpdate -= hours;
            totalHoursForNextStage -= hours;
            lastMoistureLevelUpdateTotalDays -= hours / Api.World.Calendar.HoursPerDay;
            Update(1);
        }

        internal void SetWaterForTest(float litres)
        {
            WaterLitres = GameMath.Clamp(litres, 0, Capacity);
            UpdateFarmlandBlock();
        }

        internal void ShortUpdateForTest() => ShortUpdate(4.5f);

        /// <summary>How often the tray was sent to the players.</summary>
        internal int SentForTest { get; private set; }

        public override void MarkDirty(bool redrawOnClient = false, IPlayer skipPlayer = null)
        {
            SentForTest++;
            base.MarkDirty(redrawOnClient, skipPlayer);
        }

        internal float MoistureForTest => moistureLevel;
        internal float GrowthRateMulForTest => growthRateMul;
    }
}
