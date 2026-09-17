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
        private const int FLEE_DISTANCE = 15;
        private const int FORAGE_SEARCH_RADIUS = 30;

        protected override Job TryGiveJob(Pawn pawn)
        {
            CompFlyBrain brain = pawn.TryGetComp<CompFlyBrain>();
            if (brain == null || !brain.IsInitialized || brain.Decoder == null)
                return null;

            FlyAction action = brain.Decoder.CurrentAction;

            switch (action)
            {
                case FlyAction.Flee:
                    return TryMakeFleeJob(pawn, brain);

                case FlyAction.Forage:
                    return TryMakeForageJob(pawn, brain);

                case FlyAction.Attack:
                    return TryMakeAttackJob(pawn, brain);

                case FlyAction.MoveForward:
                case FlyAction.TurnAndMove:
                    return TryMakeMoveJob(pawn, brain);

                case FlyAction.Rest:
                    return TryMakeRestJob(pawn, brain);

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

            Job job = JobMaker.MakeJob(FlyDefOf.FlyMove, targetCell);
            job.locomotionUrgency = LocomotionUrgency.Walk;
            job.expiryInterval = 200;
            return job;
        }

        private Job TryMakeFleeJob(Pawn pawn, CompFlyBrain brain)
        {
            Thing threat = brain.Decoder.ThreatSource;
            if (threat != null && !threat.Destroyed)
            {
                // Use RimWorld's built-in flee utility
                Job fleeJob = FleeUtility.FleeJob(pawn, threat, FLEE_DISTANCE);
                if (fleeJob != null)
                    return fleeJob;
            }

            // Fallback: flee in the heading direction
            float heading = brain.Decoder.HeadingAngle;
            int dx = (int)(Math.Cos(heading) * FLEE_DISTANCE);
            int dz = (int)(Math.Sin(heading) * FLEE_DISTANCE);
            IntVec3 targetCell = pawn.Position + new IntVec3(dx, 0, dz);
            targetCell = targetCell.ClampInsideMap(pawn.Map);

            if (targetCell.Standable(pawn.Map) && pawn.CanReach(targetCell, PathEndMode.OnCell, Danger.Some))
            {
                Job job = JobMaker.MakeJob(FlyDefOf.FlyFlee, targetCell);
                job.locomotionUrgency = LocomotionUrgency.Sprint;
                job.expiryInterval = 150;
                return job;
            }

            return null;
        }

        private Job TryMakeForageJob(Pawn pawn, CompFlyBrain brain)
        {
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

        private Job TryMakeRestJob(Pawn pawn, CompFlyBrain brain)
        {
            Job job = JobMaker.MakeJob(FlyDefOf.FlyRest, pawn.Position);
            job.expiryInterval = 120;
            return job;
        }
    }
}
