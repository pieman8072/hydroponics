using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace Hydroponics
{
    /// <summary>
    /// A bright lamp panel. Clicking the underside of a block hangs it from the ceiling; anything else stands it on the floor
    /// (or hangs it, when clicking the side of a block with something solid above).
    /// </summary>
    public class BlockGrowLamp : Block
    {
        public override bool TryPlaceBlock(IWorldAccessor world, IPlayer byPlayer, ItemStack itemstack, BlockSelection blockSel, ref string failureCode)
        {
            string position = ChoosePosition(world.BlockAccessor, blockSel.Position, blockSel.Face);
            Block block = world.GetBlock(CodeWithVariant("position", position)) ?? this;
            if (!block.CanPlaceBlock(world, byPlayer, blockSel, ref failureCode)) return false;
            return block.DoPlaceBlock(world, byPlayer, blockSel, itemstack);
        }

        /// <summary>"ceiling" or "floor" for a lamp placed at <paramref name="pos"/> by clicking <paramref name="face"/>.</summary>
        public static string ChoosePosition(IBlockAccessor ba, BlockPos pos, BlockFacing face)
        {
            if (face == BlockFacing.DOWN) return "ceiling";
            if (face == BlockFacing.UP) return "floor";
            BlockPos up = pos.UpCopy();
            return ba.GetBlock(up).SideIsSolid(ba, up, BlockFacing.indexDOWN) ? "ceiling" : "floor";
        }

        public override ItemStack OnPickBlock(IWorldAccessor world, BlockPos pos)
        {
            return new ItemStack(world.GetBlock(CodeWithVariant("position", "ceiling")) ?? this);
        }
    }
}
