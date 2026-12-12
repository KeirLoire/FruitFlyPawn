using System;
using FruitFlyPawn.Neural;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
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
                    // Use the exact sampled cell, including a due-east target
                    // whose bearing would otherwise be treated as random.
                    if (!brain.Encoder.LightTargetStillValid(pawn)
                        || !pawn.CanReach(brain.Encoder.LightTarget, PathEndMode.OnCell, Danger.None))
                        return null;
                    return MakeMoveJob(brain.Encoder.LightTarget);

                case FlyAction.MoveForward:
                case FlyAction.TurnAndMove:
                    return TryMakeMoveJob(pawn, brain);

                case FlyAction.Groom:
                    return MakeGroomJob(pawn);

                default:
                    return null;
            }
        }

        private Job TryMakeMoveJob(Pawn pawn, CompFlyBrain brain)
        {
            // Convert heading angle to a target cell
            float heading = brain.Decoder.HeadingAngle;
            if (heading == 0f)
            {
                // Random heading when no specific direction
                heading = Rand.Range(0f, (float)Math.PI * 2f);
            }

            int dx = (int)(Math.Cos(heading) * MOVE_DISTANCE);
            int dz = (int)(Math.Sin(heading) * MOVE_DISTANCE);
            IntVec3 targetCell = pawn.Position + new IntVec3(dx, 0, dz);

            // Clamp to map bounds and find walkable cell
            targetCell = targetCell.ClampInsideMap(pawn.Map);
            if (!targetCell.Standable(pawn.Map) || !pawn.CanReach(targetCell, PathEndMode.OnCell, Danger.Some))
            {
                // Try to find a nearby walkable cell
                if (!CellFinder.TryFindRandomCellNear(pawn.Position, pawn.Map, MOVE_DISTANCE,
                    c => c.Standable(pawn.Map) && pawn.CanReach(c, PathEndMode.OnCell, Danger.Some), out targetCell))
                {
                    return null;
                }
            }

            return MakeMoveJob(targetCell);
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
            if (target != null && !target.Destroyed && pawn.CanReach(target, PathEndMode.Touch, Danger.Deadly))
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
