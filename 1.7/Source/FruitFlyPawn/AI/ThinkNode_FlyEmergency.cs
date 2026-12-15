using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Execute a sprint selected by the brain. The constant tree can
    /// interrupt an ongoing job only after the corresponding action wins.
    /// </summary>
    public class ThinkNode_FlyEmergency : ThinkNode_JobGiver
    {
        private const int EscapeDistance = 15;

        protected override Job TryGiveJob(Pawn pawn) => TryMakeSprint(pawn, pawn.TryGetComp<CompFlyBrain>());

        internal static Job TryMakeSprint(Pawn pawn, CompFlyBrain brain)
        {
            if (brain?.Decoder == null || !pawn.Spawned || pawn.DeadOrDowned
                || pawn.InMentalState || pawn.CurJob?.playerForced == true)
                return null;
            var action = brain.Decoder.CurrentAction;
            bool seekingRelief = action is FlyAction.SeekCooler or FlyAction.SeekWarmer;
            if (action != FlyAction.Flee && !seekingRelief)
                return null;
            if (pawn.CurJobDef == JobDefOf.Flee || pawn.CurJobDef == FlyDefOf.FlyFlee)
                return null;

            // Only a winning neural response can interrupt the current job.
            // A thermal alarm must never fall back to a random sprint.
            if (seekingRelief || brain.Encoder.ThermalEscape)
            {
                if (brain.Encoder.Temperature.Alarm <= 0f
                    || !brain.Encoder.ThermalTargetStillValid(pawn, emergency: true))
                    return null;
                var escape = JobMaker.MakeJob(FlyDefOf.FlyFlee, brain.Encoder.ThermalTarget);
                escape.locomotionUrgency = LocomotionUrgency.Sprint;
                escape.expiryInterval = 150;
                return escape;
            }

            Thing source = brain.Decoder.ThreatSource;
            bool hasSource = source != null && source.Spawned && source.Map == pawn.Map && source != pawn;
            Job job = hasSource ? FleeUtility.FleeJob(pawn, source, EscapeDistance) : null;
            if (job == null)
            {
                // With no path from RimWorld, follow the decoded escape bearing.
                var target = JobGiver_FruitFlyPawn.FindCellAhead(pawn, brain.Decoder.HeadingAngle,
                    EscapeDistance, hasSource ? source : null);
                if (!target.IsValid)
                    return null;

                job = JobMaker.MakeJob(FlyDefOf.FlyFlee, target);
                job.expiryInterval = 150;
            }

            job.locomotionUrgency = LocomotionUrgency.Sprint;
            return job;
        }
    }
}
