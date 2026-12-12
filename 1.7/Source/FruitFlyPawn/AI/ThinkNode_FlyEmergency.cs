using System;
using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Both think trees use the same neural decision. The constant tree can
    /// interrupt an ongoing job without waiting for a second spike threshold.
    /// </summary>
    public class ThinkNode_FlyEmergency : ThinkNode_JobGiver
    {
        private const int EscapeDistance = 15;

        protected override Job TryGiveJob(Pawn pawn)
        {
            var brain = pawn.TryGetComp<CompFlyBrain>();
            if (brain?.Decoder == null || !pawn.Spawned || pawn.DeadOrDowned)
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
                // A hit can come from a vanished source or have no instigator.
                // Use the impact direction when available, otherwise pick a heading.
                float angle = brain.Encoder.EscapeHeading ?? Rand.Range(0f, 2f * MathF.PI);
                var step = new IntVec3((int)(MathF.Cos(angle) * EscapeDistance), 0,
                    (int)(MathF.Sin(angle) * EscapeDistance));
                var target = (pawn.Position + step).ClampInsideMap(pawn.Map);

                bool CanEscapeTo(IntVec3 cell) =>
                    cell != pawn.Position && cell.Standable(pawn.Map)
                    && (!hasSource || cell.DistanceToSquared(source.Position) > pawn.Position.DistanceToSquared(source.Position))
                    && pawn.CanReach(cell, PathEndMode.OnCell, Danger.Some);

                if (!CanEscapeTo(target) && !CellFinder.TryFindRandomCellNear(target, pawn.Map, 8, CanEscapeTo, out target))
                    return null;

                job = JobMaker.MakeJob(FlyDefOf.FlyFlee, target);
                job.expiryInterval = 150;
            }

            job.locomotionUrgency = LocomotionUrgency.Sprint;
            return job;
        }
    }
}
