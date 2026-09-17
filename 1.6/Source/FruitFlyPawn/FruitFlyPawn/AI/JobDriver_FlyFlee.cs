using System.Collections.Generic;
using Verse;
using Verse.AI;

namespace FruitFlyPawn
{
    /// <summary>
    /// Emergency escape locomotion driven by the Giant Fiber system.
    /// The fly sprints away from the threat source at maximum speed.
    /// In real Drosophila, the Giant Fiber escape response triggers
    /// within 10ms — the fastest reflex in the insect's repertoire.
    /// </summary>
    public class JobDriver_FlyFlee : JobDriver
    {
        public override bool TryMakePreToilReservations(bool errorOnFailed)
        {
            return true;
        }

        protected override IEnumerable<Toil> MakeNewToils()
        {
            Toil fleeToil = Toils_Goto.GotoCell(TargetIndex.A, PathEndMode.OnCell);
            fleeToil.defaultCompleteMode = ToilCompleteMode.PatherArrival;
            yield return fleeToil;
        }
    }
}
