using System.Collections.Generic;
using RimWorld;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Foraging behavior: the fly moves toward a food source and consumes it.
    /// Driven by the olfactory food gradient sensory pathway and
    /// proboscis extension motor neurons.
    /// </summary>
    public class JobDriver_FlyForage : JobDriver
    {
        private const int EAT_DURATION = 300;

        private Thing Food => TargetThingA;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return pawn.Reserve(Food, job, 1, -1, null, errorOnFailed);
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedNullOrForbidden(TargetIndex.A);

            // Go to the food
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            // Eat the food
            Toil eatToil = ToilMaker.MakeToil("FlyEat");
            eatToil.defaultCompleteMode = ToilCompleteMode.Delay;
            eatToil.defaultDuration = EAT_DURATION;
            eatToil.tickAction = delegate
            {
                if (Food == null || Food.Destroyed)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }
                pawn.rotationTracker.FaceTarget(Food);
            };
            eatToil.WithProgressBarToilDelay(TargetIndex.A);
            yield return eatToil;

            // Cleanup also runs if a neural escape interrupts the meal.
            // Consume the food only after the full eating delay.
            Toil ingest = ToilMaker.MakeToil("FlyIngest");
            ingest.defaultCompleteMode = ToilCompleteMode.Instant;
            ingest.initAction = delegate
            {
                if (Food != null && !Food.Destroyed)
                {
                    // Actually ingest the food
                    float nutrition = Food.Ingested(pawn, pawn.needs?.food?.NutritionWanted ?? 0.5f);
                    if (pawn.needs?.food != null)
                    {
                        pawn.needs.food.CurLevel += nutrition;
                    }
                }
            };
            yield return ingest;
        }
    }
}
