using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Melee attack behavior. The fly approaches a target and
    /// performs bite attacks. Driven by aggression motor neurons.
    /// </summary>
    public class JobDriver_FlyAttack : JobDriver
    {
        private Thing Target => TargetThingA;

        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true; // No reservation for combat
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            this.FailOnDespawnedOrNull(TargetIndex.A);

            // Move to melee range
            yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.Touch);

            // Attack
            Toil attackToil = ToilMaker.MakeToil("FlyAttack");
            attackToil.defaultCompleteMode = ToilCompleteMode.Delay;
            attackToil.defaultDuration = 120;
            attackToil.tickAction = delegate
            {
                if (Target == null || Target.Destroyed)
                {
                    EndJobWith(JobCondition.Incompletable);
                    return;
                }

                pawn.rotationTracker.FaceTarget(Target);

                // Attempt melee attack every 60 ticks
                if (pawn.IsHashIntervalTick(60))
                {
                    if (pawn.meleeVerbs?.TryMeleeAttack(Target) == true)
                    {
                        // Attack succeeded
                    }
                }
            };
            yield return attackToil;
        }
    }
}
