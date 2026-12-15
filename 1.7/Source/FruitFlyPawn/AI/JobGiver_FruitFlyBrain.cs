using System;
using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    // Vanilla Wait can initiate combat. Use a passive job when no action is available.
    public class JobGiver_FlyIdle : ThinkNode_JobGiver
    {
        protected override Job TryGiveJob(Pawn pawn) => JobMaker.MakeJob(FlyDefOf.FlyIdle);
    }

    /// <summary>
    /// Primary AI decision node for the fruit fly pawn.
    /// Reads the CompFlyBrain's motor decoder output and translates
    /// the dominant FlyAction into a concrete RimWorld Job.
    /// </summary>
    public class JobGiver_FruitFlyPawn : ThinkNode_JobGiver
    {
        private const int MOVE_DISTANCE = 5;
        private const int FORAGE_SEARCH_RADIUS = 30;

        protected override Job TryGiveJob(Pawn pawn)
        {
            CompFlyBrain brain = pawn.TryGetComp<CompFlyBrain>();
            if (brain == null || !brain.IsInitialized || brain.Decoder == null)
                return null;

            FlyAction action = brain.Decoder.CurrentAction;

            foreach (var place in brain.Encoder.Places)
                if (action == place.Action)
                    return place.TryMakeJob(pawn);

            switch (action)
            {
                case FlyAction.Forage:
                    return TryMakeForageJob(pawn, brain);

                case FlyAction.Attack:
                    return TryMakeAttackJob(pawn, brain);

                case FlyAction.SeekCooler:
                case FlyAction.SeekWarmer:
                    return brain.Encoder.ThermalTargetStillValid(pawn, emergency: false)
                        ? MakeMoveJob(brain.Encoder.ThermalTarget) : null;

                case FlyAction.SeekLight:
                    // Use the exact sampled cell.
                    if (!brain.Encoder.LightTargetStillValid(pawn)
                        || !pawn.CanReach(brain.Encoder.LightTarget, PathEndMode.OnCell, Danger.None))
                        return null;
                    return MakeMoveJob(brain.Encoder.LightTarget);

                case FlyAction.MoveForward:
                case FlyAction.TurnAndMove:
                    var cell = FindCellAhead(pawn, brain.Decoder.HeadingAngle, MOVE_DISTANCE);
                    return cell.IsValid ? MakeMoveJob(cell) : null;

                case FlyAction.Groom:
                    return MakeGroomJob(pawn);

                default:
                    return null;
            }
        }

        internal static IntVec3 FindCellAhead(Pawn pawn, float heading, int distance, Thing avoid = null)
        {
            // Shorten a blocked move along the chosen bearing. Zero is due east.
            float dx = MathF.Cos(heading);
            float dz = MathF.Sin(heading);
            for (int i = distance; i > 0; i--)
            {
                var cell = pawn.Position + new IntVec3((int)MathF.Round(dx * i), 0, (int)MathF.Round(dz * i));
                if (!cell.InBounds(pawn.Map) || !cell.Standable(pawn.Map)
                    || cell.IsForbidden(pawn) || cell.ContainsStaticFire(pawn.Map))
                    continue;
                if (avoid != null && cell.DistanceToSquared(avoid.Position) <= pawn.Position.DistanceToSquared(avoid.Position))
                    continue;
                if (pawn.CanReach(cell, PathEndMode.OnCell, Danger.Some))
                    return cell;
            }
            return IntVec3.Invalid;
        }

        private static Job MakeMoveJob(IntVec3 targetCell)
        {
            Job job = JobMaker.MakeJob(FlyDefOf.FlyMove, targetCell);
            job.locomotionUrgency = LocomotionUrgency.Walk;
            job.expiryInterval = 200;
            return job;
        }

        private Job TryMakeForageJob(Pawn pawn, CompFlyBrain brain)
        {
            if (pawn.needs?.food == null || pawn.needs.food.NutritionWanted <= 0f)
                return null;

            Thing food = brain.Decoder.FoodTarget;
            if (food != null && !food.Destroyed && pawn.CanReach(food, PathEndMode.Touch, Danger.Some))
            {
                Job job = JobMaker.MakeJob(FlyDefOf.FlyForage, food);
                job.expiryInterval = 500;
                return job;
            }

            // Fallback: try to find any food nearby
            Thing anyFood = GenClosest.ClosestThingReachable(
                pawn.Position,
                pawn.Map,
                ThingRequest.ForGroup(ThingRequestGroup.FoodSourceNotPlantOrTree),
                PathEndMode.Touch,
                TraverseParms.For(pawn),
                FORAGE_SEARCH_RADIUS,
                t => t.def.IsNutritionGivingIngestible && pawn.RaceProps.CanEverEat(t));

            if (anyFood != null)
            {
                Job job = JobMaker.MakeJob(FlyDefOf.FlyForage, anyFood);
                job.expiryInterval = 500;
                return job;
            }

            return null;
        }

        private Job TryMakeAttackJob(Pawn pawn, CompFlyBrain brain)
        {
            Thing target = brain.Decoder.AttackTarget;
            if (SensoryEncoder.CanAttack(pawn, target) && pawn.HostileTo(target))
            {
                Job job = JobMaker.MakeJob(FlyDefOf.FlyAttack, target);
                job.maxNumMeleeAttacks = 3;
                job.expiryInterval = 300;
                return job;
            }

            return null;
        }

        private static Job MakeGroomJob(Pawn pawn)
        {
            Job job = JobMaker.MakeJob(FlyDefOf.FlyRest, pawn.Position);
            job.expiryInterval = 120;
            return job;
        }
    }
}
