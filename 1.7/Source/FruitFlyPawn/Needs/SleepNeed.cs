using RimWorld;
using Verse;
using Verse.AI.Group;

namespace FruitFlyPawn
{
    internal static class SleepNeed
    {
        public static bool CanStart(Pawn pawn)
        {
            // Check whether sleep is possible only after the brain selects it.
            return pawn.needs?.rest?.CurLevelPercentage < 1f
                && Find.TickManager.TicksGame >= pawn.mindState.canSleepTick
                && pawn.GetLord()?.CurLordToil?.AllowSatisfyLongNeeds != false
                && RestUtility.CanFallAsleep(pawn);
        }
    }
}
