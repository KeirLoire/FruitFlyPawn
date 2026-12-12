using RimWorld;
using Verse;
using Verse.AI.Group;

namespace FruitFlyPawn
{
    internal static class SleepNeed
    {
        private static readonly JobGiver_GetRest ScheduledRest = new JobGiver_GetRest();

        public static bool CanStart(Pawn pawn)
        {
            if (pawn.needs?.rest == null)
                return false;

            // Honor explicit timetable blocks. Wild pawns and colonists on
            // Anything can respond to darkness before vanilla's 30% cutoff.
            var assignment = pawn.timetable?.CurrentAssignment;
            if (assignment != null && assignment != TimeAssignmentDefOf.Anything)
                return ScheduledRest.GetPriority(pawn) > 0f;

            return Find.TickManager.TicksGame >= pawn.mindState.canSleepTick
                && pawn.GetLord()?.CurLordToil?.AllowSatisfyLongNeeds != false
                && RestUtility.CanFallAsleep(pawn);
        }
    }
}
