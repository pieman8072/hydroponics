using System.Collections.Generic;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using Vintagestory.GameContent;

namespace Hydroponics
{
    /// <summary>
    /// The tray block. A BlockFarmland so crops, the hoe-less planting code, fertilisers and crop info treat it as farmland.
    /// Its code starts with "farmland" on purpose: vanilla crops not on a "farmland*" block also grow on random ticks
    /// (wild crops), which would make tray crops grow twice.
    /// </summary>
    public class BlockHydroponicTray : BlockFarmland
    {
        private WorldInteraction[] interactions;

        public override void OnLoaded(ICoreAPI api)
        {
            base.OnLoaded(api);
            if (api.Side != EnumAppSide.Client) return;

            interactions = ObjectCacheUtil.GetOrCreate(api, "hydroponicsTrayInteractions", () =>
            {
                var water = new List<ItemStack>();
                var concentrate = new List<ItemStack>();
                Item conc = api.World.GetItem(new AssetLocation(HydroponicsModSystem.ModId, "nutrientconcentrate"));
                if (conc != null) concentrate.Add(new ItemStack(conc));
                Item waterPortion = api.World.GetItem(new AssetLocation("game", "waterportion"));
                foreach (string code in new[] { "game:woodbucket", "game:jug-blue-fired" })
                {
                    if (waterPortion == null) break;
                    Block b = api.World.GetBlock(new AssetLocation(code));
                    if (b is BlockLiquidContainerBase lc)
                    {
                        var stack = new ItemStack(b);
                        lc.SetContent(stack, new ItemStack(waterPortion, (int)(lc.CapacityLitres * 100)));
                        water.Add(stack);
                    }
                }
                return new[]
                {
                    new WorldInteraction { ActionLangCode = "hydroponics:help-addwater", MouseButton = EnumMouseButton.Right, Itemstacks = water.ToArray() },
                    new WorldInteraction { ActionLangCode = "hydroponics:help-addnutrients", MouseButton = EnumMouseButton.Right, Itemstacks = concentrate.ToArray() }
                };
            });
        }

        public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        {
            WorldInteraction[] baseHelp = base.GetPlacedBlockInteractionHelp(world, selection, forPlayer) ?? new WorldInteraction[0];
            return (interactions ?? new WorldInteraction[0]).Append(baseHelp);
        }

        // BlockFarmland names itself after its "state" variant, which the tray doesn't have.
        public override string GetPlacedBlockName(IWorldAccessor world, BlockPos pos)
        {
            return GetHeldItemName(new ItemStack(this));
        }

        public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
        {
            Block empty = world.GetBlock(CodeWithVariant("water", "empty"));
            return new ItemStack(empty ?? this);
        }
    }
}
